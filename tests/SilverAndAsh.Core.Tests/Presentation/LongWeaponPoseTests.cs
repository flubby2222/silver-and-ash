using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The rifle and the blunderbuss in the hand (issue #859): the parts of their files, the resting posture and that
/// everything drawn stays within <see cref="WeaponPose.Reach"/> of the eyes at rest, also while walking (bob) and turning
/// (sway), checked on the checked-in files.
/// </summary>
public class LongWeaponPoseTests
{
    // The movements of WeaponView (Game, internal): the bob's size, the most the hands trail when turning, the bob cycles per
    // metre walked. The test sweeps them as the game would draw them.
    private const float BobAmount = 0.004f;
    private const float MaxTurnSway = 0.025f;
    private const float BobCyclesPerMetre = 0.3f;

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
    public void The_rifle_is_held_21_millimetres_further_back_than_posture_a1_of_the_probe()
    {
        // Issue #859: the probe's posture a1 (grip z 0.125) reached 0.3034 m in a real course of play (review of PR 880); 6 mm
        // back was not enough, 21 mm keeps the worst case below the reach (LongWeaponRealMotionTests). The test follows the
        // design value, it does not loosen the reach.
        Assert.Equal(0.125f - 0.021f, LongWeaponPose.Hold(WeaponKind.Rifle)!.Grip.Z, 1e-6f);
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

    [Theory]
    [MemberData(nameof(Weapons))]
    public void Everything_drawn_stays_within_reach_of_the_eyes_through_all_the_ticks_of_walking_and_turning(WeaponKind kind)
    {
        var file = LongWeaponPose.Hold(kind)!.File;
        var speed = Balance.Default.Player.MaxSpeed;
        for (var tick = 0; tick < 240; tick++)
        {
            // The bob as the game computes it from the distance walked; the hands trail at the most, in a direction that turns every tick.
            var phase = tick * speed / SimulationClock.TicksPerSecond * BobCyclesPerMetre * 2f * MathF.PI;
            var angle = tick * 2.399963f;
            var soft = Matrix4x4.CreateTranslation(
                (MathF.Sin(phase) * BobAmount) + (MathF.Cos(angle) * MaxTurnSway),
                (-MathF.Abs(MathF.Cos(phase)) * BobAmount) + (MathF.Sin(angle) * MaxTurnSway),
                0f);

            WeaponPoseTests.AssertWithinReach(file, LongWeaponPose.Weapon(kind) * soft, _ => Matrix4x4.Identity);
            WeaponPoseTests.AssertWithinReach("pistol_hand.glb", LongWeaponPose.Hand(kind) * soft, _ => Matrix4x4.Identity);
        }
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void The_farthest_point_stays_below_the_reach_with_the_bob_and_the_most_sway_in_every_direction(WeaponKind kind)
    {
        var worst = 0f;
        foreach (var part in WeaponPoseTests.Triangles(LongWeaponPose.Hold(kind)!.File))
        {
            for (var ring = 0; ring < 72; ring++)
            {
                var angle = ring * MathF.Tau / 72f;
                var soft = Matrix4x4.CreateTranslation(
                    (MathF.Cos(angle) * MaxTurnSway) + (BobAmount * MathF.Sign(MathF.Cos(angle))),
                    (MathF.Sin(angle) * MaxTurnSway) - BobAmount,
                    0f);
                var frame = Matrix4x4.CreateTranslation(part.Pivot) * LongWeaponPose.Weapon(kind) * soft * Matrix4x4.CreateScale(WeaponPose.ShrinkTowardsEye);
                worst = Math.Max(worst, part.Corners.Max(corner => Vector3.Transform(corner, frame).Length()));
            }
        }

        Assert.True(worst < WeaponPose.Reach, $"The farthest point lies {worst:0.0000} m from the eyes, not below {WeaponPose.Reach} m.");
    }

    private sealed class VectorComparer : IEqualityComparer<Vector3>
    {
        public bool Equals(Vector3 a, Vector3 b) => (a - b).Length() < 1e-5f;

        public int GetHashCode(Vector3 v) => v.GetHashCode();
    }
}
