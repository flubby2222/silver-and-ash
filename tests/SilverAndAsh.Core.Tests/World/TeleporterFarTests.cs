using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1825: a level with a large group of rooms far from the three teleporters gets a fourth one there - at least
/// five combat rooms that belong together, each more than one room away, corridors not counted. Checked on the levels the
/// game generates, with the ways and the groups counted here on their own.
/// </summary>
public class TeleporterFarTests
{
    private const int Seeds = 300;

    // The widest enemy a combat room can hold: the stronger ghoul or the crypt warden. Gorm only fights in the boss room.
    private static readonly float Widest = MathF.Max(
        BodySizes.CryptWarden.Radius, BodySizes.Ghoul.Radius * Balance.Default.Variants.Ghoul.BodyFactor);

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly LevelZero Catacombs = new(Templates);

    // Generating is the slow part: once for all.
    private static readonly Lazy<GeneratedLevel[]> Levels = new(() =>
        Enumerable.Range(0, Seeds).Select(seed => Catacombs.Build(seed, Balance.Default)).ToArray());

    [Fact]
    public void A_fourth_teleporter_is_added_exactly_when_five_far_combat_rooms_belong_together()
    {
        var levelsWith = new Dictionary<int, int>();
        var apart = 0;
        var byCorridor = 0;
        Assert.All(Levels.Value, level =>
        {
            var largest = Groups(level, ThroughCorridors).Select(group => group.Count).FirstOrDefault();
            levelsWith[largest] = levelsWith.GetValueOrDefault(largest) + 1;

            var fourth = level.Teleporters!.Where(plan => plan.Site == TeleporterSite.Far).ToList();
            Assert.True(
                fourth.Count == (largest >= 5 ? 1 : 0),
                $"seed {level.Seed}: a group of {largest} far combat rooms, {fourth.Count} far teleporters");
            apart += largest < 5 && FarCombatRooms(level).Count >= 5 ? 1 : 0;
            byCorridor += largest >= 5 && Groups(level, ThroughADoor).All(group => group.Count < 5) ? 1 : 0;
        });

        // Counter-check: levels on both sides of the line, levels with enough far rooms that are no group, and groups that
        // only corridors hold together.
        Assert.True(levelsWith.GetValueOrDefault(4) > 0, "no level with a group of four");
        Assert.True(levelsWith.GetValueOrDefault(5) > 0, "no level with a group of five");
        Assert.True(apart > 0, "no level with five far combat rooms that do not belong together");
        Assert.True(byCorridor > 0, "no level whose group only corridors hold together");
    }

    // Like the level the human named (issue #1825, seed 2 until the rooms of issue #1011): a group just large enough.
    [Fact]
    public void Seed_4_gets_one_for_its_group_of_five()
    {
        var level = Catacombs.Build(4, Balance.Default);

        var group = Groups(level, ThroughCorridors).First();

        Assert.Equal(5, group.Count);
        Assert.Contains(Far(level).Room, group);
    }

    // Seed 2587 is the one level in three thousand with two such groups, five rooms each.
    [Fact]
    public void Of_two_groups_as_large_the_one_with_the_lowest_room_number_gets_it_and_the_other_only_if_that_one_has_no_place()
    {
        var level = Catacombs.Build(2587, Balance.Default);
        var groups = Large(level);
        Assert.Equal(2, groups.Count);
        Assert.Equal(groups[0].Count, groups[1].Count);
        Assert.True(groups[0].Min() < groups[1].Min());
        Assert.Contains(Far(level).Room, groups[0]);

        var other = TeleporterPlacement.PlaceFar(Full(Without(level), groups[0].Contains));
        Assert.Contains(Far(other).Room, groups[1]);
    }

    // No level has two large groups of different sizes: here one room beside the group with the higher numbers counts as
    // a combat room, too.
    [Fact]
    public void Of_two_groups_the_larger_one_gets_it_even_with_the_higher_room_numbers()
    {
        var level = Without(Catacombs.Build(2587, Balance.Default));
        var grown = level.Rooms
            .Where(room => room.Kind != RoomKind.Combat)
            .Select(changed => level with
            {
                Rooms = level.Rooms.Select(room => room.Index == changed.Index ? room with { Kind = RoomKind.Combat } : room).ToList(),
            })
            .First(each => Large(each) is [var first, var second] && first.Count > second.Count && second.Min() < first.Min());

        Assert.Contains(Far(TeleporterPlacement.PlaceFar(grown)).Room, Large(grown)[0]);
    }

