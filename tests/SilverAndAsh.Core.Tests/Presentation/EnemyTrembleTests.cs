using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>Issue #1529: Gorm and the stronger ghoul tremble when a weapon hit lands - in the picture only.</summary>
public sealed class EnemyTrembleTests
{
    private const float Tick = SimulationClock.SecondsPerTick;

    private static readonly TrembleBalance Table = Balance.Default.Tremble;

    // The boss fight of the test kit with a ghoul standing in a side column of the hall as well.
    private const string Hall =
        "##.P.##\n###.###\n#.....#\n#.....#\n#.....#\n#G....#\n#.....#\n#.....#\n#.....#\n#.....#\n#..T..#\n#.....#";

    // The fight has begun: the player is in the sealed boss room.
    private static GameWorld World(bool strong = true, bool still = false)
    {
        var balance = TestKit.Tough;
        var variant = balance.Variants.Ghoul with { MinDistance = 0, Chance = strong ? 1f : 0f, ChancePerStep = 0f, MaxChance = strong ? 1f : 0f };
        var world = TestKit.GormHallWorld(LevelParser.Parse(Hall), balance: balance with
        {
            Ghoul = balance.Ghoul with { MaxHealth = 100_000, Speed = still ? 0f : balance.Ghoul.Speed },
            Gorm = balance.Gorm with { MaxHealth = 100_000 },
            Variants = balance.Variants with { Ghoul = variant },
        });
        TestKit.EnterGormHall(world);
        return world;
    }

    private static TargetHitBy Hit(int target, Weapon weapon = Weapon.Pistol, float charge = 0f, int player = 0) =>
        new(target, player, weapon) { Charge = charge };

    // How far the ghoul is moved in each frame after one hit, tick by tick, until it has stood still for good.
    private static List<Vector3> Shown(EnemyTremble tremble, Ghoul ghoul, int ticks, float yaw = 0f)
    {
        var shown = new List<Vector3>();
        for (var tick = 0; tick < ticks; tick++)
        {
            tremble.Step(Tick);
            shown.Add(tremble.Show(ghoul, yaw));
        }

        return shown;
    }

    private static int LastMoved(List<Vector3> shown) => shown.FindLastIndex(offset => offset != Vector3.Zero) + 1;

