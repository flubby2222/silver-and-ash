using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The club and the whip are held a little higher than the blade and turned a little away from the middle of the picture
/// (issue #1069, the human's pick "S1" of the second round: 14 degrees lift and -4 degrees yaw of the whole pose, arm and
/// weapon together); the blade, the hunter's axe and the shooting weapons stay as they were. Measured on the checked-in
/// models, posed as WeaponView draws them (<see cref="WeaponPose.MeleeBend"/>, <see cref="WeaponPose.MeleeGrip"/>).
/// </summary>
public class MeleeGripPoseTests
{
    private static readonly float[] Phases = [0f, 0.25f, 0.5f, 1f];

    [Theory]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.Whip)]
    public void The_club_and_the_whip_are_held_lifted_and_turned_as_chosen(WeaponKind kind)
    {
        var files = WeaponPose.MeleeModel(kind)!;

        Assert.Equal(14f, files.GripLiftDegrees);
        Assert.Equal(-4f, files.GripYawDegrees);
    }

    [Theory]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.Whip)]
    public void From_the_hit_on_the_club_and_the_whip_are_held_as_the_blade_is_so_they_strike_what_the_crosshair_is_on(WeaponKind kind)
    {
        // The turn belongs to the rest pose: at the height of the swing and in its overshoot it is gone (issue #1069,
        // review: the whip's tip lay 9.7 degrees beside the view's axis at the hit when the turn held there).
        foreach (var swing in (float[])[1f, 1.02f, 1.05f])
        {
            foreach (var windUp in Phases)
            {
                Assert.Equal(WeaponPose.Blade(swing, windUp, 0.001f), WeaponPose.MeleeGrip(kind, swing, windUp, 0.001f));
            }
        }

        Assert.Equal(0f, WeaponPose.GripHold(1f));
        Assert.Equal(0f, WeaponPose.GripHold(1.05f));
    }

    [Fact]
    public void At_rest_and_in_the_dip_past_rest_the_whole_turn_is_held_and_it_fades_out_evenly_with_the_swing()
    {
        Assert.Equal(1f, WeaponPose.GripHold(0f));
        Assert.Equal(1f, WeaponPose.GripHold(-0.04f));
        var holds = Enumerable.Range(0, 101).Select(step => WeaponPose.GripHold(step / 100f)).ToList();
        Assert.Equal(holds.OrderDescending(), holds);
        Assert.Equal(0.5f, WeaponPose.GripHold(0.5f), 1e-5f);
    }

    [Theory]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.Whip)]
    public void The_turn_fades_out_without_a_jump_a_point_of_the_weapon_moves_no_more_than_a_little_extra_per_percent_of_the_swing(WeaponKind kind)
    {
        var head = new Vector3(0f, 0f, 0.3f);
        for (var step = 0; step < 100; step++)
        {
            var (a, b) = (step / 100f, (step + 1) / 100f);
            var drawn = Vector3.Distance(Vector3.Transform(head, WeaponPose.MeleeGrip(kind, a, 0f, 0f)), Vector3.Transform(head, WeaponPose.MeleeGrip(kind, b, 0f, 0f)));
            var plain = Vector3.Distance(Vector3.Transform(head, WeaponPose.Blade(a, 0f, 0f)), Vector3.Transform(head, WeaponPose.Blade(b, 0f, 0f)));
            Assert.True(drawn <= plain + 0.002f, $"{kind}, swing {a:0.00}: a point moves {drawn:0.0000} m, {plain:0.0000} m without the turn.");
        }
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.HuntersAxe)]
    public void The_blade_and_the_axe_keep_the_grip_of_the_blade_in_every_phase(WeaponKind kind)
    {
        foreach (var swing in Phases)
        {
            foreach (var windUp in Phases)
            {
                Assert.Equal(WeaponPose.Blade(swing, windUp, 0.002f), WeaponPose.MeleeGrip(kind, swing, windUp, 0.002f));
            }
        }
    }

    [Theory]
    [InlineData(WeaponKind.Club, "club.glb")]
    [InlineData(WeaponKind.Whip, "whip_rest.glb")]
    public void At_rest_the_club_and_the_whip_stand_steeper_in_the_picture_than_the_blade_grip_would_hold_them(WeaponKind kind, string file)
    {
        var before = AxisDegreesFromUpright(file, WeaponPose.MeleeBend(kind, 0f, 0f) * WeaponPose.Blade(0f, 0f, 0f));
        var now = AxisDegreesFromUpright(file, WeaponPose.MeleeBend(kind, 0f, 0f) * WeaponPose.MeleeGrip(kind, 0f, 0f, 0f));

        Assert.True(before - now >= 8f, $"{kind}: the axis stands {before:0.0} degrees from upright with the blade's grip and {now:0.0} with its own; it must be at least 8 degrees steeper.");
    }

    /// <summary>The principal axis of the weapon's first part, projected on the picture, in degrees from upright.</summary>
    private static float AxisDegreesFromUpright(string file, Matrix4x4 pose)
    {
        var (_, pivot, corners, _) = WeaponPoseTests.Triangles(file).First();
        var frame = Matrix4x4.CreateTranslation(pivot) * pose * Matrix4x4.CreateScale(WeaponPose.ShrinkTowardsEye);
        var flat = corners.Select(corner => Vector3.Transform(corner, frame)).Where(point => point.Z > WeaponPose.NearPlane)
            .Select(point => new Vector2(point.X / point.Z, point.Y / point.Z)).ToArray();
        var mean = new Vector2(flat.Average(p => p.X), flat.Average(p => p.Y));
        var (sxx, syy, sxy) = (0f, 0f, 0f);
        foreach (var p in flat)
        {
            var d = p - mean;
            (sxx, syy, sxy) = (sxx + (d.X * d.X), syy + (d.Y * d.Y), sxy + (d.X * d.Y));
        }

        var angleFromX = 0.5f * MathF.Atan2(2f * sxy, sxx - syy);
        var fromUpright = MathF.Abs((angleFromX * 180f / MathF.PI) - 90f);
        return MathF.Min(fromUpright, 180f - fromUpright);
    }
}
