using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The hunter's axe at rest is turned 55 degrees to the right around the axis of its cuff, bent less upwards and finally
/// raised 90 degrees about the grip, as held upright in the fist, pushed 0.20 m forward and 0.05 m outward and turned 12 degrees about the grip towards the forearm (issue #986, rounds 1 to 7), so its head no longer hangs
/// across the crosshair in the middle of the picture; a swing starts from that pose and ends in it again. Measured on the checked-in model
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
    public void Fully_wound_up_for_a_charged_swing_the_axe_does_not_cover_the_crosshair_either()
    {
        // The pose a charged swing is let go from (the photo scene axe-charged-release shows its first moments): the
        // turn does not fade with the wind-up, only with the swing.
        var gap = NearestToCrosshair(WeaponPose.MeleeBend(WeaponKind.HuntersAxe, 0f, 1f) * WeaponPose.Blade(0f, 1f, 0f));

        Assert.True(gap > Clearance, $"The wound-up axe comes within {gap / WeaponPoseTests.HalfHeight * 240f:0.0} pixels of the crosshair; it must stay {CrosshairClearancePixels} away.");
    }

    [Fact]
    public void Turned_to_the_right_alone_the_axe_leans_towards_the_crosshair_and_covers_it()
    {
        // Round 2 of issue #986: only the 55-degree roll, without the lower bend and the outward turn, still hung the
        // head across the crosshair ("the axe is tilted towards the crosshair"). The two extra turns are what free it.
        var files = WeaponPose.MeleeModel(WeaponKind.HuntersAxe)!;
        var rollOnly = files with { RestLowerDegrees = 0f, RestOutwardDegrees = 0f, RestRaiseDegrees = 0f, RestForwardMetres = 0f, RestSideMetres = 0f, RestGripRollDegrees = 0f };
        var pose = Matrix4x4.CreateScale(files.Scale) * WeaponPose.ClubBend(0f, 0f) * WeaponPose.RestTurn(rollOnly, 0f) * WeaponPose.Blade(0f, 0f, 0f);

        Assert.True(NearestToCrosshair(pose) < Clearance);
    }

    [Fact]
    public void At_rest_the_axe_is_turned_55_degrees_to_the_right_around_the_cuff_axis_with_the_sign_checked()
    {
        var files = WeaponPose.MeleeModel(WeaponKind.HuntersAxe)!;
        Assert.Equal(55f, files.RestTurnDegrees);
        Assert.Equal(25f, files.RestLowerDegrees);
        Assert.Equal(10f, files.RestOutwardDegrees);
        Assert.Equal(90f, files.RestRaiseDegrees);
        Assert.Equal(0.20f, files.RestForwardMetres);
        Assert.Equal(0.05f, files.RestSideMetres);
        Assert.Equal(-12f, files.RestGripRollDegrees);
        Assert.Equal(0f, files.RestGripPitchDegrees);

        // File space: first the lower bend (around x), then the outward turn (around y), then the roll, counter-clockwise
        // seen from +z (a point on +x goes towards +y); all around the axis through the pivot.
        var pivot = WeaponPose.ClubBendPivot;
        var expected = Matrix4x4.CreateTranslation(-pivot) *
            Matrix4x4.CreateRotationX(25f * MathF.PI / 180f) *
            Matrix4x4.CreateRotationY(10f * MathF.PI / 180f) *
            Matrix4x4.CreateRotationZ(55f * MathF.PI / 180f) *
            Matrix4x4.CreateTranslation(pivot) *
            Matrix4x4.CreateRotationX(-90f * MathF.PI / 180f) *
            Matrix4x4.CreateRotationZ(-12f * MathF.PI / 180f) *
            Matrix4x4.CreateTranslation(0.05f, -0.05f * MathF.Tan(20f * MathF.PI / 180f), 0.20f);
        AssertSame(expected, WeaponPose.RestTurn(files, 0f));

        // The roll alone: a point on the cuff's axis stays, a point beside it turns by +55 (signed, not just its size).
        var rollOnly = files with { RestLowerDegrees = 0f, RestOutwardDegrees = 0f, RestRaiseDegrees = 0f, RestForwardMetres = 0f, RestSideMetres = 0f, RestGripRollDegrees = 0f };
        var onAxis = pivot + new Vector3(0f, 0f, 0.1f);
        Assert.Equal(0f, Vector3.Distance(onAxis, Vector3.Transform(onAxis, WeaponPose.RestTurn(rollOnly, 0f))), Tolerance);
        var beside = pivot + new Vector3(0.05f, 0f, 0.2f);
        var turned = Vector3.Transform(beside, WeaponPose.RestTurn(rollOnly, 0f));
        var angle = MathF.Atan2(turned.Y - pivot.Y, turned.X - pivot.X) - MathF.Atan2(beside.Y - pivot.Y, beside.X - pivot.X);
        Assert.Equal(55f, angle * 180f / MathF.PI, 0.01f);
        Assert.Equal(beside.Z, turned.Z, Tolerance);
    }

    [Fact]
    public void The_axe_blade_swings_to_the_right_in_the_picture_not_to_the_left()
    {
        // Seen from the player (camera space, +x right): the axe's middle (the mean of its corners) lies further right with
        // the turn than with the same turn the other way round (round 1 of issue #986 was refused as "turned the wrong way").
        var files = WeaponPose.MeleeModel(WeaponKind.HuntersAxe)!;
        var otherWay = files with { RestTurnDegrees = -files.RestTurnDegrees };
        var corners = WeaponPoseTests.Triangles("hunters_axe.glb")
            .SelectMany(part => part.Corners.Select(corner => corner + part.Pivot))
            .ToArray();

        float MiddleX(MeleeModelFiles pose) => corners
            .Select(corner => Vector3.Transform(corner, Matrix4x4.CreateScale(files.Scale) * WeaponPose.ClubBend(0f, 0f) * WeaponPose.RestTurn(pose, 0f) * WeaponPose.Blade(0f, 0f, 0f)).X)
            .Average();

        Assert.True(MiddleX(files) > MiddleX(otherWay) + 0.02f, $"The axe should lean to the right: {MiddleX(otherWay):0.000} (other way) -> {MiddleX(files):0.000}.");
    }

    [Fact]
    public void Raised_the_axe_stands_up_in_the_picture_head_up_not_head_down()
    {
        // Round 4 of issue #986 ("angle it 90 degrees upwards, as if held in the fist"): the axe's middle (the mean of its
        // corners, camera space, +y up) lies higher with the raise than without it, and than with the raise the other way.
        var files = WeaponPose.MeleeModel(WeaponKind.HuntersAxe)!;
        var corners = WeaponPoseTests.Triangles("hunters_axe.glb")
            .SelectMany(part => part.Corners.Select(corner => corner + part.Pivot))
            .ToArray();

        float MiddleY(MeleeModelFiles pose) => corners
            .Select(corner => Vector3.Transform(corner, Matrix4x4.CreateScale(files.Scale) * WeaponPose.ClubBend(0f, 0f) * WeaponPose.RestTurn(pose, 0f) * WeaponPose.Blade(0f, 0f, 0f)).Y)
            .Average();

        var flat = MiddleY(files with { RestRaiseDegrees = 0f, RestForwardMetres = 0f, RestSideMetres = 0f });
        var other = MiddleY(files with { RestRaiseDegrees = -files.RestRaiseDegrees });
        Assert.True(MiddleY(files) > flat + 0.02f && MiddleY(files) > other + 0.02f, $"The raised axe should stand higher: {other:0.000} (other way), {flat:0.000} (flat) -> {MiddleY(files):0.000}.");
    }

    [Fact]
    public void At_rest_only_the_tip_of_the_axe_spike_reaches_over_the_top_edge_of_the_picture()
    {
        // Round 5 of issue #986 ("the axe has to go further forward"): pushed forward the axe stands smaller; its head is no
        // longer cut off at the top edge, only the spike on top still is (118 pixels at 0.20 m with the grip turn of round 7; 97 before it; 0.30 m would free it, but
        // then the axe comes 3 mm past the reach of FirstPersonReachTests).
        var over = OverTheTopEdge(WeaponPose.MeleeBend(WeaponKind.HuntersAxe, 0f, 0f) * WeaponPose.Blade(0f, 0f, 0f));

        Assert.True(over < 120f, $"The axe at rest reaches {over:0.0} pixels over the top edge of the 480-line picture.");
    }

    [Fact]
    public void Without_the_push_forward_the_axe_head_is_cut_off_at_the_top_edge()
    {
        var files = WeaponPose.MeleeModel(WeaponKind.HuntersAxe)!;
        var pose = Matrix4x4.CreateScale(files.Scale) * WeaponPose.ClubBend(0f, 0f) * WeaponPose.RestTurn(files with { RestForwardMetres = 0f, RestSideMetres = 0f }, 0f) * WeaponPose.Blade(0f, 0f, 0f);

        Assert.True(OverTheTopEdge(pose) > 1000f);
    }

    [Fact]
    public void The_push_goes_away_from_the_eye_not_towards_it()
    {
        // Sign check: the mean depth (camera z, +z away from the eye) of the axe grows with the push, and is smaller with
        // the push the other way round.
        var files = WeaponPose.MeleeModel(WeaponKind.HuntersAxe)!;
        var corners = WeaponPoseTests.Triangles("hunters_axe.glb")
            .SelectMany(part => part.Corners.Select(corner => corner + part.Pivot))
            .ToArray();

        float MiddleZ(MeleeModelFiles pose) => corners
            .Select(corner => Vector3.Transform(corner, Matrix4x4.CreateScale(files.Scale) * WeaponPose.ClubBend(0f, 0f) * WeaponPose.RestTurn(pose, 0f) * WeaponPose.Blade(0f, 0f, 0f)).Z)
            .Average();

        var none = MiddleZ(files with { RestForwardMetres = 0f, RestSideMetres = 0f });
        var other = MiddleZ(files with { RestForwardMetres = -files.RestForwardMetres });
        Assert.Equal(none + files.RestForwardMetres, MiddleZ(files), 0.001f);
        Assert.True(MiddleZ(files) > none && none > other);
    }

    [Fact]
    public void At_rest_the_axe_stays_clear_of_the_middle_column_of_the_picture()
    {
        // Round 6 of issue #986 ("the axe reaches too far into the middle of the picture"): the nearest drawn point of the
        // axe is at least 50 pixels (of the 480-line picture) left of the middle line (measured with the accepted grip turn of 12 degrees: 61.4; the limit is about 80 percent of it).
        var near = NearestToMiddleColumn(WeaponPose.MeleeBend(WeaponKind.HuntersAxe, 0f, 0f) * WeaponPose.Blade(0f, 0f, 0f));

        Assert.True(near >= 50f, $"The axe at rest comes within {near:0.0} pixels of the middle line; it must stay 50 away.");
    }

    [Fact]
    public void Without_the_push_outward_the_axe_hangs_across_the_middle_column()
    {
        var files = WeaponPose.MeleeModel(WeaponKind.HuntersAxe)!;
        var pose = Matrix4x4.CreateScale(files.Scale) * WeaponPose.ClubBend(0f, 0f) * WeaponPose.RestTurn(files with { RestSideMetres = 0f, RestGripRollDegrees = 0f }, 0f) * WeaponPose.Blade(0f, 0f, 0f);

        Assert.True(NearestToMiddleColumn(pose) < 5f);
    }

    [Fact]
    public void The_push_outward_goes_to_the_left_in_the_picture_not_to_the_right()
    {
        // Sign check (camera space, +x right): the axe's middle lies further left with the push than without, and without
        // it further left than with the push the other way round; it also stays at the same height (the push follows the roll).
        var files = WeaponPose.MeleeModel(WeaponKind.HuntersAxe)!;
        var corners = WeaponPoseTests.Triangles("hunters_axe.glb")
            .SelectMany(part => part.Corners.Select(corner => corner + part.Pivot))
            .ToArray();

        Vector3 Middle(MeleeModelFiles pose) => corners
            .Select(corner => Vector3.Transform(corner, Matrix4x4.CreateScale(files.Scale) * WeaponPose.ClubBend(0f, 0f) * WeaponPose.RestTurn(pose, 0f) * WeaponPose.Blade(0f, 0f, 0f)))
            .Aggregate(Vector3.Zero, (sum, point) => sum + point) / corners.Length;

        var none = Middle(files with { RestSideMetres = 0f });
        var other = Middle(files with { RestSideMetres = -files.RestSideMetres });
        var pushed = Middle(files);
        Assert.True(pushed.X < none.X - 0.03f && none.X < other.X - 0.03f, $"The axe should move left: {other.X:0.000} (other way), {none.X:0.000} (none) -> {pushed.X:0.000}.");
        Assert.Equal(none.Y, pushed.Y, 0.005f);
    }

    [Fact]
    public void The_grip_turn_leans_the_haft_to_the_left_in_the_picture_about_the_grip_not_about_the_model_origin()
    {
        // Round 7 of issue #986 ("the grip is not in line with where the hand would be"): the head (the highest point of the
        // axe, camera space, +x right) lies further left with the grip turn than without, and without it further left than with
        // the turn the other way round.
        var files = WeaponPose.MeleeModel(WeaponKind.HuntersAxe)!;
        Assert.True(files.RestGripRollDegrees < 0f);
        var corners = WeaponPoseTests.Triangles("hunters_axe.glb")
            .SelectMany(part => part.Corners.Select(corner => corner + part.Pivot))
            .ToArray();

        float TopX(MeleeModelFiles pose)
        {
            var placed = corners.Select(corner => Vector3.Transform(corner, Matrix4x4.CreateScale(files.Scale) * WeaponPose.ClubBend(0f, 0f) * WeaponPose.RestTurn(pose, 0f) * WeaponPose.Blade(0f, 0f, 0f))).ToArray();
            return placed.MaxBy(point => point.Y).X;
        }

        var none = TopX(files with { RestGripRollDegrees = 0f });
        var other = TopX(files with { RestGripRollDegrees = -files.RestGripRollDegrees });
        Assert.True(TopX(files) < none - 0.02f && none < other - 0.02f, $"The haft should lean left: {other:0.000} (other way), {none:0.000} (none) -> {TopX(files):0.000}.");

        // The grip point (the fixed point of the turns before it) stays put; a point beside it moves.
        var before = files with { RestGripRollDegrees = 0f, RestGripPitchDegrees = 0f, RestSideMetres = 0f, RestForwardMetres = 0f };
        Matrix4x4.Invert(WeaponPose.RestTurn(before, 0f), out var undo);
        var grip = Vector3.Transform(WeaponPose.AxeRaisePivot, undo);
        var plain = WeaponPose.RestTurn(files with { RestGripRollDegrees = 0f }, 0f);
        var turned = WeaponPose.RestTurn(files, 0f);
        Assert.Equal(0f, Vector3.Distance(Vector3.Transform(grip, plain), Vector3.Transform(grip, turned)), 0.0005f);
        var beside = grip + new Vector3(0f, 0.2f, 0f);
        Assert.True(Vector3.Distance(Vector3.Transform(beside, plain), Vector3.Transform(beside, turned)) > 0.02f);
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

    /// <summary>
    /// How many pixels of the 480-line picture the drawn axe reaches over the top edge (0 when none does): the highest
    /// projected point of the triangles clipped by the near plane.
    /// </summary>
    private static float OverTheTopEdge(Matrix4x4 pose)
    {
        var top = float.MinValue;
        var shrink = Matrix4x4.CreateScale(WeaponPose.ShrinkTowardsEye);
        foreach (var (_, pivot, corners, triangles) in WeaponPoseTests.Triangles("hunters_axe.glb"))
        {
            var frame = Matrix4x4.CreateTranslation(pivot) * pose * shrink;
            var placed = corners.Select(corner => Vector3.Transform(corner, frame)).ToArray();
            for (var first = 0; first < triangles.Length; first += 3)
            {
                var drawn = WeaponPoseTests.Clip([placed[triangles[first]], placed[triangles[first + 1]], placed[triangles[first + 2]]], point => point.Z - WeaponPose.NearPlane);
                foreach (var point in drawn)
                {
                    top = MathF.Max(top, point.Y / point.Z);
                }
            }
        }

        return MathF.Max(0f, (top / WeaponPoseTests.HalfHeight - 1f) * 240f);
    }

    /// <summary>
    /// The smallest horizontal distance in pixels of the 480-line picture between the middle line and any drawn triangle of
    /// the axe (0 when one crosses it), triangles that lie wholly below the picture left out.
    /// </summary>
    private static float NearestToMiddleColumn(Matrix4x4 pose)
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
                if (drawn.Length < 3 || drawn.Max(point => point.Y / point.Z) < -WeaponPoseTests.HalfHeight)
                {
                    continue;
                }

                var left = drawn.Min(point => point.X / point.Z);
                var right = drawn.Max(point => point.X / point.Z);
                best = MathF.Min(best, left <= 0f && right >= 0f ? 0f : MathF.Min(MathF.Abs(left), MathF.Abs(right)));
            }
        }

        return best / WeaponPoseTests.HalfHeight * 240f;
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
