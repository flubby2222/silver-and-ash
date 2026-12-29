using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>What others do to its body: heal it, hit it, kill it, pull it, stun it.</summary>
public partial class CrossbowSkeletonTests
{
    // It neither sees nor fears anybody, so it stands where it was put.
    private static readonly Balance Blind = Balance.Default with
    {
        Ghoul = Balance.Default.Ghoul with { SightRange = 0f },
        CrossbowSkeleton = Balance.Default.CrossbowSkeleton with { SightRange = 0f, EvadeRange = 0f, EvadeEndRange = 0f },
    };

    // Under a low ceiling: the warden looks at the middle of its body, not over its head into the stone.
    [Theory]
    [InlineData(150)]
    [InlineData(20)]
    public void The_ring_of_a_crypt_warden_heals_it_also_in_a_low_passage(int hurt)
    {
        var healed = Math.Min(hurt, Balance.Default.CryptWarden.RingHeal);
        var level = Hall(9, 9);
        level = level.WithCells(from x in Enumerable.Range(0, 9) from z in Enumerable.Range(0, 9) select (x, z, new Cell(false, 0f, 2.6f)));
        var warden = new CryptWarden(1, level.CellCenter(4, 4), -Vector3.UnitZ);
        var skeleton = new CrossbowSkeleton(2, warden.Position + new Vector3(2f, 0f, 0f));
        var player = new Player(level, new Random(0));
        player.PlaceAt(warden.Position - new Vector3(0f, 0f, Balance.Default.CryptWarden.RingTriggerRange - 0.5f));
        skeleton.TakeDamage(hurt, []);
        var events = new List<GameEvent>();
        for (var tick = 0; tick < 1200 && !events.Any(e => e is CryptWardenRingReleased); tick++)
        {
            warden.Act(level, [player], [], events, null, [warden, skeleton]);
            warden.Tick(events);
        }

        Assert.Equal(healed, Assert.Single(events.OfType<CryptWardenRingHealed>()).Amount);
        Assert.Equal(Values.MaxHealth - hurt + healed, skeleton.Health);
    }

    [Fact]
    public void Dead_it_takes_no_more_harm_and_a_shot_flies_on_over_its_bones()
    {
        var level = LevelParser.Parse("P\n.\n.\n.\n.\n.").WithEnemies([(0, 4)], [], skeletonCells: [(0, 2)]);
        Assert.Contains(ShotAtTheGhoul(level, dead: false), e => e is CrossbowSkeletonHit);
        var events = ShotAtTheGhoul(level, dead: true);
        Assert.DoesNotContain(events, e => e is CrossbowSkeletonHit or CrossbowSkeletonDied);
        Assert.Contains(events, e => e is GhoulHit);
    }

    // The bones disappear once and do not come back while the game goes on.
    [Fact]
    public void Its_bones_disappear_after_a_while_and_stay_away()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\n.").WithEnemies([], [], skeletonCells: [(0, 2)]), 1, Blind);
        var skeleton = world.CrossbowSkeletons[0];
        skeleton.TakeDamage(Values.MaxHealth, []);
        var lies = SimulationClock.SecondsToTicks(Values.CorpseTime);