    private static void Near(Vector3 expected, Vector3 actual) =>
        Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"Expected {expected}, got {actual}.");

    private static void Aim(Player player, Vector3 point)
    {
        var direction = Vector3.Normalize(point - player.EyePosition);
        player.Look(PlayerInput.None with
        {
            Look = new Vector2(
                -(MathF.Atan2(direction.X, direction.Z) - player.View.YawRadians) / ControlSettings.MouseSensitivity,
                -(MathF.Asin(direction.Y) - player.View.PitchRadians) / ControlSettings.MouseSensitivity),
        });
    }

    [Fact]
    public void The_same_hits_give_the_same_places_and_hit_bodies_with_and_without_it()
    {
        // The ghoul stands still, out of the way of the shots at Gorm.
        var drawn = World(still: true);
        var bare = World(still: true);
        var tremble = new EnemyTremble(Table);
        var moved = new HashSet<int>();
        for (var tick = 0; tick < 600; tick++)
        {
            // Slower than the pistol can fire.
            var input = tick % 60 == 0 ? PlayerInput.None with { Shoot = true } : PlayerInput.None;

            // Alternately at the ghoul and at Gorm; both worlds aim by what they hold themselves.
            foreach (var world in (GameWorld[])[drawn, bare])
            {
                var target = tick / 60 % 2 == 0 ? world.Ghouls[0].Position : world.Gorm!.Position;
                Aim(world.Player, target + new Vector3(0f, 0.9f, 0f));
                world.Tick(input);
            }

            foreach (var gameEvent in drawn.Events)
            {
                tremble.OnEvent(gameEvent);
            }

            tremble.Step(Tick);
            var ghoul = drawn.Ghouls[0];
            if (tremble.Show(ghoul, MathF.Atan2(ghoul.Facing.X, ghoul.Facing.Z)) != Vector3.Zero)
            {
                moved.Add(ghoul.Id);
            }

            if (tremble.Show(drawn.Gorm!) != Vector3.Zero)
            {
                moved.Add(drawn.Gorm!.Id);
            }

            Assert.Equal(bare.Events.Select(e => e.ToString()), drawn.Events.Select(e => e.ToString()));
            Assert.Equal(bare.Ghouls[0].Position, ghoul.Position);
            Assert.Equal(bare.Ghouls[0].Body, ghoul.Body);
            Assert.Equal(bare.Ghouls[0].Facing, ghoul.Facing);
            Assert.Equal(bare.Gorm!.Position, drawn.Gorm!.Position);
            Assert.Equal(bare.Gorm!.Body, drawn.Gorm!.Body);
            Assert.Equal(bare.Gorm!.ShotBodies, drawn.Gorm!.ShotBodies);
            Assert.Equal(bare.Gorm!.Facing, drawn.Gorm!.Facing);
        }

        Assert.True(moved.SetEquals([drawn.Ghouls[0].Id, drawn.Gorm!.Id]), "Both must have been hit and have trembled.");
    }

    [Fact]
    public void A_burning_enemy_does_not_tremble()
    {
        var world = World();
        var ghoul = world.Ghouls[0];
        var gorm = world.Gorm!;
        var tremble = new EnemyTremble(Table);
        world.ApplyStatus(ghoul, StatusKind.CleansingFlame, world.Player);
        world.ApplyStatus(gorm, StatusKind.CleansingFlame, world.Player);
        var pulses = 0;
        for (var tick = 0; tick < 12 * SimulationClock.TicksPerSecond; tick++)
        {
            world.Tick(PlayerInput.None);
            pulses += world.Events.OfType<TargetHitBy>().Count(hit => hit.Weapon == Weapon.CleansingFlame);
            foreach (var gameEvent in world.Events)
            {
                tremble.OnEvent(gameEvent);
            }

            tremble.Step(Tick);
            Assert.Equal(Vector3.Zero, tremble.Show(ghoul, 0f));
            Assert.Equal(Vector3.Zero, tremble.Show(gorm));
        }

        Assert.True(pulses >= 4, "The flame never pulsed - the test would prove nothing.");
    }

    [Fact]
    public void A_weapon_hit_on_a_burning_enemy_trembles_once_and_dies_down()
    {
        var ghoul = World().Ghouls[0];
        var tremble = new EnemyTremble(Table);
        tremble.OnEvent(Hit(ghoul.Id));
        var shown = new List<Vector3>();
        for (var tick = 0; tick < 3 * Table.Light.Ticks; tick++)
        {
            tremble.OnEvent(Hit(ghoul.Id, Weapon.CleansingFlame));
            tremble.Step(Tick);
            shown.Add(tremble.Show(ghoul, 0f));
        }

        Assert.Equal(Table.Light.Ticks - 1, LastMoved(shown));
    }

    [Theory]
    [InlineData(Weapon.Pistol, 0f, false)]
    [InlineData(Weapon.Blade, 0f, false)]
    [InlineData(Weapon.Blunderbuss, 0f, false)]
    [InlineData(Weapon.Blade, 1f, true)]
    [InlineData(Weapon.Club, 0f, true)]
    [InlineData(Weapon.HuntersAxe, 0f, true)]
    [InlineData(Weapon.Rifle, 0f, true)]
    public void Light_and_heavy_hits_shake_as_long_and_as_far_as_the_table_says(Weapon weapon, float charge, bool heavy)
    {
        var world = World();
        var ghoul = world.Ghouls[0];
        var tremble = new EnemyTremble(Table);
        var step = heavy ? Table.Heavy : Table.Light;
        tremble.OnEvent(Hit(ghoul.Id, weapon, charge));
        var shown = Shown(tremble, ghoul, 2 * Table.Heavy.Ticks);

        // Facing along +Z the sideways shake is along X.
        Assert.Equal(step.Ticks - 1, LastMoved(shown));
        Assert.Equal(step.Ghoul, shown.Max(offset => MathF.Abs(offset.X)), 5);
        Assert.Contains(shown, offset => offset.X > 0f);
        Assert.Contains(shown, offset => offset.X < 0f);
        Assert.All(shown, offset => Assert.Equal(0f, offset.Y));
    }

    [Fact]
    public void Gorm_shakes_further_than_the_ghoul_and_dies_down()
    {
        var world = World();
        var gorm = world.Gorm!;
        var tremble = new EnemyTremble(Table);
        tremble.OnEvent(Hit(gorm.Id, Weapon.Club));
        var across = Vector3.Normalize(new Vector3(-gorm.Facing.Z, 0f, gorm.Facing.X));
        var shown = new List<float>();
        for (var tick = 0; tick < Table.Heavy.Ticks + 2; tick++)
        {
            tremble.Step(Tick);
            shown.Add(MathF.Abs(Vector3.Dot(tremble.Show(gorm), across)));
        }

        Assert.Equal(Table.Heavy.Gorm, shown.Max(), 5);
        Assert.True(shown[0] > shown[Table.Heavy.Ticks - 3], "It dies down.");
        Assert.Equal(0f, shown[^1]);
    }

    [Fact]
    public void The_ordinary_ghoul_does_not_tremble_and_keeps_its_jerk()
    {
        var ghoul = World(strong: false).Ghouls[0];
        var tremble = new EnemyTremble(Table);
        tremble.OnEvent(Hit(ghoul.Id, Weapon.Club));

        Assert.All(Shown(tremble, ghoul, 30), offset => Assert.Equal(Vector3.Zero, offset));
        Assert.False(tremble.Trembles(ghoul));
        Assert.True(tremble.Trembles(World().Ghouls[0]));
    }

    [Fact]
    public void A_dead_enemy_does_not_tremble()
    {
        var ghoul = World().Ghouls[0];
        var tremble = new EnemyTremble(Table);
        tremble.OnEvent(Hit(ghoul.Id, Weapon.Club));
        ghoul.TakeDamage(1_000_000, []);

        Assert.True(ghoul.IsDead);
        Assert.False(tremble.Trembles(ghoul));
        Assert.All(Shown(tremble, ghoul, 30), offset => Assert.Equal(Vector3.Zero, offset));
    }

    [Fact]
    public void With_the_table_at_nothing_the_ghoul_stands_still_and_keeps_its_jerk()
    {
        var ghoul = World().Ghouls[0];
        var none = new TrembleStep { Ticks = 0, Ghoul = 0f, Gorm = 0f };
        var tremble = new EnemyTremble(new TrembleBalance { Light = none, Heavy = none });
        tremble.OnEvent(Hit(ghoul.Id, Weapon.Club));

        Assert.False(tremble.Trembles(ghoul));
        Assert.All(Shown(tremble, ghoul, 30), offset => Assert.Equal(Vector3.Zero, offset));
    }

    [Fact]
    public void A_melee_hit_shakes_once_the_swing_has_arrived()
    {
        var ghoul = World().Ghouls[0];
        var tremble = new EnemyTremble(Table);
        tremble.OnEvent(Hit(ghoul.Id, Weapon.Blade), 10 * Tick);
        var shown = Shown(tremble, ghoul, 40);

        Assert.InRange(shown.FindIndex(offset => offset != Vector3.Zero), 9, 11);
        Assert.InRange(LastMoved(shown), 9 + Table.Light.Ticks - 1, 11 + Table.Light.Ticks - 1);
    }

    [Fact]
    public void A_shot_starts_at_once_whatever_the_swing_takes()
    {
        var ghoul = World().Ghouls[0];
        var tremble = new EnemyTremble(Table);
        tremble.OnEvent(Hit(ghoul.Id), 10 * Tick);

        Assert.NotEqual(Vector3.Zero, Shown(tremble, ghoul, 1)[0]);
    }

    // Issue #334: it trembles like the stronger ghoul, but its bones do the shove back themselves.
    [Theory]
    [InlineData(Weapon.Pistol)]
    [InlineData(Weapon.Club)]
    public void A_crossbow_skeleton_trembles_to_the_sides_only_until_it_is_dead(Weapon weapon)
    {
        var step = weapon == Weapon.Pistol ? Table.Light : Table.Heavy;
        var skeleton = new CrossbowSkeleton(7, Vector3.Zero, Vector3.UnitZ);
        var tremble = new EnemyTremble(Table);
        tremble.OnEvent(Hit(skeleton.Id, weapon));
        var shown = new List<Vector3>();
        for (var tick = 0; tick < 2 * step.Ticks; tick++)
        {
            tremble.Step(Tick);
            shown.Add(tremble.Show(skeleton));
            Assert.Equal(shown[^1], tremble.OffsetOf(skeleton.Id));
        }

        Assert.Equal(step.CrossbowSkeleton, shown.Max(offset => offset.X), 4);
        Assert.InRange(shown.Min(offset => offset.X), -step.CrossbowSkeleton, -0.5f * step.CrossbowSkeleton);
        Assert.All(shown, offset => Assert.Equal((0f, 0f), (offset.Y, offset.Z)));
        Assert.Equal(step.Ticks - 1, LastMoved(shown));
        Assert.Equal(Vector3.Zero, skeleton.Position);

        tremble.OnEvent(Hit(skeleton.Id, Weapon.Club));
        skeleton.TakeDamage(1_000_000, []);
        tremble.Step(Tick);

        Assert.Equal(Vector3.Zero, tremble.Show(skeleton));
        Assert.Equal(Vector3.Zero, tremble.OffsetOf(skeleton.Id));
    }

    // When the second hit comes; the ticks follow from the table and the pause.
    public enum After
    {
        TooSoon,
        LongEnough,
        AtOnce,
        LateInAHeavyOne,
        Over,
    }

    private static int TicksOf(After after) => after switch
    {
        After.TooSoon => (int)EnemyTremble.RestartAfterTicks / 2,
        After.LongEnough => (int)EnemyTremble.RestartAfterTicks + 1,
        After.AtOnce => 3,
        After.LateInAHeavyOne => (int)EnemyTremble.RestartAfterTicks + 3,
        _ => Table.Heavy.Ticks + 1,
    };

    // Whether the second hit starts anew (then the figure stands still its own length after it) or the first runs on.
    [Theory]
    [InlineData(Weapon.Pistol, Weapon.Pistol, After.TooSoon, false)]          // too soon: the first runs on
    [InlineData(Weapon.Pistol, Weapon.Pistol, After.LongEnough, true)]        // late enough: anew
    [InlineData(Weapon.Pistol, Weapon.Club, After.AtOnce, true)]              // a heavy one interrupts at once
    [InlineData(Weapon.Club, Weapon.Club, After.LateInAHeavyOne, false)]      // the same heavy weapon lets it run out
    [InlineData(Weapon.Rifle, Weapon.Club, After.AtOnce, true)]               // another weapon shows at once
    [InlineData(Weapon.Club, Weapon.Pistol, After.LateInAHeavyOne, true)]
    [InlineData(Weapon.Club, Weapon.Pistol, After.Over, true)]                // once over, anything starts again
    public void Quick_hits_do_not_flicker(Weapon first, Weapon second, After after, bool anew)
    {
        // Otherwise the cases would prove nothing.
        Assert.True(TicksOf(After.LongEnough) < Table.Light.Ticks && TicksOf(After.LateInAHeavyOne) < Table.Heavy.Ticks);
        static int Length(Weapon weapon) => (weapon is Weapon.Pistol ? Table.Light : Table.Heavy).Ticks;
        var ghoul = World().Ghouls[0];
        var tremble = new EnemyTremble(Table);
        tremble.OnEvent(Hit(ghoul.Id, first));
        var shown = Shown(tremble, ghoul, TicksOf(after));
        tremble.OnEvent(Hit(ghoul.Id, second));
        shown.AddRange(Shown(tremble, ghoul, 2 * Table.Heavy.Ticks));

        Assert.Equal((anew ? TicksOf(after) + Length(second) : Length(first)) - 1, LastMoved(shown));
    }

    // A swing is judged where it arrives, and what still runs goes on until then. Whip shortly after the pistol, club shortly
    // after the rifle.
    [Theory]
    [InlineData(Weapon.Pistol, Weapon.Whip, 3, 15)]
    [InlineData(Weapon.Rifle, Weapon.Club, 18, 5)]
    public void A_swing_shortly_after_another_hit_shows_at_its_impact(Weapon first, Weapon second, int after, int lead)
    {
        var ghoul = World().Ghouls[0];
        var alone = new EnemyTremble(Table);
        var both = new EnemyTremble(Table);
        alone.OnEvent(Hit(ghoul.Id, first));
        var expected = Shown(alone, ghoul, after + lead - 1);
        both.OnEvent(Hit(ghoul.Id, first));
        var shown = Shown(both, ghoul, after);
        both.OnEvent(Hit(ghoul.Id, second), lead * Tick);
        shown.AddRange(Shown(both, ghoul, lead - 1));

        Assert.Equal(expected, shown);
        var atImpact = Shown(both, ghoul, 6);
        Assert.Contains(atImpact, offset => MathF.Abs(offset.X) > 0.5f * Table.Light.Ghoul);
    }

    // The same club again, swung while the first tremble still runs and arriving once it is over.
    [Fact]
    public void The_same_swing_arriving_once_the_tremble_is_over_shows_at_its_impact()
    {
        const int Lead = 10;
        A_swing_shortly_after_another_hit_shows_at_its_impact(Weapon.Club, Weapon.Club, Table.Heavy.Ticks - (Lead / 2), Lead);
    }

    // A shot that lands while a swing is on its way shows at once, and the swing still at its impact.
    [Fact]
    public void A_shot_during_a_swing_shows_at_once_and_the_swing_still_arrives()
    {
        var ghoul = World().Ghouls[0];
        var tremble = new EnemyTremble(Table);
        var lead = Table.Light.Ticks + 6;
        tremble.OnEvent(Hit(ghoul.Id, Weapon.Whip), lead * Tick);
        tremble.OnEvent(Hit(ghoul.Id));
        var shown = Shown(tremble, ghoul, lead + Table.Light.Ticks + 4);

        Assert.NotEqual(Vector3.Zero, shown[0]);
        Assert.Equal(Vector3.Zero, shown[lead - 2]);
        Assert.InRange(LastMoved(shown), lead + Table.Light.Ticks - 2, lead + Table.Light.Ticks);
    }

    [Fact]
    public void Gorm_dead_stands_still()
    {
        var gorm = World().Gorm!;
        var tremble = new EnemyTremble(Table);
        tremble.OnEvent(Hit(gorm.Id, Weapon.Club));
        gorm.TakeDamage(1_000_000, []);

        Assert.True(gorm.IsDead);
        for (var tick = 0; tick < Table.Heavy.Ticks; tick++)
        {
            tremble.Step(Tick);
            Assert.Equal(Vector3.Zero, tremble.Show(gorm));
            Assert.Equal(Vector3.Zero, tremble.OffsetOf(gorm.Id));
        }
    }

    // A knife thrown into the strong ghoul moves with it; one in a wall does not.
    [Fact]
    public void A_stuck_knife_trembles_with_its_enemy_and_one_in_a_wall_does_not()
    {
        var world = World(still: true);
        var ghoul = world.Ghouls[0];
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        var tremble = new EnemyTremble(Table);
        for (var tick = 0; tick < 600 && !world.StuckKnives.Any(knife => knife.TargetId == ghoul.Id); tick++)
        {
            Aim(world.Player, ghoul.Position + new Vector3(0f, 0.9f, 0f));
            world.Tick(tick % 60 == 30 ? PlayerInput.None with { Shoot = true } : PlayerInput.None);
            foreach (var gameEvent in world.Events)
            {
                tremble.OnEvent(gameEvent);
            }
        }

        var inGhoul = Assert.Single(world.StuckKnives, knife => knife.TargetId == ghoul.Id);
        tremble.Step(Tick);
        var offset = tremble.Show(ghoul, 0f);

        Assert.NotEqual(Vector3.Zero, offset);
        Near(inGhoul.Point + offset, TrembleOverlays.Shift(inGhoul, inGhoul.Point, tremble.OffsetOf));

        // In a world of its own, at the floor in front of the player.
        var bare = World(still: true);
        bare.Player.Equip(0, WeaponKind.ThrowingKnives);
        for (var tick = 0; tick < 120 && bare.StuckKnives.Count == 0; tick++)
        {
            Aim(bare.Player, bare.Player.Position + new Vector3(0.3f, 0f, 1f));
            bare.Tick(tick == 30 ? PlayerInput.None with { Shoot = true } : PlayerInput.None);
        }

        var inStone = Assert.Single(bare.StuckKnives, knife => knife.TargetId is null);
        Assert.Equal(inStone.Point, TrembleOverlays.Shift(inStone, inStone.Point, _ => Vector3.One));
    }

    // Gorm's head is a shot body of its own (issue #1683): a knife in it trembles with the picture, the head that is hit stays.
    [Fact]
    public void A_knife_in_Gorms_head_trembles_and_his_head_stays_where_it_is_hit()
    {
        var world = World(still: true);
        var gorm = world.Gorm!;
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        var tremble = new EnemyTremble(Table);
        for (var tick = 0; tick < 600 && !world.StuckKnives.Any(knife => knife.TargetId == gorm.Id); tick++)
        {
            Aim(world.Player, gorm.ShotBodies[1].Position + new Vector3(0f, gorm.ShotBodies[1].Height / 2f, 0f));
            world.Tick(tick % 60 == 30 ? PlayerInput.None with { Shoot = true } : PlayerInput.None);
            foreach (var gameEvent in world.Events)
            {
                tremble.OnEvent(gameEvent);
            }
        }

        var inHead = Assert.Single(world.StuckKnives, knife => knife.TargetId == gorm.Id);
        var head = gorm.ShotBodies[1];
        Assert.True(head.Contains(inHead.Point, 0.01f), "The knife is not in the head.");
        tremble.Step(Tick);
        var offset = tremble.Show(gorm);

        Assert.NotEqual(Vector3.Zero, offset);
        Near(inHead.Point + offset, TrembleOverlays.Shift(inHead, inHead.Point, tremble.OffsetOf));
        Assert.Equal(head, gorm.ShotBodies[1]);
    }

    [Fact]
    public void Every_players_hit_counts()
    {
        var ghoul = World().Ghouls[0];
        var tremble = new EnemyTremble(Table);
        tremble.OnEvent(Hit(ghoul.Id, player: 3));

        Assert.NotEqual(Vector3.Zero, Shown(tremble, ghoul, 1)[0]);
    }

    // With the hit reaction (#1022), which pushes a lurking or chasing ghoul back itself, the two pushes must not add up.
    [Theory]
    [InlineData(GhoulState.Chasing, false)]
    [InlineData(GhoulState.WindingUp, true)]
    public void It_shoves_back_only_where_the_hit_reaction_does_not(GhoulState state, bool shoves)
    {
        var world = World();
        var ghoul = world.Ghouls[0];
        for (var tick = 0; tick < 900 && ghoul.State != state; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.Equal(state, ghoul.State);
        var tremble = new EnemyTremble(Table);
        tremble.OnEvent(Hit(ghoul.Id, Weapon.Club));
        var shown = Shown(tremble, ghoul, Table.Heavy.Ticks);

        // Facing along +Z: back is -Z, and the sideways shake stays in both.
        Assert.Equal(shoves, shown.Any(offset => offset.Z < -0.01f));
        Assert.Equal(shoves ? 1 : 0, shown[0].Z < 0f ? 1 : 0);
        Assert.Equal(Table.Heavy.Ghoul, shown.Max(offset => MathF.Abs(offset.X)), 5);
    }

    [Fact]
    public void Timers_flames_frost_and_the_life_bar_move_with_the_figure_and_the_floor_does_not()
    {
        var world = World();
        var ghoul = world.Ghouls[0];
        var gorm = world.Gorm!;
        world.ApplyStatus(ghoul, StatusKind.CleansingFlame, world.Player);
        world.ApplyStatus(ghoul, StatusKind.GraveChill, world.Player);
        world.ApplyStatus(gorm, StatusKind.CleansingFlame, world.Player);
        world.Tick(PlayerInput.None);
        var tremble = new EnemyTremble(Table);
        tremble.OnEvent(Hit(ghoul.Id, Weapon.Club));
        tremble.Step(Tick);
        var offset = tremble.Show(ghoul, 0f);
        tremble.Show(gorm);

        var still = EnemyStatusReadout.Of(world);
        var moved = TrembleOverlays.Shift(still, tremble.OffsetOf);

        Assert.NotEqual(Vector3.Zero, offset);
        var before = Assert.Single(still, readout => readout.EnemyId == ghoul.Id);
        var after = Assert.Single(moved, readout => readout.EnemyId == ghoul.Id);
        Near(before.Anchor + offset, after.Anchor);
        Near(before.Crown + offset, after.Crown);
        Assert.NotEmpty(before.FlameSpots);
        Assert.Equal(before.FlameSpots.Select(spot => spot.Foot + offset), after.FlameSpots.Select(spot => spot.Foot));
        Assert.NotEmpty(before.Cores);
        Assert.Equal(before.Cores.Select(core => core.From + offset), after.Cores.Select(core => core.From));
        Assert.Equal(before.Cores.Select(core => core.To + offset), after.Cores.Select(core => core.To));
        Assert.Same(before.Disc, after.Disc);

        // Gorm was not hit: what he wears stays where it is.
        Assert.Same(Assert.Single(still, readout => readout.EnemyId == gorm.Id), Assert.Single(moved, readout => readout.EnemyId == gorm.Id));

        var bar = new EnemyLifeBar(ghoul.Id, EnemyClass.Elite, 1f, new Vector3(1f, 2f, 3f), 5f);
        var other = bar with { EnemyId = gorm.Id };
        Assert.Equal(
            [bar with { Anchor = bar.Anchor + offset }, other],
            TrembleOverlays.Shift((IReadOnlyList<EnemyLifeBar>)[bar, other], tremble.OffsetOf));
    }

    // The real sequence (issues #1022, #1583): the axe and the blade show their hit only when they arrive (HeldBlows), and the
    // tremble of the stronger ghoul begins there, together with its reaction - not in the tick of the swing.
    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.HuntersAxe)]
    public void With_a_blow_that_shows_at_its_impact_the_tremble_begins_there(WeaponKind weapon)
    {
        var play = new HitReactionPlay(strong: true);
        play.World.Player.EquipMelee(weapon);
        for (var tick = 0; tick < 900 && Vector3.Distance(play.Ghoul.Position, play.World.Player.Position) > 2.4f; tick++)
        {
            play.Tick();
        }

        Assert.Equal(GhoulState.Chasing, play.Ghoul.State);
        play.ApplyStun();
        play.Attack(melee: true);
        for (var tick = 0; tick < 30 && !play.World.Events.OfType<MeleeSwung>().Any(); tick++)
        {
            play.Tick();
        }

        Assert.Contains(play.World.Events, gameEvent => gameEvent is GhoulHit);
        for (var tick = 0; tick < play.TicksToImpact; tick++)
        {
            Assert.Equal(Vector3.Zero, play.Shake);
            play.Tick();
        }

        Assert.True(play.Recoil.Active, "Nothing at the impact.");
        Assert.NotEqual(Vector3.Zero, play.Shake);
    }

    // A blow struck before the wind-up shows its pose over it (issue #1022), with a push back of its own: the tremble then adds
    // none, though the ghoul winds up.
    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.HuntersAxe)]
    public void Over_a_wind_up_the_pose_of_an_earlier_blow_takes_the_shove(WeaponKind weapon)
    {
        var overAWindUp = 0;
        for (var tenths = 30; tenths >= 21; tenths--)
        {
            var play = new HitReactionPlay(strong: true);
            play.World.Player.EquipMelee(weapon);
            for (var tick = 0; tick < 900 && Vector3.Distance(play.Ghoul.Position, play.World.Player.Position) > tenths / 10f; tick++)
            {
                play.Tick();
            }

            play.Attack(melee: true);
            for (var tick = 0; tick < 40 && !play.Recoil.Active; tick++)
            {
                play.Tick();
            }

            if (!play.Recoil.Active || !play.Ghoul.IsAnnouncingBlow)
            {
                continue;
            }

            overAWindUp++;
            var forward = new Vector3(MathF.Sin(play.Recoil.Yaw), 0f, MathF.Cos(play.Recoil.Yaw));
            Assert.NotEqual(Vector3.Zero, play.Shake);
            Assert.Equal(0f, Vector3.Dot(play.Shake, forward), 4);
        }

        Assert.True(overAWindUp > 0, "No blow arrived over a wind-up.");
    }

    [Fact]
    public void The_shipped_table_is_the_default_table()
    {
        var loaded = BalanceFile.Load(RepositoryFiles.Find("assets/balance.json"));

        Assert.Empty(loaded.Warnings);
        Assert.Equal(Balance.Default.Tremble, loaded.Balance.Tremble);
    }
}
