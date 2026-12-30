using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #985: a cracked wall of an arena that is damaged during the fight crumbles but stays standing, and falls when
/// the room is cleared. There is never an open gap that blocks without being seen.
/// </summary>
public class CrackedWallFightTests
{
    // Room 0 (start) in row 0, door A in row 1, room 1 (combat, one ghoul) in rows 2-5, the cracked wall in row 6 (south
    // wall of the arena), room 2 (the secret room) in rows 7-8. The wall's cells span 12 m to 14 m along Z.
    private const string Map = "#.P.#\n##.##\n#...#\n#...#\n#.G.#\n#...#\n##.##\n#...#\n#...#";

    private const int Wall = 1;
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly PlayerInput Forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput PressF = PlayerInput.None with { Interact = true };
    private static readonly int FullCharge = SimulationClock.SecondsToTicks(Balance.Default.Blade.ChargeTime);

    private static List<(int X, int Z)> Rows(int from, int to) =>
        Enumerable.Range(from, to - from + 1).SelectMany(z => new[] { (1, z), (2, z), (3, z) }).ToList();

    // A ghoul that never hurts the player, so a test can stand in the fight as long as it needs.
    private static readonly Balance Harmless = Balance.Default with
    {
        Ghoul = Balance.Default.Ghoul with { AttackDamage = 0 },
    };