        for (var tick = 1; tick <= lies + SimulationClock.TicksPerSecond; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.True(skeleton.IsGone == (tick >= lies), $"Gone is {skeleton.IsGone} in tick {tick} of {lies}.");
        }
    }

    // A wave that has not come out yet: all of it is in the floor, and shots fly on over it until it has risen.
    [Fact]
    public void It_waits_in_the_floor_and_cannot_be_hit_until_it_has_risen()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\n.").WithEnemies([], [], skeletonCells: [(0, 2)]), 1, Blind);
        var skeleton = world.CrossbowSkeletons[0];
        PhotoStudio.Face(world.Player, skeleton.Position + new Vector3(0f, 1.2f, 0f));
        ((IEnemy)skeleton).HideAt(world.Level, skeleton.Position);
        Assert.Equal(-BodySizes.CrossbowSkeleton.Height, skeleton.ShownPosition.Y - skeleton.Position.Y, 0.001f);
        Assert.False(IsHit());

        const int Rises = 60;
        ((IEnemy)skeleton).Emerge(Rises);
        for (var tick = 1; tick < Rises; tick++)
        {
            var before = skeleton.ShownPosition.Y;
            Assert.False(IsHit(), $"Hit in tick {tick} of rising.");
            Assert.InRange(skeleton.ShownPosition.Y, before + 0.001f, skeleton.Position.Y);
        }

        world.Tick(PlayerInput.None);
        Assert.Equal(skeleton.Position, skeleton.ShownPosition);
        Assert.True(Enumerable.Range(0, 60).Any(_ => IsHit()), "Risen it was never hit - the test would prove nothing.");

        // He pulls the trigger again and again: the pistol shoots as soon as it can.
        bool IsHit() => Run(world, PlayerInput.None with { Shoot = world.Ticks % 2 == 0 }, 1).Any(e => e is CrossbowSkeletonHit);
    }

    // The skeleton stands between the player and the ghoul he aims at.
    private static List<GameEvent> ShotAtTheGhoul(Level level, bool dead)
    {
        var world = new GameWorld(level, 1, Blind);
        var skeleton = world.CrossbowSkeletons[0];
        if (dead)
        {
            var death = new List<GameEvent>();
            Assert.Equal(Values.MaxHealth, skeleton.TakeDamage(Values.MaxHealth, death));
            Assert.Equal([typeof(CrossbowSkeletonHit), typeof(CrossbowSkeletonDied)], death.Select(e => e.GetType()));

            // A second blow in the same tick: it dies only once.
            Assert.Equal(0, skeleton.TakeDamage(Values.MaxHealth, death));
            Assert.Equal(2, death.Count);
        }

        PhotoStudio.Face(world.Player, world.Ghouls[0].Position + new Vector3(0f, 0.5f, 0f));
        return Run(world, PlayerInput.None with { Shoot = true }, 1);
    }

    // The skull ends where the model ends: a shot right over it misses.
    [Theory]
    [InlineData(-0.06f, true)]
    [InlineData(0.06f, false)]
    public void A_shot_hits_its_skull_and_not_the_air_above_it(float aboveTheTop, bool hits)
    {
        var level = LevelParser.Parse("P\n.\n.\n.").WithEnemies([], [], skeletonCells: [(0, 1)]);
        var world = new GameWorld(level, 1, Blind);
        PhotoStudio.Face(world.Player, world.CrossbowSkeletons[0].Position + new Vector3(0f, BodySizes.CrossbowSkeleton.Height + aboveTheTop, 0f));

        var events = Run(world, PlayerInput.None with { Shoot = true }, 1);

        Assert.Contains(events, e => e is ShotFired);
        Assert.Equal(hits, events.Any(e => e is CrossbowSkeletonHit));
    }

    // It walks on the floor: the whip pulls it to the edge of a pit and not into it.
    [Fact]
    public void The_whip_does_not_drag_it_into_a_pit()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\n_\n.").WithEnemies([], [], skeletonCells: [(0, 3)]), 1, Blind);
        world.Player.EquipMelee(WeaponKind.Whip);
        const float PitFar = 6f;

        var events = Run(world, PlayerInput.None with { Melee = true }, 1);
        events.AddRange(Run(world, PlayerInput.None, 90));

        Assert.Single(events, e => e is MeleePulled);
        Assert.InRange(world.CrossbowSkeletons[0].Position.Z, PitFar - BodySizes.CrossbowSkeleton.Radius, PitFar);
        Assert.Equal(0f, world.CrossbowSkeletons[0].Position.Y, 0.001f);
    }

    // On its way up to a far player it is stunned, or slides: it stands (or only slides), and then it starts from standing again.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stopped_on_its_walk_it_does_nothing_and_then_walks_on_from_standing(bool stunned)
    {
        var world = World(7, cannotDie: true);
        var skeleton = world.CrossbowSkeletons[0];
        Assert.True(RunUntil(world, PlayerInput.None, 200, _ => Speed() > Values.WalkSpeed - 0.01f), "It never walked.");
        const int Stopped = 20;
        if (stunned)
        {
            skeleton.Status.Apply(StatusKind.Stun, Stopped + 1, 0);
        }
        else
        {
            skeleton.Knockback.Blow(Vector3.UnitZ, 1f, Stopped / (float)SimulationClock.TicksPerSecond);
            Assert.Equal(Stopped, skeleton.Knockback.TicksLeft);
        }

        var (at, facing) = (skeleton.Position, skeleton.Facing);
        for (var tick = 1; tick <= Stopped; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.Equal(0, skeleton.GaitTicks);
            Assert.Equal(facing, skeleton.Facing);
            Assert.Equal(stunned ? 0f : 1f / Stopped * tick, skeleton.Position.Z - at.Z, 0.001f);
            Assert.True(!stunned || skeleton.Velocity == Vector3.Zero, $"Stunned it still has the speed {skeleton.Velocity}.");
        }

        Assert.True(RunUntil(world, PlayerInput.None, 3, _ => Speed() is > 0f and < 1f && !skeleton.Knockback.IsActive), "It did not walk on.");
        Assert.Equal(Values.WalkSpeed / CrossbowSkeletonGait.WalkUp, Speed(), 0.001f);

        float Speed() => (skeleton.Velocity with { Y = 0f }).Length();
    }
}
