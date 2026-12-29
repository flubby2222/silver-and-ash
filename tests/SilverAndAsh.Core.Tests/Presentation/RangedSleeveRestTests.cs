using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1358: the pistol has a new hand whose forearm points at <see cref="WeaponPose.PistolGripShoulder"/> at rest. The
/// other ranged weapons turn their forearm towards <see cref="WeaponPose.PistolShoulder"/> from the pose the file leaves it
/// in (<see cref="WeaponPose.ForearmTurn"/>), so in their resting pose the sleeve file they draw must already point there:
/// with the new hand the rifle's forearm was 50 to 56 degrees off the shoulder.
/// </summary>
public class RangedSleeveRestTests
{
    // The old hand stands 3.8 to 4.6 degrees off PistolShoulder at rest (16 for the knives, whose fan is turned); the new hand, 42 to 56.
    private const float MaxDegreesOff = 25f;

    public static TheoryData<WeaponKind> Kinds => new(
        WeaponKind.StakeCrossbow, WeaponKind.ThrowingKnives, WeaponKind.Rifle, WeaponKind.Blunderbuss);

    [Theory]
    [MemberData(nameof(Kinds))]
    public void At_rest_the_forearm_of_the_sleeve_each_ranged_weapon_draws_points_at_its_shoulder(WeaponKind kind)
    {
        var rest = kind switch
        {
            WeaponKind.StakeCrossbow => StakeCrossbowPose.Pose(0f),
            WeaponKind.ThrowingKnives => WeaponPose.FileToCamera, // the hand's file stands as it is at rest (issue #1459)
            _ => LongWeaponPose.Hand(kind),
        };

        AssertPointsAtTheShoulder(SleeveFile(kind), rest, WeaponPose.PistolShoulder, kind.ToString());
    }

    [Fact]
    public void At_rest_the_forearm_of_the_pistols_sleeve_points_at_its_shoulder()
    {
        AssertPointsAtTheShoulder("pistol_hand.glb", WeaponPose.Pistol(0f), WeaponPose.PistolGripShoulder, "Pistol");
    }

    // The file each weapon's view draws as sleeve (WeaponViews): the pistol and the knives their own hand, all others the old one.
    private static string SleeveFile(WeaponKind kind) =>
        kind == WeaponKind.ThrowingKnives ? KnifeHandPose.HandFile : WeaponPose.OldHandFile;

    private static void AssertPointsAtTheShoulder(string file, Matrix4x4 rest, Vector3 shoulder, string name)
    {
        var forearm = WeaponPoseTests.Triangles(file).Single(part => part.Name == WeaponPose.Forearm);
        var axis = Vector3.Normalize(forearm.Corners.Aggregate(Vector3.Zero, (sum, corner) => sum + corner) / forearm.Corners.Length);
        var toShoulder = WeaponPose.ShoulderDirection(rest, forearm.Pivot, shoulder);
        var degrees = MathF.Acos(Math.Clamp(Vector3.Dot(axis, toShoulder), -1f, 1f)) * 180f / MathF.PI;

        Assert.True(degrees < MaxDegreesOff, $"{name} with {file}: the forearm's axis is {degrees:0.0} degrees off the shoulder at rest.");
    }
}
