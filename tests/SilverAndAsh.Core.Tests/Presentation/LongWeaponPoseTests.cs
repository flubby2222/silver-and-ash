using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The rifle and the blunderbuss in the hand (issue #859): the parts of their files and the resting posture, checked on the
/// checked-in files. That everything drawn stays within <see cref="WeaponPose.Reach"/> of the eyes while walking, turning,
/// jumping and shooting is checked in the real flow of play (<see cref="FirstPersonReachTests"/>,
/// <see cref="LongWeaponRealMotionTests"/>, issue #881).
/// </summary>
public class LongWeaponPoseTests
{
    public static TheoryData<WeaponKind> Weapons => new(LongWeaponPose.Kinds);

    [Theory]
    [MemberData(nameof(Weapons))]
    public void The_file_has_the_two_parts_of_the_rig(WeaponKind kind)
    {
        Assert.Equal(
            LongWeaponPose.Parts.Select(part => part.Name).Order(),
            WeaponPoseTests.Triangles(LongWeaponPose.Hold(kind)!.File).Select(part => part.Name).Order());
    }

    [Fact]
    public void Only_the_rifle_and_the_blunderbuss_have_a_hold()
    {
        Assert.Equal([WeaponKind.Rifle, WeaponKind.Blunderbuss], LongWeaponPose.Kinds.Order());
        Assert.Null(LongWeaponPose.Hold(WeaponKind.Pistol));
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void The_weapon_rests_on_the_right_with_its_barrel_ahead_and_leaning_to_the_middle(WeaponKind kind)
    {
        var hold = LongWeaponPose.Hold(kind)!;
        var origin = Vector3.Transform(Vector3.Zero, LongWeaponPose.Hand(kind));
        var muzzle = Vector3.Transform(new Vector3(0f, 0f, 0.3f), LongWeaponPose.Weapon(kind));
        var seat = Vector3.Transform(Vector3.Zero, LongWeaponPose.Weapon(kind));

        Assert.Equal(hold.Grip, origin, new VectorComparer());
        Assert.True(muzzle.Z > seat.Z + 0.2f, "The barrel points ahead, along the line of sight.");
        Assert.True(muzzle.Y > seat.Y, "The muzzle is lifted a little.");
    }

    [Fact]
    public void The_rifle_is_held_30_millimetres_further_back_than_posture_a1_of_the_probe()
    {
        // Issue #859: the probe's posture a1 (grip z 0.125) reached 0.3034 m in a real course of play (review of PR 880); 6 mm
        // back was not enough, 21 mm kept the courses then below the reach. Issue #881: with a jerk of the mouse that brings
        // the trailing hands to their cap (review of PR 883) 21 mm reached 0.3028 m; 30 mm keeps the worst case below the reach
        // (LongWeaponRealMotionTests, FirstPersonReachTests). The test follows the design value, it does not loosen the reach.
        Assert.Equal(0.125f - 0.030f, LongWeaponPose.Hold(WeaponKind.Rifle)!.Grip.Z, 1e-6f);
    }

    [Fact]
    public void The_blunderbuss_is_held_where_round_4_of_the_probe_put_it()
    {
        // Pinned: a grip further ahead, or lower, would still pass the reach tests but is not the approved picture.
        var hold = LongWeaponPose.Hold(WeaponKind.Blunderbuss)!;
        Assert.Equal(new Vector3(0.100f, -0.055f, 0.170f), hold.Grip, new VectorComparer());
        Assert.Equal(new Vector3(0f, -0.075f, 0.035f), hold.Seat, new VectorComparer());
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void The_top_of_the_weapon_leans_twelve_degrees_to_the_middle(WeaponKind kind)
    {
        // The middle is to the left (x < 0) of a weapon held on the right; the lift of the muzzle turns around the x axis and
        // leaves the sideways lean of the weapon's up axis as it is.
        var up = Vector3.TransformNormal(Vector3.UnitY, LongWeaponPose.Hand(kind));

        Assert.Equal(-MathF.Sin(12f * MathF.PI / 180f), up.X, 1e-4f);
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void The_forearm_stays_as_it_stands_in_the_file_at_rest(WeaponKind kind)
    {
        var turn = LongWeaponPose.Forearm(kind, new Vector3(-0.063f, -0.083f, -0.126f));

        Assert.True(turn.Translation.Length() < 1e-4f, "No shift at rest.");
        Assert.Equal(1f, turn.M11, 1e-4f);
        Assert.Equal(1f, turn.M22, 1e-4f);
        Assert.Equal(1f, turn.M33, 1e-4f);
    }

    private sealed class VectorComparer : IEqualityComparer<Vector3>
    {
        public bool Equals(Vector3 a, Vector3 b) => (a - b).Length() < 1e-5f;

        public int GetHashCode(Vector3 v) => v.GetHashCode();
    }
}
