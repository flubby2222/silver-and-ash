using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The right hand that throws the knives (issue #1459, probe B of issue #1452): it holds one knife by its blade between
/// thumb and forefinger, the spare ones stand between the other fingers. The hand is its own model
/// (<see cref="HandFile"/>: hand, thumb and forefinger in three postures, sleeve), the knives are the whole knife of the
/// flight (<see cref="ThrowingKnivesPose.KnifeFile"/>), set into the hand by <see cref="Seat"/>.
/// <para>
/// The file stands in the picture as it is at rest (+x left, y up, z forward, the eyes at 0, before
/// <see cref="WeaponPose.ShrinkTowardsEye"/>); everything turns around the wrist, the pivot of the cuff. How it moves is
/// the table of <see cref="KnifeHandMotion"/>.
/// </para>
/// </summary>
public static class KnifeHandPose
{
    /// <summary>The hand with its sleeve.</summary>
    public const string HandFile = "throwing_hand.glb";

    /// <summary>The place of the palm with the three other fingers in <see cref="Parts"/>.</summary>
    public const int PalmIndex = 0;

    /// <summary>The first of the <see cref="GripCount"/> postures of thumb and forefinger in <see cref="Parts"/>.</summary>
    public const int GripIndex = 1;

    /// <summary>Thumb and forefinger hold the blade, have let go of it, are open. The same corners in the same order.</summary>
    public const int GripCount = 3;

    /// <summary>The cuff in <see cref="Parts"/>; its pivot is the wrist.</summary>
    public const int CuffIndex = GripIndex + GripCount;

    /// <summary>The forearm in <see cref="Parts"/>.</summary>
    public const int ForearmIndex = CuffIndex + 1;

    // The elbow lies this far behind the wrist (metres) and follows this share of what the wrist moves; this share of the
    // hand's turn comes out of the forearm, so the hand never presses through the cuff.
    private const float ForearmLength = 0.50f;
    private const float ElbowShare = 0.35f;
    private const float ArmShare = 0.35f;

    /// <summary>The parts of <see cref="HandFile"/>.</summary>
    public static IReadOnlyList<RigPart> Parts { get; } =
        [new("hand", null), new("grip0", null), new("grip1", null), new("grip2", null), new(WeaponPose.Cuff, null), new(WeaponPose.Forearm, null)];

    // Knife file to hand file, around the wrist (tools/models/throwing_hand.py prints them): the knife held by its blade,
    // then the spare ones between forefinger and middle finger and between middle and ring finger.
    private static readonly Matrix4x4[] Seats =
    [
        new(-0.24926f, -0.18876f, -0.26693f, 0f, 0.28665f, -0.28759f, -0.06431f, 0f, -0.15720f, -0.22511f, 0.30598f, 0f, 0.10090f, 0.09210f, -0.01407f, 1f),
        new(-0.07246f, 0.39676f, -0.07963f, 0f, 0.33015f, 0.01118f, -0.24472f, 0f, -0.23401f, -0.10708f, -0.32060f, 0f, 0.09983f, 0.05434f, 0.11813f, 1f),
        new(0.10460f, 0.39527f, 0.04284f, 0f, 0.35786f, -0.07430f, -0.18823f, 0f, -0.17323f, 0.08519f, -0.36297f, 0f, 0.08685f, 0.00124f, 0.12281f, 1f),
    ];

    /// <summary>Knife <paramref name="index"/> (0: the held one, 1 and 2: the spare ones) from its file into the hand's, around the wrist.</summary>
    public static Matrix4x4 Seat(int index) => Seats[index];

    /// <summary>The knife as the hand holds it at rest, from its file into camera space - where a thrown one begins.</summary>
    /// <param name="hand">The rig of <see cref="HandFile"/>.</param>
    public static Matrix4x4 HeldAtRest(Rig hand) => Seats[0] * WeaponPose.FileToCamera * Matrix4x4.CreateTranslation(Wrist(hand));

    /// <summary>
    /// Hand and sleeve in the posture <paramref name="row"/>, in camera space. The sleeve is one straight piece: it turns
    /// around the wrist so that it keeps pointing at the elbow, which follows the hand only in part.
    /// </summary>
    /// <param name="hand">The rig of <see cref="HandFile"/>.</param>
    /// <param name="row">The posture (<see cref="KnifeHandMotion"/>).</param>
    /// <param name="stock">The knives in the hand.</param>
    public static KnifeHandPicture Place(Rig hand, KnifeHandRow row, KnifeStock stock)
    {
        ArgumentNullException.ThrowIfNull(hand);
        var wrist = Wrist(hand);
        var toForearm = hand.Pivots[ForearmIndex] - hand.Pivots[CuffIndex];
        var alongArm = Vector3.Normalize(Vector3.Transform(-toForearm, WeaponPose.FileToCamera));
        var elbow = wrist - (alongArm * ForearmLength) + (row.Shift * ElbowShare);
        var bend = Quaternion.CreateFromRotationMatrix(
            Matrix4x4.CreateRotationZ(Radians(-row.RollDegrees)) *
            Matrix4x4.CreateRotationX(Radians(row.ForwardDegrees)) *
            Matrix4x4.CreateRotationY(Radians(-row.LeftDegrees)));
        var place = Matrix4x4.CreateTranslation(wrist + row.Shift);
        var sleeve = WeaponPose.FileToCamera *
            WeaponPose.ShortestTurn(alongArm, Vector3.Normalize(wrist + row.Shift - elbow)) *
            Matrix4x4.CreateFromQuaternion(Quaternion.Slerp(Quaternion.Identity, bend, ArmShare)) *
            place;
        return new KnifeHandPicture(
            WeaponPose.FileToCamera * Matrix4x4.CreateFromQuaternion(bend) * place,
            sleeve,
            Matrix4x4.CreateTranslation(toForearm) * sleeve,
            Math.Clamp(row.Open, 0f, GripCount - 1),
            stock);
    }

    private static Vector3 Wrist(Rig hand) => Vector3.Transform(hand.Pivots[CuffIndex], WeaponPose.FileToCamera);

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;
}

/// <summary>
/// The hand with the throwing knives as it is drawn: every matrix takes corners relative to their part's pivot into camera
/// space, without the soft movements and the shrinking.
/// </summary>
/// <param name="Hand">The palm and the postures of thumb and forefinger; the knives stand in it.</param>
/// <param name="Cuff">The cuff.</param>
/// <param name="Forearm">The forearm.</param>
/// <param name="Open">How far thumb and forefinger are open: 0 holds, 1 has let go, 2 open.</param>
/// <param name="Stock">The knives in the hand.</param>
public readonly record struct KnifeHandPicture(Matrix4x4 Hand, Matrix4x4 Cuff, Matrix4x4 Forearm, float Open, KnifeStock Stock)
{
    /// <summary>The knife in seat <paramref name="index"/>, from its file into camera space.</summary>
    public Matrix4x4 Knife(int index) => KnifeHandPose.Seat(index) * Hand;

    /// <summary>
    /// Thumb and forefinger lie between two postures of the file: <c>From</c> and the next one, blended by <c>Share</c>;
    /// <c>Nearer</c> is the one of the two whose shading is drawn.
    /// </summary>
    public (int From, float Share, int Nearer) Grip
    {
        get
        {
            var from = Math.Min((int)Open, KnifeHandPose.GripCount - 2);
            var share = Open - from;
            return (from, share, share < 0.5f ? from : from + 1);
        }
    }
}

/// <summary>The knives in the hand: whether one is held between thumb and forefinger, and how many stand between the other fingers.</summary>
public readonly record struct KnifeStock(bool Holds, int Spare)
{
    /// <summary>All knives in the hand.</summary>
    public int Count => Spare + (Holds ? 1 : 0);

    /// <summary>Whether the knife in seat <paramref name="index"/> is there (<see cref="KnifeHandPose.Seat"/>).</summary>
    public bool Shows(int index) => index == 0 ? Holds : index <= Spare;
}
