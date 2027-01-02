using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>Issue #1011: every room template names its layout and its concept, and no concept follows itself in a level.</summary>
public class RoomConceptTests
{
    private const string Rows = "##+##\n#...#\n#...#\n#...#\n##+##";

    private static readonly IReadOnlyList<RoomTemplate> Rooms = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly IReadOnlyList<RoomTemplate> RoomsWithoutConcepts = [.. Rooms.Select(room => room.WithConcept(RoomLayout.None, null, null))];

    private static readonly Dictionary<string, string?> ConceptOf = Rooms.ToDictionary(room => room.Name, room => room.Concept);

    private static readonly LayoutBalance Layout = Balance.Default.Layout;

    private static readonly Lazy<IReadOnlyList<GeneratedLevel>> ManyLevels =
        new(() => [.. Enumerable.Range(0, 200).Select(seed => LevelGenerator.Generate(Rooms, seed, Layout))]);

    [Fact]
    public void A_template_names_its_layout_its_concept_and_the_idea()
    {
        var room = Parse("layout: nodes\nconcept: two-chambers\nidea: Two chambers, joined twice: go round.\nceiling: 4.5\n");

        Assert.Equal(RoomLayout.Nodes, room.Layout);
        Assert.Equal("two-chambers", room.Concept);
        Assert.Equal("Two chambers, joined twice: go round.", room.Idea);
        Assert.Equal(4.5f, room.CeilingHeight);
        Assert.Equal(5, room.Depth);
    }

    [Theory]
    [InlineData("")]
    [InlineData("layout: none\nconcept: none\n")]
    public void Without_a_concept_a_room_has_none(string settings)
    {
        var room = Parse(settings);

        Assert.Equal(RoomLayout.None, room.Layout);
        Assert.Null(room.Concept);
        Assert.Null(room.Idea);
    }

    [Fact]
    public void Turned_mirrored_and_with_fittings_the_concept_stays()
    {
        var hall = Rooms.Single(room => room.Name == "boss/great-hall.txt");

        Assert.NotNull(hall.Fittings);
        Assert.NotNull(hall.WithConcept(RoomLayout.Field, "other", "Another one.").Fittings);
        Assert.All([hall, hall.Rotated(1), hall.Mirrored(), hall.Rotated(3).Mirrored()], room =>
        {
            Assert.Equal(RoomLayout.Symmetric, room.Layout);
            Assert.Equal("breaking-cover", room.Concept);
            Assert.Equal(hall.Idea, room.Idea);
            Assert.NotNull(room.Idea);
        });
    }

