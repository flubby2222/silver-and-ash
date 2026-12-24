using System.Numerics;
using SilverAndAsh.Core.Presentation.Coat;
using SilverAndAsh.Core.Showroom;

namespace SilverAndAsh.Core.Tests.Presentation.Coat;

/// <summary>The coat and the hunter's hanging left hand (issue #1447).</summary>
public class CoatHandTests(HunterCoat coat) : IClassFixture<HunterCoat>
{
    [Fact]
    public void The_coat_passes_through_the_hanging_hand_at_no_tick_of_the_hunters_round()
    {
        var sway = coat.AtLoopStart();
        Assert.Equal(0, HandCuts(coat.CornersOf(sway)));

        for (long t = 1; t <= ShowroomHunterCycle.Length(HunterCoat.Player); t++)
        {
            HunterCoat.Run(sway, t - 1, t);
            Assert.Equal(0, HandCuts(coat.CornersOf(sway)));
        }
    }

    // How many coat triangles cut a triangle of the left hand.
    private int HandCuts(Vector3[] corners) => HandZone.Cutting(corners, coat.Rig.Triangles, [coat.Parts["hand_l"]]).Count();
}
