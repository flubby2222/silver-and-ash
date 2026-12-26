using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The stagger of issue #1086 on the crossbow skeleton (issue #334), which does what no other enemy does: it runs away and
/// shoots. A heavy foe: it stands, neither runs nor begins to span; a shot it has begun still comes. The rules it shares
/// with the others are in <see cref="StaggerTests"/>. The shipped values, only more health.
/// </summary>
public class CrossbowSkeletonStaggerTests
{
    private static readonly Balance Shipped = Balance.Default with
    {
        CrossbowSkeleton = Balance.Default.CrossbowSkeleton with { MaxHealth = 1_000_000 },
    };

    private static readonly PlayerInput Forward = PlayerInput.None with { Move = Vector2.UnitY };

    // Long enough for a whole shot and the wait after it, or for a player to walk up.
    private static readonly StaggerStep Long = new() { Seconds = 5f, GraceSeconds = 1f };

    private static int Ticks(float seconds) => SimulationClock.SecondsToTicks(seconds);

    private static (GameWorld World, CrossbowSkeleton Skeleton) Hall(int cellsAhead, int cells = 24)
    {
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, cells).Select(z => z == 0 ? "...P..." : ".......")))
            .WithEnemies([], [], skeletonCells: [(3, cellsAhead)]);
        var world = new GameWorld(level, 1, Shipped) { PlayersCannotDie = true };
        return (world, world.CrossbowSkeletons[0]);
    }

    // One tick, the player looking at the skeleton; how far it got.
    private static float Step(GameWorld world, CrossbowSkeleton skeleton, PlayerInput input)
    {
        var before = skeleton.Position;
        PhotoStudio.Face(world.Player, before + new Vector3(0f, 1f, 0f));
        world.Tick(input);
        return Vector3.Distance(before, skeleton.Position);
    }

    [Fact]
    public void A_charged_blow_stops_it_on_its_flight_and_then_it_runs_on()
    {
        var (world, skeleton) = Hall(cellsAhead: 2);
        world.Player.EquipMelee(WeaponKind.SilverBlade);
        var charge = Ticks(Balance.Default.Blade.ChargeTime) + 1;
        var ran = 0f;
        for (var held = 0; held < charge || !Reaches(world, skeleton); held++)
        {
            ran = Step(world, skeleton, Forward with { Melee = true });
            Assert.True(held < 600, "The player never caught it.");
        }

        Assert.Equal(CrossbowSkeletonState.Evading, skeleton.State);
        Assert.True(skeleton.IsRunning && ran > 0.01f, "It was not running - the test would prove nothing.");

        // The tick of the blow is the first of its ticks.
        var step = Step(world, skeleton, PlayerInput.None);
        Assert.Single(world.Events, e => e is EnemyStaggered stagger && stagger.TargetId == skeleton.Id);
        for (var tick = 1; tick <= Ticks(Balance.Default.Stagger.Heavy.Seconds); tick++)
        {
            Assert.Equal(0f, step, 0.0001f);
            Assert.Equal((0f, 0), (skeleton.Velocity.Length(), skeleton.GaitTicks));
            Assert.DoesNotContain(world.Events, e => e is CrossbowSkeletonStepped);
            step = Step(world, skeleton, PlayerInput.None);
        }

        Assert.True(step > 0.001f, "It did not run on after its stagger.");
        Assert.Equal(CrossbowSkeletonState.Evading, skeleton.State);
    }

    [Fact]
    public void It_does_not_begin_to_run_from_a_player_who_comes_near_while_it_staggers()
    {
        var (world, skeleton) = Hall(cellsAhead: 2);
        Assert.True(skeleton.Stagger.TryStart(Long, 0));

        for (var tick = 0; tick < Ticks(Long.Seconds); tick++)
        {
            Assert.Equal(0f, Step(world, skeleton, PlayerInput.None), 0.0001f);
            Assert.NotEqual(CrossbowSkeletonState.Evading, skeleton.State);
            Assert.DoesNotContain(world.Events, e => e is CrossbowSkeletonWindUp);
        }

        Step(world, skeleton, PlayerInput.None);
        Assert.Equal(CrossbowSkeletonState.Evading, skeleton.State);
    }

    [Fact]
    public void It_does_not_begin_to_span_while_it_staggers_and_does_so_right_after()
    {
        // From the shot on: the recoil and the wait after it run on, so nothing but the stagger holds the next one back.
        var (world, skeleton) = Hall(cellsAhead: 5);
        Assert.True(RunUntil(world, PlayerInput.None, 600, w => w.Events.Any(e => e is CrossbowSkeletonShot)), "It never shot.");
        var rest = Balance.Default.CrossbowSkeleton.RecoverTime + Balance.Default.CrossbowSkeleton.PauseTime;
        Assert.True(rest < Long.Seconds, "The stagger is too short - the test would prove nothing.");
        Assert.True(skeleton.Stagger.TryStart(Long, 0));

        Assert.DoesNotContain(Run(world, PlayerInput.None, Ticks(Long.Seconds)), e => e is CrossbowSkeletonWindUp);

        Assert.Equal(CrossbowSkeletonState.Ready, skeleton.State);
        world.Tick(PlayerInput.None);
        Assert.Single(world.Events, e => e is CrossbowSkeletonWindUp);
    }

    [Theory]
    [InlineData(CrossbowSkeletonState.Announcing)]
    [InlineData(CrossbowSkeletonState.Settling)]
    public void A_player_who_comes_near_during_its_shot_makes_it_run_only_after_the_stagger(CrossbowSkeletonState begun)
    {
        // As ever it takes the crossbow down when somebody is too near - but the running waits.
        var (world, skeleton) = Hall(cellsAhead: 5);
        Assert.True(RunUntil(world, PlayerInput.None, 600, _ => skeleton.State == begun), "It never got that far.");
        Assert.True(skeleton.Stagger.TryStart(Long, 0));

        // The player is there at once: a walk would take longer than the shot.
        world.Player.TeleportTo(skeleton.Position - new Vector3(0f, 0f, Balance.Default.CrossbowSkeleton.EvadeRange - 1f));
        var events = new List<GameEvent>();
        for (var tick = 0; tick < Ticks(Long.Seconds); tick++)
        {
            Assert.Equal(0f, Step(world, skeleton, PlayerInput.None), 0.0001f);
            Assert.NotEqual(CrossbowSkeletonState.Evading, skeleton.State);
            events.AddRange(world.Events);
        }

        Assert.Equal(begun == CrossbowSkeletonState.Announcing ? 1 : 0, events.Count(e => e is CrossbowSkeletonBrokeOff));
        Assert.DoesNotContain(events, e => e is CrossbowSkeletonShot or CrossbowSkeletonWindUp);
        Step(world, skeleton, PlayerInput.None);
        Assert.Equal(CrossbowSkeletonState.Evading, skeleton.State);
    }

    private static bool Reaches(GameWorld world, CrossbowSkeleton skeleton)
    {
        PhotoStudio.Face(world.Player, skeleton.Position + new Vector3(0f, 1f, 0f));
        return MeleeStrike.Hits(world.Level, world.Player.EyePosition, world.Player.View.Forward, skeleton.Body, Balance.Default.Blade);
    }
}
