using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1007: enemies find their way round every prop up to the player - in the middle of a room, at its walls, in its
/// corners and in a corridor - and never through one.
/// </summary>
public class PropWaysTests
{
    private const int Second = SimulationClock.TicksPerSecond;

    public static TheoryData<char, string> SetsAndRooms
    {
        get
        {
            // X: the prop, G and P right behind and before it.
            string[] rooms =
            [
                "#######\n#.....#\n#.GXP.#\n#.....#\n#######",       // in the middle
                "#######\n#.GXP.#\n#.....#\n#.....#\n#######",       // at the wall
                "#####\n#XP.#\n#G..#\n#...#\n#####",                 // in the corner
                "########\n#G..X.P#\n########",                       // in a corridor one cell wide
                "########\n#P.X..G#\n########",
                "#####\n#.P.#\n#.X.#\n#.X.#\n#.G.#\n#...#\n#####",   // two in a row
                "######\n#..P.#\n#.XX.#\n#.XG.#\n#....#\n######",    // three in an L, the ghoul in its nook
                "######\n#.G..#\n#.XX.#\n#.XP.#\n#....#\n######",    // the player in it
            ];
            var data = new TheoryData<char, string>();
            foreach (var set in PropLibrary.Sets)
            {
                // A door that is shut for good and stands across its passage leaves no way there, that is what it is for
                // (issue #1475; the counterpart is DungeonPropTests.An_enemy_behind_the_grille_...). In every room with a way
                // round it, it is checked like the others.
                var shutsThePassage = set.Alignment == PropAlignment.Passage;
                foreach (var room in rooms.Where(room => !shutsThePassage || !room.StartsWith("########\n", StringComparison.Ordinal)))
                {
                    data.Add(set.Symbol, room);
                }
            }

            return data;
        }
    }

