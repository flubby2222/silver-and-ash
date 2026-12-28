using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The thrust of the silver blade as it is seen (issue #1583, the accepted version A "from the hip"), one per pair of hands: while it is
/// charged the blade is drawn back to the hip, then it thrusts at the crosshair and comes back. It replaces the table of issue #977.
/// <para>
/// The poses are those of the probe (design/proben/animation/klinge-ausholen-1583/skripte/haltungen.json, "huefte"), in 60ths of a
/// second. Blade and hand are one rigid piece; the sleeve has a pose of its own at the same wrist (<see cref="Sleeve"/>, issue #1661). The quick and the fully charged thrust are two tables, blended by how far the
/// blade was drawn back when the thrust began. Only the picture: the hit itself falls in the tick of the swing (<c>Player</c>).
/// </para>
/// </summary>
public sealed class BladeThrust
{
    /// <summary>How long the thrust takes on screen (seconds; the human's verdict of 2026-12-21, "Langsamer (0,36 s)"; before 0.28 s).</summary>
    public const float Seconds = SwingTiming.BladeSeconds;

    /// <summary>
    /// Which share of the thrust is gone when the point arrives (<see cref="SwingTiming.ImpactShare"/>): the hit-stop begins here, and
    /// flash, sound, life bar and death wait for it (<see cref="HeldBlows"/>).
    /// </summary>
    public const float ImpactProgress = SwingTiming.BladeImpact;

    /// <summary>
    /// The thrust is drawn smaller about the eyes by this factor on top of <see cref="WeaponPose.ShrinkTowardsEye"/> (position and
    /// size alike, so the picture stays the same): its fist and blade would otherwise reach 0.38 m from the eyes, past the
    /// <see cref="WeaponPose.Reach"/> of 0.30 m that keeps weapons out of the walls (issue #977).
    /// </summary>
    public const float ShrinkTowardsEye = 0.77f;

    private const float Ticks = Seconds * 60f;
    private const float ImpactTick = 9.17f;

    /// <summary>
    /// The sleeve behind the hand (blade_fist_hand.glb), apart from the turn of the hand: whoever turns the hand leaves the arm alone
    /// (issue #1661). <paramref name="Turn"/>: how the arm runs. <paramref name="Mouth"/>: from the wrist to the middle of the cuff's
    /// mouth, in the arm's own directions (to its seam, along it, across; metres), so the cuff stays at the wrist while both turn.
    /// </summary>
    private readonly record struct Arm(Vector3 Mouth, Quaternion Turn)
    {
        // The middle of the cuff's mouth, the way to the seam of its texture and the way along the arm (elbow to hand), all in the
        // space of the file.
        private static readonly Vector3 FileMouth = new(-0.0409406f, 0.0414079f, -0.0725477f);
        private static readonly Vector3 FileSeam = new(0.7193398f, 0f, -0.6946584f);
        private static readonly Vector3 FileAlong = new(0.6912109f, -0.0995037f, 0.7157699f);

        /// <summary>
        /// An arm by where it points in the picture: <paramref name="yaw"/> to the right and <paramref name="pitch"/> up from straight
        /// ahead, and <paramref name="roll"/>, how far the seam is turned about the arm from up to the right (degrees).
        /// </summary>
        public static Arm Of(float yaw, float pitch, float roll, Vector3 mouth)
        {
            var (y, p, r) = (FistGrip.Radians(yaw), FistGrip.Radians(pitch), FistGrip.Radians(roll));
            var along = new Vector3(MathF.Sin(y) * MathF.Cos(p), MathF.Sin(p), MathF.Cos(y) * MathF.Cos(p));
            var up = Vector3.Normalize(Vector3.UnitY - (along.Y * along));
            var seam = (up * MathF.Cos(r)) + (Vector3.Cross(up, along) * MathF.Sin(r));
            return new(mouth, Quaternion.CreateFromRotationMatrix(Rows(seam, along, Vector3.Cross(seam, along))));
        }

        /// <summary>The way to <paramref name="to"/>, gone by <paramref name="way"/> (0 to 1).</summary>
        public Arm Towards(in Arm to, float way) => new(Vector3.Lerp(Mouth, to.Mouth, way), Quaternion.Slerp(Turn, to.Turn, way));

        /// <summary>File to camera space with the wrist at <paramref name="wrist"/>; mirrored like every model.</summary>
        public Matrix4x4 At(Vector3 wrist)
        {
            var file = Rows(FileSeam, FileAlong, -Vector3.Cross(FileSeam, FileAlong));
            var matrix = Matrix4x4.Transpose(file) * Matrix4x4.CreateFromQuaternion(Turn);
            matrix.Translation = wrist + Vector3.Transform(Mouth, Turn) - Vector3.TransformNormal(FileMouth, matrix);
            return matrix;
        }

        private static Matrix4x4 Rows(Vector3 x, Vector3 y, Vector3 z) =>
            new(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, 0f, 0f, 0f, 1f);
    }

    /// <summary>
    /// Where the blade is and how it is turned. <paramref name="Place"/>: the middle of the grip in the fist (camera space, metres).
    /// <paramref name="Sleeve"/>: the arm behind it.
    /// </summary>
    private readonly record struct Hold(Vector3 Place, Quaternion Turn, Arm Sleeve)
    {
        // The middle of the grip in the space of the file (blade_fist.glb).
        private static readonly Vector3 Fist = new(0f, 0f, -0.042f);

        // The wrist in the same space: here the hand bends against the sleeve, inside the cuff.
        private static readonly Vector3 Wrist = new(-0.052f, 0.043f, -0.084f);

        /// <summary>
        /// A pose by where the blade points (<paramref name="blade"/>) and where the back of the hand looks for its forearm
        /// (<paramref name="hand"/>, wrist to fist): this only says how the blade is turned about itself. The arm that is drawn is
        /// <paramref name="sleeve"/>.
        /// </summary>
        public static Hold Of(Vector3 place, Vector3 blade, Vector3 hand, Arm sleeve)
        {
            var z = Vector3.Normalize(blade);
            var x = Vector3.Normalize(hand - (Vector3.Dot(hand, z) * z));
            var y = Vector3.Cross(z, x);
            return new(place, Quaternion.CreateFromRotationMatrix(new(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, 0f, 0f, 0f, 1f)), sleeve);
        }

        /// <summary>The way to <paramref name="to"/>: the place gone by <paramref name="place"/>, the turn by <paramref name="turn"/> (0 to 1).</summary>
        public Hold Towards(in Hold to, float place, float turn) =>
            new(Vector3.Lerp(Place, to.Place, place), Quaternion.Slerp(Turn, to.Turn, turn), Sleeve.Towards(to.Sleeve, turn));

        /// <summary>The sleeve's file to camera space.</summary>
        public Matrix4x4 SleeveMatrix => Sleeve.At(Vector3.Transform(Wrist, Matrix));

        /// <summary>File to camera space; the mirror is the one every weapon model has (<see cref="WeaponPose"/>), here of y.</summary>
        public Matrix4x4 Matrix
        {
            get
            {
                var matrix = Matrix4x4.CreateScale(1f, -1f, 1f) * Matrix4x4.CreateFromQuaternion(Turn);
                matrix.Translation = Place - Vector3.TransformNormal(Fist, matrix);
                return matrix;
            }
        }
    }

    // One stretch of the thrust: until when, how the way there is gone, and to which pose.
    private readonly record struct Stretch(float Until, Func<float, float> Way, Hold Hold);

    private static readonly Hold Rest = Hold.Of(new(-0.170f, -0.125f, 0.300f), new(0.12f, 0.52f, 0.85f), new(0.30f, 0f, 0.95f),
        Arm.Of(-10.7f, 7.5f, 124.9f, new(0.0001f, -0.0341f, -0.0242f)));

    // The way back to the hip bends towards this one.
    private static readonly Hold DrawnHalf = Hold.Of(new(-0.205f, -0.125f, 0.280f), new(0.10f, 0.35f, 0.93f), new(0.45f, 0.10f, 0.85f),
        Arm.Of(-16.2f, 2.4f, 135.2f, new(0.0058f, -0.0473f, -0.0300f)));

    private static readonly Hold Drawn = Hold.Of(new(-0.185f, -0.105f, 0.175f), new(0.24f, 0.06f, 0.97f), new(0.90f, 0f, 0.45f),
        Arm.Of(-2.1f, 3.0f, 140.4f, new(0.0009f, -0.0350f, -0.0267f)));

    // Back a little, forward, a touch further, and off.
    private static readonly Stretch[] Quick =
    [
        new(4.6f, Out, Hold.Of(new(-0.200f, -0.140f, 0.250f), new(0.12f, 0.33f, 0.93f), new(0.45f, 0.10f, 0.85f),
            Arm.Of(-14.6f, 0.7f, 140.2f, new(-0.0042f, -0.0460f, -0.0263f)))),
        new(ImpactTick, QuickThrust, Hold.Of(new(-0.100f, -0.119f, 0.360f), new(0.21f, 0.28f, 0.94f), new(0.70f, 0.40f, 0.60f),
            Arm.Of(9.3f, 22.0f, 114.4f, new(-0.0003f, -0.0357f, -0.0290f)))),
        new(12f, Out, Hold.Of(new(-0.099f, -0.118f, 0.370f), new(0.205f, 0.275f, 0.94f), new(0.70f, 0.40f, 0.60f),
            Arm.Of(8.2f, 21.1f, 114.7f, new(-0.0006f, -0.0364f, -0.0262f)))),
        new(16f, Soft, Hold.Of(new(-0.160f, -0.128f, 0.308f), new(0.15f, 0.40f, 0.90f), new(0.45f, 0.15f, 0.85f),
            Arm.Of(-2.6f, 10.7f, 117.7f, new(0.0005f, -0.0349f, -0.0265f)))),
    ];

    private static readonly Stretch[] Charged =
    [
        new(3f, Out, Hold.Of(new(-0.195f, -0.112f, 0.160f), new(0.25f, 0.04f, 0.97f), new(0.90f, 0f, 0.45f),
            Arm.Of(-0.3f, 3.5f, 140.5f, new(-0.0012f, -0.0353f, -0.0255f)))),
        new(ImpactTick, ChargedThrust, Hold.Of(new(-0.080f, -0.112f, 0.420f), new(0.17f, 0.24f, 0.95f), new(0.85f, 0.30f, 0.45f),
            Arm.Of(9.3f, 22.0f, 114.4f, new(-0.0014f, -0.0358f, -0.0255f)))),
        new(12.5f, OutFast, Hold.Of(new(-0.078f, -0.110f, 0.434f), new(0.17f, 0.235f, 0.955f), new(0.85f, 0.25f, 0.45f),
            Arm.Of(7.6f, 20.5f, 114.8f, new(0.0007f, -0.0357f, -0.0261f)))),
        new(17f, Soft, Hold.Of(new(-0.165f, -0.135f, 0.320f), new(0.13f, 0.38f, 0.92f), new(0.50f, 0.15f, 0.80f),
            Arm.Of(-5.9f, 7.3f, 118.9f, new(0.0007f, -0.0367f, -0.0256f)))),
    ];

    private Hold _from = Rest;
    private Hold _now = Rest;
    private float _charged;

    /// <summary>The grip (file to camera space, without tremble, bob and sway) as of the last <see cref="Step"/>.</summary>
    public Matrix4x4 Pose => _now.Matrix;

    /// <summary>
    /// The sleeve (file to camera space) as of the last <see cref="Step"/>, as <see cref="Pose"/>. Its arm runs as it did before the
    /// blade got its new hand (v0.14.0): the hand bends in the cuff, the arm does not follow its turns (issue #1661).
    /// </summary>
    public Matrix4x4 Sleeve => _now.SleeveMatrix;

    /// <summary>The thrust's <paramref name="pose"/> placed as drawn: with the hands' soft motion, shrunk towards the eyes (game and tests use this one).</summary>
    public static Matrix4x4 Placed(Matrix4x4 pose, Matrix4x4 modelMotion) => pose * modelMotion * Matrix4x4.CreateScale(ShrinkTowardsEye);

    /// <summary>A thrust begins, from the pose the blade is in. <paramref name="windUp"/>: how far it is drawn back (0 to 1).</summary>
    public void Begin(float windUp)
    {
        _from = _now;
        _charged = Soft(Math.Clamp((windUp - 0.3f) / 0.6f, 0f, 1f));
    }

    /// <summary>Puts the blade where it is when <paramref name="swing"/> of its thrust is gone (1 = over) and it is drawn back by <paramref name="windUp"/>.</summary>
    public void Step(float swing, float windUp)
    {
        var rest = DrawnBack(Math.Clamp(windUp, 0f, 1f));
        _now = swing >= 1f ? rest : At(MathF.Max(swing, 0f) * Ticks, rest);
    }

    // Along the bow from the rest to the hip.
    private static Hold DrawnBack(float windUp) =>
        Rest.Towards(DrawnHalf, windUp, windUp).Towards(DrawnHalf.Towards(Drawn, windUp, windUp), windUp, windUp);

    private Hold At(float tick, in Hold rest)
    {
        var before = _from;
        var begin = 0f;
        for (var i = 0; i < Quick.Length; i++)
        {
            var (quick, charged) = (Quick[i], Charged[i]);
            var until = float.Lerp(quick.Until, charged.Until, _charged);
            var hold = quick.Hold.Towards(charged.Hold, _charged, _charged);
            if (tick < until)
            {
                var way = (_charged > 0.5f ? charged : quick).Way((tick - begin) / (until - begin));
                return before.Towards(hold, way, way);
            }

            before = hold;
            begin = until;
        }

        var back = Soft((tick - begin) / (Ticks - begin));
        return before.Towards(rest, back, back);
    }

    // How a stretch is gone through, 0 to 1.
    private static float Out(float u) => 1f - ((1f - u) * (1f - u));

    private static float OutFast(float u) => 1f - ((1f - u) * (1f - u) * (1f - u));

    private static float Soft(float u) => u * u * (3f - (2f * u));

    private static float QuickThrust(float u) => MathF.Pow(u, 1.8f);

    private static float ChargedThrust(float u) => MathF.Pow(u, 2f);
}
