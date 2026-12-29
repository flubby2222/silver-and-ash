using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>What stops a bolt of the crossbow skeleton (issue #334), one line at a time.</summary>
public class CrossbowBoltLineTests
{
    // Under a low lintel: the middle of the bolt would get through, its upper edge would not.
    [Theory]
    [InlineData(0.15f, true)]
    [InlineData(0.05f, false)]
    [InlineData(-0.05f, false)]
    public void The_whole_bolt_has_to_fit_under_a_lintel(float aboveTheCrossbow, bool free)
    {
        var lintel = new Cell(false, 0f, BodySizes.CrossbowSkeleton.MuzzleHeight + aboveTheCrossbow);
        var level = LevelParser.Parse("P\n.\n.\n.\n.").WithCells([(0, 3, lintel)]);
        var player = new Player(level, new Random(0));

        // The crossbow is just before the lintel, so the bolt has not sunk yet.
        var skeleton = new Vector3(1f, 0f, 8.05f + BodySizes.CrossbowSkeleton.MuzzleForward);

        Assert.Equal(free, CrossbowBoltLine.IsFree(level, skeleton, player, Balance.Default.CrossbowSkeleton.BoltRadius));
    }
}
