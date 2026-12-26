using System.Collections.Immutable;
using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The line from Gorm's boots to his head: the pivots its parts turn around (metres from the middle of his feet; X towards
/// his club side, Y up, Z in front). The rules take <see cref="Standard"/>, the picture the pivots of the model file it
/// loaded; a test holds the two together (issue #1562).
/// </summary>
internal readonly record struct GormSkeleton(
    Vector3 Torso, Vector3 Head, Vector3 ThighClubSide, Vector3 ShinClubSide, Vector3 ThighChainSide, Vector3 ShinChainSide)
{
    /// <summary>As in assets/models/gorm.glb.</summary>
    public static readonly GormSkeleton Standard = new(
        new(0f, 1.15f, 0f), new(0f, 2.5f, 0.42f),
        new(0.36f, 1.12f, 0f), new(0.44f, 0.6f, 0.12f),
        new(-0.36f, 1.12f, 0f), new(-0.44f, 0.6f, 0.12f));

    /// <summary>The middle of his drawn head, from the pivot of the head.</summary>
    public static readonly Vector3 HeadMiddle = new(0f, 0.36f, 0.205f);

    /// <summary>
    /// The soles of his boots (around the pivot of the shin on his club side; mirrored for the other): the lowest points
    /// of the boot, the ball of the foot and the heel.
    /// </summary>
    public static readonly ImmutableArray<Vector3> SoleClubSide =
    [
        new(-0.02f, -0.599f, 0.149f), new(-0.161f, -0.587f, 0.153f), new(0.121f, -0.587f, 0.153f),
        new(-0.02f, -0.577f, -0.082f), new(-0.02f, -0.536f, -0.289f), new(-0.02f, -0.569f, 0.217f), new(-0.161f, -0.587f, 0.153f), new(0.121f, -0.587f, 0.153f), new(-0.02f, -0.419f, -0.308f), new(-0.008f, -0.17f, -0.282f), new(-0.002f, -0.03f, 0.222f),
    ];

    /// <summary>One part's turn; <paramref name="side"/> is 1 on the club side, -1 on the chain side, 0 in the middle (no spread).</summary>
    public static Matrix4x4 Turn(GormJoint joint, float side) =>
        Lift(joint.Lift) *
        Matrix4x4.CreateRotationZ(Radians(joint.Spread * side)) *
        Matrix4x4.CreateRotationY(Radians(joint.Turn));

    /// <summary>A turn that brings the front end of a part up by <paramref name="degrees"/>.</summary>
    public static Matrix4x4 Lift(float degrees) => Matrix4x4.CreateRotationX(-degrees * MathF.PI / 180f);

    /// <summary>Where the middle of his head is in the pose <paramref name="body"/>, the hips not moved.</summary>
    public Vector3 HeadIn(GormBody body)
    {
        var torso = Turn(body.Torso, 0f) * Matrix4x4.CreateTranslation(Torso);
        return Vector3.Transform(HeadMiddle, Turn(body.Head, 0f) * Matrix4x4.CreateTranslation(Head - Torso) * torso);
    }

    /// <summary>The lowest point of his boots (height above the middle of his feet at rest) in the pose <paramref name="body"/>.</summary>
    public float SoleHeight(GormBody body)
    {
        var torso = Turn(body.Torso, 0f) * Matrix4x4.CreateTranslation(Torso);
        return MathF.Min(
            Lowest(torso, body.ThighClubSide, body.ShinClubSide, ThighClubSide, ShinClubSide, 1f),
            Lowest(torso, body.ThighChainSide, body.ShinChainSide, ThighChainSide, ShinChainSide, -1f));
    }

    private float Lowest(Matrix4x4 torso, GormJoint thigh, GormJoint shin, Vector3 hip, Vector3 knee, float side)
    {
        var upper = Turn(thigh, side) * Matrix4x4.CreateTranslation(hip - Torso) * torso;
        var lower = Turn(shin, side) * Matrix4x4.CreateTranslation(knee - hip) * upper;
        var low = float.MaxValue;
        foreach (var sole in SoleClubSide)
        {
            low = MathF.Min(low, Vector3.Transform(new Vector3(sole.X * side, sole.Y, sole.Z), lower).Y);
        }

        return low;
    }

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;
}
