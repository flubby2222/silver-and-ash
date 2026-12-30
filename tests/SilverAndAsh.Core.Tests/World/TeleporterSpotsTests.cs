using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// The fixed places of the teleporters (issue #979): in the start room in the corner right of the exit, and midway halfway,
/// by walking, between it and the one at the boss gate (issue #1809).
/// </summary>
public class TeleporterSpotsTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly LevelZero Catacombs = new(Templates);

    // Built once for this class and for WellPlacementTests: generating is the slow part of both.
    internal static readonly Lazy<GeneratedLevel[]> Levels = new(() => Enumerable.Range(0, 200)
        .Select(seed => Catacombs.Build(seed, Balance.Default))
        .ToArray());

    private static PlacedRoom StartRoom(GeneratedLevel level) => level.Rooms.Single(room => room.Kind == RoomKind.Start);

    private static TeleporterPlan At(GeneratedLevel level, TeleporterSite site) =>
        level.Teleporters!.Single(teleporter => teleporter.Site == site);

    private static int Steps((int X, int Z) a, (int X, int Z) b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Z - b.Z));

    // The exit of the start room, seen by a player in it who looks at it: the floor cell in front of the door, the step
    // out through it and the step to the right (the game's own camera says which side that is).
    private static ((int X, int Z) Front, (int X, int Z) Out, (int X, int Z) Right) Exit(GeneratedLevel level)
    {
        var room = StartRoom(level);
        var door = Assert.Single(level.Doors, door => door.Joins(room.Index));
        var front = Assert.Single(room.FloorCells, cell => Math.Abs(cell.X - door.X) + Math.Abs(cell.Z - door.Z) == 1);
        var (outX, outZ) = (door.X - front.X, door.Z - front.Z);
        var right = new FirstPersonView(MathF.Atan2(outX, outZ)).FlatRight;
        return (front, (outX, outZ), ((int)MathF.Round(right.X), (int)MathF.Round(right.Z)));
    }

    // How many cells right of the exit a cell lies (negative: left of it).
    private static int RightOfExit(GeneratedLevel level, (int X, int Z) cell)
    {
        var (front, _, right) = Exit(level);
        return ((cell.X - front.X) * right.X) + ((cell.Z - front.Z) * right.Z);
    }

    // The corner of the start room on the right (side 1) or left (side -1) of the exit: walked along the exit's wall.
    private static (int X, int Z) Corner(GeneratedLevel level, int side = 1)
    {
        var room = StartRoom(level);
        var (front, _, right) = Exit(level);
        var cell = front;
        while (room.FloorCells.Contains((cell.X + (right.X * side), cell.Z + (right.Z * side))))
        {
            cell = (cell.X + (right.X * side), cell.Z + (right.Z * side));
        }

        return cell;
    }

    // From the corner right of the exit: "inward" cells towards the exit and "back" cells back into the room.
    private static (int X, int Z) FromCorner(GeneratedLevel level, int inward, int back)
    {
        var (_, way, right) = Exit(level);
        var corner = Corner(level);
        return (corner.X - (right.X * inward) - (way.X * back), corner.Z - (right.Z * inward) - (way.Z * back));
    }

    // Straight ahead of the exit at the far wall: a start of a player that is in the way of no cell tried here.
    private static (int X, int Z) FarFromTheExit(GeneratedLevel level)
    {
        var room = StartRoom(level);
        var (front, way, _) = Exit(level);
        var cell = front;
        while (room.FloorCells.Contains((cell.X - way.X, cell.Z - way.Z)))
        {
            cell = (cell.X - way.X, cell.Z - way.Z);
        }

        return cell;
    }

    [Fact]
    public void The_start_teleporter_stands_in_the_corner_right_of_the_exit_and_looks_into_the_room()
    {
        var sides = new HashSet<(int X, int Z)>();
        Assert.All(Levels.Value, level =>
        {
            var room = StartRoom(level);
            var (_, way, right) = Exit(level);
            sides.Add(way);
            var start = At(level, TeleporterSite.Start);
            var what = $"seed {level.Seed}: ({start.X}, {start.Z}), exit leads {way}";

            // Right of the exit, with the wall of the exit ahead of it and the side wall to its right: the corner.
            Assert.True(RightOfExit(level, (start.X, start.Z)) > 0, what);
            Assert.True(room.FloorCells.Contains((start.X, start.Z)), what);
            Assert.False(room.FloorCells.Contains((start.X + way.X, start.Z + way.Z)), what);
            Assert.False(room.FloorCells.Contains((start.X + right.X, start.Z + right.Z)), what);

            // Its show side looks into the room, away from both walls.
            Assert.True(Vector2.Dot(start.Facing, new Vector2(way.X, way.Z)) < -0.5f, what);
            Assert.True(Vector2.Dot(start.Facing, new Vector2(right.X, right.Z)) < -0.5f, what);
            Assert.Equal(1f, start.Facing.Length(), 3);
        });

        // The exits of the seeds lead all four ways, so "right" is checked in every direction.
        Assert.Equal(4, sides.Count);
    }

    [Fact]
    public void The_corner_leaves_the_exit_and_the_start_of_a_player_free_and_holds_nothing_else()
    {
        Assert.All(Levels.Value, level =>
        {
            var room = StartRoom(level);
            var start = At(level, TeleporterSite.Start);
            var cell = (start.X, start.Z);
            var exit = level.Doors.Single(door => door.Joins(room.Index));
            var what = $"seed {level.Seed}: ({start.X}, {start.Z})";

            Assert.All(exit.Cells, door => Assert.True(Steps(cell, door) >= 2, what));
            Assert.True(Steps(cell, (level.Level.PlayerStartX, level.Level.PlayerStartZ)) >= 2, what);
            Assert.False(level.Level[start.X, start.Z].IsSolid, what);
            Assert.DoesNotContain(cell, room.ChestSlots ?? []);
            Assert.All(level.Chests!, chest => Assert.True(Steps(cell, (chest.X, chest.Z)) >= 2, what));
            Assert.True(level.Well is null || Steps(cell, (level.Well.X, level.Well.Z)) >= 2, what);
        });
    }

    // Walked through the real tick, not set there: nothing stands in the way, and on it the player can use it.
    [Fact]
    public void A_player_walks_from_the_start_into_the_corner_and_can_use_the_teleporter()
    {
        Assert.All(Enumerable.Range(0, 120), seed =>
        {
            var world = Catacombs.NewRun(seed, Balance.Default);
            var teleporter = world.Teleporters.Single(t => t.Plan.Site == TeleporterSite.Start);
            Assert.False(teleporter.IsUnlocked, $"seed {seed}: unlocked before the first step");

            for (var tick = 0; tick < 600 && !teleporter.IsUnlocked; tick++)
            {
                var way = teleporter.Position - world.Player.Position;
                var ground = Vector3.Normalize(new Vector3(way.X, 0f, way.Z));
                var view = world.Player.View;
                var move = new Vector2(Vector3.Dot(ground, view.FlatRight), Vector3.Dot(ground, view.FlatForward));
                world.Tick(PlayerInput.None with { Move = move });
            }

            Assert.True(teleporter.IsUnlocked, $"seed {seed}: the walk never reached the teleporter");
            Assert.Same(teleporter, world.TeleporterUnder(world.Player));
            Assert.Contains(world.TravelChoices(world.Player), choice => ReferenceEquals(choice.Teleporter, teleporter));
        });
    }

    // Cells counted from the corner (see FromCorner); a cell is blocked by a chest place.
    [Theory]
    [InlineData("", 0, 0)]
    [InlineData("0,0", 1, 0)]
    [InlineData("0,0 1,0", 0, 1)]
    [InlineData("0,0 1,0 0,1", 1, 1)]
    public void A_blocked_corner_passes_the_teleporter_on_to_the_nearest_free_cell_right_of_the_exit(
        string blocked, int inward, int back)
    {
        Assert.All(Levels.Value.Take(40), level =>
        {
            var taken = blocked.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(pair => pair.Split(',').Select(int.Parse).ToArray())
                .Select(pair => FromCorner(level, pair[0], pair[1]))
                .ToList();

            var placed = PlaceWithChestPlaces(StartingAt(level, FarFromTheExit(level)), taken);

            var start = At(placed, TeleporterSite.Start);
            Assert.Equal(FromCorner(level, inward, back), (start.X, start.Z));
        });
    }

    [Fact]
    public void Without_a_free_cell_right_of_the_exit_the_start_teleporter_takes_the_corner_on_the_left()
    {
        Assert.All(Levels.Value.Take(40), level =>
        {
            var rightOfExit = StartRoom(level).FloorCells.Where(cell => RightOfExit(level, cell) > 0).ToList();

            var placed = PlaceWithChestPlaces(StartingAt(level, FarFromTheExit(level)), rightOfExit);

            var start = At(placed, TeleporterSite.Start);
            Assert.Equal(Corner(level, side: -1), (start.X, start.Z));
        });
    }

    [Fact]
    public void Without_a_free_cell_beside_the_exit_the_start_teleporter_stands_near_the_middle_and_is_not_turned()
    {
        var level = Levels.Value[0];
        var room = StartRoom(level);

        // Every cell that is not straight ahead of the door.
        var beside = room.FloorCells.Where(cell => RightOfExit(level, cell) != 0).ToList();

        var start = At(PlaceWithChestPlaces(level, beside), TeleporterSite.Start);

        Assert.DoesNotContain((start.X, start.Z), beside);
        Assert.Contains((start.X, start.Z), room.FloorCells);
        Assert.Equal(Vector2.Zero, start.Facing);
    }

    [Fact]
    public void Another_door_or_the_start_of_a_player_beside_the_corner_passes_the_teleporter_on()
    {
        var level = Levels.Value[0];
        var room = StartRoom(level);
        var corner = Corner(level);
        var (_, way, right) = Exit(level);

        // A second door of the room in the side wall, next to the corner.
        var wall = (X: corner.X + right.X, Z: corner.Z + right.Z);
        var second = new LevelDoor(wall.X, wall.Z, room.Index, room.Index, RoomSide.North);
        var besideDoor = At(TeleporterPlacement.Place(level with { Doors = [.. level.Doors, second], Teleporters = null }), TeleporterSite.Start);

        Assert.True(Steps((besideDoor.X, besideDoor.Z), (second.X, second.Z)) >= 2, $"({besideDoor.X}, {besideDoor.Z}), door {wall}, exit {way}");
        Assert.True(RightOfExit(level, (besideDoor.X, besideDoor.Z)) > 0);

        // A player starts in the corner.
        var started = StartingAt(level, corner) with { Teleporters = null };
        var besideStart = At(TeleporterPlacement.Place(started), TeleporterSite.Start);

        Assert.True(Steps((besideStart.X, besideStart.Z), corner) >= 2, $"({besideStart.X}, {besideStart.Z}), start {corner}");
        Assert.True(RightOfExit(level, (besideStart.X, besideStart.Z)) > 0);
    }

    private static GeneratedLevel StartingAt(GeneratedLevel level, (int X, int Z) start)
    {
        var cells = new Cell[level.Level.Width, level.Level.Depth];
        for (var x = 0; x < level.Level.Width; x++)
        {
            for (var z = 0; z < level.Level.Depth; z++)
            {
                cells[x, z] = level.Level[x, z];
            }
        }

        return level with { Level = new Level(cells, start.X, start.Z) };
    }

    private static GeneratedLevel PlaceWithChestPlaces(GeneratedLevel level, IReadOnlyList<(int X, int Z)> chestPlaces)
    {
        var rooms = level.Rooms.Select(room => room.Kind == RoomKind.Start ? room with { ChestSlots = chestPlaces } : room).ToList();
        return TeleporterPlacement.Place(level with { Rooms = rooms, Teleporters = null });
    }

    // Issue #1809: the rule changed from "farthest from both other teleporters" to "halfway between them".
    [Fact]
    public void The_midway_teleporter_stands_halfway_in_a_room_the_shortest_way_to_the_boss_leads_through()
    {
        Assert.All(Levels.Value, level =>
        {
            var (fromStart, fromGate, shortest) = Ways(level);

            // The combat rooms with a cell on a shortest way, each with how far from halfway that way is in it at best.
            var rooms = level.Rooms
                .Where(room => room.Kind == RoomKind.Combat)
                .Select(room => (room.Index, Way: room.FloorCells
                    .Where(cell => fromStart.ContainsKey(cell) && fromStart[cell] + fromGate[cell] == shortest)
                    .ToList()))
                .Where(room => room.Way.Count > 0)
                .Select(room => (room.Index, Off: room.Way.Min(cell => Math.Abs(fromStart[cell] - fromGate[cell]))))
                .OrderBy(room => room.Off)
                .ThenBy(room => room.Index)
                .ToList();

            var midway = At(level, TeleporterSite.Midway);
            Assert.True(rooms[0].Index == midway.Room, $"seed {level.Seed}: room {midway.Room}, halfway is {rooms[0]}");
        });
    }

    // The acceptance criteria of issue #1809, counted in rooms through every door. Before it, the midway teleporter was
    // on the way or one room beside it in 7 % of the levels and in a dead end in 68 %.
    [Fact]
    public void The_midway_teleporter_is_on_the_way_to_the_boss_or_one_room_beside_and_hardly_ever_in_a_dead_end()
    {
        var near = 0;
        var deadEnds = 0;
        foreach (var level in Levels.Value)
        {
            var fromStart = RoomsFrom(level, [At(level, TeleporterSite.Start).Room]);
            var gate = At(level, TeleporterSite.BossGate).Room;
            var fromGate = RoomsFrom(level, [gate]);
            var onTheWay = level.Rooms.Select(room => room.Index).Where(room => fromStart[room] + fromGate[room] == fromStart[gate]).ToList();

            var midway = At(level, TeleporterSite.Midway).Room;
            near += RoomsFrom(level, onTheWay)[midway] <= 1 ? 1 : 0;
            deadEnds += level.Doors.Where(door => door.Joins(midway)).Select(door => door.Beyond(midway)).Distinct().Count() <= 1 ? 1 : 0;
        }

        Assert.True(near >= 0.95 * Levels.Value.Length, $"on the way or beside it in {near} of {Levels.Value.Length} levels");
        Assert.True(deadEnds <= 0.05 * Levels.Value.Length, $"in a dead end in {deadEnds} of {Levels.Value.Length} levels");
    }

    [Fact]
    public void Without_a_place_on_the_way_the_midway_teleporter_stands_as_close_beside_it_as_it_can()
    {
        Assert.All(Levels.Value.Take(40), level =>
        {
            var (fromStart, fromGate, shortest) = Ways(level);
            var onTheWay = level.Rooms
                .Where(room => room.FloorCells.Any(cell => fromStart.ContainsKey(cell) && fromStart[cell] + fromGate[cell] == shortest))
                .Select(room => room.Index)
                .ToList();

            // No room on the way has a free cell.
            var full = level with
            {
                Rooms = level.Rooms.Select(room => onTheWay.Contains(room.Index) ? room with { ChestSlots = room.FloorCells } : room).ToList(),
                Teleporters = level.Teleporters!.Where(t => t.Site != TeleporterSite.Midway).ToList(),
            };

            // The fewest rooms beside the way first, then the branch nearest to halfway.
            var aside = RoomsFrom(level, onTheWay, withoutKey: true);
            var expected = level.Rooms
                .Where(room => room.Kind is RoomKind.Combat or RoomKind.Treasure && !onTheWay.Contains(room.Index))
                .Select(room => (room.Index, Middle: PlacementMath.MiddleCell(room.FloorCells)))
                .Where(room => fromStart.ContainsKey(room.Middle))
                .OrderBy(room => aside[room.Index])
                .ThenBy(room => Math.Abs(fromStart[room.Middle] - fromGate[room.Middle]))
                .ThenBy(room => room.Index)
                .First();

            var midway = At(TeleporterPlacement.PlaceMidway(full), TeleporterSite.Midway);

            Assert.True(expected.Index == midway.Room, $"seed {level.Seed}: room {midway.Room}, nearest beside is {expected}");
        });
    }

    // Issue #1575: the mirrors have a front. In its corner the start teleporter stands diagonally, however long the room is.
    [Fact]
    public void The_start_teleporter_stands_diagonally_in_its_corner()
    {
        Assert.All(Levels.Value, level =>
        {
            var facing = At(level, TeleporterSite.Start).Facing;

            Assert.Equal(MathF.Sqrt(0.5f), MathF.Abs(facing.X), 4);
            Assert.Equal(MathF.Sqrt(0.5f), MathF.Abs(facing.Y), 4);
        });
    }

    // Issue #1575: a player who comes into the room sees the midway teleporter from the front.
    [Fact]
    public void The_midway_teleporter_looks_towards_the_entrance_of_its_room()
    {
        Assert.All(Levels.Value, level =>
        {
            var midway = At(level, TeleporterSite.Midway);
            var room = level.Rooms[midway.Room];
            var fromStart = Walk(level, (level.Level.PlayerStartX, level.Level.PlayerStartZ));

            // The entrance: the door of the room a player reaches first.
            var entrance = level.Doors.Where(door => door.Joins(room.Index))
                .SelectMany(door => door.Cells)
                .Where(fromStart.ContainsKey)
                .MinBy(cell => fromStart[cell]);
            var towards = Vector2.Normalize(new Vector2(entrance.X - midway.X, entrance.Z - midway.Z));
            var what = $"seed {level.Seed}: at ({midway.X}, {midway.Z}), entrance {entrance}, facing {midway.Facing}";

            Assert.Equal(1f, midway.Facing.Length(), 3);
            Assert.True(Vector2.Dot(midway.Facing, towards) > 0.99f, what);
        });
    }

    [Fact]
    public void A_room_without_a_free_cell_leaves_the_midway_teleporter_to_another_room()
    {
        Assert.All(Levels.Value.Take(20), level =>
        {
            var chosen = At(level, TeleporterSite.Midway).Room;
            var without = level with { Teleporters = level.Teleporters!.Where(t => t.Site != TeleporterSite.Midway).ToList() };
            var full = without with
            {
                Rooms = without.Rooms.Select(room => room.Index == chosen ? room with { ChestSlots = room.FloorCells } : room).ToList(),
            };

            var placed = TeleporterPlacement.PlaceMidway(full);

            Assert.NotEqual(chosen, At(placed, TeleporterSite.Midway).Room);
        });
    }

    [Theory]
    [InlineData(TeleporterSite.Start)]
    [InlineData(TeleporterSite.BossGate)]
    public void Without_one_of_the_other_two_there_is_no_midway_teleporter(TeleporterSite missing)
    {
        var level = Levels.Value[0];
        var one = level with
        {
            Teleporters = level.Teleporters!.Where(t => t.Site != missing && t.Site != TeleporterSite.Midway).ToList(),
        };

        Assert.Same(one, TeleporterPlacement.PlaceMidway(one));
    }

    [Fact]
    public void No_teleporter_blocks_a_doorway_a_chest_the_well_or_the_start_of_a_player()
    {
        Assert.All(Levels.Value, level =>
        {
            var doorCells = level.Doors.SelectMany(door => door.Cells).ToList();
            Assert.All(level.Teleporters!, teleporter =>
            {
                var cell = (teleporter.X, teleporter.Z);
                var what = $"seed {level.Seed}: {teleporter.Site} at {cell}";

                // Neither on a door nor straight in front of one: the way through stays open.
                Assert.All(doorCells, door => Assert.True(Math.Abs(cell.X - door.X) + Math.Abs(cell.Z - door.Z) >= 2, what));
                Assert.All(level.Chests!, chest => Assert.True(cell != (chest.X, chest.Z), what));
                Assert.True(level.Well is null || Steps(cell, (level.Well.X, level.Well.Z)) >= 2, what);
                Assert.True(cell != (level.Level.PlayerStartX, level.Level.PlayerStartZ), what);
            });
        });
    }

    [Fact]
    public void The_start_teleporter_never_moves_the_well()
    {
        // Issue #1571: there is no well in the start room, so the teleporter in its corner is never in a well's way.
        var inItsWay = 0;
        var withWell = 0;
        foreach (var level in Levels.Value)
        {
            var start = At(level, TeleporterSite.Start);

            // The roll alone, as it happens before the midway teleporter is added: the start teleporter somewhere out of
            // the way (the corner of the grid, a wall).
            var others = level.Teleporters!.Where(t => t.Site == TeleporterSite.BossGate).ToList();
            var out_of_the_way = level with { Teleporters = [start with { X = 0, Z = 0 }, .. others], Well = null };
            var rolled = WellPlacement.Place(out_of_the_way, Balance.Default.Well).Well;

            Assert.Equal(rolled, level.Well);
            if (level.Well is { } well)
            {
                withWell++;
                inItsWay += Steps((start.X, start.Z), (well.X, well.Z)) < 2 ? 1 : 0;
            }
        }

        Assert.Equal(0, inItsWay);
        Assert.True(withWell >= Levels.Value.Length / 2, $"Only {withWell} levels have a well - the test would prove nothing.");
    }

    // The cells walked from the start teleporter and from the one at the boss gate, and the shortest way between them.
    private static (Dictionary<(int X, int Z), int> FromStart, Dictionary<(int X, int Z), int> FromGate, int Shortest) Ways(
        GeneratedLevel level)
    {
        var start = At(level, TeleporterSite.Start);
        var gate = At(level, TeleporterSite.BossGate);
        var fromStart = Walk(level, (start.X, start.Z));
        return (fromStart, Walk(level, (gate.X, gate.Z)), fromStart[(gate.X, gate.Z)]);
    }

    // Rooms gone through from the nearest of the rooms in from to every room - through every door, or without a key and
    // a broken wall.
    private static Dictionary<int, int> RoomsFrom(GeneratedLevel level, IReadOnlyList<int> from, bool withoutKey = false)
    {
        var way = from.ToDictionary(room => room, _ => 0);
        var queue = new Queue<int>(from);
        while (queue.TryDequeue(out var room))
        {
            foreach (var door in level.Doors.Where(door => door.Joins(room)))
            {
                if (!(withoutKey && door.Kind is DoorKind.Locked or DoorKind.Cracked) && way.TryAdd(door.Beyond(room), way[room] + 1))
                {
                    queue.Enqueue(door.Beyond(room));
                }
            }
        }

        return way;
    }

    // The cells walked from one cell to every cell it reaches (straight, not diagonal), locked doors and cracked walls
    // shut.
    private static Dictionary<(int X, int Z), int> Walk(GeneratedLevel level, (int X, int Z) from)
    {
        var shut = level.Doors
            .Where(door => door.Kind is DoorKind.Locked or DoorKind.Cracked)
            .SelectMany(door => door.Cells)
            .ToHashSet();
        var way = new Dictionary<(int X, int Z), int> { [from] = 0 };
        var queue = new Queue<(int X, int Z)>([from]);
        while (queue.TryDequeue(out var cell))
        {
            foreach (var (x, z) in new[] { (cell.X + 1, cell.Z), (cell.X - 1, cell.Z), (cell.X, cell.Z + 1), (cell.X, cell.Z - 1) })
            {
                if (!level.Level[x, z].IsSolid && !shut.Contains((x, z)) && way.TryAdd((x, z), way[cell] + 1))
                {
                    queue.Enqueue((x, z));
                }
            }
        }

        return way;
    }
}
