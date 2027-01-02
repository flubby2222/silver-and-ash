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

    private static IReadOnlyList<GeneratedLevel> Levels(int seeds, LayoutBalance layout) =>
        [.. Enumerable.Range(0, seeds).Select(seed => LevelGenerator.Generate(Rooms, seed, layout))];

    // A level without loops is a tree with one door less than rooms; every further door closes one.
    private static int Loops(GeneratedLevel level) => level.Doors.Count - level.Rooms.Count + 1;
}
