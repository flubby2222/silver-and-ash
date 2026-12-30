using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1825: a level with a large group of rooms far from the three teleporters gets a fourth one there. Checked on
/// the levels the game generates, with the rooms counted here on their own.
/// </summary>
public class TeleporterFarTests
{
    private const int Seeds = 300;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly LevelZero Catacombs = new(Templates);

    // Generating is the slow part: once for all.
    private static readonly Lazy<GeneratedLevel[]> Levels = new(() =>
        Enumerable.Range(0, Seeds).Select(seed => Catacombs.Build(seed, Balance.Default)).ToArray());

    [Fact]
    public void A_fourth_teleporter_is_added_exactly_when_three_combat_rooms_lie_more_than_three_rooms_from_the_other_three()
    {
        var levelsWith = new Dictionary<int, int>();
        Assert.All(Levels.Value, level =>
        {
            var far = FarCombatRooms(level).Count;
            levelsWith[far] = levelsWith.GetValueOrDefault(far) + 1;

            var fourth = level.Teleporters!.Where(plan => plan.Site == TeleporterSite.Far).ToList();
            Assert.True(fourth.Count == (far >= 3 ? 1 : 0), $"seed {level.Seed}: {far} far combat rooms, {fourth.Count} far teleporters");
        });

        // Counter-check: levels on both sides of the line, two far rooms and three, and some with none at all.
        Assert.True(levelsWith.GetValueOrDefault(0) > 0, "no level without a far combat room");
        Assert.True(levelsWith.GetValueOrDefault(2) > 0, "no level with two far combat rooms");
        Assert.True(levelsWith.GetValueOrDefault(3) > 0, "no level with three far combat rooms");
    }

    [Fact]
    public void It_comes_last_after_the_three_the_level_has_anyway_and_only_once()
    {
        Assert.All(Levels.Value, level =>
        {
            Assert.Equal(
                [TeleporterSite.Start, TeleporterSite.BossGate, TeleporterSite.Midway],
                level.Teleporters!.Take(3).Select(plan => plan.Site));
            Assert.InRange(level.Teleporters!.Count, 3, 4);
            Assert.Same(level, TeleporterPlacement.PlaceFar(level));
            Assert.Equal(level.Teleporters, TeleporterPlacement.PlaceFar(Without(level)).Teleporters);
        });
    }

    [Fact]
    public void It_stands_in_the_far_room_that_shortens_the_ways_the_most_and_is_no_dead_end_if_it_can()
    {
        var shorter = 0;
        Assert.All(WithFar(), level =>
        {
            var chosen = Far(level).Room;
            var rooms = Candidates(level);

            Assert.Contains(chosen, rooms);
            var best = rooms
                .OrderBy(room => IsDeadEnd(level, room))
                .ThenByDescending(room => Shortening(level, room))
                .ThenBy(room => room)
                .First();
            Assert.True(best == chosen, $"seed {level.Seed}: room {chosen} ({Shortening(level, chosen)}), not {best} ({Shortening(level, best)})");
            shorter += FarCombatRooms(level, Far(level)).Count < FarCombatRooms(level).Count ? 1 : 0;
        });

        // In every one of these levels fewer combat rooms are far away afterwards.
        Assert.Equal(WithFar().Count(), shorter);
    }

    [Fact]
    public void It_stands_on_a_free_floor_cell_of_its_room_that_cuts_off_no_way()
    {
        Assert.All(WithFar(), level =>
        {
            var plan = Far(level);
            var room = level.Rooms[plan.Room];
            var cell = (plan.X, plan.Z);
            var where = $"seed {level.Seed}: {cell} in {room.TemplateName}";

            Assert.Contains(cell, room.FloorCells);
            Assert.False(room.HasPropPlace(cell), where);
            Assert.DoesNotContain(cell, room.ChestSlots ?? []);
            Assert.DoesNotContain(level.Doors.SelectMany(door => door.Cells), door => Steps(cell, door) < 2);
            Assert.DoesNotContain(level.Chests ?? [], chest => Math.Abs(chest.X - plan.X) + Math.Abs(chest.Z - plan.Z) <= 1);
            Assert.True(level.Well is not { } well || Steps(cell, (well.X, well.Z)) > 1, $"{where}: at the well");
            Assert.True(!(room.PropSlots ?? []).Any(slot => Math.Abs(slot.X - plan.X) + Math.Abs(slot.Z - plan.Z) == 1), $"{where}: beside a prop");

            var centre = level.Level.CellCenter(plan.X, plan.Z);
            Assert.DoesNotContain(level.Level.Solids, solid => solid.Covers(new(centre.X, centre.Z), Level.CellSize / 2f, 0f));

            var walled = level.Level.WithEnemies([], []).WithCells([(plan.X, plan.Z, Cell.Wall)]);
            var before = ChestFacing.WalkingSteps(level.Level);
            var after = ChestFacing.WalkingSteps(walled);
            Assert.True(before.Keys.All(other => other == cell || after.ContainsKey(other)), $"{where}: cuts off a way");
        });
    }

