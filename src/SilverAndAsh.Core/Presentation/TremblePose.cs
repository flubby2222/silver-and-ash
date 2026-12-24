using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// PROBE (issue #1027, not for main): the values of the two trembles - amplitudes in metres (A) and angles in degrees (B) -
/// for the stronger ghoul and Gorm. Position and hit bodies in Core never change; only the drawn figure does.
/// </summary>
public static class TremblePose
{
    // Variant A: how far the whole figure jumps sideways, metres.
    public const float GhoulShakeLight = 0.07f;
    public const float GhoulShakeHeavy = 0.13f;
    public const float GormShakeLight = 0.09f;
    public const float GormShakeHeavy = 0.17f;

    // Variant B: a light hit moves every angle by this share of a heavy one.
    public const float RippleLightShare = 0.7f;

    // While the enemy winds up, arms (and the club) ripple less, so the announced blow stays readable.
    private const float WindUpArms = 0.35f;
    private const float WindUpBody = 0.6f;
    private const float StuckBody = 0.15f;

    /// <summary>Variant A: the offset of the figure in the world for an enemy facing <paramref name="facing"/>.</summary>
    public static Vector3 Shake(Tremble tremble, Vector3 facing, bool gorm)
    {
        var amplitude = gorm
            ? (tremble.Heavy ? GormShakeHeavy : GormShakeLight)
            : (tremble.Heavy ? GhoulShakeHeavy : GhoulShakeLight);
        var forward = Vector3.Normalize(facing with { Y = 0f });
        var side = new Vector3(-forward.Z, 0f, forward.X);
        return (side * (tremble.ShakeShare * amplitude)) - (forward * (tremble.ShoveShare * amplitude));
    }

    /// <summary>
    /// Variant B for the stronger ghoul: extra turns laid on top of <paramref name="turns"/> (order of
    /// <see cref="GhoulPose.Parts"/>). Hands and feet keep their place as nearly as the rigid arms allow.
    /// </summary>
    public static void RippleGhoul(Tremble tremble, bool windingUp, Span<Matrix4x4> turns)
    {
        var size = tremble.Heavy ? 1f : RippleLightShare;
        var body = size * (windingUp ? WindUpBody : 1f);
        var arms = size * (windingUp ? WindUpArms : 1f);

        var roll = 13f * tremble.Ripple(0f) * body;
        Add(turns, GhoulBody.Torso, lift: 9f * tremble.Ripple(0f) * body, roll: roll);
        Add(turns, GhoulBody.Head, lift: 18f * tremble.Ripple(2f) * body, roll: -24f * tremble.Ripple(2f) * body);
        Add(turns, Jaw, lift: -26f * MathF.Max(0f, tremble.Ripple(1f)) * body);

        // The arms hang from the trunk: they turn back against its roll (the hands stay near their place) and quiver out.
        Add(turns, GhoulBody.UpperArmLeft, lift: -8f * tremble.Ripple(0f) * arms, roll: (-0.7f * roll) - (10f * tremble.Ripple(3f) * arms));
        Add(turns, GhoulBody.UpperArmRight, lift: -8f * tremble.Ripple(0f) * arms, roll: (-0.7f * roll) + (10f * tremble.Ripple(3f) * arms));
        // The forearms also come up with every swing of the trunk, so the claws do not dig into the floor.
        var claws = 18f * MathF.Abs(tremble.Ripple(0f)) * arms;
        Add(turns, GhoulBody.ForearmLeft, lift: (10f * tremble.Ripple(4f) * arms) + claws);
        Add(turns, GhoulBody.ForearmRight, lift: (10f * tremble.Ripple(5f) * arms) + claws);
    }

    /// <summary>
    /// Variant B for Gorm: extra turns laid on top of <paramref name="turns"/> (order of <see cref="GormPose.Parts"/>). The
    /// caller keeps the legs where they stand (<see cref="IsGormLeg"/>). With the club stuck in the floor, the club arm
    /// holds still.
    /// </summary>
    public static void RippleGorm(Tremble tremble, bool windingUp, bool stuck, Span<Matrix4x4> turns)
    {
        var size = tremble.Heavy ? 1f : RippleLightShare;
        // With the club stuck in the floor the trunk barely moves, or it would tear the club out: only head and chain arm quiver.
        var body = size * (stuck ? StuckBody : windingUp ? WindUpBody : 1f);
        var arms = size * (windingUp ? WindUpArms : 1f);
        var clubArm = stuck ? 0f : arms;
        var skull = size * (windingUp ? WindUpBody : 1f);

        Add(turns, GormPose.IndexOf(GormPose.Torso), lift: 6f * tremble.Ripple(0f) * body, roll: 8f * tremble.Ripple(0f) * body, yaw: 5f * tremble.Ripple(1f) * body);
        Add(turns, GormPose.IndexOf(GormPose.Head), lift: 14f * tremble.Ripple(2f) * skull, roll: -17f * tremble.Ripple(2f) * skull);
        Add(turns, GormPose.IndexOf(GormPose.Jaw), lift: -26f * MathF.Max(0f, tremble.Ripple(1f)) * skull);
        Add(turns, GormPose.IndexOf(GormPose.ClubUpperArm), roll: 12f * tremble.Ripple(3f) * clubArm);
        Add(turns, GormPose.IndexOf(GormPose.ChainUpperArm), roll: -12f * tremble.Ripple(3f) * arms);
        Add(turns, GormPose.IndexOf(GormPose.ClubForearm), lift: 14f * tremble.Ripple(4f) * clubArm);
        Add(turns, GormPose.IndexOf(GormPose.ChainForearm), lift: 17f * tremble.Ripple(4f) * arms);
        Add(turns, GormPose.IndexOf(GormPose.Club), lift: 10f * tremble.Ripple(5f) * clubArm);
    }

    /// <summary>True for the parts of Gorm's legs, which hang on the trunk in the rig but stay planted in variant B.</summary>
    public static bool IsGormLeg(int part) => GormPose.Parts[part].Name is
        GormPose.ThighClubSide or GormPose.ShinClubSide or GormPose.ThighChainSide or GormPose.ShinChainSide;

    private const int Jaw = 2;   // GhoulPose.Parts: torso, head, jaw, ...

    private static void Add(Span<Matrix4x4> turns, int part, float lift = 0f, float roll = 0f, float yaw = 0f) =>
        turns[part] = turns[part] *
            Rig.Lift(lift) *
            Matrix4x4.CreateRotationZ(roll * MathF.PI / 180f) *
            Matrix4x4.CreateRotationY(yaw * MathF.PI / 180f);
}