    public static TheoryData<string, bool> KindsAndHeights
    {
        get
        {
            var data = new TheoryData<string, bool>();
            foreach (var kind in PropLibrary.Kinds)
            {
                data.Add(kind.Name, false);
                data.Add(kind.Name, true);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(SetsAndRooms))]
    public void A_ghoul_gets_round_it_up_to_the_player_and_never_into_it(char symbol, string room) =>
        AssertGhoulArrives(LevelParser.Parse(room.Replace('X', symbol)), $"'{symbol}' in\n{room}");

    [Theory]
    [InlineData("barrel")]
    [InlineData("table")]
    [InlineData("large crate")]
    public void It_does_so_wherever_the_prop_stands_between_them(string name)
    {
        // Every quarter metre and turn, in an otherwise empty room: middle, off-centre, near a wall and right at it.
        var empty = LevelParser.Parse("######\n#.G..#\n#....#\n#.P..#\n######");
        var kind = PropLibraryTests.Kind(name);
        for (var turns = 0; turns < 2; turns++)
        {
            for (var x = 3f; x <= 7f; x += 0.25f)
            {
                foreach (var z in new[] { 4.75f, 5f, 5.25f })
                {
                    AssertGhoulArrives(empty.WithProps([new Prop(kind, x, z, turns: turns)]), $"{name} at {x}/{z}, {turns} turns");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(KindsAndHeights))]
    public void It_hits_a_player_leaning_against_the_far_side_of_the_prop(string name, bool asHighAsAMan)
    {
        // In the prop's own cell: the grid leads straight at it, only the detour gets round it. Over a low one the ghoul
        // strikes; one that hides the player - a chair already does - it has to go round.
        var kind = PropLibraryTests.Kind(name);
        var prop = new Prop(asHighAsAMan ? AsHighAsAMan(kind) : kind, 5f, 5f);
        var level = LevelParser.Parse("#####\n#.G.#\n#...#\n#.P.#\n#...#\n#####").WithProps([prop]);
        var world = new GameWorld(level, balance: Tough);
        world.Player.PlaceAt(new Vector3(5f, 0f, prop.Ground.Max.Y + BodySizes.Player.Radius));

        Assert.True(Arrives(world, () => world.Ghouls[0].Position, BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, 0f),
            $"stuck at {world.Ghouls[0].Position}, the player at {world.Player.Position}");
    }

    [Fact]
    public void It_goes_round_the_side_that_is_not_shut_by_the_wall()
    {
        // The table's left end at the wall, the player right behind it: the shorter way would lead into the wall.
        var table = new Prop(AsHighAsAMan(PropLibrary.Table), 2.77f, 5f);
        var level = LevelParser.Parse("#####\n#G..#\n#...#\n#P..#\n#...#\n#####").WithProps([table]);
        var world = new GameWorld(level, balance: Tough);
        world.Player.PlaceAt(new Vector3(2.4f, 0f, table.Ground.Max.Y + BodySizes.Player.Radius));

        Assert.True(Arrives(world, () => world.Ghouls[0].Position, BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, 0f),
            $"stuck at {world.Ghouls[0].Position}, the player at {world.Player.Position}");
    }

    [Fact]
    public void A_warden_and_Gorm_get_round_a_table_too()
    {
        var level = LevelParser.Parse("#######\n#.....#\n#..P..#\n#.....#\n#.....#\n#.....#\n#..T..#\n#.....#\n#######")
            .WithProps([new Prop(PropLibrary.Table, 7f, 9f)]);
        var calm = Tough with { Gorm = Tough.Gorm with { NearRange = 0f, FarRange = 0f } };   // he only walks
        var gorm = new GameWorld(level, balance: calm);
        var warden = new GameWorld(level.WithEnemies([], [], [], [(3, 6)]), balance: Tough);

        Assert.True(Arrives(gorm, () => gorm.Gorm!.Position, BodySizes.Gorm.Radius, BodySizes.Gorm.Height, calm.Gorm.StopDistance + 0.5f), $"Gorm stuck at {gorm.Gorm!.Position}");
        Assert.True(Arrives(warden, () => warden.CryptWardens[0].Position, BodySizes.CryptWarden.Radius, BodySizes.CryptWarden.Height, 2.2f), $"the warden stuck at {warden.CryptWardens[0].Position}");
    }

    [Fact]
    public void A_warden_hits_a_player_behind_a_prop_as_high_as_a_man()
    {
        var level = LevelParser.Parse("#####\n#...#\n#...#\n#.P.#\n#...#\n#####").WithProps([new Prop(AsHighAsAMan(PropLibrary.Table), 5f, 5f)]);
        var world = new GameWorld(level.WithEnemies([], [], [], [(2, 1)]), balance: Tough);
        world.Player.PlaceAt(new Vector3(5f, 0f, 5.385f + BodySizes.Player.Radius));
        world.CryptWardens[0].TakeDamage(1, []);

        Assert.True(RunUntil(world, PlayerInput.None, 15 * Second, w => w.Events.Any(e => e is CryptWardenStruck { Hit: true })),
            $"stuck at {world.CryptWardens[0].Position}, the player at {world.Player.Position}");
    }

    [Fact]
    public void A_ghoul_walks_straight_on_once_the_prop_is_gone()
    {
        var level = LevelParser.Parse("#####\n#.P.#\n#.t.#\n#.G.#\n#####");
        var (standing, gone) = (new GameWorld(level, balance: Tough), new GameWorld(level, balance: Tough));
        Assert.True(gone.RemoveProp(gone.Level.Props[0]));

        static int TicksToTheBlow(GameWorld world)
        {
            world.Ghouls[0].TakeDamage(1, []);
            Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, w => w.Events.Any(e => e is GhoulWindUp)));
            return (int)world.Ticks;
        }

        Assert.True(TicksToTheBlow(gone) < TicksToTheBlow(standing), "the way without the table is no shorter");
    }

    [Fact]
    public void The_cells_of_props_are_closed_only_where_a_way_round_them_is_left()
    {
        // One in a hall, one at its wall, one in the corridor to the next room, two that together would close the hall.
        var hall = LevelParser.Parse("#######\n#P....#\n#.....#\n#.....#\n###.###\n#.....#\n#######");

        Assert.Equal([(2, 2)], PropWays.CellsToClose(hall, [(2, 2)]));
        Assert.Equal([(2, 1)], PropWays.CellsToClose(hall, [(2, 1)]));
        Assert.Empty(PropWays.CellsToClose(hall, [(3, 4)]));
        Assert.Equal([(4, 1), (4, 2)], PropWays.CellsToClose(hall, [(4, 1), (4, 2), (4, 3)]));
        Assert.Empty(PropWays.CellsToClose(hall, [(0, 0)]));   // a wall already

        // Three ways meet in a cell, two of them also behind it: closing it would cut off the third. The one beside it is no
        // such place.
        var junction = LevelParser.Parse("#####\n#P..#\n#...#\n##.##\n##.##\n#####");
        Assert.Empty(PropWays.CellsToClose(junction, [(2, 3)]));
        Assert.Empty(PropWays.CellsToClose(junction, [(2, 2)]));
        Assert.Equal([(1, 2)], PropWays.CellsToClose(junction, [(1, 2)]));

        // Over a platform there is a way round only if one can step onto it - and down again.
        static Level WithPlatform(float height) => LevelParser.Parse("P..\n...")
            .WithCells(Enumerable.Range(0, 3).Select(x => (x, 1, new Cell(false, height, height + 4f))));
        Assert.Equal([(1, 0)], PropWays.CellsToClose(WithPlatform(BodySizes.Player.StepHeight), [(1, 0)]));
        Assert.Empty(PropWays.CellsToClose(WithPlatform(BodySizes.Player.StepHeight + 0.1f), [(1, 0)]));

        // A ring of floor around a pit is a way round, the pit itself is none: nobody gets out of it.
        var pit = LevelParser.Parse("P..\n...\n___");
        Assert.Empty(PropWays.CellsToClose(LevelParser.Parse("P..\n___"), [(1, 0)]));
        Assert.Equal([(1, 0)], PropWays.CellsToClose(pit, [(1, 0)]));
    }

    [Fact]
    public void Down_a_step_there_is_a_way_without_a_way_back()
    {
        // The foot of a platform one cannot climb: whoever comes down there has no other way.
        var foot = LevelParser.Parse("###\n#3#\n#.#\n#P#\n###");
        Assert.Empty(PropWays.CellsToClose(foot, [(1, 2)]));

        // Beside the foot one can jump down too.
        Assert.Equal([(1, 2)], PropWays.CellsToClose(LevelParser.Parse("####\n#33#\n#..#\n#P.#\n####"), [(1, 2)]));

        // From 1 (0.25 m) to 2 (0.5 m) one steps diagonally only, past two cells in a pit: no way leads through these cells,
        // but a wall in one of them would shut the diagonal.
        var diagonal = LevelParser.Parse("1_\n_2\nP2");
        Assert.NotNull(Pathfinder.FindPath(diagonal, (0, 0), (1, 1)));
        Assert.Empty(PropWays.CellsToClose(diagonal, [(1, 0)]));
    }

    [Fact]
    public void Where_no_way_led_over_a_cell_it_can_be_closed()
    {
        // A block too high to climb between two floors: from one side to the other nobody could go before either.
        var block = LevelParser.Parse("P3.");
        Assert.Null(Pathfinder.FindPath(block, (0, 0), (2, 0)));

        Assert.Equal([(1, 0)], PropWays.CellsToClose(block, [(1, 0)]));
    }

    [Fact]
    public void The_way_round_may_lead_diagonally_between_pits()
    {
        // Below the middle cell the way goes 1 - 2 - 2 over corners only, with a pit on each side of every step.
        var level = LevelParser.Parse("P##\n112\n1_2\n_2_");
        Assert.NotNull(Pathfinder.FindPath(level.WithCells([(1, 1, Cell.Wall)]), (0, 1), (2, 1)));

        Assert.Equal([(1, 1)], PropWays.CellsToClose(level, [(1, 1)]));
    }

    [Theory]
    [InlineData("P......\n.#####.\n.......", 6, 1, true)]     // a wall with two gaps, the other one six cells to the left ...
    [InlineData("P......\n.#####.\n.......", 0, 1, true)]     // ... to the right
    [InlineData("P.......\n.######.\n........", 7, 1, false)]  // seven are too far
    [InlineData("P.......\n.######.\n........", 0, 1, false)]
    [InlineData("P..\n.#.\n.#.\n.#.\n.#.\n.#.\n...", 1, 6, true)]          // the same upwards ...
    [InlineData("...\n.#.\n.#.\n.#.\n.#.\n.#.\nP..", 1, 0, true)]          // ... and downwards
    [InlineData("P..\n.#.\n.#.\n.#.\n.#.\n.#.\n.#.\n...", 1, 7, false)]
    [InlineData("...\n.#.\n.#.\n.#.\n.#.\n.#.\n.#.\nP..", 1, 0, false)]
    public void A_way_round_counts_up_to_six_cells_away(string map, int x, int z, bool isClosed) =>
        Assert.Equal(isClosed ? [(x, z)] : [], PropWays.CellsToClose(LevelParser.Parse(map), [(x, z)]));

    [Theory]
    [InlineData(3.6f, 1, 2)]   // of the table's 1.5 m, 1.15 m lie in the left cell
    [InlineData(4.4f, 2, 1)]   // ... in the right cell
    public void Of_the_two_cells_of_a_prop_across_a_corridor_the_one_with_more_room_stays_open(float x, int closed, int open)
    {
        var level = LevelParser.Parse("####\n#P.#\n#..#\n#..#\n####").WithProps([new Prop(PropLibrary.Table, x, 5f)]);

        Assert.Equal([(closed, 2), (open, 2)], PropWays.CellsWithProps(level));
        Assert.Equal([(closed, 2)], PropWays.CellsToClose(level, PropWays.CellsWithProps(level)));
    }

    [Fact]
    public void The_cell_of_two_small_props_has_less_room_than_that_of_a_larger_one()
    {
        // Two chairs cover 0.51 m² of the left cell, the large crate 0.49 m² of the right one.
        var level = LevelParser.Parse("####\n#P.#\n#..#\n#..#\n####").WithProps(
            [new Prop(PropLibrary.LargeCrate, 5f, 5f), new Prop(PropLibrary.Chair, 2.5f, 5f), new Prop(PropLibrary.Chair, 3.5f, 5f)]);

        Assert.Equal([(1, 2), (2, 2)], PropWays.CellsWithProps(level));
        Assert.Equal([(1, 2)], PropWays.CellsToClose(level, PropWays.CellsWithProps(level)));
    }

    [Theory]
    [InlineData(".")]
    [InlineData(".123_")]
    public void Closing_cells_in_random_halls_leaves_every_way_between_the_others(string floors)
    {
        for (var seed = 0; seed < 150; seed++)
        {
            // Walls and props at random, and one of the floors in every cell. No prop at the player's start: it stays open.
            var random = new Random(seed);
            var size = 5 + random.Next(5);
            var rows = Enumerable.Range(0, size)
                .Select(_ => string.Concat(Enumerable.Range(0, size).Select(_ => random.Next(4) == 0 ? '#' : floors[random.Next(floors.Length)])))
                .ToArray();
            rows[0] = "P" + rows[0][1..];
            var map = string.Join('\n', rows);
            var level = LevelParser.Parse(map);
            var cells = Enumerable.Range(0, size * size).Select(i => (X: i % size, Z: i / size)).Where(cell => !level[cell.X, cell.Z].IsSolid).ToList();

            var closed = PropWays.CellsToClose(level, cells.Skip(1).Where(_ => random.Next(4) == 0).ToList());

            var after = level.WithCells(closed.Select(cell => (cell.X, cell.Z, Cell.Wall)));
            var others = cells.Except(closed).ToList();
            foreach (var from in others)
            {
                var to = others[random.Next(others.Count)];
                Assert.True(
                    Pathfinder.FindPath(level, from, to) is null || Pathfinder.FindPath(after, from, to) is not null,
                    $"seed {seed}: no way from {from} to {to} with {string.Join(' ', closed)} closed in\n{map}");
            }
        }
    }

    [Fact]
    public void A_detour_leads_past_the_nearer_corner_and_to_the_goal_itself_where_nothing_stands()
    {
        var level = LevelParser.Parse("P....\n.....\n.....\n.....\n.....").WithProps([new Prop(PropLibrary.Table, 5f, 5f)]);
        const float Body = BodySizes.Ghoul.Radius;
        Vector3 Around(Vector3 from, Vector3 to) =>
            BoxDetour.Around(level, from, to, Body, BodySizes.Ghoul.Height, BodySizes.Player.StepHeight);
        var goal = new Vector3(5.2f, 0f, 9f);
        var corner = PropLibrary.Table.Body.HalfSize + new Vector2(Body + BoxDetour.Margin);

        var heading = Around(new Vector3(5.2f, 0f, 1f), goal);

        Assert.True(Vector3.Distance(new Vector3(5f + corner.X, 0f, 5f - corner.Y), heading) < 0.0001f, $"{heading}");
        Assert.Equal(goal, Around(new Vector3(8f, 0f, 1f), goal));                              // passes beside it
        Assert.Equal(goal, Around(new Vector3(5.2f, 0f, 6f), goal));                            // already past it
        var before = new Vector3(5f, 0f, 5f - 0.385f - BodySizes.Player.Radius);
        Assert.Equal(before, Around(new Vector3(5f, 0f, 1f), before));                          // leaning against its near side
        Assert.Equal(new Vector3(5f, 0.78f, 5f), Around(new Vector3(5f, 0f, 1f), new Vector3(5f, 0.78f, 5f))); // standing on it
        Assert.Equal(goal with { Y = 2f }, BoxDetour.Around(level, new Vector3(5.2f, 2f, 1f), goal with { Y = 2f }, Body, 0.4f, float.PositiveInfinity)); // flying over it
        Assert.Throws<ArgumentNullException>(() => BoxDetour.Around(null!, goal, goal, Body, 1f, 0.4f));
    }

    [Fact]
    public void Two_props_without_room_between_them_are_passed_on_the_outside()
    {
        // 0.6 m apart: too narrow for a ghoul. The straight way leads right through the gap.
        var level = LevelParser.Parse("P....\n.....\n.....\n.....\n.....")
            .WithProps([new Prop(PropLibrary.LargeCrate, 4.35f, 5f), new Prop(PropLibrary.LargeCrate, 5.65f, 5f)]);
        var goal = new Vector3(5f, 0f, 9f);

        var heading = BoxDetour.Around(level, new Vector3(5f, 0f, 1f), goal, BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, 0.4f);

        Assert.True(MathF.Abs(heading.X - 5f) > 1f, $"it heads for the gap: {heading}");
    }

    [Fact]
    public void Out_of_the_nook_of_two_props_it_goes_round_the_one_in_its_way()
    {
        // Together they would count as one rectangle, for there is no room between them - but the ghoul stands in it.
        var level = LevelParser.Parse("P....\n.....\n.....\n.....\n.....")
            .WithProps([new Prop(PropLibrary.Table, 5f, 5f), new Prop(PropLibrary.LargeCrate, 6.2f, 5.9f)]);

        var heading = BoxDetour.Around(level, new Vector3(4.9f, 0f, 5.9f), new Vector3(5f, 0f, 1f), BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, 0.4f);

        var corner = new Vector2(5f, 5f) + (new Vector2(-1f, 1f) * (PropLibrary.Table.Body.HalfSize + new Vector2(BodySizes.Ghoul.Radius + BoxDetour.Margin)));
        Assert.True(Vector3.Distance(new Vector3(corner.X, 0f, corner.Y), heading) < 0.0001f, $"{heading}");
    }

    private static PropKind AsHighAsAMan(PropKind kind) => kind with { Body = kind.Body with { Height = 2.4f } };

    private static void AssertGhoulArrives(Level level, string where)
    {
        var world = new GameWorld(level, balance: Tough);
        Assert.True(Arrives(world, () => world.Ghouls[0].Position, BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, 0f),
            $"{where}: stuck at {world.Ghouls[0].Position}, the player at {world.Player.Position}");
    }

    // True if a blow of the enemy lands - or comes as near as asked - within eight seconds, never standing in a solid.
    private static bool Arrives(GameWorld world, Func<Vector3> position, float radius, float height, float near)
    {
        foreach (var enemy in world.Enemies.ToList())
        {
            enemy.TakeDamage(1, []);   // a hit wakes it, though the prop may hide the player
        }

        for (var tick = 0; tick < 8 * Second; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.False(CharacterCollision.Overlaps(world.Level, position(), radius, height), $"Tick {tick}: at {position()} it is inside a prop.");
            if (world.Events.Any(e => e is GhoulStruck { Hit: true }) || FlatDistance(position(), world.Player.Position) <= near)
            {
                return true;
            }
        }

        return false;
    }
}
