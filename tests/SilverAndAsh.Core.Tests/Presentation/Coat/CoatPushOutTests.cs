using SilverAndAsh.Core.Presentation.Coat;

namespace SilverAndAsh.Core.Tests.Presentation.Coat;

/// <summary>
/// That the coat is pushed out of every part of the body (issue #1135, mutation testing of #1374). The rig asks a part
/// only when a point lies in the box around it; here every part is asked for every point, without any box.
/// </summary>
public class CoatPushOutTests(HunterCoat coat) : IClassFixture<HunterCoat>
{
    private static readonly string[] PartNames = ["left leg", "right leg", "hips", "back", "left arm", "sheath", "left hand"];

    private readonly Capsule[] _capsules = CoatBody.Capsules();

    [Fact]
    public void The_boxes_around_the_parts_never_spare_a_point_that_a_part_would_push()
    {
        // The corners at rest, drawn in toward the body's axis, and moved by 3 and 6 cm along each axis: the swinging coat
        // reaches a few centimetres into the parts, and the widest limit (the corner margin) is 4 cm.
        var rig = coat.Rig;
        var pushed = new int[PartNames.Length];
        for (var c = 0; c < rig.CornerCount; c++)
        {
            foreach (var p in Around(rig.Corners[c]))
            {
                var expected = PartByPart(p, rig.CornerLimits[c], pushed);
                var actual = rig.PushOut(p, rig.CornerLimits[c]);

                // Both ways do the same sums; only a part left out makes a difference.
                Assert.True((expected - actual).MaxAbs < 1e-12, $"corner {c} from {p}: {actual} instead of {expected}");
            }
        }

        for (var part = 0; part < pushed.Length; part++)
        {
            Assert.True(pushed[part] > 0, $"No point was pushed out of the {PartNames[part]}.");
        }
    }

    [Fact]
    public void The_boxes_are_wide_enough_for_the_widest_limit_of_any_point()
    {
        // A grid of 2 cm over the whole body, each point with the widest limit any corner or support point has for each
        // part. The limits reach up to 4 cm off the surface, so the grid meets the outermost layer of every part.
        var rig = coat.Rig;
        CornerLimits[] all = [.. rig.CornerLimits, .. rig.SupportLimits];
        var widest = new CornerLimits(
            all.Max(l => l.Hips), all.Max(l => l.Back), all.Max(l => l.Arm), all.Max(l => l.Sheath), all.Max(l => l.Hand),
            all.MaxBy(l => l.Left.Margin).Left, all.MaxBy(l => l.Right.Margin).Right);
        var pushed = new int[PartNames.Length];
        for (var x = -25; x <= 25; x++)
        {
            for (var y = 0; y <= 65; y++)
            {
                for (var z = -20; z <= 20; z++)
                {
                    var p = new Point3d(x, y, z) * 0.02;
                    var expected = PartByPart(p, widest, pushed);
                    var actual = rig.PushOut(p, widest);
                    Assert.True((expected - actual).MaxAbs < 1e-12, $"from {p}: {actual} instead of {expected}");
                }
            }
        }

        for (var part = 0; part < pushed.Length; part++)
        {
            Assert.True(pushed[part] > 0, $"No point was pushed out of the {PartNames[part]}.");
        }
    }

    [Fact]
    public void The_hanging_coat_lies_outside_legs_and_body()
    {
        // The parts push one after the other, so where two of them meet the last one may push a corner a little back into
        // the one before. A tenth of the margin the corners keep is allowed for that; the model itself reaches in deeper.
        var rig = coat.Rig;
        var allowed = rig.Values.CornerMargin / 10.0;
        var deepest = 0.0;
        for (var c = 0; c < rig.CornerCount; c++)
        {
            var hanging = rig.Hanging[c];
            var left = (PartByPart(hanging, rig.CornerLimits[c], new int[PartNames.Length]) - hanging).Length;
            Assert.True(left <= allowed, $"corner {c} hangs {left * 1000:0.0} mm too deep in the body");
            deepest = Math.Max(deepest, (PartByPart(rig.Corners[c], rig.CornerLimits[c], new int[PartNames.Length]) - rig.Corners[c]).Length);
        }

        Assert.True(deepest > allowed, "The model's corners already hang outside the body: the test shows nothing.");
    }

    private static IEnumerable<Point3d> Around(Point3d corner)
    {
        yield return corner;
        foreach (var scale in new[] { 0.9, 0.75, 0.5 })
        {
            yield return corner with { X = corner.X * scale, Z = corner.Z * scale };
        }

        foreach (var by in new[] { -0.06, -0.03, 0.03, 0.06 })
        {
            yield return corner + new Point3d(by, 0, 0);
            yield return corner + new Point3d(0, by, 0);
            yield return corner + new Point3d(0, 0, by);
        }
    }

    // Legs, hips, back, left arm, sheath and hand in this order, each asked directly; counts which of them moved the point.
    private Point3d PartByPart(Point3d p, CornerLimits limits, int[] pushed)
    {
        Func<Point3d, Point3d>[] parts =
        [
            q => OutOfLeg(0, q, limits.Left),
            q => OutOfLeg(1, q, limits.Right),
            q => _capsules[6].PushOut(q, limits.Hips),
            q => _capsules[7].PushOut(q, limits.Back),
            q => _capsules[9].PushOut(q, limits.Arm),
            q => CoatBody.Sheath.PushOut(q, limits.Sheath),
            q => CoatBody.Hand.PushOut(q, limits.Hand),
        ];
        for (var i = 0; i < parts.Length; i++)
        {
            var next = parts[i](p);
            pushed[i] += next == p ? 0 : 1;
            p = next;
        }

        return p;
    }

    private Point3d OutOfLeg(int side, Point3d p, LegLimit limit) =>
        limit.Tested ? coat.Rig.Legs[side].PushOut(p, limit.Margin, limit.WayX, limit.WayZ) : p;
}
