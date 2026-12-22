using System.Numerics;
using SilverAndAsh.Core.Presentation.Coat;

namespace SilverAndAsh.Core.Tests.Presentation.Coat;

/// <summary>
/// The edges of a leg's profile (issue #1135, mutation testing of #1374): its top, the box around it, and where a corner
/// stops being pushed. The mesh is made by hand: one ring of corners per band of 3 cm from 0.30 m, every 15 degrees.
/// </summary>
public class LegProfileEdgeTests
{
    private const int Bands = 25;
    private const int Angles = 24;

    // The angle pointing to +x.
    private const int PlusX = 6;

    // In the sliver between the last full band (up to 1.05 m) and the top of the profile (1.06 m).
    private const double Sliver = 1.055;

    private static readonly Joints Straight = new(new Point3d(0, 1.0, 0), new Point3d(0, 0.6, 0), new Point3d(0, 0.1, 0));

    [Fact]
    public void A_corner_above_the_last_full_band_counts_to_the_top_band()
    {
        // Rings 8 cm wide, one corner 12 cm out in the sliver: it widens the top band and the one below, no other.
        var mesh = Rings(Straight, 0.08);
        mesh.Add(new Vector3(0.12f, (float)Sliver, 0f));

        var profile = new LegProfile(mesh, Straight);

        Assert.Equal(0.12, profile.Widest, 1e-6);
        foreach (var y in new[] { Middle(23), Middle(24), Sliver })
        {
            Assert.Equal(0.12, profile.ReachAt(y, 1, 0), 1e-6);
        }

        Assert.Equal(0.08, profile.ReachAt(Middle(22), 1, 0), 1e-6);
        Assert.Equal(0.08, profile.ReachAt(Sliver, -1, 0), 1e-6);
    }

    [Fact]
    public void A_corner_of_the_coat_in_the_sliver_is_pushed_out_as_in_the_top_band()
    {
        var profile = new LegProfile(Rings(Straight, 0.125), Straight);

        var pushed = profile.PushOut(new Point3d(0.0625, Sliver, 0), 0.0625, 1, 0);

        Assert.Equal(0.1875, pushed.X, 1e-9);
        Assert.Equal(Sliver, pushed.Y);
        Assert.Equal(0.0, pushed.Z, 1e-9);
    }

    [Theory]
    // Knee bent towards -x and +z, and the mirror of it: each side of the box is once decided by the knee.
    [InlineData(1, -0.06, 0.124, -0.0105, 0.07)]
    [InlineData(-1, -0.124, 0.06, -0.07, 0.0105)]
    public void The_box_holds_the_bent_axis_with_the_widest_reach_and_the_margin_around_it(
        int side, double axisLowX, double axisHighX, double axisLowZ, double axisHighZ)
    {
        var leg = new Joints(
            new Point3d(side * 0.10, 1.00, side * 0.00),
            new Point3d(side * -0.06, 0.60, side * 0.07),
            new Point3d(side * 0.04, 0.10, side * -0.02));
        var profile = new LegProfile(Rings(leg, 0.1), leg);

        // The axis lies between these at 0.30 m, at the knee and at 1.06 m; a margin below zero never narrows the box.
        foreach (var (margin, reach) in new[] { (0.02, 0.12), (-0.02, 0.1) })
        {
            var box = profile.Near(margin);

            Assert.Equal(axisLowX - reach, box.LowX, 1e-6);
            Assert.Equal(axisHighX + reach, box.HighX, 1e-6);
            Assert.Equal(axisLowZ - reach, box.LowZ, 1e-6);
            Assert.Equal(axisHighZ + reach, box.HighZ, 1e-6);
            Assert.Equal(0.30, box.LowY);
            Assert.Equal(1.06, box.HighY);
        }
    }

    [Fact]
    public void The_profile_has_something_to_say_from_its_bottom_up_to_below_its_top()
    {
        Assert.True(LegProfile.Covers(new Point3d(0, 0.30, 0)));
        Assert.True(LegProfile.Covers(new Point3d(0, Sliver, 0)));
        Assert.False(LegProfile.Covers(new Point3d(0, Math.BitDecrement(0.30), 0)));
        Assert.False(LegProfile.Covers(new Point3d(0, 1.06, 0)));
    }

    [Fact]
    public void Nothing_is_pushed_from_35_centimetres_off_the_axis_however_wide_the_margin()
    {
        // 12.5 cm of leg and 25 cm of margin would need 37.5 cm.
        var profile = new LegProfile(Rings(Straight, 0.125), Straight);

        Assert.Equal(0.375, profile.PushOut(new Point3d(0.34, Middle(12), 0), 0.25, 1, 0).X, 1e-9);
        foreach (var x in new[] { 0.35, 0.36 })
        {
            var p = new Point3d(x, Middle(12), 0);
            Assert.Equal(p, profile.PushOut(p, 0.25, 1, 0));
        }
    }

    [Fact]
    public void A_corner_a_billionth_of_a_metre_off_the_axis_still_has_a_side_of_its_own()
    {
        // Almost on the axis the way at rest (+x) decides; the corner's own side (+z) keeps its tiny part in it.
        var profile = new LegProfile(Rings(Straight, 0.125), Straight);

        var pushed = profile.PushOut(new Point3d(0, Middle(12), 1e-9), 0.0625, 1, 0);

        Assert.Equal(0.1875, pushed.X, 1e-9);
        Assert.InRange(pushed.Z, 0.5e-9, 2e-9);
    }

    // A ring of corners of the given reach around the leg's axis in every band.
    private static List<Vector3> Rings(Joints leg, double reach)
    {
        var mesh = new List<Vector3>();
        for (var b = 0; b < Bands; b++)
        {
            var y = Middle(b);
            var to = y >= leg.Knee.Y ? leg.Hip : leg.Ankle;
            var axis = leg.Knee + ((to - leg.Knee) * ((y - leg.Knee.Y) / (to.Y - leg.Knee.Y)));
            for (var a = 0; a < Angles; a++)
            {
                var angle = (a - PlusX) * 2 * Math.PI / Angles;
                mesh.Add(new Point3d(axis.X + (reach * Math.Cos(angle)), y, axis.Z - (reach * Math.Sin(angle))).ToVector3());
            }
        }

        return mesh;
    }

    private static double Middle(int band) => 0.30 + (0.03 * (band + 0.5));
}