    // Its mirrors are solid and keep wall pieces away: a world with it must still start every enemy where the world
    // without it does, and hang the same pieces.
    [Fact]
    public void With_it_every_enemy_starts_where_it_did_and_the_walls_keep_their_pieces()
    {
        var enemies = 0;
        Assert.All(WithFar(), level =>
        {
            var with = World(level);
            var without = World(Without(level));

            var starts = Starts(without);
            Assert.Equal(starts, Starts(with));
            enemies += starts.Count;
            Assert.DoesNotContain(starts, start => Level.ToGrid(start.X, start.Z) == (Far(level).X, Far(level).Z));
            Assert.Equal(WallTilePlacement.Place(Without(level)), WallTilePlacement.Place(level));
        });

        Assert.True(enemies > 0, "no enemy at all: the comparison says nothing");
    }

    [Fact]
    public void A_room_without_a_free_cell_leaves_it_to_the_next_and_without_any_there_is_none()
    {
        var level = WithFar().First(level => Candidates(level).Count(room => !IsDeadEnd(level, room)) >= 2);
        var chosen = Far(level).Room;

        var other = TeleporterPlacement.PlaceFar(Full(Without(level), room => room == chosen));
        Assert.NotEqual(chosen, Far(other).Room);
        Assert.Contains(Far(other).Room, Candidates(level));

        var none = Full(Without(level), Candidates(level).Contains);
        Assert.Same(none, TeleporterPlacement.PlaceFar(none));
    }

    [Fact]
    public void It_goes_into_a_dead_end_only_if_no_other_far_room_has_a_place()
    {
        var level = WithFar().First(level =>
            Candidates(level).Any(room => IsDeadEnd(level, room)) && Candidates(level).Any(room => !IsDeadEnd(level, room)));

        var only = Full(Without(level), room => Candidates(level).Contains(room) && !IsDeadEnd(level, room));
        var placed = TeleporterPlacement.PlaceFar(only);

        Assert.Contains(Far(placed).Room, Candidates(level));
        Assert.True(IsDeadEnd(level, Far(placed).Room));
    }

