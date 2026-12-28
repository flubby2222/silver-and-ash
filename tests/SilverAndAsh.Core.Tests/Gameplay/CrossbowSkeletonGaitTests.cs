using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>When the crossbow skeleton's feet come down (issue #334): what its steps are heard by.</summary>
public class CrossbowSkeletonGaitTests
{
    // Left, right, left, right ...: evenly, half a period apart, and none in the tick it sets off.
    [Theory]
    [InlineData(false, new[] { 16, 33, 50, 67, 84 })]
    [InlineData(true, new[] { 12, 23, 34, 45, 56 })]
    public void Its_feet_come_down_in_turn_half_a_period_apart(bool running, int[] expected)
    {
        var steps = Enumerable.Range(0, expected[^1] + 1).Where(tick => CrossbowSkeletonGait.FootComesDown(tick, running));

        Assert.Equal(expected, steps);
    }
}
