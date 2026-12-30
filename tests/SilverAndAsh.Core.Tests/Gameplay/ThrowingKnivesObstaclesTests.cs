using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #816: what a thrown knife does at the things of a level that can change - a door (shut, then open), the grate of
/// an arena (down, then up), a column that breaks under Gorm's blows - and how many knives stay stuck by default. The
/// world is driven tick by tick with the game's own values; the knives of these tests stick in the first stone
/// (<see cref="ThrownBalance.Ricochets"/> = 0), so the place a knife ends at is the place it met.
/// </summary>
public class ThrowingKnivesObstaclesTests
{
    private static readonly RangedBalance Knives = Balance.Default.ThrowingKnives;
    private static readonly ThrownBalance Flight = Balance.Default.KnifeFlight;
    private static readonly int CooldownTicks = SimulationClock.SecondsToTicks(Knives.Cooldown);
    private static readonly int Second = SimulationClock.TicksPerSecond;

    /// <summary>The game's values, but a knife sticks in the first stone it meets.</summary>
    private static readonly Balance FirstStoneKeeps = Balance.Default with { KnifeFlight = Flight with { Ricochets = 0 } };

    private static readonly PlayerInput Forward = new(new Vector2(0f, 1f), Vector2.Zero, false);

    private static void Equip(GameWorld world) => world.Player.Equip(0, WeaponKind.ThrowingKnives);

    /// <summary>Turns the view (like the mouse would) so it looks at <paramref name="point"/>.</summary>
    private static void AimAt(GameWorld world, Vector3 point)
    {
        var player = world.Player;
        var direction = Vector3.Normalize(point - player.EyePosition);
        var pixels = new Vector2(
            -(MathF.Atan2(direction.X, direction.Z) - player.View.YawRadians) / ControlSettings.MouseSensitivity,
            -(MathF.Asin(direction.Y) - player.View.PitchRadians) / ControlSettings.MouseSensitivity);
        player.Look(PlayerInput.None with { Look = pixels });
    }

    /// <summary>Throws once and lets the knife fly until it sticks (at most <paramref name="maxTicks"/>); returns what it stuck in.</summary>
    private static (KnifeStuck Stuck, List<GameEvent> Events) ThrowAndWatch(GameWorld world, int maxTicks = 240)
    {
        world.Tick(PlayerInput.None with { Shoot = true });
        var events = world.Events.ToList();
        for (var tick = 1; tick < maxTicks && !events.Any(e => e is KnifeStuck); tick++)
        {
            world.Tick(PlayerInput.None);
            events.AddRange(world.Events);
        }

        return (Assert.Single(events.OfType<KnifeStuck>()), events);
    }

