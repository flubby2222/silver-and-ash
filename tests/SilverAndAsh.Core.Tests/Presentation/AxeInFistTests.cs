using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using Xunit.Abstractions;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The hunter's axe in the closed fist (issue #1541; the hand of issue #1064): what it leaves free of the picture at rest, that a
/// swing starts and ends there, and that fist, weapon and sleeve stay one arm in every pose of the strike. Measured on the
/// checked-in models, posed as WeaponView draws them (<see cref="DrawnAxe"/>).
/// </summary>
public class AxeInFistTests(ITestOutputHelper output)
{
    // The furthest the sleeve or its forearm may turn in 1/1000 of the swing (degrees); a tick is about 30 of them.
    private const float MaxDegreesAtOnce = 3f;

    private const float Tolerance = 0.0001f;

    // The crosshair sits in the middle of the picture, a few pixels wide. Kept free by this radius in pixels of the
    // 480-line picture (the HUD's crosshair is far smaller; the rest is room for bob and sway).
    private const float CrosshairClearancePixels = 12f;

    // How far the cuff's mouth may slip from where it closes round the fist's wrist (metres; the limit of issue #1097).
    private const float MaxMouthSlip = 0.020f;

    private static readonly float Clearance = CrosshairClearancePixels / 240f * WeaponPoseTests.HalfHeight;

    [Fact]
    public void At_rest_no_drawn_part_of_the_axe_covers_the_crosshair()
    {
        var gap = DrawnAxe.NearestToCrosshair(DrawnAxe.Axe(AxeStrike.Rest));

        Assert.True(gap > Clearance, $"The axe at rest comes within {gap / WeaponPoseTests.HalfHeight * 240f:0.0} pixels of the crosshair; it must stay {CrosshairClearancePixels} away.");
    }

    [Fact]
    public void On_the_clubs_grip_the_axe_head_covers_the_crosshair()
    {
        // The pose before issue #986: bent like the club, not turned. The measuring is meant to catch that.
        var before = Matrix4x4.CreateScale(0.835f) * WeaponPose.ClubBend(0f, 0f) * WeaponPose.Blade(0f, 0f, 0f);

        Assert.True(DrawnAxe.NearestToCrosshair(before) < Clearance);
    }

    [Theory]
    [InlineData(0.25f)]
    [InlineData(0.5f)]
    [InlineData(0.75f)]
    [InlineData(1f)]
    public void Drawn_back_the_axe_does_not_cover_the_crosshair_either(float windUp)
    {
        var strike = new AxeStrike();
        strike.Step(1f, windUp);
        var gap = DrawnAxe.NearestToCrosshair(DrawnAxe.Axe(strike.Pose));

        Assert.True(gap > Clearance, $"The wound-up axe comes within {gap / WeaponPoseTests.HalfHeight * 240f:0.0} pixels of the crosshair; it must stay {CrosshairClearancePixels} away.");
    }

    [Fact]
    public void At_rest_the_axe_is_not_cut_off_at_the_top_edge_of_the_picture()
    {
        // Round 5 of issue #986 ("the axe has to go further forward"); pulled nearer to the eye it is cut off.
        var over = DrawnAxe.OverTheTopEdge(DrawnAxe.Axe(AxeStrike.Rest));
        var near = AxeStrike.Rest with { Hand = AxeStrike.Rest.Hand - new Vector3(0f, 0f, 0.25f) };

        Assert.True(over < 120f, $"The axe at rest reaches {over:0.0} pixels over the top edge of the 480-line picture.");
        Assert.True(DrawnAxe.OverTheTopEdge(DrawnAxe.Axe(near)) > 120f);
    }

    [Fact]
    public void At_rest_the_axe_stays_clear_of_the_middle_column_of_the_picture()
    {
        // Round 6 of issue #986 ("the axe reaches too far into the middle of the picture"); held further in it hangs across.
        var near = DrawnAxe.NearestToMiddleColumn(DrawnAxe.Axe(AxeStrike.Rest));
        var inward = AxeStrike.Rest with { Hand = AxeStrike.Rest.Hand + new Vector3(0.10f, 0f, 0f) };

        Assert.True(near >= 50f, $"The axe at rest comes within {near:0.0} pixels of the middle line; it must stay 50 away.");
        Assert.True(DrawnAxe.NearestToMiddleColumn(DrawnAxe.Axe(inward)) < 5f);
    }

