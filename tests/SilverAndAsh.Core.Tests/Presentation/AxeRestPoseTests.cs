using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The hunter's axe at rest is turned around its handle (issue #986), so its head no longer hangs across the crosshair in
/// the middle of the picture; a swing starts from that pose and ends in it again. Measured on the checked-in model
/// (hunters_axe.glb), posed as WeaponView draws it (<see cref="WeaponPose.MeleeBend"/>, <see cref="WeaponPose.Blade"/>,
/// shrunk towards the eye).
/// </summary>
public class AxeRestPoseTests
{
    private const float Tolerance = 0.0001f;

    // The crosshair sits in the middle of the picture, a few pixels wide. Kept free by this radius in pixels of the
    // 480-line picture (the HUD's crosshair is far smaller; the rest is room for bob and sway).
    private const float CrosshairClearancePixels = 12f;

    private static readonly float Clearance = CrosshairClearancePixels / 240f * WeaponPoseTests.HalfHeight;

    [Fact]
    public void At_rest_no_drawn_part_of_the_axe_covers_the_crosshair()
    {
        var gap = NearestToCrosshair(WeaponPose.MeleeBend(WeaponKind.HuntersAxe, 0f, 0f) * WeaponPose.Blade(0f, 0f, 0f));

        Assert.True(gap > Clearance, $"The axe at rest comes within {gap / WeaponPoseTests.HalfHeight * 240f:0.0} pixels of the crosshair; it must stay {CrosshairClearancePixels} away.");
    }

    [Fact]
    public void Without_the_turn_the_axe_head_covers_the_crosshair_as_it_did_before()
    {
        // The pose before issue #986: scaled and bent like the club, not turned. The measuring is meant to catch that.
        var files = WeaponPose.MeleeModel(WeaponKind.HuntersAxe)!;
        var before = Matrix4x4.CreateScale(files.Scale) * WeaponPose.ClubBend(0f, 0f) * WeaponPose.Blade(0f, 0f, 0f);

        Assert.True(NearestToCrosshair(before) < Clearance);
    }

    [Fact]
    public void The_axe_is_turned_30_degrees_around_its_handle_at_rest()
    {
        var files = WeaponPose.MeleeModel(WeaponKind.HuntersAxe)!;
        Assert.Equal(30f, files.RestTurnDegrees);
        var head = new Vector3(0.05f, 0f, 0.2f);

        var turned = Vector3.Transform(head, WeaponPose.RestTurn(files, 0f));
        var pivot = WeaponPose.ClubBendPivot;
        var angle = MathF.Atan2(turned.Y - pivot.Y, turned.X - pivot.X) - MathF.Atan2(head.Y - pivot.Y, head.X - pivot.X);

        Assert.Equal(30f, MathF.Abs(angle) * 180f / MathF.PI, 0.01f);
        Assert.Equal(head.Z, turned.Z, Tolerance);
    }

    [Fact]
    public void The_other_melee_weapons_are_not_turned()
    {
        foreach (var kind in new[] { WeaponKind.SilverBlade, WeaponKind.Club, WeaponKind.Whip })
        {
            Assert.Equal(Matrix4x4.Identity, WeaponPose.RestTurn(WeaponPose.MeleeModel(kind)!, 0f));
        }
    }

    [Fact]
    public void A_swing_starts_and_ends_exactly_in_the_resting_pose()
    {
        var rest = AxePose(0f);

        AssertSame(rest, AxePose(WeaponPose.SwingCurve(0f)));
        AssertSame(rest, AxePose(WeaponPose.SwingCurve(1f)));
    }

    [Fact]
    public void At_the_height_of_a_swing_the_turn_is_gone()
    {
        var files = WeaponPose.MeleeModel(WeaponKind.HuntersAxe)!;

        AssertSame(Matrix4x4.Identity, WeaponPose.RestTurn(files, 1f));
        AssertSame(Matrix4x4.Identity, WeaponPose.RestTurn(files, 1.06f));
    }