    private static GameWorld World(bool withGhoul = true, Balance? balance = null)
    {
        var map = withGhoul ? Map : Map.Replace('G', '.');
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 0, 5, 1, 0, Rows(0, 0), [], []),
            new(1, RoomKind.Combat, "arena", 0, 2, 5, 4, 1, Rows(2, 5), [(2, 4)], []),
            new(2, RoomKind.Secret, "nook", 0, 7, 5, 2, 2, Rows(7, 8), [], []),
        ];
        LevelDoor[] doors = [new(2, 1, 0, 1, RoomSide.South), new(2, 6, 1, 2, RoomSide.South, DoorKind.Cracked)];
        return new GameWorld(LevelParser.Parse(map), 1, balance ?? Harmless, doors, rooms);
    }

    // Opens door A, walks in until the room seals, then on until the wall stops the player.
    private static void WalkToTheWall(GameWorld world)
    {
        Run(world, PressF, 1);
        Run(world, Forward, 5 * Second, () => world.Rooms[1].IsSealed);
        Run(world, Forward, 4 * Second, () => world.Player.Position.Z > 11.4f);
    }

    private static List<GameEvent> Strike(GameWorld world)
    {
        var events = Run(world, Melee, FullCharge + 5);
        events.AddRange(Run(world, PlayerInput.None, 2 * Second));
        return events;
    }

    private static void KillEverything(GameWorld world)
    {
        foreach (var target in world.Targets.ToList())
        {
            target.TakeDamage(1_000_000, []);
        }
    }

    [Fact]
    public void No_open_gap_in_the_wall_blocks_without_being_seen()
    {
        // The state of the issue: the wall broken in the fight, gone from the picture, and the player held in front of it.
        var world = World();
        WalkToTheWall(world);

        Strike(world);
        Run(world, Forward, 2 * Second);

        // Either the wall still stands (and shuts the way), or the gap is open and the player is through it.
        var wall = world.Doors[Wall];
        Assert.True(!wall.IsOpen || world.Player.Position.Z > 12f, $"The wall is gone but the player is held at z = {world.Player.Position.Z}.");
    }

    [Fact]
    public void A_charged_strike_in_the_fight_makes_the_wall_crumble_but_it_stays_and_blocks()
    {
        var world = World();
        WalkToTheWall(world);

        var events = Strike(world);
        Run(world, Forward, 2 * Second);

        var wall = world.Doors[Wall];
        Assert.Single(events, e => e is WallCrumbled);
        Assert.Contains(new WallCrumbled(wall.Id, world.Player.Id), events);
        Assert.DoesNotContain(events, e => e is WallBroken);
        Assert.False(wall.IsOpen);
        Assert.True(wall.IsCrumbling);
        Assert.True(wall.Blocks);
        Assert.True(world.Level[2, 6].IsSolid);
        Assert.True(world.LevelAsBuilt[2, 6].IsSolid);
        Assert.True(world.Player.Position.Z < 12f, $"The player got to z = {world.Player.Position.Z}.");
    }

    [Fact]
    public void The_crumbling_wall_falls_when_the_last_enemy_dies()
    {
        var world = World();
        WalkToTheWall(world);
        Strike(world);
        var builtBefore = world.LevelAsBuilt;

        KillEverything(world);
        var events = Run(world, PlayerInput.None, 2);
        events.AddRange(Run(world, Forward, 2 * Second));

        var wall = world.Doors[Wall];
        Assert.Single(events, e => e is WallBroken);
        Assert.Contains(new WallBroken(wall.Id, world.Player.Id), events);
        Assert.True(wall.IsOpen);
        Assert.False(wall.IsCrumbling);
        Assert.False(wall.Blocks);
        Assert.False(world.Level[2, 6].IsSolid);
        Assert.NotSame(builtBefore, world.LevelAsBuilt);
        Assert.False(world.LevelAsBuilt[2, 6].IsSolid);
        Assert.True(world.Player.Position.Z > 14f, $"The player only got to z = {world.Player.Position.Z}.");
    }

    [Fact]
    public void The_wall_falls_in_the_tick_the_room_is_cleared_not_before_and_not_later()
    {
        var world = World();
        WalkToTheWall(world);
        Strike(world);

        Run(world, PlayerInput.None, 30);
        Assert.False(world.Doors[Wall].IsOpen);

        KillEverything(world);
        world.Tick(PlayerInput.None);

        Assert.Contains(world.Events, e => e is RoomCleared);
        Assert.Contains(world.Events, e => e is WallBroken);
        Assert.True(world.Doors[Wall].IsOpen);
    }

    [Fact]
    public void More_blows_on_the_crumbling_wall_change_nothing_and_say_nothing()
    {
        var world = World();
        WalkToTheWall(world);
        Strike(world);

        var events = Strike(world);

        Assert.DoesNotContain(events, e => e is WallCrumbled or WallBroken);
        Assert.True(world.Doors[Wall].IsCrumbling);
        Assert.False(world.Doors[Wall].IsOpen);
    }

    [Fact]
    public void A_wall_that_was_not_hit_stays_whole_when_the_room_is_cleared()
    {
        var world = World();
        WalkToTheWall(world);

        KillEverything(world);
        var events = Run(world, PlayerInput.None, 2 * Second);

        Assert.DoesNotContain(events, e => e is WallBroken or WallCrumbled);
        Assert.False(world.Doors[Wall].IsOpen);
        Assert.False(world.Doors[Wall].IsCrumbling);
        Assert.True(world.Level[2, 6].IsSolid);
    }

    [Fact]
    public void In_a_cleared_room_the_wall_breaks_at_once_as_before()
    {
        var world = World(withGhoul: false);
        WalkToTheWall(world);
        Assert.True(world.Rooms[1].IsCleared);

        var events = Strike(world);

        var wall = world.Doors[Wall];
        Assert.Contains(new WallBroken(wall.Id, world.Player.Id), events);
        Assert.DoesNotContain(events, e => e is WallCrumbled);
        Assert.True(wall.IsOpen);
        Assert.False(wall.IsCrumbling);
        Assert.False(world.Level[2, 6].IsSolid);
    }

    // The player starts in the start room, the arena (one ghoul, asleep) is one row, its south wall is the cracked wall,
    // the secret room lies behind it. The blade reaches 6 m here, so the player strikes the wall before the room is entered.
    private const string EarlyMap = "#.P.#\n##.##\n#.G.#\n##.##\n#...#\n#...#";

    private static readonly Balance LongBlade = Harmless with { Blade = Harmless.Blade with { Range = 6f } };

    private static GameWorld EarlyWorld()
    {
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "start", 0, 0, 5, 1, 0, Rows(0, 0), [], []),
            new(1, RoomKind.Combat, "arena", 0, 2, 5, 1, 1, Rows(2, 2), [(2, 2)], []),
            new(2, RoomKind.Secret, "nook", 0, 4, 5, 2, 2, Rows(4, 5), [], []),
        ];
        LevelDoor[] doors = [new(2, 1, 0, 1, RoomSide.South), new(2, 3, 1, 2, RoomSide.South, DoorKind.Cracked)];
        return new GameWorld(LevelParser.Parse(EarlyMap), 1, LongBlade, doors, rooms);
    }

    // Opens door A and steps into its doorway - not further: the room is not entered yet. Issue #1072: a blow reaches the
    // wall only on a free line, so the player strikes from here (the closed door would be in the way).
    private static void OpenDoorAndStandInDoorway(GameWorld world)
    {
        Run(world, PressF, 1);
        Run(world, PlayerInput.None, 2 * Second);
        Run(world, Forward, 5 * Second, () => world.Player.Position.Z > 2.5f);
        Run(world, PlayerInput.None, 5);
    }

    // Walks on from the doorway until the room is entered (it seals if enemies are alive).
    private static void WalkIn(GameWorld world)
    {
        Run(world, Forward, 5 * Second, () => world.Rooms[1].IsEntered);
    }

    [Fact]
    public void A_wall_struck_before_the_room_is_entered_crumbles_stays_through_the_seal_and_falls_when_cleared()
    {
        var world = EarlyWorld();
        var wall = world.Doors[Wall];
        OpenDoorAndStandInDoorway(world);

        var events = Strike(world);

        Assert.False(world.Rooms[1].IsEntered);
        Assert.Single(events, e => e is WallCrumbled);
        Assert.DoesNotContain(events, e => e is WallBroken);
        Assert.True(wall.IsCrumbling);
        Assert.True(world.Level[2, 3].IsSolid);

        WalkIn(world);
        Run(world, Forward, 2 * Second);

        Assert.True(world.Rooms[1].IsSealed);
        Assert.True(wall.IsCrumbling);
        Assert.False(wall.IsOpen);
        Assert.True(wall.Blocks);
        Assert.True(world.Player.Position.Z < 6f, $"The player got to z = {world.Player.Position.Z}.");

        KillEverything(world);
        var after = Run(world, PlayerInput.None, 2);
        after.AddRange(Run(world, Forward, 2 * Second));

        Assert.Single(after, e => e is WallBroken);
        Assert.True(wall.IsOpen);
        Assert.True(world.Player.Position.Z > 8f, $"The player only got to z = {world.Player.Position.Z}.");
    }

    [Fact]
    public void A_wall_that_crumbled_before_the_room_is_entered_falls_when_entering_clears_the_room()
    {
        var world = EarlyWorld();
        var wall = world.Doors[Wall];
        OpenDoorAndStandInDoorway(world);
        Strike(world);
        Assert.True(wall.IsCrumbling);
        KillEverything(world);
        Run(world, PlayerInput.None, 5);
        Assert.True(wall.IsCrumbling);

        var events = new List<GameEvent>();
        for (var i = 0; i < 5 * Second && !world.Rooms[1].IsEntered; i++)
        {
            world.Tick(Forward);
            events.AddRange(world.Events);
        }

        Assert.True(world.Rooms[1].IsCleared);
        Assert.Single(events, e => e is RoomCleared);
        Assert.Single(events, e => e is WallBroken);
        Assert.True(wall.IsOpen);
        Assert.False(world.Level[2, 3].IsSolid);
    }
}