    // What lies behind a locked door or a cracked wall cannot be walked to and is no part of a group (issue #1825: none
    // stands behind a locked door). Seed 4 has its group of five only just: one room of it shut off, and none is left.
    [Theory]
    [InlineData(DoorKind.Locked)]
    [InlineData(DoorKind.Cracked)]
    public void A_room_behind_a_locked_door_or_a_cracked_wall_is_no_part_of_a_group(DoorKind shut)
    {
        var level = Without(Catacombs.Build(4, Balance.Default));
        var cutOff = Large(level)[0]
            .Select(member => level with
            {
                Doors = level.Doors.Select(door => door.Joins(member) ? door with { Kind = shut } : door).ToList(),
            })
            .First(each => Large(each).Count == 0);

        Assert.Same(cutOff, TeleporterPlacement.PlaceFar(cutOff));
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
    public void It_stands_in_the_room_of_the_group_that_shortens_its_ways_the_most_and_is_no_dead_end_if_it_can()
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

    // In one or two levels of a thousand the cell nearest to the middle of combat/niches lies before the only way from one half
    // of the room to the other: each half has doors of its own, so the level as a whole stays open, and in a fight nobody
    // gets across. The cell and the facing given here are those it would take then.
    [Theory]
    [InlineData(1630, 26, 21, 0.14142136f, 0.98994946f)]
    [InlineData(1490, 82, 61, -0.31622776f, -0.94868326f)]
    [InlineData(1082, 12, 26, 0.98639387f, 0.16439898f)]
    public void It_leaves_the_only_way_through_its_room_open(int seed, int x, int z, float facingX, float facingZ)
    {
        var level = Catacombs.Build(seed, Balance.Default);
        var plan = Far(level);
        var before = plan with { X = x, Z = z, Facing = new(facingX, facingZ) };

        Assert.Equal("combat/niches.txt", level.Rooms[plan.Room].TemplateName);
        Assert.False(LeavesItsRoomOpen(level, before), "counter-check: this cell shuts the way");
        Assert.NotEqual((x, z), (plan.X, plan.Z));
        Assert.True(LeavesItsRoomOpen(level, plan, Catacombs.NewRun(seed, Balance.Default).Level), $"({plan.X}, {plan.Z}) shuts a way");
    }

    // The same asked of bodies, not of cells: props and mirrors narrow a way a cell alone does not tell of.
    [Fact]
    public void Behind_shut_doors_the_widest_enemy_gets_wherever_it_got_without_it()
    {
        Assert.All(WithFar(), level =>
            Assert.True(LeavesItsRoomOpen(level, Far(level)), $"seed {level.Seed}: {level.Rooms[Far(level).Room].TemplateName}"));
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
        var level = WithFar().First(level =>
            Large(level).Count == 1 && Candidates(level).Count(room => !IsDeadEnd(level, room)) >= 2);
        var chosen = Far(level).Room;

        var other = TeleporterPlacement.PlaceFar(Full(Without(level), room => room == chosen));
        Assert.NotEqual(chosen, Far(other).Room);
        Assert.Contains(Far(other).Room, Candidates(level));

        var none = Full(Without(level), Candidates(level).Contains);
        Assert.Same(none, TeleporterPlacement.PlaceFar(none));
    }

    [Fact]
    public void It_goes_into_a_dead_end_only_if_no_other_room_of_the_group_has_a_place()
    {
        var level = WithFar().First(level => Large(level).Count == 1
            && Candidates(level).Any(room => IsDeadEnd(level, room))
            && Candidates(level).Any(room => !IsDeadEnd(level, room)));

        var only = Full(Without(level), room => Candidates(level).Contains(room) && !IsDeadEnd(level, room));
        var placed = TeleporterPlacement.PlaceFar(only);

        Assert.Contains(Far(placed).Room, Candidates(level));
        Assert.True(IsDeadEnd(level, Far(placed).Room));
    }

    [Fact]
    public void A_dead_end_loses_even_to_a_room_that_shortens_the_ways_less()
    {
        var (level, dead, through) = WithFar()
            .Where(level => Large(level).Count == 1)
            .SelectMany(level =>
                from dead in Candidates(level)
                from through in Candidates(level)
                where IsDeadEnd(level, dead) && !IsDeadEnd(level, through)
                    && Shortening(level, dead) > Shortening(level, through)
                select (level, dead, through))
            .First();

        var only = Full(Without(level), room => room != dead && room != through);

        Assert.Equal(through, Far(TeleporterPlacement.PlaceFar(only)).Room);
    }

    [Fact]
    public void The_far_teleporter_looks_into_its_room_and_is_called_Far_Hall()
    {
        Assert.All(WithFar(), level => Assert.InRange(Far(level).Facing.Length(), 0.999f, 1.001f));

        Assert.Equal("Far Hall", TeleporterLook.PlaceName(TeleporterSite.Far));
        var names = Enum.GetValues<TeleporterSite>().Select(TeleporterLook.PlaceName).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    // As the midway teleporter does (issue #1575): a player who comes into the room sees it from the front.
    [Fact]
    public void The_far_teleporter_looks_towards_the_entrance_of_its_room()
    {
        Assert.All(WithFar(), level =>
        {
            var plan = Far(level);
            var fromStart = ChestFacing.WalkingSteps(level.Level);
            // The entrance: the door of the room a player reaches first.
            var entrance = level.Doors.Where(door => door.Joins(plan.Room))
                .SelectMany(door => door.Cells)
                .Where(fromStart.ContainsKey)
                .MinBy(cell => fromStart[cell]);
            var towards = System.Numerics.Vector2.Normalize(new(entrance.X - plan.X, entrance.Z - plan.Z));

            Assert.True(
                System.Numerics.Vector2.Dot(plan.Facing, towards) > 0.99f,
                $"seed {level.Seed}: at ({plan.X}, {plan.Z}), entrance {entrance}, facing {plan.Facing}");
        });
    }

    // Beside the best place of an L-shaped hall the entrance lies beyond the wall round its corner: looking that way one
    // would arrive with the face to the wall. It looks south instead, down the hall. In the game this does not happen at
    // present (none in 8000 seeds): it took an enemy on the best place, and since issue #1012 no point for enemies lies
    // there. The rule stays for rooms to come, whose middle may be taken or lie beside a wall; so here the test puts a ghoul
    // on the place chosen first.
    [Theory]
    [InlineData(2451, 1)]      // the entrance and the wall to the east
    [InlineData(695, -1)]      // and to the west
    public void With_a_wall_on_the_way_to_the_entrance_it_looks_another_way(int seed, int side)
    {
        var built = Catacombs.Build(seed, Balance.Default);
        var first = Far(built);
        var ghouls = built.Level.GhoulPositions.Select(at => Level.ToGrid(at.X, at.Z)).Append((first.X, first.Z));
        var level = TeleporterPlacement.PlaceFar(Without(built) with { Level = built.Level.WithEnemies(ghouls, []) });
        var plan = Far(level);

        Assert.NotEqual((first.X, first.Z), (plan.X, plan.Z));

        Assert.True(level.Level[plan.X + side, plan.Z].IsSolid, "counter-check: a wall towards the entrance");
        Assert.Equal(new System.Numerics.Vector2(0f, 1f), plan.Facing);
        Assert.False(level.Level[plan.X, plan.Z + 1].IsSolid);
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
            var rooms = Large(level).SelectMany(group => group).ToList();
            var floor = rooms.SelectMany(room => level.Rooms[room].FloorCells).ToList();

            void NoneOn(string kind, Func<(int X, int Z), bool> isOfKind, GeneratedLevel? stocked = null)
            {
                var cells = floor.Where(isOfKind).ToHashSet();
                offered[kind] = offered.GetValueOrDefault(kind) + cells.Count;
                var only = (stocked ?? bare) with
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
            // No chest and no fitting stands in a room of a group, so the test puts one of each on a cell of every such room.
            var spots = rooms.Select(room => (Room: room, Cell: level.Rooms[room].FloorCells[0])).ToList();
            var chests = spots.Select(spot => new ChestPlan(spot.Cell.X, spot.Cell.Z, spot.Room, ItemTier.Common, false, false)).ToList();
            NoneOn(
                "chest",
                cell => chests.Any(chest => Math.Abs(chest.X - cell.X) + Math.Abs(chest.Z - cell.Z) <= 1),
                bare with { Chests = [.. bare.Chests ?? [], .. chests] });
            var wells = spots[0];
            NoneOn(
                "well",
                cell => Steps(cell, wells.Cell) <= 1,
                bare with { Well = new WellPlan(wells.Cell.X, wells.Cell.Z, wells.Room) });
            NoneOn("fixed body", cell =>
            {
                var centre = level.Level.CellCenter(cell.X, cell.Z);
                return level.Level.Solids.Any(solid => solid.Covers(new(centre.X, centre.Z), Level.CellSize / 2f, 0f));
            });
            NoneOn("way through", cell => CutsOff(level.Level, cell));
            var models = spots
                .Select(spot => new FittedModel("any", bare.Level.CellCenter(spot.Cell.X, spot.Cell.Z), 0f, FittedModelKind.Stone))
                .ToList();
            var fittings = models.Select(model => Level.ToGrid(model.Position.X, model.Position.Z)).ToHashSet();
            NoneOn("fitting", fittings.Contains, bare with { Fittings = bare.Fittings with { Models = [.. bare.Fittings.Models, .. models] } });
        });

        // Counter-check: every kind was offered somewhere.
        Assert.Equal(7, offered.Count);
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

            // A column that only reaches ten centimetres into the cell from the side; no column stands inside a wall.
            var eastOfIt = level.Level[plan.X - 1, plan.Z].IsSolid;
            var beside = new Column(
                eastOfIt ? ((plan.X + 1) * Level.CellSize) + 0.4f : (plan.X * Level.CellSize) - 0.4f,
                (plan.Z + 0.5f) * Level.CellSize);
            var edge = bare with { Level = bare.Level.WithColumns([.. bare.Level.Columns, beside]) };

            foreach (var blocked in new[] { column, fitted, edge })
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

    // Whether the widest enemy, all doors of the room shut, still gets from every floor cell of it to every other it got to
    // without the teleporter of <paramref name="plan"/> (the cell of the teleporter itself apart). Asked in the level a run
    // is played in, with its mirrors and its closed doors; <paramref name="run"/> is that of a run the game started.
    private static bool LeavesItsRoomOpen(GeneratedLevel level, TeleporterPlan plan, Level? run = null)
    {
        var bare = Without(level);
        var with = Stretches(run ?? World(bare with { Teleporters = [.. bare.Teleporters!, plan] }).Level, level, plan.Room);
        return Stretches(World(bare).Level, level, plan.Room)
            .All(before => with.Any(after => before.All(cell => cell == (plan.X, plan.Z) || after.Contains(cell))));
    }

    // The stretches of a room the widest enemy can walk with all doors shut, each as the floor cells it gets into: tried on
    // points every ten centimetres, against walls, props, fittings and mirrors.
    private static List<HashSet<(int X, int Z)>> Stretches(Level run, GeneratedLevel level, int number)
    {
        var room = level.Rooms[number];
        // Counter-check: the doors of the room are shut in this level.
        Assert.All(level.Doors.Where(door => door.Joins(number)).SelectMany(door => door.Cells), door => Assert.True(run[door.X, door.Z].IsSolid));
        const int PerCell = 20;
        const float Apart = Level.CellSize / PerCell;
        var (minX, minZ) = (room.FloorCells.Min(cell => cell.X), room.FloorCells.Min(cell => cell.Z));
        var columns = (room.FloorCells.Max(cell => cell.X) - minX + 1) * PerCell;
        var rows = (room.FloorCells.Max(cell => cell.Z) - minZ + 1) * PerCell;

        var half = Math.Max(columns, rows) * Apart / 2f;
        var centre = new System.Numerics.Vector2((minX * Level.CellSize) + (columns * Apart / 2f), (minZ * Level.CellSize) + (rows * Apart / 2f));
        var near = run.WithSolids(run.Solids.Where(solid => solid.Covers(centre, half, Widest + 1f)).ToList());

        var floor = room.FloorCells.ToHashSet();
        (int X, int Z) CellOf(int point) => (minX + (point % columns / PerCell), minZ + (point / columns / PerCell));
        var free = new HashSet<int>();
        for (var point = 0; point < columns * rows; point++)
        {
            var cell = CellOf(point);
            var at = new System.Numerics.Vector3(
                (minX * Level.CellSize) + ((point % columns) + 0.5f) * Apart,
                near[cell.X, cell.Z].FloorHeight,
                (minZ * Level.CellSize) + ((point / columns) + 0.5f) * Apart);
            if (floor.Contains(cell)
                && !CharacterCollision.Overlaps(near, at, Widest, BodySizes.CryptWarden.Height, BodySizes.Player.StepHeight))
            {
                free.Add(point);
            }
        }

        bool NoLedge(int from, int to)
        {
            var (a, b) = (CellOf(from), CellOf(to));
            return MathF.Abs(near[a.X, a.Z].FloorHeight - near[b.X, b.Z].FloorHeight) <= BodySizes.Player.StepHeight;
        }

        var stretches = new List<HashSet<(int X, int Z)>>();
        while (free.Count > 0)
        {
            var first = free.First();
            free.Remove(first);
            var open = new Stack<int>([first]);
            var cells = new HashSet<(int X, int Z)>();
            while (open.TryPop(out var point))
            {
                cells.Add(CellOf(point));
                foreach (var next in new[] { point - columns, point + columns, point % columns > 0 ? point - 1 : -1, point % columns < columns - 1 ? point + 1 : -1 })
                {
                    if (free.Contains(next) && NoLedge(point, next))
                    {
                        free.Remove(next);
                        open.Push(next);
                    }
                }
            }

            stretches.Add(cells);
        }

        return stretches;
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

    // For every room behind doors that open without a key or a broken wall: how many rooms it is from the nearest of the
    // start rooms, a corridor not counted. Gone over again and again until no way gets shorter.
    private static Dictionary<int, int> RoomsFrom(GeneratedLevel level, IEnumerable<int> start)
    {
        var rooms = start.Distinct().ToDictionary(room => room, _ => 0);
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var room in rooms.Keys.ToList())
            {
                foreach (var next in Neighbours(level, room))
                {
                    var there = rooms[room] + (level.Rooms[next].Kind == RoomKind.Corridor ? 0 : 1);
                    if (!rooms.TryGetValue(next, out var known) || there < known)
                    {
                        rooms[next] = there;
                        changed = true;
                    }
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

    // The rooms reached from a room through one door.
    private static IEnumerable<int> ThroughADoor(GeneratedLevel level, int room) => Neighbours(level, room);

    // The rooms reached from a room through doors and corridors alone.
    private static IEnumerable<int> ThroughCorridors(GeneratedLevel level, int room)
    {
        var seen = new HashSet<int> { room };
        var open = new Stack<int>([room]);
        while (open.TryPop(out var here))
        {
            foreach (var next in Neighbours(level, here).Where(seen.Add))
            {
                if (level.Rooms[next].Kind == RoomKind.Corridor)
                {
                    open.Push(next);
                }
                else
                {
                    yield return next;
                }
            }
        }
    }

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
            .Where(room => room.Value > 1 && level.Rooms[room.Key].Kind == RoomKind.Combat)
            .Select(room => room.Key)
            .ToList();
    }

    // The far combat rooms in groups, the largest first, on a tie the one with the lowest room number. Every room takes the
    // lowest number among the rooms it is linked to, until nothing changes: rooms with the same number are a group.
    private static List<List<int>> Groups(GeneratedLevel level, Func<GeneratedLevel, int, IEnumerable<int>> linked)
    {
        var numbers = FarCombatRooms(level).ToDictionary(room => room, room => room);
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var room in numbers.Keys.ToList())
            {
                foreach (var next in linked(level, room).Where(numbers.ContainsKey))
                {
                    if (numbers[next] > numbers[room])
                    {
                        numbers[next] = numbers[room];
                        changed = true;
                    }
                }
            }
        }

        return numbers
            .GroupBy(room => room.Value, room => room.Key)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key)
            .Select(group => group.ToList())
            .ToList();
    }

    // The groups large enough for a teleporter.
    private static List<List<int>> Large(GeneratedLevel level) =>
        Groups(level, ThroughCorridors).Where(group => group.Count >= 5).ToList();

    // The rooms where a fourth teleporter belongs: the largest group large enough for one.
    private static List<int> Candidates(GeneratedLevel level) => Large(level).FirstOrDefault() ?? [];

    private static int Shortening(GeneratedLevel level, int room)
    {
        var near = FromTheThree(level);
        var here = RoomsFrom(level, [room]);
        return Candidates(level).Sum(other => near[other] - Math.Min(near[other], here[other]));
    }

    private static int Steps((int X, int Z) a, (int X, int Z) b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Z - b.Z));
}
