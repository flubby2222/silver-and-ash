using System.Globalization;
using System.Text.RegularExpressions;
using SilverAndAsh.Core.Presentation.Coat;

namespace SilverAndAsh.Core.Tests.Presentation.Coat;

/// <summary>The body the coat stays outside of (issue #1135): the boxes of sheath and hand, and the measures of the probe.</summary>
public class CoatBodyTests(HunterCoat coat) : IClassFixture<HunterCoat>
{
    private const double Exact = 1e-12;

    // Centre (1, 2, 3), half sizes (1, 2, 3): every axis has its own size, so a mixed-up axis shows.
    private static readonly Box Unit = new(new Point3d(0, 0, 0), new Point3d(2, 4, 6));

    [Theory]
    [InlineData(3, 2, 3, 1)]
    [InlineData(-1, 2, 3, 1)]
    [InlineData(1, 6.5, 3, 2.5)]
    [InlineData(1, 2, -0.5, 0.5)]
    [InlineData(3, 6, 3, 2.2360679774997898)]
    [InlineData(1.5, 2, 3, -0.5)]
    [InlineData(1, 3.5, 3, -0.5)]
    [InlineData(1, 2, 5.75, -0.25)]
    public void A_box_measures_outside_from_its_closest_point_and_inside_to_its_nearest_face(double x, double y, double z, double distance)
    {
        Assert.Equal(distance, Unit.Distance(new Point3d(x, y, z)), Exact);
    }

    [Theory]
    [InlineData(3, 2, 3, 1)]
    [InlineData(4, 2, 3, 1)]
    [InlineData(1, 2, 7, 0.5)]
    public void A_point_far_enough_from_a_box_stays_where_it_is(double x, double y, double z, double need)
    {
        var p = new Point3d(x, y, z);
        Assert.Equal(p, Unit.PushOut(p, need));
    }

    [Theory]
    [InlineData(3, 2, 3, 3.5, 2, 3)]
    [InlineData(-1, 2, 3, -1.5, 2, 3)]
    [InlineData(1, 5, 3, 1, 5.5, 3)]
    [InlineData(1, -1, 3, 1, -1.5, 3)]
    [InlineData(1, 2, 6.5, 1, 2, 7.5)]
    [InlineData(1, 2, -0.5, 1, 2, -1.5)]
    public void A_point_beside_a_face_is_pushed_straight_away_from_it(double x, double y, double z, double ex, double ey, double ez)
    {
        AssertNear(new Point3d(ex, ey, ez), Unit.PushOut(new Point3d(x, y, z), 1.5));
    }

    [Fact]
    public void A_point_beside_an_edge_is_pushed_away_from_the_edge()
    {
        // Closest point of the box: the edge point (2, 4, 3); the way out runs along (1, 2, 0).
        var pushed = Unit.PushOut(new Point3d(3, 6, 3), 4.0);

        AssertNear(new Point3d(2, 4, 3) + (new Point3d(1, 2, 0) / Math.Sqrt(5) * 4.0), pushed);
    }

    [Theory]
    [InlineData(1.8, 2, 3, 2.1, 2, 3)]
    [InlineData(0.2, 2, 3, -0.1, 2, 3)]
    [InlineData(1, 3.9, 3, 1, 4.1, 3)]
    [InlineData(1, 0.1, 3, 1, -0.1, 3)]
    [InlineData(1, 2, 5.9, 1, 2, 6.1)]
    [InlineData(1, 2, 0.1, 1, 2, -0.1)]
    [InlineData(2, 2, 3, 2.1, 2, 3)]
    public void A_point_in_a_box_leaves_through_its_nearest_face(double x, double y, double z, double ex, double ey, double ez)
    {
        AssertNear(new Point3d(ex, ey, ez), Unit.PushOut(new Point3d(x, y, z), 0.1));
    }

    [Fact]
    public void A_point_as_near_to_two_faces_leaves_through_the_first_axis_and_from_the_centre_to_the_high_side()
    {
        // (1, 3, 3): 1 from the x faces and the high y face, in the middle of x. It leaves through x, to the high side.
        AssertNear(new Point3d(2.1, 3, 3), Unit.PushOut(new Point3d(1, 3, 3), 0.1));

        // (1.2, 3.5, 5.5): 0.5 from the high y and z faces, 0.8 from x. It leaves through y.
        AssertNear(new Point3d(1.2, 4.1, 5.5), Unit.PushOut(new Point3d(1.2, 3.5, 5.5), 0.1));
    }

    [Fact]
    public void A_point_on_a_capsule_axis_is_pushed_out_along_z()
    {
        var capsule = new Capsule(new Point3d(0, 0, 0), new Point3d(0, 1, 0), 0.1);

        AssertNear(new Point3d(0, 0.5, 0.2), capsule.PushOut(new Point3d(0, 0.5, 0), 0.2));
    }

