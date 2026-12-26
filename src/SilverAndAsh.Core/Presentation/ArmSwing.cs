using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How far an arm that holds a weapon in its closed fist has gone from its rest (issue #1379): fist, weapon, cuff and forearm
/// turn as one about a point near the elbow, so the wrist never kinks and the forearm stays low. Camera space (x right, y up,
/// z forward), degrees and metres, before the soft movements of the hands. The club (<see cref="ClubStrike"/>) and the whip
/// (<see cref="WhipStrike"/>) strike with it; the hunter's axe bends its wrist instead (<see cref="FistPose"/>).
/// </summary>
/// <param name="Pitch">The head goes forward and down.</param>
/// <param name="Roll">The head goes to the left.</param>
/// <param name="Yaw">The turn about the camera's up axis.</param>
/// <param name="Move">How far the whole arm is moved after the turn.</param>
/// <param name="Near">The whole pose is scaled about the eye by this much: 1 as it is; less looks the same and is nearer to the eye.</param>
public readonly record struct ArmSwing(float Pitch, float Roll, float Yaw, Vector3 Move, float Near)
{
    /// <summary>The arm at rest.</summary>
    public static ArmSwing Rest { get; } = new(0f, 0f, 0f, Vector3.Zero, 1f);

    // Behind the cuff, near the elbow (camera space).
    private static readonly Vector3 Elbow = new(-0.24f, -0.14f, 0.05f);

    /// <summary>The turn and the move of the whole arm, in camera space.</summary>
    public Matrix4x4 Motion =>
        Matrix4x4.CreateTranslation(-Elbow) *
        Matrix4x4.CreateRotationZ(FistGrip.Radians(Roll)) *
        Matrix4x4.CreateRotationX(FistGrip.Radians(Pitch)) *
        Matrix4x4.CreateRotationY(FistGrip.Radians(Yaw)) *
        Matrix4x4.CreateTranslation(Elbow + Move) *
        Matrix4x4.CreateScale(Near);

    /// <summary>The way from <paramref name="from"/> to <paramref name="to"/>, gone by <paramref name="way"/> (0 to 1).</summary>
    public static ArmSwing Lerp(in ArmSwing from, in ArmSwing to, float way) => new(
        float.Lerp(from.Pitch, to.Pitch, way),
        float.Lerp(from.Roll, to.Roll, way),
        float.Lerp(from.Yaw, to.Yaw, way),
        Vector3.Lerp(from.Move, to.Move, way),
        float.Lerp(from.Near, to.Near, way));

    /// <summary>The same, sunk a little further under the weight of the weapon.</summary>
    internal ArmSwing Sunk(float pitch, float drop) =>
        this with { Pitch = Pitch + pitch, Move = Move - new Vector3(0f, drop, 0f) };

    /// <summary>How much of a charged strike a swing is that began drawn back by <paramref name="windUp"/> (0 to 1).</summary>
    internal static float Charged(float windUp) => Soft((windUp - 0.3f) / 0.6f);

    /// <summary>From 0 to 1 with a soft start and end; held outside.</summary>
    internal static float Soft(float u)
    {
        u = Math.Clamp(u, 0f, 1f);
        return u * u * (3f - (2f * u));
    }

    /// <summary>From 0 to 1, fast at first.</summary>
    internal static float Out(float u) => 1f - ((1f - u) * (1f - u));
}
