using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Physics;

/// <summary>Issue #1510: the searches of one world for ways that fit a body - counted for each tick, all in the same memory.</summary>
public class FittedWaySearchesTests
{
    private static readonly Vector3 Left = new(3.5f, 0f, 5f);
    private static readonly Vector3 Right = new(10f, 0f, 5f);

    // A block in the middle of the hall, to walk round.
    private static readonly Level Hall = LevelParser.Parse("#######\n#P....#\n#.....#\n#.....#\n#######")
        .WithProps([new Prop(PropLibrary.Table with { Body = PropBody.Box(1f, 2f, 2.4f) }, 7f, 5f)]);

    private static readonly FittedWay.Ground Ground =
        new(Hall, Hall, BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, BodySizes.Player.StepHeight);

    [Fact]
    public void After_the_last_one_of_a_tick_none_is_left_until_the_next()
    {
        var searches = new FittedWaySearches(mostPerTick: 2);

        searches.Find(Ground, Left, Right, near: 0.1f);
        Assert.True(searches.IsOneLeft);
        searches.Find(Ground, Left, Right, near: 0.1f);
        Assert.False(searches.IsOneLeft);

        searches.BeginTick();
        Assert.True(searches.IsOneLeft);
    }

    [Fact]
    public void A_search_finds_the_same_whatever_was_searched_before_it()
    {
        var searches = new FittedWaySearches();
        searches.Find(Ground, Right, Left, near: 0.1f);
        searches.Find(Ground, Left, new Vector3(3.5f, 0f, 3f), near: 0.1f);

        Assert.Equal(FittedWay.Find(Ground, Left, Right, near: 0.1f), searches.Find(Ground, Left, Right, near: 0.1f));
    }

    [Fact]
    public void Only_the_first_search_takes_memory_worth_mentioning()
    {
        var searches = new FittedWaySearches();
        searches.Find(Ground, Left, Right, near: 0.1f);
        var before = GC.GetAllocatedBytesForCurrentThread();

        Assert.NotNull(searches.Find(Ground, Left, Right, near: 0.1f));

        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 4_096);
    }
}