    [Fact]
    public void At_rest_the_axe_stands_head_up_over_the_fist_on_the_left()
    {
        // Rounds 1 and 4 of issue #986 were refused as turned the wrong way and hanging down (camera space, +x right, +y up).
        var axe = DrawnAxe.Axe(AxeStrike.Rest);
        var placed = WeaponPoseTests.Triangles("hunters_axe.glb")
            .SelectMany(part => part.Corners.Select(corner => Vector3.Transform(corner + part.Pivot, axe)))
            .ToArray();
        var fist = Vector3.Transform(Vector3.Zero, axe);

        Assert.True(placed.Max(corner => corner.Y) > fist.Y + 0.15f, "The head should stand over the fist.");
        Assert.True(fist.X < -0.05f, "The fist should be on the left.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_swing_starts_and_ends_exactly_in_the_resting_pose(bool lands)
    {
        var strike = DrawnAxe.Begun(0f, lands);
        foreach (var swing in (float[])[0f, 0.99999f, 1f])
        {
            strike.Step(swing, 0f);
            AssertSame(DrawnAxe.Axe(AxeStrike.Rest), DrawnAxe.Axe(strike.Pose));
        }
    }

    [Theory]
    [InlineData(0f, false)]
    [InlineData(0f, true)]
    [InlineData(1f, false)]
    [InlineData(1f, true)]
    public void Through_a_whole_swing_the_pose_never_jumps(float windUp, bool lands)
    {
        // Every 1/1000 of the swing (a tick of the axe's swing is about 1/34), the pose moves only a little.
        var strike = DrawnAxe.Begun(windUp, lands);
        strike.Step(0f, windUp);
        var last = DrawnAxe.Axe(strike.Pose);
        var corner = new Vector3(0.05f, 0.04f, 0.22f);
        for (var step = 1; step <= 1000; step++)
        {
            strike.Step(step / 1000f, 0f);
            var now = DrawnAxe.Axe(strike.Pose);
            var moved = Vector3.Distance(Vector3.Transform(corner, last), Vector3.Transform(corner, now));
            Assert.True(moved < 0.012f, $"At {step / 1000f:0.000} of the swing the axe jumps {moved:0.0000} m.");
            last = now;
        }
    }

    [Theory]
    [InlineData(0f, false)]
    [InlineData(0f, true)]
    [InlineData(0.5f, false)]
    [InlineData(0.5f, true)]
    [InlineData(1f, false)]
    [InlineData(1f, true)]
    public void Through_a_whole_swing_neither_the_sleeve_nor_the_forearm_jumps(float windUp, bool lands)
    {
        // As the test above, for the arm behind the fist: no direction of it turns by more than a little at once, and it stays on the way.
        var strike = DrawnAxe.Begun(windUp, lands);
        strike.Step(0f, windUp);
        var last = DrawnAxe.Arm(strike.Pose);
        var (sleeve, forearm, slid) = (0f, 0f, 0f);
        for (var step = 1; step <= 1000; step++)
        {
            strike.Step(step / 1000f, 0f);
            var now = DrawnAxe.Arm(strike.Pose);
            sleeve = MathF.Max(sleeve, Turned(last.Sleeve, now.Sleeve));
            forearm = MathF.Max(forearm, Turned(last.Forearm, now.Forearm));
            slid = MathF.Max(slid, Vector3.Distance(last.Sleeve.Translation, now.Sleeve.Translation));
            last = now;
        }

        output.WriteLine($"sleeve {sleeve:0.00} degrees, {slid * 1000f:0.0} mm, forearm {forearm:0.00} degrees");
        Assert.True(sleeve <= MaxDegreesAtOnce, $"The sleeve turns {sleeve:0.00} degrees at once.");
        Assert.True(forearm <= MaxDegreesAtOnce, $"The forearm turns {forearm:0.00} degrees at once.");
        Assert.True(slid < 0.012f, $"The sleeve jumps {slid:0.0000} m.");
    }

    private static float Turned(Matrix4x4 before, Matrix4x4 now) =>
        ((Vector3[])[Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ]).Max(direction =>
            Degrees(Vector3.TransformNormal(direction, before), Vector3.TransformNormal(direction, now)));

    [Theory]
    [InlineData(0f, false)]
    [InlineData(0f, true)]
    [InlineData(0.25f, false)]
    [InlineData(0.25f, true)]
    [InlineData(0.5f, false)]
    [InlineData(0.5f, true)]
    [InlineData(0.75f, false)]
    [InlineData(0.75f, true)]
    [InlineData(1f, false)]
    [InlineData(1f, true)]
    public void Through_every_strike_the_cuffs_mouth_stays_round_the_wrist_and_no_joint_breaks(float windUp, bool lands)
    {
        var mouth = MouthMiddle();
        var strike = DrawnAxe.Begun(windUp, lands);
        var (slip, wrist, forearm) = (0f, 0f, 0f);
        foreach (var (step, tremble) in Enumerable.Range(-1, 338).SelectMany(step => new[] { -0.0012f, 0f, 0.0012f }.Select(tremble => (step, tremble))))
        {
            // First still drawn back (step -1), then through the swing.
            strike.Step(step < 0 ? 1f : step / 336f, step < 0 ? windUp : 0f);
            var arm = FistGrip.Hold(strike.Pose, AxeStrike.Rest, tremble, DrawnAxe.ForearmPivot);
            slip = MathF.Max(slip, Vector3.Distance(Vector3.Transform(mouth, arm.Sleeve), Vector3.Transform(mouth, arm.Unit)));
            wrist = MathF.Max(wrist, Degrees(Vector3.TransformNormal(Vector3.UnitZ, arm.Sleeve), Vector3.TransformNormal(Vector3.UnitZ, arm.Unit)));
            forearm = MathF.Max(forearm, Degrees(Vector3.TransformNormal(Vector3.UnitZ, arm.Forearm), Vector3.UnitZ));
        }

        output.WriteLine($"mouth {slip * 1000f:0.0} mm, wrist {wrist:0.0} degrees, forearm {forearm:0.0} degrees");
        Assert.True(slip <= MaxMouthSlip, $"The cuff's mouth slips {slip * 1000f:0.0} mm off the wrist.");
        Assert.True(wrist > 10f, "The wrist does not bend at all; the test has nothing to check.");
        Assert.True(wrist <= FistGrip.WristStopDegrees + 0.01f && forearm <= FistGrip.ForearmStopDegrees + 0.01f, $"wrist {wrist:0.0}, forearm {forearm:0.0} degrees");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Everything_drawn_of_the_axe_the_fist_and_the_sleeve_stays_within_reach_and_the_near_plane_cuts_no_axe_open(bool lands)
    {
        var shrink = Matrix4x4.CreateScale(WeaponPose.ShrinkTowardsEye);
        foreach (var windUp in (float[])[0f, 0.25f, 0.5f, 0.75f, 1f])
        {
            var strike = DrawnAxe.Begun(windUp, lands);
            for (var step = -1; step <= 68; step++)
            {
                strike.Step(step < 0 ? 1f : step / 68f, step < 0 ? windUp : 0f);
                var arm = DrawnAxe.Arm(strike.Pose);
                var axe = DrawnAxe.Axe(strike.Pose);
                WeaponPoseTests.AssertWithinReach("hunters_axe.glb", axe, _ => Matrix4x4.Identity);
                WeaponPoseTests.AssertWithinReach(FistGrip.HandFile, FistGrip.FistInSleeve * arm.Unit, _ => Matrix4x4.Identity);
                WeaponPoseTests.AssertWithinReach(FistGrip.SleeveFile, arm.Sleeve, part => part == WeaponPose.Forearm ? arm.Forearm : Matrix4x4.Identity);

                var nearest = WeaponPoseTests.Triangles("hunters_axe.glb")
                    .SelectMany(part => part.Corners.Select(corner => Vector3.Transform(corner + part.Pivot, axe * shrink).Z))
                    .Min();
                Assert.True(nearest > WeaponPose.NearPlane, $"wind-up {windUp}, step {step}: the axe comes {nearest:0.0000} m near the eye.");
            }
        }
    }

    [Fact]
    public void The_axe_runs_through_the_closed_fist()
    {
        // The haft (the file's z axis) enters the fist on one side and leaves it on the other: fist corners all round it.
        var fist = WeaponPoseTests.Triangles(FistGrip.HandFile).Single(part => part.Name == FistGrip.Fist);
        var corners = fist.Corners.Select(corner => corner + fist.Pivot).ToArray();
        var quadrants = corners.Select(corner => (corner.X > 0f, corner.Y > 0f)).Distinct().Count();
        var haft = WeaponPoseTests.Triangles("hunters_axe.glb").SelectMany(part => part.Corners.Select(corner => corner.Z + part.Pivot.Z)).ToArray();

        Assert.Equal(4, quadrants);
        Assert.True(haft.Min() < corners.Min(corner => corner.Z) && haft.Max() > corners.Max(corner => corner.Z));
    }

    // The middle of the front ring of the cuff (its front 1 cm), in the sleeve's file.
    private static Vector3 MouthMiddle()
    {
        var (_, pivot, corners, _) = WeaponPoseTests.Triangles(FistGrip.SleeveFile).Single(part => part.Name == WeaponPose.Cuff);
        var placed = corners.Select(corner => corner + pivot).Distinct().ToArray();
        var front = placed.Max(corner => corner.Z);
        var ring = placed.Where(corner => corner.Z > front - 0.01f).ToArray();
        return ring.Aggregate(Vector3.Zero, (sum, corner) => sum + corner) / ring.Length;
    }

    private static float Degrees(Vector3 a, Vector3 b) =>
        MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(a), Vector3.Normalize(b)), -1f, 1f)) * 180f / MathF.PI;

    private static void AssertSame(Matrix4x4 expected, Matrix4x4 actual)
    {
        float[] e = [expected.M11, expected.M12, expected.M13, expected.M21, expected.M22, expected.M23, expected.M31, expected.M32, expected.M33, expected.M41, expected.M42, expected.M43];
        float[] a = [actual.M11, actual.M12, actual.M13, actual.M21, actual.M22, actual.M23, actual.M31, actual.M32, actual.M33, actual.M41, actual.M42, actual.M43];
        for (var i = 0; i < e.Length; i++)
        {
            Assert.Equal(e[i], a[i], Tolerance);
        }
    }
}