    [Theory]
    [InlineData("sheath,sheath_fittings")]
    [InlineData("hand_l,cuff_-1,ruffle_-1_0,ruffle_-1_1")]
    public void Sheath_and_hand_boxes_hold_their_parts_of_the_model_with_at_most_a_centimetre_to_spare(string parts)
    {
        var names = parts.Split(',');
        var box = names[0] == "sheath" ? CoatBody.Sheath : CoatBody.Hand;
        var corners = names.SelectMany(name => coat.Parts[name].Corners).Select(Point3d.From).ToArray();
        var low = corners.Aggregate(Point3d.Min);
        var high = corners.Aggregate(Point3d.Max);

        // Each pair: the smaller and the larger of box and model on one side; the box lies outside, at most 1 cm off.
        foreach (var (smaller, larger) in new[] { (box.Low, low), (high, box.High) })
        {
            Assert.InRange(larger.X - smaller.X, 0.0, 0.01);
            Assert.InRange(larger.Y - smaller.Y, 0.0, 0.01);
            Assert.InRange(larger.Z - smaller.Z, 0.0, 0.01);
        }
    }

    [Fact]
    public void The_body_has_the_measures_of_the_probe()
    {
        var probe = File.ReadAllText(RepositoryFiles.Find("tools/models/mantel_lib.py"));
        var radii = Numbers(Match(probe, @"R_OBERSCHENKEL, R_UNTERSCHENKEL, R_FUSS = ([^\n]+)"));
        var toe = Point(Match(probe, @"np\.array\(g\[""knoechel""\]\) \+ \(([^)]*)\)"));
        var heel = Point(Match(probe, @"fuss0 = a_ \+ np\.array\(\[([^\]]*)\]\)"));
        var capsules = CoatBody.Capsules();
        for (var side = 0; side < 2; side++)
        {
            var joints = Regex.Match(probe, @$"""{(side == 0 ? "l" : "r")}"": dict\(huefte=\(([^)]*)\), knie=\(([^)]*)\), knoechel=\(([^)]*)\)\)");
            var (hip, knee, ankle) = (Point(joints.Groups[1].Value), Point(joints.Groups[2].Value), Point(joints.Groups[3].Value));
            Assert.Equal(new Joints(hip, knee, ankle), CoatBody.Leg(side));
            Assert.Equal(new Capsule(hip, knee, radii[0]), capsules[(3 * side) + 0]);
            Assert.Equal(new Capsule(knee, ankle, radii[1]), capsules[(3 * side) + 1]);
            AssertNear(ankle + heel, capsules[(3 * side) + 2].A);
            AssertNear(ankle + toe, capsules[(3 * side) + 2].B);
            Assert.Equal(radii[2], capsules[(3 * side) + 2].Radius);
        }

        string[] fixedParts = ["huefte", "ruecken", "scheide", "arm_l"];
        for (var i = 0; i < fixedParts.Length; i++)
        {
            var part = Regex.Match(probe, @$"\(""{fixedParts[i]}"", \(([^)]*)\), \(([^)]*)\), ([\d.]+)\)");
            Assert.Equal(new Capsule(Point(part.Groups[1].Value), Point(part.Groups[2].Value), Numbers(part.Groups[3].Value)[0]), capsules[6 + i]);
        }

        Assert.Equal(BoxOf(probe, "SCHEIDE"), CoatBody.Sheath);
        Assert.Equal(BoxOf(probe, "HAND"), CoatBody.Hand);
    }

    private static Box BoxOf(string probe, string name)
    {
        var box = Regex.Match(probe, @$"\n{name} = \(\(([^)]*)\), \(([^)]*)\)\)");
        Assert.True(box.Success, name);
        return new Box(Point(box.Groups[1].Value), Point(box.Groups[2].Value));
    }

    private static string Match(string text, string pattern)
    {
        var match = Regex.Match(text, pattern);
        Assert.True(match.Success, pattern);
        return match.Groups[1].Value;
    }

    private static double[] Numbers(string text) =>
        [.. text.Split(',').Select(n => double.Parse(n.Split('#')[0].Trim(), CultureInfo.InvariantCulture))];

    private static Point3d Point(string text)
    {
        var n = Numbers(text);
        return new Point3d(n[0], n[1], n[2]);
    }

    private static void AssertNear(Point3d expected, Point3d actual)
    {
        Assert.Equal(expected.X, actual.X, 1e-9);
        Assert.Equal(expected.Y, actual.Y, 1e-9);
        Assert.Equal(expected.Z, actual.Z, 1e-9);
    }
}