    [Fact]
    public void Through_a_whole_swing_the_pose_never_jumps()
    {
        // Every 1/1000 of the swing (a tick of the axe's swing is about 1/40), the pose moves only a little. The strike's
        // first moments are the steepest (the curve rises 3 per 1 of the strike's quarter): 5 mm at the start, 12 mm at most.
        var last = AxePose(WeaponPose.SwingCurve(0f));
        var corner = new Vector3(0.05f, 0.04f, 0.22f);
        for (var step = 1; step <= 1000; step++)
        {
            var now = AxePose(WeaponPose.SwingCurve(step / 1000f));
            var moved = Vector3.Distance(Vector3.Transform(corner, last), Vector3.Transform(corner, now));
            Assert.True(moved < 0.012f, $"At {step / 1000f:0.000} of the swing the axe jumps {moved:0.0000} m.");
            last = now;
        }
    }

    private static Matrix4x4 AxePose(float swing) =>
        WeaponPose.MeleeBend(WeaponKind.HuntersAxe, swing, 0f) * WeaponPose.Blade(swing, 0f, 0f);

    private static void AssertSame(Matrix4x4 expected, Matrix4x4 actual)
    {
        float[] e = [expected.M11, expected.M12, expected.M13, expected.M21, expected.M22, expected.M23, expected.M31, expected.M32, expected.M33, expected.M41, expected.M42, expected.M43];
        float[] a = [actual.M11, actual.M12, actual.M13, actual.M21, actual.M22, actual.M23, actual.M31, actual.M32, actual.M33, actual.M41, actual.M42, actual.M43];
        for (var i = 0; i < e.Length; i++)
        {
            Assert.Equal(e[i], a[i], Tolerance);
        }
    }

    /// <summary>
    /// How near the crosshair (the line of sight, the middle of the picture) the drawn axe comes, in the tangent plane at
    /// z = 1 (0 when it covers it): each triangle clipped by the near plane, shrunk towards the eye, projected.
    /// </summary>
    private static float NearestToCrosshair(Matrix4x4 pose)
    {
        var best = float.MaxValue;
        var shrink = Matrix4x4.CreateScale(WeaponPose.ShrinkTowardsEye);
        foreach (var (_, pivot, corners, triangles) in WeaponPoseTests.Triangles("hunters_axe.glb"))
        {
            var frame = Matrix4x4.CreateTranslation(pivot) * pose * shrink;
            var placed = corners.Select(corner => Vector3.Transform(corner, frame)).ToArray();
            for (var first = 0; first < triangles.Length; first += 3)
            {
                var drawn = WeaponPoseTests.Clip([placed[triangles[first]], placed[triangles[first + 1]], placed[triangles[first + 2]]], point => point.Z - WeaponPose.NearPlane);
                if (drawn.Length < 3)
                {
                    continue;
                }

                var flat = drawn.Select(point => new Vector2(point.X / point.Z, point.Y / point.Z)).ToArray();
                best = MathF.Min(best, DistanceToPolygon(flat));
            }
        }

        return best;
    }

    // Distance from the origin to a convex polygon (fan of triangles); 0 inside.
    private static float DistanceToPolygon(Vector2[] polygon)
    {
        var inside = false;
        for (var i = 1; i + 1 < polygon.Length; i++)
        {
            inside |= InTriangle(polygon[0], polygon[i], polygon[i + 1]);
        }

        if (inside)
        {
            return 0f;
        }

        var best = float.MaxValue;
        for (var i = 0; i < polygon.Length; i++)
        {
            best = MathF.Min(best, DistanceToSegment(polygon[i], polygon[(i + 1) % polygon.Length]));
        }

        return best;
    }

    private static bool InTriangle(Vector2 a, Vector2 b, Vector2 c)
    {
        var d1 = Cross(a, b);
        var d2 = Cross(b, c);
        var d3 = Cross(c, a);
        return !((d1 < 0f || d2 < 0f || d3 < 0f) && (d1 > 0f || d2 > 0f || d3 > 0f));
    }

    // z of (to - from) x (origin - from)
    private static float Cross(Vector2 from, Vector2 to) => ((to.X - from.X) * -from.Y) - ((to.Y - from.Y) * -from.X);

    private static float DistanceToSegment(Vector2 from, Vector2 to)
    {
        var edge = to - from;
        var t = edge.LengthSquared() < 1e-12f ? 0f : Math.Clamp(Vector2.Dot(-from, edge) / edge.LengthSquared(), 0f, 1f);
        return (from + (edge * t)).Length();
    }
}
