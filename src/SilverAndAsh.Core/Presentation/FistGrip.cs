using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// A pose of the fist that holds a weapon, in camera space (x right, y up, z forward, metres) and degrees, before the soft
/// movements of the hands. The fist and the weapon in it are one rigid piece; the arm behind follows (<see cref="FistGrip.Hold"/>).
/// </summary>
/// <param name="Hand">Where the fist is.</param>
/// <param name="Pitch">How far the weapon tips forward: more brings its head down in front.</param>
/// <param name="Lean">How far it leans to the side.</param>
/// <param name="Yaw">How far it is turned about the camera's up axis.</param>
/// <param name="Twist">How far it is turned about its own haft.</param>
/// <param name="Elbow">Where the arm behind the fist comes from.</param>
/// <param name="Near">The whole pose is scaled about the eye by this much: 1 as it is; less looks the same and is nearer to the eye.</param>
public readonly record struct FistPose(
    Vector3 Hand, float Pitch, float Lean, float Yaw, float Twist, Vector3 Elbow, float Near)
{
    /// <summary>The way from <paramref name="from"/> to <paramref name="to"/>: the places gone by <paramref name="place"/>, the angles by <paramref name="turn"/> (0 to 1).</summary>
    public static FistPose Lerp(in FistPose from, in FistPose to, float place, float turn) => new(
        Vector3.Lerp(from.Hand, to.Hand, place),
        float.Lerp(from.Pitch, to.Pitch, turn),
        float.Lerp(from.Lean, to.Lean, turn),
        float.Lerp(from.Yaw, to.Yaw, turn),
        float.Lerp(from.Twist, to.Twist, turn),
        Vector3.Lerp(from.Elbow, to.Elbow, place),
        float.Lerp(from.Near, to.Near, place));

    /// <summary>The turn of the fist, without its place.</summary>
    internal Matrix4x4 Turn =>
        Matrix4x4.CreateRotationY(FistGrip.Radians(Twist)) *
        Matrix4x4.CreateRotationX(FistGrip.Radians(Pitch)) *
        Matrix4x4.CreateRotationZ(FistGrip.Radians(-Lean)) *
        Matrix4x4.CreateRotationY(FistGrip.Radians(Yaw));
}

/// <summary>
/// The drawn arm of a <see cref="FistPose"/>: <paramref name="Unit"/> takes the fist and the weapon (first through
/// <see cref="FistGrip.FistInSleeve"/> or <see cref="FistGrip.WeaponInFist"/>) into camera space, <paramref name="Sleeve"/> the
/// file of the sleeve, and <paramref name="Forearm"/> turns the sleeve's long part about its pivot (file space).
/// </summary>
public readonly record struct FistArm(Matrix4x4 Unit, Matrix4x4 Sleeve, Matrix4x4 Forearm);

/// <summary>
/// The closed fist round a haft (issue #1064, "variant 1"): its files, how a weapon sits in it and how the arm follows. The
/// hunter's axe, the club and the whip are held in it (issue #1379), each with an entry of its own
/// (<see cref="MeleeModelFiles.FistTurnDegrees"/>) and its own poses.
/// <para>
/// With the axe the wrist bends in the cuff between the fist and the sleeve, the long part of the sleeve turns to the shoulder.
/// Both follow freely up to an angle and then ease against a stop, so no pose breaks the wrist or folds the sleeve. The arm of
/// the club and the whip is one rigid piece with the fist (<see cref="ArmSwing"/>).
/// </para>
/// </summary>
public static class FistGrip
{
    /// <summary>The fist (tools/models/melee_fist.py), in the space of the axe's file.</summary>
    public const string HandFile = "melee_fist.glb";

    /// <summary>The straight sleeve behind it (tools/models/fist_sleeve.py), with the parts of every sleeve (<see cref="WeaponPose.HandParts"/>).</summary>
    public const string SleeveFile = "fist_sleeve.glb";

    /// <summary>The size of the fist against its file. It is part of <see cref="FistInSleeve"/>, so a weapon in the fist has it as well unless its entry undoes it (<see cref="MeleeModelFiles.FistScale"/>).</summary>
    public const float Size = 0.835f;

    /// <summary>
    /// How far a weapon whose handle ends at its grip (the club, the whip) is pushed forward along the haft, so the fingers
    /// close where they close on the axe's haft (<see cref="MeleeModelFiles.FistShift"/>, file units of the fist).
    /// </summary>
    public const float ShiftOnHandle = 0.008f + (0.025f / Size);

    /// <summary>The one part of <see cref="HandFile"/>.</summary>
    public const string Fist = "fist";

    /// <summary>The parts of <see cref="HandFile"/>.</summary>
    public static IReadOnlyList<RigPart> FistParts { get; } = [new(Fist, null)];

    /// <summary>How far the wrist bends in the cuff (degrees): freely, and at most.</summary>
    public const float WristFreeDegrees = 25f;

    /// <inheritdoc cref="WristFreeDegrees"/>
    public const float WristStopDegrees = 44f;

    /// <summary>How far the long part of the sleeve turns behind the cuff (degrees): freely, and at most.</summary>
    public const float ForearmFreeDegrees = 20f;