    [Fact]
    public void The_far_teleporter_looks_into_its_room_and_is_called_Far_Hall()
    {
        Assert.All(WithFar(), level => Assert.InRange(Far(level).Facing.Length(), 0.999f, 1.001f));

        Assert.Equal("Far Hall", TeleporterLook.PlaceName(TeleporterSite.Far));
        var names = Enum.GetValues<TeleporterSite>().Select(TeleporterLook.PlaceName).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    // Around the middle of a room there is rarely anything in the way. So each room is offered only the cells of one kind
    // it has to keep off: then there is no fourth teleporter.
    [Fact]
    public void Offered_only_cells_it_has_to_keep_off_it_takes_none()
    {
        var offered = new Dictionary<string, int>();
        Assert.All(WithFar(), level =>
        {
            var bare = Without(level);
            var rooms = Candidates(level);
            var floor = rooms.SelectMany(room => level.Rooms[room].FloorCells).ToList();

            void NoneOn(string kind, Func<(int X, int Z), bool> isOfKind)
            {
                var cells = floor.Where(isOfKind).ToHashSet();
                offered[kind] = offered.GetValueOrDefault(kind) + cells.Count;
                var only = bare with
                {
                    Rooms = bare.Rooms
                        .Select(room => rooms.Contains(room.Index)
                            ? room with { ChestSlots = room.FloorCells.Where(cell => !cells.Contains(cell)).ToList() }
                            : room)
                        .ToList(),
                };

                var placed = TeleporterPlacement.PlaceFar(only);
                Assert.True(ReferenceEquals(only, placed), $"seed {level.Seed}: a teleporter on a cell of kind '{kind}'");
            }

            var pieces = WallTilePlacement.Place(bare).Select(tile => (tile.X, tile.Z)).ToHashSet();
            var enemies = level.Level.GhoulPositions.Concat(level.Level.BatPositions).Concat(level.Level.WardenPositions)
                .Concat(level.Level.SkeletonPositions)
                .Select(position => Level.ToGrid(position.X, position.Z))
                .ToHashSet();
            NoneOn("wall piece", pieces.Contains);
            NoneOn("enemy start", enemies.Contains);
            NoneOn("well or chest", cell =>
                (level.Well is { } well && Steps(cell, (well.X, well.Z)) <= 1)
                || (level.Chests ?? []).Any(chest => Math.Abs(chest.X - cell.X) + Math.Abs(chest.Z - cell.Z) <= 1));
            NoneOn("fixed body", cell =>
            {
                var centre = level.Level.CellCenter(cell.X, cell.Z);
                return level.Level.Solids.Any(solid => solid.Covers(new(centre.X, centre.Z), Level.CellSize / 2f, 0f));
            });
            NoneOn("way through", cell => CutsOff(level.Level, cell));
            var fittings = bare.Fittings.Models.Select(model => Level.ToGrid(model.Position.X, model.Position.Z)).ToHashSet();
            NoneOn("fitting", fittings.Contains);
        });

        // Counter-check: every kind was offered somewhere.
        Assert.Equal(6, offered.Count);
        Assert.All(offered, kind => Assert.True(kind.Value > 0, $"no cell of kind '{kind.Key}' was offered"));
    }

    [Fact]
    public void A_prop_beside_its_cell_moves_it_to_another_cell_of_the_room()
    {
        Assert.All(WithFar(), level =>
        {
            var plan = Far(level);
            var room = level.Rooms[plan.Room];
            var propped = room with { PropSlots = [.. room.PropSlots ?? [], new PropSlot(plan.X + 1, plan.Z, 'p')] };
            var bare = Without(level);

            var moved = Far(TeleporterPlacement.PlaceFar(
                bare with { Rooms = bare.Rooms.Select(other => other.Index == room.Index ? propped : other).ToList() }));

            Assert.Equal(plan.Room, moved.Room);
            Assert.NotEqual((plan.X, plan.Z), (moved.X, moved.Z));
            Assert.DoesNotContain(propped.PropSlots!, slot => Math.Abs(slot.X - moved.X) + Math.Abs(slot.Z - moved.Z) == 1);
        });
    }

    // The room templates put no body and no fitting where only this rule would keep the teleporter off, so the test
    // puts one there itself: a column and a fitted model on the cell it would take.
    [Fact]
    public void A_body_or_a_fitting_on_its_cell_moves_it_off_that_cell()
    {
        Assert.All(WithFar(), level =>
        {
            var plan = Far(level);
            var bare = Without(level);

            var column = bare with { Level = bare.Level.WithColumns([.. bare.Level.Columns, Column.AtCell(plan.X, plan.Z)]) };
            var fitted = bare with
            {
                Fittings = bare.Fittings with
                {
                    Models =
                    [
                        .. bare.Fittings.Models,
                        new FittedModel("any", bare.Level.CellCenter(plan.X, plan.Z), 0f, FittedModelKind.Stone),
                    ],
                },
            };

            foreach (var blocked in new[] { column, fitted })
            {
                var moved = Far(TeleporterPlacement.PlaceFar(blocked));
                Assert.NotEqual((plan.X, plan.Z), (moved.X, moved.Z));
            }
        });
    }

    // Whether some cell can be walked to only over this one. Only a cell whose free neighbours do not reach each other
    // around it can be such a cell, so only for those the whole level is walked.
    private static bool CutsOff(Level level, (int X, int Z) cell)
    {
        (int X, int Z)[] ring = [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];
        var free = ring.Select(step => !level[cell.X + step.X, cell.Z + step.Z].IsSolid).ToArray();
        var groups = 0;
        for (var i = 0; i < ring.Length; i += 2)
        {
            // A straight neighbour that the one before it does not reach over the corner between them.
            groups += free[i] && !(free[(i + 6) % 8] && free[(i + 7) % 8]) ? 1 : 0;
        }

        if (groups < 2)
        {
            return false;
        }

        var after = ChestFacing.WalkingSteps(level.WithEnemies([], []).WithCells([(cell.X, cell.Z, Cell.Wall)]));
        return ChestFacing.WalkingSteps(level).Keys.Any(other => other != cell && !after.ContainsKey(other));
    }

    private static IEnumerable<GeneratedLevel> WithFar() =>
        Levels.Value.Where(level => level.Teleporters!.Any(plan => plan.Site == TeleporterSite.Far));

    private static TeleporterPlan Far(GeneratedLevel level) => level.Teleporters!.Single(plan => plan.Site == TeleporterSite.Far);

    private static GeneratedLevel Without(GeneratedLevel level) =>
        level with { Teleporters = level.Teleporters!.Where(plan => plan.Site != TeleporterSite.Far).ToList() };

    // The rooms <paramref name="full"/> names have a chest place on every floor cell: no teleporter goes there.
    private static GeneratedLevel Full(GeneratedLevel level, Func<int, bool> full) =>
        level with { Rooms = level.Rooms.Select(room => full(room.Index) ? room with { ChestSlots = room.FloorCells } : room).ToList() };

    private static GameWorld World(GeneratedLevel level) => new(
        level.Level, level.Seed, Balance.Default, level.Doors, level.Rooms, level.Chests, level.Well, level.Teleporters);

    private static List<System.Numerics.Vector3> Starts(GameWorld world) =>
    [
        .. world.Ghouls.Select(ghoul => ghoul.Body.Position),
        .. world.Bats.Select(bat => bat.Body.Position),
        .. world.CryptWardens.Select(warden => warden.Body.Position),
        .. world.CrossbowSkeletons.Select(skeleton => skeleton.Body.Position),
    ];

    // Rooms from the nearest of the start rooms, through every door that opens without a key or a broken wall.
    private static Dictionary<int, int> RoomsFrom(GeneratedLevel level, IEnumerable<int> start)
    {
        var rooms = start.Distinct().ToDictionary(room => room, _ => 0);
        var queue = new Queue<int>(rooms.Keys);
        while (queue.TryDequeue(out var room))
        {
            foreach (var next in Neighbours(level, room))
            {
                if (rooms.TryAdd(next, rooms[room] + 1))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return rooms;
    }

    private static List<int> Neighbours(GeneratedLevel level, int room) =>
        level.Doors
            .Where(door => (door.RoomA == room || door.RoomB == room) && door.Kind != DoorKind.Locked && door.Kind != DoorKind.Cracked)
            .Select(door => door.RoomA == room ? door.RoomB : door.RoomA)
            .Distinct()
            .ToList();

    private static bool IsDeadEnd(GeneratedLevel level, int room) => Neighbours(level, room).Count == 1;

    // How many rooms each room is from the three teleporters every level has.
    private static Dictionary<int, int> FromTheThree(GeneratedLevel level) =>
        RoomsFrom(level, Without(level).Teleporters!.Select(plan => plan.Room));

    private static List<int> FarCombatRooms(GeneratedLevel level, TeleporterPlan? fourth = null)
    {
        var plans = Without(level).Teleporters!.Select(plan => plan.Room).ToList();
        if (fourth is not null)
        {
            plans.Add(fourth.Room);
        }

        return RoomsFrom(level, plans)
            .Where(room => room.Value > 3 && level.Rooms[room.Key].Kind == RoomKind.Combat)
            .Select(room => room.Key)
            .ToList();
    }

    // The far combat and treasure rooms: where a fourth teleporter may stand.
    private static List<int> Candidates(GeneratedLevel level) =>
        FromTheThree(level)
            .Where(room => room.Value > 3 && level.Rooms[room.Key].Kind is RoomKind.Combat or RoomKind.Treasure)
            .Select(room => room.Key)
            .ToList();

    private static int Shortening(GeneratedLevel level, int room)
    {
        var near = FromTheThree(level);
        var here = RoomsFrom(level, [room]);
        return FarCombatRooms(level).Sum(far => near[far] - Math.Min(near[far], here[far]));
    }

    private static int Steps((int X, int Z) a, (int X, int Z) b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Z - b.Z));
}
