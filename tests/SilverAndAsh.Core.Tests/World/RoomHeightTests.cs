using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Tests.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>A room template may name its own ceiling height (issue #1405).</summary>
public class RoomHeightTests
{
    private const float Tolerance = 0.001f;
    private const int Seeds = 12;

    // A small room with door slots north and south; {0} is the settings above the rows.
    private const string Small = "{0}##+##\n#G..#\n#.B.#\n#..G#\n##+##";

    private static readonly IReadOnlyList<RoomTemplate> Shipped = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    public static TheoryData<float> EveryHeight => [3.5f, 4f, 4.5f, 6f, 8f];

    public static TheoryData<string, float> EveryTestRoom => new()
    {
        { "combat/height-35.txt", 3.5f },
        { "combat/height-45.txt", 4.5f },
        { "combat/height-60.txt", 6f },
        { "combat/height-80.txt", 8f },
        { "boss/height-60.txt", 6f },
        { "boss/height-80.txt", 8f },
    };

    [Theory]
    [MemberData(nameof(EveryTestRoom))]
    public void Every_test_room_has_the_height_its_file_names_on_every_floor_cell(string file, float height)
    {
        var room = TestRoom(file);

        Assert.Equal(height, room.CeilingHeight);
        var floor = CellsOf(room).Where(cell => !cell.IsSolid).ToList();
        Assert.NotEmpty(floor);
        Assert.All(floor, cell => Assert.Equal(height, cell.CeilingHeight));
    }

    [Fact]
    public void Turned_and_mirrored_the_room_keeps_its_height()
    {
        var room = TestRoom("combat/height-45.txt");

        foreach (var turned in Enumerable.Range(0, 4).Select(room.Rotated).Append(room.Mirrored()))
        {
            Assert.Equal(4.5f, turned.CeilingHeight);
            Assert.All(CellsOf(turned).Where(cell => !cell.IsSolid), cell => Assert.Equal(4.5f, cell.CeilingHeight));
        }
    }

    [Fact]
    public void Without_a_line_of_its_own_every_room_of_the_game_keeps_the_height_of_its_kind()
    {
        // Issue #1405 gives no shipped room a height of its own: they stand as before. Only the room dug into the earth has
        // one (issue #1416, rule "Raumhöhe"): its timber is built for a ceiling of 4 m.
        const string Dug = "secret/nook.txt";
        Assert.Equal(4f, Shipped.Single(room => room.Name == Dug).CeilingHeight);
        Assert.All(Shipped.Where(room => room.Name != Dug), room => Assert.Equal(RoomTemplate.CeilingFor(room.Kind), room.CeilingHeight));
        var files = Directory.GetFiles(RepositoryFiles.Find("assets/rooms"), "*.txt", SearchOption.AllDirectories);
        var dug = Assert.Single(files, file => file.Replace('\\', '/').EndsWith(Dug, StringComparison.Ordinal));
        Assert.StartsWith("ceiling: 4\n", File.ReadAllText(dug).ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.All(files.Where(file => file != dug), file => Assert.DoesNotContain("ceiling", File.ReadAllText(file), StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("ceiling: 4.5\n")]
    [InlineData("ceiling:4.5\r\n\r\n")]
    [InlineData("\n  ceiling :  4.5  \n\n")]
    public void Spaces_and_blank_lines_around_the_line_do_not_matter(string settings)
    {
        var room = Parse(settings, RoomKind.Combat);

        Assert.Equal(4.5f, room.CeilingHeight);
        Assert.Equal(5, room.Depth);
        Assert.Equal(5, room.Width);
    }

    [Theory]
    [InlineData("ceiling: high\n", RoomKind.Combat, 1, "'high' is no ceiling height")]
    [InlineData("ceiling: 4,5\n", RoomKind.Combat, 1, "'4,5' is no ceiling height")]
    [InlineData("ceiling:\n", RoomKind.Combat, 1, "'' is no ceiling height")]
    [InlineData("ceiling: NaN\n", RoomKind.Combat, 1, "'NaN' is no ceiling height")]
    [InlineData("ceiling: 3\n", RoomKind.Combat, 1, "A ceiling of 3 m is not allowed in a combat room: between 3.5 m and 8 m.")]
    [InlineData("ceiling: 8.5\n", RoomKind.Combat, 1, "A ceiling of 8.5 m is not allowed in a combat room: between 3.5 m and 8 m.")]
    [InlineData("ceiling: -6\n", RoomKind.Corridor, 1, "A ceiling of -6 m is not allowed in a corridor room")]
    [InlineData("ceiling: 4.5\n\nceiling: 6\n", RoomKind.Combat, 3, "Second 'ceiling' line")]
    [InlineData("height: 4.5\n", RoomKind.Combat, 1, "Unknown setting 'height'. Allowed: 'ceiling', 'concept', 'entrance', 'idea', 'layout'.")]
    public void A_wrong_line_is_refused_with_its_line_and_what_is_wrong(string settings, RoomKind kind, int line, string problem)
    {
        var error = Assert.Throws<LevelFormatException>(() => Parse(settings, kind));

        Assert.Equal(line, error.LineNumber);
        Assert.StartsWith($"room, line {line}: ", error.Message, StringComparison.Ordinal);
        Assert.Contains(problem, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_boss_room_may_not_be_lower_than_Gorm_needs()
    {
        var error = Assert.Throws<LevelFormatException>(
            () => RoomTemplateParser.Parse("ceiling: 4.5\n##+##\n#...#\n#####", RoomKind.Boss, "boss"));

        Assert.Contains("A ceiling of 4.5 m is not allowed in a boss room: between 6 m and 8 m.", error.Message, StringComparison.Ordinal);
        Assert.Equal(6f, RoomTemplateParser.Parse("ceiling: 6\n##+##\n#...#\n#####", RoomKind.Boss, "boss").CeilingHeight);
    }

    [Fact]
    public void A_line_below_the_first_row_is_refused()
    {
        var error = Assert.Throws<LevelFormatException>(
            () => RoomTemplateParser.Parse("##+##\nceiling: 4.5\n#...#\n##+##", RoomKind.Combat, "room"));

        Assert.Equal(2, error.LineNumber);
        Assert.Contains("must stand above the first row", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_error_in_a_row_names_its_line_in_the_file_below_the_settings()
    {
        var error = Assert.Throws<LevelFormatException>(
            () => RoomTemplateParser.Parse("ceiling: 4.5\n\n##+##\n#.X.#\n##+##", RoomKind.Combat, "room"));

        Assert.Equal(4, error.LineNumber);
        Assert.Contains("Unknown symbol 'X'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_file_with_settings_only_is_empty()
    {
        var error = Assert.Throws<LevelFormatException>(() => RoomTemplateParser.Parse("ceiling: 4.5\n", RoomKind.Combat, "room"));

        Assert.Contains("The room is empty.", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(EveryHeight))]
    public void A_level_of_rooms_of_one_height_is_laid_out_as_before_and_has_that_height(float height)
    {
        var templates = WithHeights(_ => height);

        for (var seed = 1; seed <= Seeds; seed++)
        {
            var before = LevelGenerator.Generate(Shipped, seed, Balance.Default.Layout);
            var generated = LevelGenerator.Generate(templates, seed, Balance.Default.Layout);

            // The height changes nothing about where rooms and doors lie.
            Assert.Equal(before.Rooms.Select(room => (room.TemplateName, room.X, room.Z)), generated.Rooms.Select(room => (room.TemplateName, room.X, room.Z)));
            Assert.Equal(before.Doors.Select(door => (door.X, door.Z, door.Kind)), generated.Doors.Select(door => (door.X, door.Z, door.Kind)));
            foreach (var room in generated.Rooms.Where(room => room.Kind != RoomKind.Antechamber))
            {
                var expected = room.Kind == RoomKind.Boss ? MathF.Max(height, RoomTemplate.RoomCeilingHeight) : height;
                Assert.All(room.FloorCells, cell => Assert.Equal(expected, generated.Level[cell.X, cell.Z].CeilingHeight));
            }

            // The doorways keep their own height: 3.5 m, the boss portal 6 m.
            Assert.All(generated.Doors.SelectMany(door => door.Cells.Select(cell => (door.Kind, cell))), door =>
                Assert.Equal(DoorFrameLook.Height(door.Kind), generated.Level[door.cell.X, door.cell.Z].CeilingHeight));

            // Every way of a player or an enemy stays.
            var boss = Assert.Single(generated.Rooms, room => room.Kind == RoomKind.Boss);
            var goal = boss.FloorCells[0];
            var start = (generated.Level.PlayerStartX, generated.Level.PlayerStartZ);
            Assert.Equal(Pathfinder.FindPath(before.Level, start, goal), Pathfinder.FindPath(generated.Level, start, goal));
            AssertClosed(generated.Level);
        }
    }

    [Fact]
    public void Between_rooms_of_different_heights_the_wall_is_closed_from_both_sides()
    {
        // Each template gets one of the heights in turn, so doors join every pair of them.
        float[] heights = [3.5f, 4.5f, 6f, 8f];
        var templates = WithHeights(index => heights[index % heights.Length]);
        var joined = new HashSet<(float, float)>();

        for (var seed = 1; seed <= Seeds; seed++)
        {
            var generated = LevelGenerator.Generate(templates, seed, Balance.Default.Layout);
            AssertClosed(generated.Level);
            foreach (var door in generated.Doors)
            {
                float Height(int room) => generated.Level[generated.Rooms[room].FloorCells[0].X, generated.Rooms[room].FloorCells[0].Z].CeilingHeight;
                joined.Add((Height(door.RoomA), Height(door.RoomB)));
                joined.Add((Height(door.RoomB), Height(door.RoomA)));
            }
        }

        Assert.Contains((3.5f, 8f), joined);
        Assert.Contains((4.5f, 6f), joined);
    }

    [Theory]
    [MemberData(nameof(EveryHeight))]
    public void The_door_model_and_the_portcullis_stay_below_the_doorway_at_every_height(float height)
    {
        var world = new LevelZero(WithHeights(_ => height)).NewRun(1, Balance.Default);

        Assert.Contains(world.Doors, door => door.HasGrate);
        Assert.All(world.Doors, door =>
        {
            Assert.Equal(DoorFrameLook.Height(door.Kind), door.BoxMax.Y, Tolerance);
            Assert.True(GrateTravel.OpenHeight <= door.BoxMax.Y, "The portcullis hangs above its doorway.");
        });
    }

    [Theory]
    [MemberData(nameof(EveryHeight))]
    public void The_wall_pieces_fit_under_the_ceiling_at_every_height(float height)
    {
        // Issue #1543 came after #1405: the pieces in the walls of level 0 are picked by the clear height of their wall.
        var zero = new LevelZero(WithHeights(_ => height));
        var pieces = 0;

        for (var seed = 1; seed <= Seeds; seed++)
        {
            var generated = zero.Build(seed, Balance.Default);
            foreach (var tile in WallTilePlacement.Place(generated))
            {
                var cell = generated.Level[tile.X, tile.Z];
                Assert.True(
                    tile.Shape.Top <= cell.CeilingHeight - cell.FloorHeight,
                    string.Create(CultureInfo.InvariantCulture, $"{tile} reaches through a ceiling of {cell.CeilingHeight} m."));
                pieces++;
            }
        }

        Assert.True(pieces > 0, "No wall piece was placed at all.");
    }

    [Theory]
    [InlineData("combat/height-35.txt")]
    [InlineData("combat/height-45.txt")]
    [InlineData("combat/height-60.txt")]
    [InlineData("combat/height-80.txt")]
    public void The_bats_fly_below_the_ceiling(string file)
    {
        var room = TestRoom(file);
        var balance = Balance.Default with { Player = Balance.Default.Player with { MaxHealth = 100_000 } };
        var preview = new RoomPreview(room, withEnemies: false).Build(1, balance);
        var world = new GameWorld(preview.Level.WithEnemies([], preview.Rooms[0].BatSlots), 1, balance);
        var highest = room.CeilingHeight - BodySizes.Bat.CeilingGap - BodySizes.Bat.Height;
        Assert.NotEmpty(world.Bats);
        var top = 0f;

        for (var tick = 0; tick < 20 * SimulationClock.TicksPerSecond; tick++)
        {
            world.Tick(PlayerInput.None);
            foreach (var bat in world.Bats.Where(bat => !bat.Emergence.IsHidden))
            {
                Assert.True(bat.Position.Y <= highest + Tolerance, $"A bat flies at {bat.Position.Y} m in a room of {room.CeilingHeight} m.");
                top = MathF.Max(top, bat.Position.Y);
            }
        }

        // They really fly: not lying on the floor for the whole run.
        Assert.True(top > 1.5f, $"The highest bat was at {top} m only.");
    }

    [Theory]
    [InlineData(6f)]
    [InlineData(8f)]
    public void The_staircase_goes_through_the_ceiling_of_the_boss_room_and_ends_in_the_shaft_above(float height)
    {
        var balance = Balance.Default;
        var templates = WithHeights(_ => height);
        var world = new LevelZero(templates).NewRun(1, balance);
        var boss = Assert.Single(world.Rooms, room => room.Kind == RoomKind.Boss);
        var (x, z) = boss.Cells.First();
        world.Player.PlaceAt(world.Level.CellCenter(x, z));
        world.Gorm!.TakeDamage(world.Gorm.Health, new List<GameEvent>());

        world.Tick(PlayerInput.None);
        var stairs = Assert.IsType<Stairs>(world.Stairs);
        Assert.Equal(height, stairs.ClearHeight, Tolerance);
        Assert.Equal(height, stairs.BoxMax.Y - stairs.Position.Y, Tolerance);

        // The rule of 2026-12-30 (issue #1813): the model is built for a ceiling at Stairs.Height and drawn stretched. Standing, its
        // top is through the ceiling and in the shaft, not beyond the end of it; before it rises nothing sticks out of the floor.
        // The shaft is built for the same ceiling (assets/rooms/boss/great-hall.fittings), so a higher room measures it in proportion.
        var stretch = height / Stairs.Height;
        var full = StairsLook.ModelHeight * stretch;
        Assert.Equal(full, TopAt(1f), Tolerance);
        Assert.InRange(TopAt(1f), height + 1f, ShaftEnd() * stretch);
        Assert.Equal(0f, TopAt(0f), Tolerance);
        Assert.Equal(full * 0.75f, TopAt(0.5f), Tolerance);

        // The highest point of the model file above the floor.
        float TopAt(float riseFraction)
        {
            var figure = StairsLook.Figure(stairs.Position, stairs.ClearHeight, riseFraction);
            var file = File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{StairsLook.FileName(TextureVariant.A)}"));
            return GlbVertices.Triangles(file).Max(corner => Vector3.Transform(corner, figure).Y) - stairs.Position.Y;
        }
    }

    // The underside of the lid that closes the shaft: the lowest stone over the middle of the ring of masonry.
    private static float ShaftEnd() =>
        GlbVertices.Triangles(File.ReadAllBytes(RepositoryFiles.Find("assets/models/gewoelbe_loch_ring.glb"))).Chunk(3)
            .Where(corners => corners.Min(corner => corner.X) <= 0f && corners.Max(corner => corner.X) >= 0f
                && corners.Min(corner => corner.Z) <= 0f && corners.Max(corner => corner.Z) >= 0f)
            .Min(corners => corners.Min(corner => corner.Y));

    [Theory]
    [InlineData(6f)]
    [InlineData(8f)]
    public void The_columns_of_the_boss_room_reach_its_ceiling(float height)
    {
        var world = new LevelZero(WithHeights(_ => height)).NewRun(1, Balance.Default);

        Assert.NotEmpty(world.Level.Columns);
        foreach (var column in world.Level.Columns)
        {
            var cell = world.Level.CellAt(new Vector3(column.X, 0f, column.Z));
            var clear = cell.CeilingHeight - cell.FloorHeight;
            Assert.Equal(height, clear, Tolerance);
            var top = Vector3.Transform(new Vector3(0f, ColumnBreakLook.ModelHeight, 0f), ColumnBreakLook.Figure(Vector3.Zero, clear, 0f));
            Assert.Equal(height, top.Y, Tolerance);
        }
    }

    // Every walkable cell is closed to the top: a wall up to its ceiling against rock, and against a lower ceiling a
    // wall from that ceiling up to its own (seen from the higher side, the only side there is anything to see).
    private static void AssertClosed(Level level)
    {
        var walls = LevelGeometry.Build(level).Where(face => face.Kind == SurfaceKind.Wall)
            .ToLookup(face => (LevelGeometry.CellOf(face), face.Normal));
        (int Dx, int Dz)[] directions = [(-1, 0), (1, 0), (0, -1), (0, 1)];

        for (var x = 0; x < level.Width; x++)
        {
            for (var z = 0; z < level.Depth; z++)
            {
                var cell = level[x, z];
                if (cell.IsSolid)
                {
                    continue;
                }

                foreach (var (dx, dz) in directions)
                {
                    var next = level.IsInside(x + dx, z + dz) ? level[x + dx, z + dz] : Cell.Wall;
                    var from = next.IsSolid ? cell.FloorHeight : next.CeilingHeight;
                    if (from >= cell.CeilingHeight)
                    {
                        continue;
                    }

                    var covering = walls[((x, z), new Vector3(-dx, 0f, -dz))];
                    Assert.True(
                        covering.Any(face => Corners(face).Min(corner => corner.Y) <= from + Tolerance
                            && Corners(face).Max(corner => corner.Y) >= cell.CeilingHeight - Tolerance),
                        string.Create(CultureInfo.InvariantCulture, $"Open above cell {x}/{z} towards {dx}/{dz}: {from} to {cell.CeilingHeight} m."));
                }
            }
        }
    }

    private static Vector3[] Corners(Face face) => [face.A, face.B, face.C, face.D];

    // The small room as a room of kind, without enemies where that kind has none.
    private static RoomTemplate Parse(string settings, RoomKind kind)
    {
        var text = string.Format(CultureInfo.InvariantCulture, Small, settings);
        return RoomTemplateParser.Parse(kind == RoomKind.Corridor ? text.Replace('G', '.').Replace('B', '.') : text, kind, "room");
    }

    private static RoomTemplate TestRoom(string file) => RoomPreview.Load(RepositoryFiles.Find($"tests/rooms/{file}"));

    private static IEnumerable<Cell> CellsOf(RoomTemplate room) =>
        from x in Enumerable.Range(0, room.Width)
        from z in Enumerable.Range(0, room.Depth)
        select room.CellAt(x, z);

    // The rooms of the game, each with this height line above it instead of any it brings (the boss room never lower than it
    // may be).
    private static List<RoomTemplate> WithHeights(Func<int, float> height) =>
        Directory.GetFiles(RepositoryFiles.Find("assets/rooms"), "*.txt", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select((file, index) =>
            {
                var kind = Enum.Parse<RoomKind>(Path.GetFileName(Path.GetDirectoryName(file))!, ignoreCase: true);
                var metres = MathF.Max(height(index), RoomTemplate.MinCeilingFor(kind));
                var text = string.Create(CultureInfo.InvariantCulture, $"ceiling: {metres}\n{WithoutHeight(File.ReadAllText(file))}");
                return RoomTemplateParser.Parse(text, kind, $"{Path.GetFileName(Path.GetDirectoryName(file))}/{Path.GetFileName(file)}");
            })
            .ToList();

    private static string WithoutHeight(string room) =>
        string.Join('\n', room.Split('\n').Where(line => !line.StartsWith("ceiling:", StringComparison.Ordinal)));
}
