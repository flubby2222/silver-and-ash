using System.Collections.Frozen;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The rifle and the blunderbuss in the right hand (issue #859, the models of the probe of issue #839): the posture at rest
/// as pure arithmetic. Both are held like the pistol, in the pistol's sleeve (the fist is the cuff); the weapon sits on the
/// hand at a fixed offset (<see cref="LongWeaponHold.Seat"/>) and the hand is placed in camera space by a grip point, a lean
/// to the right (roll) and a lift of the muzzle. A weapon of this kind is a table entry in <see cref="Holds"/>; the recoil,
/// the muzzle blast and the reload of these weapons are not part of this (issues #878, #860).
/// </summary>
public static class LongWeaponPose
{
    /// <summary>The weapon without the hammer: the root of the rig, its pivot at the grip.</summary>
    public const string Gun = "gun";

    /// <summary>The hammer, a part of its own with its own pivot.</summary>
    public const string Cock = "cock";

    /// <summary>The parts of both files.</summary>
    public static IReadOnlyList<RigPart> Parts { get; } = [new(Gun, null), new(Cock, null)];

    private static readonly FrozenDictionary<WeaponKind, LongWeaponHold> Table = new Dictionary<WeaponKind, LongWeaponHold>
    {
        // The rifle is held 21 mm further back than the probe's posture a1 (grip z 0.125; the first correction of 6 mm was
        // not enough): in a real course of play - jump, dash and turning, looking up or down - the barrel's end reached
        // 0.305 m, with the grip at 0.104 it stays below 0.298 m, within WeaponPose.Reach (LongWeaponRealMotionTests).
        // Provisional until the player's verdict in the playtest.
        [WeaponKind.Rifle] = new("rifle.glb", new(0f, -0.075f, 0.065f), new(0.105f, -0.050f, 0.104f), 12f, 4f),
        [WeaponKind.Blunderbuss] = new("blunderbuss.glb", new(0f, -0.075f, 0.035f), new(0.100f, -0.055f, 0.170f), 12f, 4f),
    }.ToFrozenDictionary();

    /// <summary>The weapons with a model of this kind.</summary>
    public static IEnumerable<WeaponKind> Kinds => Table.Keys;

    /// <summary>The hold of <paramref name="kind"/>, or null for a weapon that is not one of these.</summary>
    public static LongWeaponHold? Hold(WeaponKind kind) => Table.TryGetValue(kind, out var hold) ? hold : null;

    /// <summary>The hand's grip from the file into camera space (the sleeve hangs on this frame, as with the pistol).</summary>
    public static Matrix4x4 Hand(WeaponKind kind)
    {
        var hold = Table[kind];
        return WeaponPose.FileToCamera *
            Matrix4x4.CreateRotationZ(Radians(hold.RollDegrees)) *
            Matrix4x4.CreateRotationX(Radians(-hold.LiftDegrees)) *
            Matrix4x4.CreateTranslation(hold.Grip);
    }

    /// <summary>The weapon's frame from the file into camera space: its seat on the hand, then the hand.</summary>
    public static Matrix4x4 Weapon(WeaponKind kind) => Matrix4x4.CreateTranslation(Table[kind].Seat) * Hand(kind);

    /// <summary>
    /// The turn of the sleeve's forearm around its pivot at rest: none. The probe approved the picture with the forearm as it
    /// stands in the file (the turn is measured against the weapon's own resting pose, so it is the identity here).
    /// </summary>
    public static Matrix4x4 Forearm(WeaponKind kind, Vector3 pivot) =>
        WeaponPose.ForearmTurn(Hand(kind), Hand(kind), pivot, WeaponPose.PistolShoulder);

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;
}

/// <summary>How one long weapon is held: its model file, its seat on the hand, the grip point and the lean and lift of the hand.</summary>
/// <param name="File">The model file (two parts, <see cref="LongWeaponPose.Parts"/>).</param>
/// <param name="Seat">Where the weapon's origin sits relative to the hand (file units, metres).</param>
/// <param name="Grip">Where the hand rests (camera space, before <see cref="WeaponPose.ShrinkTowardsEye"/>).</param>
/// <param name="RollDegrees">The lean to the right around the line of sight, its top towards the middle.</param>
/// <param name="LiftDegrees">How far the muzzle is lifted.</param>
public sealed record LongWeaponHold(string File, Vector3 Seat, Vector3 Grip, float RollDegrees, float LiftDegrees);
