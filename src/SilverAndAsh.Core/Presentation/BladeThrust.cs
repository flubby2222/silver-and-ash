using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The thrust of the silver blade as it is seen (issue #1583, the accepted version A "from the hip"), one per pair of hands: while it is
/// charged the blade is drawn back to the hip, then it thrusts at the crosshair and comes back. It replaces the table of issue #977.
/// <para>
/// The poses are those of the probe (design/proben/animation/klinge-ausholen-1583/skripte/haltungen.json, "huefte"), in 60ths of a
/// second. Blade, hand and sleeve are one rigid piece. The quick and the fully charged thrust are two tables, blended by how far the
/// blade was drawn back when the thrust began. Only the picture: the hit itself falls in the tick of the swing (<c>Player</c>).
/// </para>
/// </summary>
public sealed class BladeThrust
{
    /// <summary>How long the thrust takes on screen (seconds; the human's verdict of 2026-12-21, "Langsamer (0,36 s)"; before 0.28 s).</summary>
    public const float Seconds = 0.364f;

    /// <summary>
    /// Which share of the thrust is gone when the point arrives (<see cref="MeleeModelFiles.ImpactShare"/>): the hit-stop begins here, and
    /// flash, sound, life bar and death wait for it (<see cref="HeldBlows"/>).
    /// </summary>
    public const float ImpactProgress = 0.42f;

    /// <summary>
    /// The thrust is drawn smaller about the eyes by this factor on top of <see cref="WeaponPose.ShrinkTowardsEye"/> (position and
    /// size alike, so the picture stays the same): its fist and blade would otherwise reach 0.38 m from the eyes, past the
    /// <see cref="WeaponPose.Reach"/> of 0.30 m that keeps weapons out of the walls (issue #977).
    /// </summary>
    public const float ShrinkTowardsEye = 0.77f;

    private const float Ticks = Seconds * 60f;
    private const float ImpactTick = 9.17f;

    /// <summary>
    /// Where the blade is and how it is turned. <paramref name="Place"/>: the middle of the grip in the fist (camera space, metres).
    /// </summary>
    private readonly record struct Hold(Vector3 Place, Quaternion Turn)
    {
        // The middle of the grip in the space of the file (blade_fist.glb).
        private static readonly Vector3 Fist = new(0f, 0f, -0.042f);

        /// <summary>
        /// A pose by where the blade points (<paramref name="blade"/>) and where the forearm comes from (<paramref name="arm"/>, elbow to
        /// hand): the arm only says how the blade is turned about itself, its angle to the blade is built into the model.
        /// </summary>
        public static Hold Of(Vector3 place, Vector3 blade, Vector3 arm)
        {
            var z = Vector3.Normalize(blade);
            var x = Vector3.Normalize(arm - (Vector3.Dot(arm, z) * z));
            var y = Vector3.Cross(z, x);
            return new(place, Quaternion.CreateFromRotationMatrix(new(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, 0f, 0f, 0f, 1f)));
        }

        /// <summary>The way to <paramref name="to"/>: the place gone by <paramref name="place"/>, the turn by <paramref name="turn"/> (0 to 1).</summary>
        public Hold Towards(in Hold to, float place, float turn) =>
            new(Vector3.Lerp(Place, to.Place, place), Quaternion.Slerp(Turn, to.Turn, turn));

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

    private static readonly Hold Rest = Hold.Of(new(-0.170f, -0.125f, 0.300f), new(0.12f, 0.52f, 0.85f), new(0.30f, 0f, 0.95f));

    // The way back to the hip bends towards this one.
    private static readonly Hold DrawnHalf = Hold.Of(new(-0.205f, -0.125f, 0.280f), new(0.10f, 0.35f, 0.93f), new(0.45f, 0.10f, 0.85f));

    private static readonly Hold Drawn = Hold.Of(new(-0.185f, -0.105f, 0.175f), new(0.24f, 0.06f, 0.97f), new(0.90f, 0f, 0.45f));

    // Back a little, forward, a touch further, and off.
    private static readonly Stretch[] Quick =
    [
        new(4.6f, Out, Hold.Of(new(-0.200f, -0.140f, 0.250f), new(0.12f, 0.33f, 0.93f), new(0.45f, 0.10f, 0.85f))),
        new(ImpactTick, QuickThrust, Hold.Of(new(-0.100f, -0.119f, 0.360f), new(0.21f, 0.28f, 0.94f), new(0.70f, 0.40f, 0.60f))),
        new(12f, Out, Hold.Of(new(-0.099f, -0.118f, 0.370f), new(0.205f, 0.275f, 0.94f), new(0.70f, 0.40f, 0.60f))),
        new(16f, Soft, Hold.Of(new(-0.160f, -0.128f, 0.308f), new(0.15f, 0.40f, 0.90f), new(0.45f, 0.15f, 0.85f))),
    ];

    private static readonly Stretch[] Charged =
    [
        new(3f, Out, Hold.Of(new(-0.195f, -0.112f, 0.160f), new(0.25f, 0.04f, 0.97f), new(0.90f, 0f, 0.45f))),
        new(ImpactTick, ChargedThrust, Hold.Of(new(-0.080f, -0.112f, 0.420f), new(0.17f, 0.24f, 0.95f), new(0.85f, 0.30f, 0.45f))),
        new(12.5f, OutFast, Hold.Of(new(-0.078f, -0.110f, 0.434f), new(0.17f, 0.235f, 0.955f), new(0.85f, 0.25f, 0.45f))),
        new(17f, Soft, Hold.Of(new(-0.165f, -0.135f, 0.320f), new(0.13f, 0.38f, 0.92f), new(0.50f, 0.15f, 0.80f))),
    ];

    private Hold _from = Rest;
    private Hold _now = Rest;
    private float _charged;

    /// <summary>The grip (file to camera space, without tremble, bob and sway) as of the last <see cref="Step"/>.</summary>
    public Matrix4x4 Pose => _now.Matrix;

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