    /// <inheritdoc cref="ForearmFreeDegrees"/>
    public const float ForearmStopDegrees = 34f;

    /// <summary>
    /// Where the fist sits in the space of the sleeve's file, its size (0.835) included: the accepted grip of issue #1064,
    /// measured by tools/models/melee_fist.py.
    /// </summary>
    public static Matrix4x4 FistInSleeve { get; } = new(
        0.07391530796264974f, 0.20308063957941427f, -0.8065480649513718f, 0f,
        -0.7846433383562336f, 0.2855868196769334f, 0f, 0f,
        0.27585568477370914f, 0.7579072649439581f, 0.21611390266060487f, 0f,
        -0.047770106716494884f, 0.026638148080299434f, 0.1337293714059227f, 1f);

    /// <summary>Where the shoulder is that the long part of the sleeve points at (camera space).</summary>
    private static Vector3 Shoulder { get; } = new(-0.42f, -0.60f, -0.25f);

    // The wrist, just inside the mouth of the cuff (file space of the sleeve, which runs along -z).
    private static readonly Vector3 Wrist = new(0f, 0f, -0.015f);

    // The sleeve at rest: the blade's rest pose, moved so the fist frees the crosshair.
    private static readonly Matrix4x4 RestSleeve =
        WeaponPose.Blade(0f, 0f, 0f) * Matrix4x4.CreateTranslation(-0.10f, -0.04f, 0f);

    /// <summary>A weapon whose file has its haft along z, turned <paramref name="turnDegrees"/> about the haft and put into the fist (then through <see cref="FistArm.Unit"/>).</summary>
    public static Matrix4x4 WeaponInFist(float turnDegrees) => Matrix4x4.CreateRotationZ(Radians(turnDegrees)) * FistInSleeve;

    /// <summary>The same for the weapon of the entry <paramref name="files"/>, with its size and its place along the haft.</summary>
    public static Matrix4x4 WeaponInFist(MeleeModelFiles files)
    {
        ArgumentNullException.ThrowIfNull(files);
        return Matrix4x4.CreateScale(files.FistScale) *
            Matrix4x4.CreateTranslation(0f, 0f, files.FistShift) *
            WeaponInFist(files.FistTurnDegrees ?? 0f);
    }

    /// <summary>
    /// The arm swung by <paramref name="swing"/> from its rest: fist, weapon, cuff and forearm as one rigid piece.
    /// <paramref name="tremble"/>: the shaking to the side when fully charged (metres).
    /// </summary>
    public static FistArm Hold(in ArmSwing swing, float tremble)
    {
        var arm = RestSleeve * Matrix4x4.CreateTranslation(tremble, 0f, 0f) * swing.Motion;
        return new FistArm(arm, arm, Matrix4x4.Identity);
    }

    /// <summary>
    /// The arm in <paramref name="pose"/>, moved from <paramref name="rest"/>, the pose in which <see cref="FistInSleeve"/> was
    /// measured. <paramref name="tremble"/>: the shaking to the side when fully charged (metres).
    /// <paramref name="forearmPivot"/>: the pivot of the sleeve's long part, from its file.
    /// </summary>
    public static FistArm Hold(in FistPose pose, in FistPose rest, float tremble, Vector3 forearmPivot)
    {
        Matrix4x4.Invert(rest.Turn, out var back);
        var unit = RestSleeve *
            Matrix4x4.CreateTranslation(-rest.Hand) * back * pose.Turn *
            Matrix4x4.CreateTranslation(pose.Hand + new Vector3(tremble, 0f, 0f));

        var wrist = Vector3.Transform(Wrist, unit);
        var straight = Vector3.Transform(Wrist - Vector3.UnitZ, unit) - wrist;
        var sleeve = unit *
            Matrix4x4.CreateTranslation(-wrist) *
            Joint(straight, pose.Elbow - wrist, WristFreeDegrees, WristStopDegrees) *
            Matrix4x4.CreateTranslation(wrist);

        Matrix4x4.Invert(sleeve, out var toFile);
        var forearm = Joint(
            -Vector3.UnitZ, Vector3.Transform(Shoulder, toFile) - forearmPivot, ForearmFreeDegrees, ForearmStopDegrees);
        var near = Matrix4x4.CreateScale(pose.Near);
        return new FistArm(unit * near, sleeve * near, forearm);
    }

    internal static float Radians(float degrees) => degrees * MathF.PI / 180f;

    // The shortest turn from one direction to another: all of it up to `free` degrees, then easing against `stop`.
    private static Matrix4x4 Joint(Vector3 from, Vector3 to, float free, float stop)
    {
        from = Vector3.Normalize(from);
        to = Vector3.Normalize(to);
        var axis = Vector3.Cross(from, to);
        var sine = axis.Length();
        if (sine < 1e-6f)
        {
            return Matrix4x4.Identity;
        }

        var angle = MathF.Atan2(sine, Vector3.Dot(from, to)) * 180f / MathF.PI;
        if (angle > free)
        {
            angle = free + ((stop - free) * MathF.Tanh((angle - free) / (stop - free)));
        }

        return Matrix4x4.CreateFromAxisAngle(axis / sine, Radians(angle));
    }
}
