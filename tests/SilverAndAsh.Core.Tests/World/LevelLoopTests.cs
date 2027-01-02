using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>Issue #1013: every level has a second way round - a loop of rooms and corridors.</summary>
public class LevelLoopTests
{
    private static readonly IReadOnlyList<RoomTemplate> Rooms = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly LayoutBalance Layout = Balance.Default.Layout;

    private static readonly Lazy<IReadOnlyList<GeneratedLevel>> ManyLevels = new(() => Levels(200, Layout));

    [Fact]
    public void Every_level_has_a_loop_and_most_have_all_the_layout_allows()
    {
        Assert.Equal(2, Layout.MaxLoops);
        Assert.All(ManyLevels.Value, level => Assert.InRange(Loops(level), 1, Layout.MaxLoops));

        // As many as before the rule on concepts (issue #1011) took some away: 1.69 on average.
        var average = ManyLevels.Value.Average(Loops);
        Assert.True(average >= 1.69, $"{average} loops per level.");

        // But only the first try insists on all of them: a level with one is as good, and trying on would cost time.
        Assert.Contains(ManyLevels.Value, level => Loops(level) == 1);
    }

    [Fact]
    public void Most_combat_rooms_have_two_ways_in()
    {
        // Before issues #1011 and #1013 they were 87.5 %.
        var share = ManyLevels.Value.Average(level => level.Rooms.Where(room => room.Kind == RoomKind.Combat)
            .Average(room => level.Doors.Count(door => door.Joins(room.Index)) >= 2 ? 100.0 : 0.0));

        Assert.True(share >= 87.5, $"{share} % of the combat rooms have two or more ways in.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void The_layout_says_how_many_loops_there_may_be(int maxLoops)
    {
        Assert.All(Levels(40, Layout with { MaxLoops = maxLoops }), level => Assert.Equal(maxLoops, Loops(level)));
    }

    [Fact]
    public void Rooms_that_allow_no_loop_still_make_a_level()
    {
        // One combat room has nothing to close a loop with.
        var layout = Layout with { CombatRoomsMin = 1, CombatRoomsMax = 1, TreasureRooms = 0, SecretRooms = 0 };

        Assert.All(Levels(10, layout), level => Assert.Equal(0, Loops(level)));
    }

    [Fact]
    public void Once_all_rooms_stand_a_corridor_closes_a_loop_between_two_that_were_not_joined()
    {
        // With many loops allowed every way to close one is used.
        var levels = Levels(60, Layout with { MaxLoops = 8 });

        // A corridor that leads to a new room has it right after or right before itself; this one joins two older rooms.
        Assert.Contains(levels, level => level.Rooms.Any(room => room.Kind == RoomKind.Corridor && Beyond(level, room.Index).All(next => next < room.Index - 1)));

        Assert.All(levels, level =>
        {
            var joined = level.Rooms.Where(room => room.Kind == RoomKind.Corridor).Select(room => Beyond(level, room.Index).Order().ToList())
                .Concat(level.Doors.Where(door => level.Rooms[door.RoomA].Kind != RoomKind.Corridor && level.Rooms[door.RoomB].Kind != RoomKind.Corridor)
                    .Select(door => new List<int> { Math.Min(door.RoomA, door.RoomB), Math.Max(door.RoomA, door.RoomB) }))
                .Select(pair => string.Join('-', pair)).ToList();
            Assert.Equal(joined.Distinct(), joined);
        });
    }

    private static IReadOnlyList<GeneratedLevel> Levels(int seeds, LayoutBalance layout) =>
        [.. Enumerable.Range(0, seeds).Select(seed => LevelGenerator.Generate(Rooms, seed, layout))];

    // The rooms behind the doors of one.
    private static List<int> Beyond(GeneratedLevel level, int room) =>
        [.. level.Doors.Where(door => door.Joins(room)).Select(door => door.Beyond(room))];

    // A level without loops is a tree with one door less than rooms; every further door closes one.
    private static int Loops(GeneratedLevel level) => level.Doors.Count - level.Rooms.Count + 1;
}
