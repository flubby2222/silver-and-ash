using System.Numerics;
using SilverAndAsh.Core.Presentation.Coat;
using SilverAndAsh.Core.Showroom;

namespace SilverAndAsh.Core.Tests.Presentation.Coat;

/// <summary>That the coat's corners get exactly as many passes as the values say (issue #1135, mutation testing of #1374).</summary>
public class CoatCornerPassesTests(HunterCoat coat) : IClassFixture<HunterCoat>
{
    [Fact]
    public void Without_corner_passes_each_corner_is_pushed_out_only_by_its_own_limits()
    {
        // A whole loop of the showroom with no pass allowed: no support point of a triangle may move a corner, so each
        // corner is the one the links carry, pushed out once by itself. One pass too many moves its neighbours too.
        var rig = CoatRig.Build(coat.Shape, coat.Rig.Values with { CornerPasses = 0 });
        var none = StartOfLoop(rig);
        var all = coat.AtLoopStart();
        var length = ShowroomHunterCycle.Length(HunterCoat.Player);
        var passesMatter = 0;
        for (var t = 1; t <= length; t++)
        {
            HunterCoat.Run(none, t - 1, t);
            HunterCoat.Run(all, t - 1, t);
            if (none.AtRest)
            {
                continue;
            }

            var corners = coat.CornersOf(none);
            for (var c = 0; c < corners.Length; c++)
            {
                var expected = rig.PushOut(Carried(rig, none, c), rig.CornerLimits[c]).ToVector3();
                Assert.True(Vector3.Distance(expected, corners[c]) < 1e-6f, $"tick {t}, corner {c}: {corners[c]} instead of {expected}");
            }

            var passed = coat.CornersOf(all);
            passesMatter += Enumerable.Range(0, corners.Length).Any(c => Vector3.Distance(passed[c], corners[c]) > 1e-3f) ? 1 : 0;
        }

        Assert.True(passesMatter > 60, $"the passes moved a corner by a millimetre in only {passesMatter} ticks");
    }

    private static CoatSway StartOfLoop(CoatRig rig)
    {
        var sway = new CoatSway(rig);
        var start = ShowroomHunterCycle.Pose(0, HunterCoat.Hunter, HunterCoat.Player);
        sway.Reset(start.Position, start.Yaw);
        return sway;
    }

    // Where the links alone carry the corner, before anything pushes it out of the body.
    private static Point3d Carried(CoatRig rig, CoatSway sway, int corner)
    {
        var shift = Point3d.Zero;
        for (var i = rig.WeightStart[corner]; i < rig.WeightStart[corner + 1]; i++)
        {
            var p = rig.WeightPoint[i];
            shift += (sway.Link(p) - rig.RestPoints[p]) * rig.WeightValue[i];
        }

        return rig.Corners[corner] + (shift * rig.Free[corner]);
    }
}
