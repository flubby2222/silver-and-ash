using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The amounts a hit reaction of the crypt warden is posed by (issue #1686), every angle and shift on its own; angles in
/// radians. The way from one blow's pose to the next one's goes through these amounts, each of them straight: one swing.
/// Turning the blow's direction over instead would lead through the poses of the directions between, out and back again.
/// </summary>
/// <param name="Lean">The trunk about the hips: back (negative) or forward.</param>
/// <param name="Roll">The trunk over to the side.</param>
/// <param name="Twist">The trunk about the upright.</param>
/// <param name="Move">The way of the hips.</param>
/// <param name="HeadRoll">The head to the side.</param>
/// <param name="HeadPitch">The chin up or down.</param>
/// <param name="HeadYaw">The look towards the blow.</param>
/// <param name="ArmPitch">The free arm to the front or back.</param>
/// <param name="ArmSpread">The free arm away from the trunk.</param>
/// <param name="Elbow">The free elbow.</param>
/// <param name="Cloth">The tabard against the trunk.</param>
/// <param name="StaffPitch">The staff to the front or back about its foot.</param>
/// <param name="StaffRoll">The staff to the side about its foot.</param>
public readonly record struct WardenStance(
    float Lean, float Roll, float Twist, Vector3 Move, float HeadRoll, float HeadPitch, float HeadYaw,
    float ArmPitch, float ArmSpread, float Elbow, float Cloth, float StaffPitch, float StaffRoll)
{
    /// <summary>The amounts the blow of <paramref name="recoil"/> asks for now.</summary>
    public static WardenStance Of(in WardenRecoil recoil)
    {
        var r = recoil.Frame;
        var b = r.Body * recoil.Strength;
        var h = r.Head * recoil.Strength;
        var trail = MathF.Max(0f, h - b);       // the weight that arrives after the jolt
        var (px, pz) = (r.Push.X, r.Push.Z);    // the way of the blow in his own space, z to the front

        // A blow from the front or behind lands in one shoulder: without it the whole jolt would run into the depth of the
        // picture, where nobody sees it.
        var shoulderHit = recoil.Shoulder * (1f - MathF.Min(1f, MathF.Abs(px)));
        var across = px + shoulderHit;
        // A blow from the side pushes along the player's line of sight: there he also folds forward, which shows in profile.
        var fold = MathF.Abs(px);

        // Back from a blow in front, stumbling forward from one behind, over to the side, twisted.
        var lean = Rad(((pz < 0f ? 9f : 11f) * pz) + (13f * fold)) * b;

        // Chin up with the jolt, lags to the side the blow came from, then turns heavily towards it.
        var back = -r.Push;
        var round = MathF.Atan2(back.X, back.Z);
        // From straight behind he looks round over the free shoulder; the two ways meet without a cut.
        var behind = HitRecoilProfile.Smooth((MathF.Abs(round) - Rad(150f)) / Rad(30f));
        var near = Math.Clamp(round, -Rad(34f), Rad(34f));
        round = near + (((recoil.Shoulder * Rad(34f)) - near) * behind);
        var glance = Math.Clamp(1.8f * MathF.Max(0f, h) * (1f - MathF.Max(0f, b)), 0f, 1f);

        return new WardenStance(
            Lean: lean + (Rad(4f) * trail),
            Roll: Rad((-10f * px) - (8f * shoulderHit)) * b,
            Twist: Rad((-13f * px) + (17f * shoulderHit)) * b,
            Move: new Vector3(((px * 0.08f) + (shoulderHit * 0.06f)) * b, (-0.05f * b) - (0.11f * trail), pz * 0.08f * b),
            HeadRoll: Rad((11f * px) + (13f * shoulderHit)) * b,
            HeadPitch: Rad(-14f + (30f * fold)) * b,
            HeadYaw: round * glance,
            // The free arm is dead weight: it trails the trunk and swings wide.
            ArmPitch: Rad((19f * pz) + (26f * fold)) * h,
            ArmSpread: Rad(-24f) * h * MathF.Min(1f, MathF.Abs(px) + (0.7f * MathF.Abs(pz))),
            Elbow: Rad(-24f) * MathF.Max(0f, h),
            // The cloth hangs: it does not lean with him, and swings on.
            Cloth: (-lean * 0.8f) + (Rad(12f * pz) * trail),
            StaffPitch: Rad((3f * pz * b) + (4f * pz * trail)),
            StaffRoll: Rad(-5f * across * b) + Rad(-6f * across * trail));
    }

    /// <summary>The amounts <paramref name="share"/> (0..1) of the way from these to <paramref name="other"/>.</summary>
    public WardenStance Toward(in WardenStance other, float share) => new(
        float.Lerp(Lean, other.Lean, share), float.Lerp(Roll, other.Roll, share), float.Lerp(Twist, other.Twist, share),
        Vector3.Lerp(Move, other.Move, share),
        float.Lerp(HeadRoll, other.HeadRoll, share), float.Lerp(HeadPitch, other.HeadPitch, share),
        float.Lerp(HeadYaw, other.HeadYaw, share),
        float.Lerp(ArmPitch, other.ArmPitch, share), float.Lerp(ArmSpread, other.ArmSpread, share),
        float.Lerp(Elbow, other.Elbow, share), float.Lerp(Cloth, other.Cloth, share),
        float.Lerp(StaffPitch, other.StaffPitch, share), float.Lerp(StaffRoll, other.StaffRoll, share));

    private static float Rad(float degrees) => degrees * MathF.PI / 180f;
}
