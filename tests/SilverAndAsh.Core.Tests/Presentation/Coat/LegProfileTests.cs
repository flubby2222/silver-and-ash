using System.Numerics;
using SilverAndAsh.Core.Presentation.Coat;

namespace SilverAndAsh.Core.Tests.Presentation.Coat;

/// <summary>
/// The profile of a leg (issue #1135), built from rings of corners around a bent leg: every band 3 cm high from 0.30 m,
/// every angle 15 degrees from +z towards +x.
/// </summary>
public class LegProfileTests
{
    private const int Bands = 25;
    private const int Angles = 24;

    // Bent at the knee, leaning in x and z differently above and below it.
    private static readonly Joints Leg = new(new Point3d(0.1, 1.0, 0.05), new Point3d(0.02, 0.6, -0.03), new Point3d(-0.05, 0.1, 0.1));

    [Fact]
    public void A_ring_around_a_bent_leg_reaches_as_far_from_the_axis_as_its_corners()
    {
        var profile = Profile((b, a) => 0.1);

        for (var b = 0; b < Bands; b++)
        {
            for (var a = 0; a < Angles; a++)
            {
                var (dx, dz) = Way(a);
                var corner = Corner(b, a, 0.1);
                var around = profile.Around(corner);
                Assert.Equal(0.1, around.R, 1e-9);
                Assert.Equal(0.1 * dx, around.Dx, 1e-9);
                Assert.Equal(0.1 * dz, around.Dz, 1e-9);
                Assert.Equal(0.1, profile.ReachAt(corner.Y, dx, dz), 1e-6);
            }
        }
    }

    [Fact]
    public void A_wide_cell_widens_its_neighbours_one_angle_and_one_band_away()
    {
        // One cell reaches out 12 cm, at an angle on the -x side (atan2 negative); the rest 8 cm.
        var profile = Profile((b, a) => b == 12 && a == 21 ? 0.12 : 0.08);

        Assert.Equal(0.12, profile.Widest, 1e-6);
        for (var b = 11; b <= 13; b++)
        {
            for (var a = 20; a <= 22; a++)
            {
                Assert.Equal(0.12, ReachAt(profile, b, a), 1e-6);
            }
        }

        foreach (var (b, a) in new[] { (12, 19), (12, 23), (10, 21), (14, 21), (12, 0) })
        {
            Assert.Equal(0.08, ReachAt(profile, b, a), 1e-6);
        }
    }

    [Fact]
    public void Empty_bands_take_the_widest_neighbour_four_bands_far_and_the_mean_beyond()
    {
        // Only the middle band has corners: every other angle 10 cm, the others 14 cm.
        var profile = Profile((b, a) => b == 12 ? (a % 2 == 0 ? 0.10 : 0.14) : double.NaN);

        // Bands 8 to 16 take the ring from their neighbours (widened to 14 cm), the rest get the mean of 12 cm.
        foreach (var b in new[] { 9, 12, 15 })
        {
            Assert.Equal(0.14, ReachAt(profile, b, 0), 1e-6);
        }

        foreach (var b in new[] { 0, 2, 6, 18, 22, 24 })
        {
            Assert.Equal(0.12, ReachAt(profile, b, 0), 1e-6);
        }
    }

    [Fact]
    public void A_corner_just_inside_the_leg_is_pushed_out_radially_blended_with_its_way_at_rest()
    {
        // 9.375 cm out along +x, 18.75 cm needed: halfway deep, so half radial (+x) and half the way at rest (+z).
        var pushed = Straight().PushOut(new Point3d(0.09375, Y(12), 0), 0.0625, 0, 1);

        var half = Math.Sqrt(0.5) * 0.1875;
        AssertNear(new Point3d(half, Y(12), half), pushed);
    }

    [Fact]
    public void A_corner_on_the_axis_or_with_opposite_ways_leaves_along_its_way_at_rest()
    {
        var profile = Straight();

        // On the axis the angle is 0 (+z), where the leg reaches 6.25 cm: out to 12.5 cm along the way at rest.
        AssertNear(new Point3d(0, Y(12), -0.125), profile.PushOut(new Point3d(0, Y(12), 0), 0.0625, 0, -1));
        AssertNear(new Point3d(-0.1875, Y(12), 0), profile.PushOut(new Point3d(0.09375, Y(12), 0), 0.0625, -1, 0));
    }

    [Fact]
    public void A_corner_outside_the_leg_or_its_heights_stays_where_it_is()
    {
        var profile = Profile((b, a) => 0.1);
        var axis = Axis(Y(12), Leg);

        foreach (var p in new[] { new Point3d(axis.X + 0.13, Y(12), axis.Z), new Point3d(Axis(0.2, Leg).X, 0.2, Axis(0.2, Leg).Z), new Point3d(Axis(1.1, Leg).X, 1.1, Axis(1.1, Leg).Z) })
        {
            Assert.Equal(p, profile.PushOut(p, 0.02, 0, 1));
        }
    }

    // A profile from one corner per band and angle at the given reach (NaN: none).
    private static LegProfile Profile(Func<int, int, double> reach, Joints? joints = null)
    {
        var mesh = new List<Vector3>();
        for (var b = 0; b < Bands; b++)
        {
            for (var a = 0; a < Angles; a++)
            {
                var r = reach(b, a);
                if (!double.IsNaN(r))
                {
                    mesh.Add(Corner(b, a, r, joints ?? Leg).ToVector3());
                }
            }
        }

        return new LegProfile(mesh, joints ?? Leg);
    }

    // A straight leg up the y axis, 12.5 cm wide along +x and 6.25 cm elsewhere: numbers a float holds exactly.
    private static LegProfile Straight() =>
        Profile((b, a) => a == 6 ? 0.125 : 0.0625, new Joints(new Point3d(0, 1.0, 0), new Point3d(0, 0.6, 0), new Point3d(0, 0.1, 0)));

    private static double ReachAt(LegProfile profile, int band, int angle)
    {
        var (dx, dz) = Way(angle);
        return profile.ReachAt(Y(band), dx, dz);
    }

    private static Point3d Corner(int band, int angle, double reach, Joints? joints = null)
    {
        var (dx, dz) = Way(angle);
        var axis = Axis(Y(band), joints ?? Leg);
        return new Point3d(axis.X + (reach * dx), Y(band), axis.Z + (reach * dz));
    }

    // The middle of a band: the corners lie clear of the band edges.
    private static double Y(int band) => 0.30 + (0.03 * (band + 0.5));

    private static (double Dx, double Dz) Way(int angle) => (Math.Sin(angle * Math.PI / 12), Math.Cos(angle * Math.PI / 12));

    // The leg's axis: straight from knee to hip above the knee, from knee to ankle below it.
    private static Point3d Axis(double y, Joints leg)
    {
        var to = y >= leg.Knee.Y ? leg.Hip : leg.Ankle;
        var t = (y - leg.Knee.Y) / (to.Y - leg.Knee.Y);
        return leg.Knee + ((to - leg.Knee) * t);
    }

    private static void AssertNear(Point3d expected, Point3d actual)
    {
        Assert.Equal(expected.X, actual.X, 1e-9);
        Assert.Equal(expected.Y, actual.Y, 1e-9);
        Assert.Equal(expected.Z, actual.Z, 1e-9);
    }
}