    [Theory]
    [InlineData("layout: round\n", RoomKind.Combat, 1, "'round' is no layout. Allowed: 'none', 'symmetric', 'concentric', 'nodes', 'field'.")]
    [InlineData("layout: Nodes\n", RoomKind.Combat, 1, "'Nodes' is no layout.")]
    [InlineData("layout: 3\n", RoomKind.Combat, 1, "'3' is no layout.")]
    [InlineData("layout: nodes\nconcept:\n", RoomKind.Combat, 2, "'' is no name of a concept")]
    [InlineData("layout: nodes\nconcept: Two chambers\n", RoomKind.Combat, 2, "'Two chambers' is no name of a concept")]
    [InlineData("layout: nodes\nconcept: two-chambers\nidea:\n", RoomKind.Combat, 3, "The idea is empty")]
    [InlineData("layout: field\n", RoomKind.Treasure, 1, "A treasure room has no fight: its layout is 'none'.")]
    [InlineData("layout: none\nconcept: breach\n", RoomKind.Secret, 2, "A secret room has no fight: its concept is 'none'.")]
    [InlineData("layout: nodes\nidea: Alone.\n", RoomKind.Combat, 0, "'layout' and 'concept' belong together")]
    [InlineData("concept: breach\nidea: Alone.\n", RoomKind.Combat, 0, "'layout' and 'concept' belong together")]
    [InlineData("layout: nodes\nconcept: breach\n", RoomKind.Combat, 0, "A room has a layout, a concept and an idea")]
    [InlineData("layout: none\nconcept: breach\nidea: No layout.\n", RoomKind.Combat, 0, "A room has a layout, a concept and an idea")]
    [InlineData("layout: nodes\nconcept: none\n", RoomKind.Combat, 0, "A room has a layout, a concept and an idea")]
    [InlineData("layout: none\nconcept: none\nidea: Of nothing.\n", RoomKind.Combat, 0, "A room has a layout, a concept and an idea")]
    [InlineData("idea: Of nothing.\n", RoomKind.Combat, 0, "A room has a layout, a concept and an idea")]
    public void A_wrong_or_half_concept_is_refused(string settings, RoomKind kind, int line, string problem)
    {
        var rows = kind.HasSingleEntrance() ? "##+##\n#...#\n#.C.#\n#####" : Rows;
        var error = Assert.Throws<LevelFormatException>(() => RoomTemplateParser.Parse(settings + rows, kind, "room"));

        Assert.Equal(line, error.LineNumber);
        Assert.Contains(problem, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_room_of_the_game_names_its_layout_and_its_concept()
    {
        Assert.All(Rooms, room =>
        {
            var lines = File.ReadAllLines(RepositoryFiles.Find($"assets/rooms/{room.Name}"));
            Assert.Contains(lines, line => line.StartsWith("layout: ", StringComparison.Ordinal));
            Assert.Contains(lines, line => line.StartsWith("concept: ", StringComparison.Ordinal));

            var hasFight = room.Kind is RoomKind.Combat or RoomKind.Boss;
            Assert.Equal(hasFight, room.Concept is not null);
            Assert.Equal(hasFight, room.Layout != RoomLayout.None);
        });
    }

    [Fact]
    public void In_a_level_no_concept_follows_itself()
    {
        Assert.All(ManyLevels.Value, level => Assert.Empty(Repeats(level)));

        // The test only says something if the same rooms repeat themselves without the rule.
        var without = Enumerable.Range(0, 50).Count(seed => Repeats(LevelGenerator.Generate(RoomsWithoutConcepts, seed, Layout)).Count > 0);
        Assert.True(without > 40, $"Only {without} of 50 levels repeat a concept without the rule.");
    }

    [Fact]
    public void Drawing_again_prefers_no_room()
    {
        // About one draw in four is repeated. Always taking the first room that keeps the rule then would give one room a third.
        var names = ManyLevels.Value.SelectMany(level => level.Rooms).Where(room => room.Kind == RoomKind.Combat).Select(room => room.TemplateName).ToList();
        var combatRooms = Rooms.Where(room => room.Kind == RoomKind.Combat).ToList();

        Assert.All(combatRooms, room => Assert.InRange(
            names.Count(name => name == room.Name) / (float)names.Count, 0.8f / combatRooms.Count, 1.2f / combatRooms.Count));
    }

    // Each way to join a room: through a shared wall, through a corridor, and with every kind of loop.
    [Theory]
    [InlineData(0f, 0)]
    [InlineData(1f, 0)]
    [InlineData(0f, 8)]
    [InlineData(1f, 8)]
    [InlineData(0.6f, 8)]
    public void However_rooms_are_joined_no_concept_follows_itself(float corridorChance, int maxLoops)
    {
        var layout = Layout with { CorridorChance = corridorChance, MaxLoops = maxLoops };
        var levels = Enumerable.Range(0, 60).Select(seed => LevelGenerator.Generate(Rooms, seed, layout)).ToList();

        Assert.All(levels, level => Assert.Empty(Repeats(level)));
        Assert.Equal(maxLoops > 0, levels.Sum(level => level.Doors.Count - level.Rooms.Count + 1) > 0);
    }

    [Fact]
    public void A_level_that_repeated_nothing_stays_as_it_was()
    {
        // Small levels: of the real ones only a few repeat nothing by chance. Without treasure and secret rooms hardly any
        // try gets stuck, without loops none is thrown away for too few of them (issue #1013). After such a try the level
        // may differ all the same: that try may have repeated a concept, and nothing in the finished level shows it.
        var layout = Layout with { CombatRoomsMin = 3, CombatRoomsMax = 4, TreasureRooms = 0, SecretRooms = 0, MaxLoops = 0 };
        var (kept, changed) = (0, 0);
        var differ = new List<int>();
        for (var seed = 0; seed < 200; seed++)
        {
            var before = LevelGenerator.Generate(RoomsWithoutConcepts, seed, layout);
            var after = LevelGenerator.Generate(Rooms, seed, layout);
            if (Repeats(before).Count == 0)
            {
                if (Describe(before) == Describe(after))
                {
                    kept++;
                }
                else
                {
                    differ.Add(seed);
                }
            }
            else
            {
                changed++;
            }
        }

        Assert.True(differ.Count <= 2, $"These seeds repeat no concept, but their levels changed: {string.Join(", ", differ)}.");
        Assert.True(kept > 30 && changed > 30, $"{kept} levels without and {changed} with a repeated concept.");
    }

    [Fact]
    public void Rooms_of_one_concept_only_make_no_level_with_two_of_them()
    {
        var alike = Rooms.Select(room => room.Kind == RoomKind.Combat ? room.WithConcept(RoomLayout.Field, "same", "The same.") : room).ToList();
        var one = Layout with { CombatRoomsMin = 1, CombatRoomsMax = 1, TreasureRooms = 0, SecretRooms = 0 };

        Assert.Single(LevelGenerator.Generate(alike, 1, one).Rooms, room => room.Kind == RoomKind.Combat);
        Assert.Throws<InvalidOperationException>(
            () => LevelGenerator.Generate(alike, 1, one with { CombatRoomsMin = 2, CombatRoomsMax = 2 }));
    }

    private static RoomTemplate Parse(string settings) => RoomTemplateParser.Parse(settings + Rows, RoomKind.Combat, "room");

    // Every two combat rooms joined directly or through a corridor that have the same concept.
    private static List<string> Repeats(GeneratedLevel level)
    {
        List<int> Beyond(int room) => [.. level.Doors.Where(door => door.Joins(room)).Select(door => door.Beyond(room))];
        return
        [
            .. from room in level.Rooms
               where room.Kind == RoomKind.Combat
               from next in Beyond(room.Index).SelectMany(next => level.Rooms[next].Kind == RoomKind.Corridor ? Beyond(next) : [next])
               let other = level.Rooms[next]
               where next > room.Index && other.Kind == RoomKind.Combat && ConceptOf[room.TemplateName] == ConceptOf[other.TemplateName]
               select $"seed {level.Seed}: {room.TemplateName} ({room.Index}) and {other.TemplateName} ({next})",
        ];
    }

    private static string Describe(GeneratedLevel level) => string.Join(
        '|',
        level.Rooms.Select(room => $"{room.TemplateName} {room.X} {room.Z} {string.Join(',', room.FloorCells)}")
            .Concat(level.Doors.Select(door => $"{door.Kind} {door.RoomA}-{door.RoomB} {string.Join(',', door.Cells)}")));
}
