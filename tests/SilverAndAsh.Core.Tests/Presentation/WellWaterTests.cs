using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The water of a used-up well stands still, in the pause menu too (issue #438).</summary>
public class WellWaterTests
{
    private const float Picture = 1f / 60f;

    [Fact]
    public void TheWaterOfAnIntactWellFlowsWithThePictures()
    {
        var water = new WellWater();
        var well = new object();

        Assert.Equal(7f, water.Seconds(well, broken: false, 7f, -1f));
        Assert.Equal(9f, water.Seconds(well, broken: false, 9f, -1f));
    }

    // In the pause the time of the pictures goes on, the throw does not.
    [Fact]
    public void TheWaterStaysWhereItStoppedWhileThePauseMenuIsOpen()
    {
        var water = new WellWater();
        var well = new object();
        const float SinceBreak = 30 * Picture;
        var stopped = water.Seconds(well, broken: true, 20f, SinceBreak);

        var inThePause = new List<float>();
        for (var picture = 1; picture <= 600; picture++)
        {
            inThePause.Add(water.Seconds(well, broken: true, 20f + (picture * Picture), SinceBreak));
        }

        Assert.Equal(20f - SinceBreak, stopped, 4);
        Assert.All(inThePause, seconds => Assert.Equal(stopped, seconds));
        Assert.All(inThePause, seconds => Assert.Equal(WellOfSiriusLook.Frame(stopped), WellOfSiriusLook.Frame(seconds)));
    }

    [Fact]
    public void AnotherWellStopsOnItsOwnMoment()
    {
        var water = new WellWater();
        water.Seconds(new object(), broken: true, 20f, 1f);

        Assert.Equal(48f, water.Seconds(new object(), broken: true, 50f, 2f));
    }
}