    private static void Run(GameWorld world, PlayerInput input, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Tick(input);
        }
    }

    // ---- A door ---------------------------------------------------------------------------------------------------

    // The arena map of the grate tests: the player at the top of a column of rooms, door A in the second row.
    [Fact]
    public void A_shut_door_keeps_the_knife_and_an_open_one_lets_it_through()
    {
        var world = GrateTests.World(balance: FirstStoneKeeps);
        Equip(world);
        var door = world.Doors[GrateTests.DoorA];
        Assert.True(door.Blocks);

        var (shut, events) = ThrowAndWatch(world);

        Assert.Null(shut.TargetId);
        Assert.InRange(shut.Point.Z, door.BoxMin.Z - 0.01f, door.BoxMin.Z + 0.01f);
        Assert.Equal(WeaponKind.ThrowingKnives, Assert.Single(events.OfType<BulletImpact>()).Weapon);

        // Open it (F), wait out the cooldown: the same throw now goes through the doorway and on to the far wall.
        Run(world, GrateTests.PressF, 1);
        Assert.False(door.Blocks);
        Run(world, PlayerInput.None, CooldownTicks);
        var (open, _) = ThrowAndWatch(world);

        Assert.Null(open.TargetId);
        Assert.True(open.Point.Z > door.BoxMax.Z, $"The knife stuck at z={open.Point.Z}, the door ends at z={door.BoxMax.Z}.");
    }

    // ---- The grate of an arena ------------------------------------------------------------------------------------

    [Fact]
    public void A_grate_that_is_down_keeps_the_knife_and_one_that_is_up_again_lets_it_through()
    {
        var world = GrateTests.World(balance: FirstStoneKeeps);
        Equip(world);
        var door = world.Doors[GrateTests.DoorA];
        Run(world, GrateTests.PressF, 1);
        for (var tick = 0; tick < 3 * Second && !world.Rooms[1].IsSealed; tick++)
        {
            world.Tick(Forward);
        }

        Assert.True(world.Rooms[1].IsSealed, "The arena never sealed - the test would prove nothing.");
        Run(world, PlayerInput.None, Balance.Default.Grates.FallTicks);
        Assert.True(door.IsOpen && door.IsBarred, "The door must be open and barred by its grate.");

        // The player looks back at the door they came through.
        AimAt(world, GrateTests.Middle(door));
        var (barred, _) = ThrowAndWatch(world);

        Assert.Null(barred.TargetId);
        Assert.InRange(barred.Point.Z, door.BoxMin.Z, door.BoxMax.Z);

        // The room is cleared, the grate rises: the knife now flies through to the start room behind it.
        foreach (var target in world.Targets.ToList())
        {
            target.TakeDamage(1_000_000, []);
        }

        Run(world, PlayerInput.None, Balance.Default.Grates.LiftTicks + CooldownTicks);
        Assert.False(door.IsBarred);
        AimAt(world, GrateTests.Middle(door));
        var (lifted, _) = ThrowAndWatch(world);

        Assert.Null(lifted.TargetId);
        Assert.True(lifted.Point.Z < door.BoxMin.Z, $"The knife stuck at z={lifted.Point.Z}, the door starts at z={door.BoxMin.Z}.");
    }

    // ---- A column that breaks ------------------------------------------------------------------------------------

    [Fact]
    public void A_column_keeps_the_knife_without_wearing_it_down_and_a_broken_one_is_flown_through()
    {
        var column = Column.AtCell(3, 6);
        var world = GormHallWorld(LevelParser.Parse(GormHallMap).WithColumns([column]), balance: Tough with { KnifeFlight = Flight with { Ricochets = 0 } });
        Equip(world);
        EnterGormHall(world);
        var through = new Vector3(column.X, world.Player.EyePosition.Y, column.Z);

        // Standing: a knife at the column sticks in it. Only Gorm's blows wear a column - the knife counts for nothing.
        AimAt(world, through);
        var (standing, standingEvents) = ThrowAndWatch(world);

        Assert.Null(standing.TargetId);
        Assert.True(standing.Point.Z < column.Z, $"The knife stuck at z={standing.Point.Z}, in front of the column's middle z={column.Z}.");
        Assert.DoesNotContain(standingEvents, e => e is ColumnHit or ColumnBroke);

        // Gorm breaks it, as in the cover tests; then it no longer stops a knife.
        var broke = false;
        for (var tick = 0; tick < 180 * Second && !broke; tick++)
        {
            world.Tick(PlayerInput.None);
            broke = world.Events.Any(e => e is ColumnBroke);
        }

        Assert.True(broke, "The column never broke - the test would prove nothing.");
        // Gorm is still alive and the room is not cleared: the column is gone from the level the moment it broke.
        Assert.True(world.Gorm!.Health > 0);
        Run(world, PlayerInput.None, CooldownTicks);
        AimAt(world, through);
        var (broken, _) = ThrowAndWatch(world);

        Assert.Null(broken.TargetId);
        Assert.True(broken.Point.Z > column.Z + Column.Radius, $"The knife stuck at z={broken.Point.Z}, the broken column stood at z={column.Z}.");
    }

    // ---- How many stay stuck --------------------------------------------------------------------------------------

    private static (ThrownKnives Knives, Level Level, Player Thrower) Wall() =>
        (new ThrownKnives(), LevelParser.Parse("P\n.\n#"), new Player(LevelParser.Parse("P\n.\n#"), new Random(0)));

    /// <summary>Throws <paramref name="count"/> knives one after the other at the wall of the corridor; each flies until it sticks.</summary>
    private static List<int> StickInTheWall(ThrownKnives knives, Level level, Player thrower, int count)
    {
        var flight = Flight with { Ricochets = 0 };
        var ids = new List<int>();
        for (var knife = 0; knife < count; knife++)
        {
            ids.Add(knives.Throw(thrower, WeaponKind.ThrowingKnives, thrower.EyePosition, Vector3.UnitZ, flight, Knives.Range).Id);
            for (var tick = 0; tick < 240 && knives.Flying.Count > 0; tick++)
            {
                knives.Move(level, [], (_, _, _) => true, []);
            }

            Assert.Empty(knives.Flying);
        }

        return ids;
    }

    [Fact]
    public void Up_to_the_stuck_limit_no_knife_goes_and_the_one_over_it_takes_the_oldest()
    {
        var limit = Flight.StuckMax;
        var (knives, level, thrower) = Wall();

        var ids = StickInTheWall(knives, level, thrower, limit - 1);
        Assert.Equal(ids, knives.Stuck.Select(knife => knife.Id));

        ids.AddRange(StickInTheWall(knives, level, thrower, 1));
        Assert.Equal(limit, ids.Count);
        Assert.Equal(ids, knives.Stuck.Select(knife => knife.Id));

        ids.AddRange(StickInTheWall(knives, level, thrower, 1));
        Assert.Equal(limit, knives.Stuck.Count);
        Assert.Equal(ids.Skip(1), knives.Stuck.Select(knife => knife.Id));
    }
}
