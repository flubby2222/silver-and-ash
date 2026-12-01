using System.Collections.Frozen;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The rifle and the blunderbuss in the right hand (issue #859, the models of the probe of issue #839): the posture at rest
/// as pure arithmetic. Both are held like the pistol, in the pistol's sleeve (the fist is the cuff); the weapon sits on the
/// hand at a fixed offset (<see cref="LongWeaponHold.Seat"/>) and the hand is placed in camera space by a grip point, a lean
/// to the right (roll) and a lift of the muzzle. A weapon of this kind is a table entry in <see cref="Holds"/>; the recoil of
/// the shot is a table entry too (<see cref="LongWeaponKick"/>, issue #878); the reload is a table of its own (<see cref="LongWeaponReload"/>, issue #926) that moves the hand and turns the hammer.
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
        // The rifle is held 30 mm further back than the probe's posture a1 (grip z 0.125; the corrections of 6 mm and of
        // 21 mm were not enough): in a real course of play - jump, dash and turning, looking up or down, and a jerk of the
        // mouse that brings the trailing hands to their cap (issue #881) - the barrel's end reached 0.3028 m with the grip at
        // 0.104; at 0.095 it stays more than a millimetre within WeaponPose.Reach at any frame rate (0.2989 m;
        // LongWeaponRealMotionTests, FirstPersonReachTests).
        // Provisional until the player's verdict in the playtest.
        // The kicks are the approved ones of the probe (round 4): the rifle 12 ticks without settling, the blunderbuss 30 ticks
        // swinging a little past rest. The muzzle is the middle of the foremost points of the gun part in its own space.
        [WeaponKind.Rifle] = new("rifle.glb", new(0f, -0.075f, 0.065f), new(0.105f, -0.050f, 0.095f), 12f, 4f,
            new(0f, 0.0297f, 0.3906f), new(12, 0f, new(0f, 0.006f, -0.045f), 5f)),
        [WeaponKind.Blunderbuss] = new("blunderbuss.glb", new(0f, -0.075f, 0.035f), new(0.100f, -0.055f, 0.170f), 12f, 4f,
            new(0f, 0.0607f, 0.2844f), new(30, 2.2f, new(0f, 0.016f, -0.055f), 12f)),
    }.ToFrozenDictionary();

    /// <summary>The weapons with a model of this kind.</summary>
    public static IEnumerable<WeaponKind> Kinds => Table.Keys;

    /// <summary>The hold of <paramref name="kind"/>, or null for a weapon that is not one of these.</summary>
    public static LongWeaponHold? Hold(WeaponKind kind) => Table.TryGetValue(kind, out var hold) ? hold : null;

    /// <summary>
    /// The hand's grip from the file into camera space (the sleeve hangs on this frame, as with the pistol), with the kick at
    /// <paramref name="kick"/> (0 at rest, 1 at the shot, see <see cref="LongWeaponKick.Amount"/>): the hand pushed back by the
    /// kick's shift and the muzzle lifted by its extra lift.
    /// </summary>
    public static Matrix4x4 Hand(WeaponKind kind, float kick = 0f) => Hand(kind, kick, default);

    /// <summary>The hand as <see cref="Hand(WeaponKind, float)"/>, moved further by the reload (<see cref="LongWeaponReload.At(WeaponKind, float, float)"/>): shift, lean and lift add to the grip.</summary>
    public static Matrix4x4 Hand(WeaponKind kind, float kick, LongReloadPose reload)
    {
        var hold = Table[kind];
        return WeaponPose.FileToCamera *
            Matrix4x4.CreateRotationZ(Radians(hold.RollDegrees + reload.RollDegrees)) *
            Matrix4x4.CreateRotationX(Radians(-(hold.LiftDegrees + (hold.Kick.LiftDegrees * kick) + reload.LiftDegrees))) *
            Matrix4x4.CreateTranslation(hold.Grip + (hold.Kick.Shift * kick) + reload.Shift);
    }

    /// <summary>The weapon's frame from the file into camera space: its seat on the hand, then the hand (with the kick at <paramref name="kick"/>).</summary>
    public static Matrix4x4 Weapon(WeaponKind kind, float kick = 0f) => Weapon(kind, kick, default);

    /// <summary>The weapon's frame with the hand moved by the reload.</summary>
    public static Matrix4x4 Weapon(WeaponKind kind, float kick, LongReloadPose reload) =>
        Matrix4x4.CreateTranslation(Table[kind].Seat) * Hand(kind, kick, reload);

    /// <summary>
    /// The turn of the sleeve's forearm around its pivot: none at rest (the probe approved the picture with the forearm as it
    /// stands in the file). In a kick the hand moves and the forearm turns towards the shoulder as with the pistol - the turn
    /// is measured against the hand at rest.
    /// </summary>
    public static Matrix4x4 Forearm(WeaponKind kind, Vector3 pivot, float kick = 0f) => Forearm(kind, pivot, kick, default);

    /// <summary>The forearm's turn with the hand moved by the reload.</summary>
    public static Matrix4x4 Forearm(WeaponKind kind, Vector3 pivot, float kick, LongReloadPose reload) =>
        WeaponPose.ForearmTurn(Hand(kind, kick, reload), Hand(kind), pivot, WeaponPose.PistolShoulder);

    /// <summary>The index of the hammer in <see cref="Parts"/>.</summary>
    public const int CockIndex = 1;

    /// <summary>The turns of the parts for <see cref="Rig.Pose"/>: none for the gun, the hammer's turn of the reload for the cock.</summary>
    public static void Turns(LongReloadPose reload, Span<Matrix4x4> turns)
    {
        turns.Fill(Matrix4x4.Identity);
        turns[CockIndex] = LongWeaponReload.HammerTurn(reload.HammerDegrees);
    }

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;
}

/// <summary>How one long weapon is held: its model file, its seat on the hand, the grip point and the lean and lift of the hand.</summary>
/// <param name="File">The model file (two parts, <see cref="LongWeaponPose.Parts"/>).</param>
/// <param name="Seat">Where the weapon's origin sits relative to the hand (file units, metres).</param>
/// <param name="Grip">Where the hand rests (camera space, before <see cref="WeaponPose.ShrinkTowardsEye"/>).</param>
/// <param name="RollDegrees">The lean to the right around the line of sight, its top towards the middle.</param>
/// <param name="LiftDegrees">How far the muzzle is lifted.</param>
/// <param name="Muzzle">The middle of the muzzle in the space of the gun part (file units, metres; a test checks it against the file).</param>
/// <param name="Kick">How the weapon kicks when it is fired.</param>
public sealed record LongWeaponHold(string File, Vector3 Seat, Vector3 Grip, float RollDegrees, float LiftDegrees, Vector3 Muzzle, LongWeaponKick Kick);
