using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// PROBE, not for main (issue #1452): a hand that holds one throwing knife by its blade between thumb and forefinger, and
/// the throw out of the wrist. Set SILVERASH_KNIFEHAND to "a" (one knife) or "b" (the spare knives between the other
/// fingers) to see it; anything else shows the hand of the game.
/// </summary>
internal sealed class KnifeThrowProbe(TexturedModel hand, TexturedModel knife, IReadOnlyList<Matrix4x4> inHand) : IDisposable
{
    /// <summary>The variant asked for, or null.</summary>
    public static string? Variant { get; } = Environment.GetEnvironmentVariable("SILVERASH_KNIFEHAND") is "a" or "b" ? Environment.GetEnvironmentVariable("SILVERASH_KNIFEHAND") : null;

    /// <summary>The knife as the hand holds it at rest, and the eye (world); a thrown knife begins there.</summary>
    public static (Matrix4x4 Knife, Vector3 Eye)? Held { get; private set; }

    public static IReadOnlyList<RigPart> Parts { get; } =
        [new("hand0", null), new("hand1", null), new("hand2", null), new("arm_cuff", null), new("arm_forearm", null)];

    // The ticks of the table (the wait between two throws) and the tick at which the next knife is in the hand.
    private const float TableTicks = 60f;
    private const float NextKnifeAt = 25f;
    private const float RefilledAt = 0.22f;
    private const float ArmShare = 0.35f;

    // tick; the wrist moved by x, y, z (camera space, metres); turned forward, to the left, rolled (degrees); fingers
    // (0 hold, 1 let go, 2 followed through).
    private static readonly float[][] Throw =
    [
        [0, 0.000f, 0.000f, 0.000f, 0, 0, 0, 0.0f],
        [2, -0.010f, 0.008f, 0.014f, 18, 8, -4, 1.0f],
        [4, -0.022f, 0.006f, 0.026f, 32, 18, -10, 1.6f],
        [7, -0.032f, -0.006f, 0.032f, 40, 26, -16, 2.0f],
        [12, -0.034f, -0.017f, 0.030f, 41, 28, -18, 1.9f],
        [19, -0.014f, -0.056f, -0.018f, 32, 18, -12, 1.2f],
        [24, 0.006f, -0.096f, -0.082f, 18, 4, 0, 0.3f],
        [27, 0.008f, -0.096f, -0.088f, 8, 0, 4, 0.0f],
        [38, 0.004f, 0.007f, 0.000f, -9, 0, 3, 0.0f],
        [46, 0.000f, -0.004f, 0.002f, 4, 0, 0, 0.0f],
        [54, 0.000f, 0.001f, 0.000f, -1, 0, 0, 0.0f],
        [60, 0.000f, 0.000f, 0.000f, 0, 0, 0, 0.0f],
    ];

    // The hand with nothing left to throw: lower, open.
    private static readonly float[] Empty = [0, -0.004f, -0.014f, 0.004f, 12, 6, -6, 1.0f];

    // The reload over its progress in percent; the same columns, on top of the hand with the knife.
    private static readonly float[][] Load =
    [
        [0, -0.004f, -0.014f, 0.004f, 12, 6, -6, 1.0f],
        [13, 0.010f, -0.100f, -0.095f, 20, 0, 6, 0.5f],
        [24, 0.010f, -0.104f, -0.100f, 14, 0, 8, 0.0f],
        [34, 0.010f, -0.098f, -0.095f, 12, 0, 8, 0.0f],
        [48, 0.004f, -0.026f, -0.014f, 10, -6, 12, 0.0f],
        [56, 0.000f, -0.030f, -0.020f, 14, -8, 16, 0.0f],
        [72, 0.000f, -0.027f, -0.018f, 12, -8, 14, 0.0f],
        [84, -0.002f, 0.010f, 0.002f, -13, 0, 2, 0.0f],
        [91, 0.000f, -0.004f, 0.003f, 6, 0, -1, 0.0f],
        [100, 0.000f, 0.000f, 0.000f, 0, 0, 0, 0.0f],
    ];

    private readonly Matrix4x4[] _still = [Matrix4x4.Identity];
    private readonly Matrix4x4[] _knifeFrame = new Matrix4x4[1];
    private readonly Vector3[] _bent = new Vector3[hand.CornerCount(0)];

    public static KnifeThrowProbe? TryLoad(string directory, SilverAndAsh.Core.Logging.FileLog? log)
    {
        if (Variant is not { } variant
            || TexturedModel.TryLoad(Path.Combine(directory, $"knife_throw_hand_{variant}.glb"), Parts, log) is not { } hand
            || TexturedModel.TryLoad(Path.Combine(directory, ThrowingKnivesPose.KnifeFile), ThrowingKnivesPose.Parts, log) is not { } knife)
        {
            return null;
        }

        return new KnifeThrowProbe(hand, knife, KnifeThrowProbeSeats.Of(variant));
    }

    /// <summary>Draws hand, sleeve and knives. The arguments are those of the game's own hand.</summary>
    public void Draw(int rounds, int size, bool reloading, float reload, float reloadWeight, float wait, float throwTick, Matrix4x4 motion)
    {
        var tick = Math.Clamp(wait, 0f, 1f) * TableTicks;
        // A wait broken off by another weapon starts anew, but nothing was thrown: the hand comes up with the next knife.
        if (throwTick >= ThrowingKnivesPose.ThrowTicks && tick < 30f)
        {
            tick = 30f;
        }

        var row = Sample(Throw, tick);
        if (rounds == 0)
        {
            row = Mix(row, Empty, Smooth((tick - 9f) / 22f));
        }

        if (reloadWeight > 0f)
        {
            // Until the hand is down it leaves from where it was: open and empty, or with the knives still in it.
            var load = Sample(Load, reload * 100f);
            if (rounds > 0 && reload < RefilledAt)
            {
                load = [.. load];
                load[7] = 0f;
            }

            row = Mix(row, load, reloadWeight);
        }

        var refilled = reloading && reload >= RefilledAt;
        var left = refilled ? size : rounds;
        var holds = left > 0 && (refilled || tick >= NextKnifeAt);
        var spare = holds ? left - 1 : left;

        var wrist = Vector3.Transform(hand.Rig.Pivots[3], WeaponPose.FileToCamera);
        var shift = new Vector3(row[1], row[2], row[3]);
        Held = (inHand[0] * WeaponPose.FileToCamera * Matrix4x4.CreateTranslation(wrist) * motion, Vector3.Transform(Vector3.Zero, motion));

        // The sleeve is one straight piece: it turns around the wrist so that it keeps pointing at the elbow, which
        // follows the hand only in part.
        var toWrist = Vector3.Normalize(Vector3.Transform(hand.Rig.Pivots[3] - hand.Rig.Pivots[4], WeaponPose.FileToCamera));
        var elbow = wrist - (toWrist * 0.50f);
        var bend = Quaternion.CreateFromRotationMatrix(
            Matrix4x4.CreateRotationZ(Radians(-row[6])) *
            Matrix4x4.CreateRotationX(Radians(row[4])) *
            Matrix4x4.CreateRotationY(Radians(-row[5])));
        // Part of the turn comes out of the forearm, so the hand never presses through the cuff.
        var arm = Turn(toWrist, Vector3.Normalize(wrist + shift - elbow - (shift * 0.35f))) *
            Matrix4x4.CreateFromQuaternion(Quaternion.Slerp(Quaternion.Identity, bend, ArmShare));
        var place = Matrix4x4.CreateTranslation(wrist + shift) * motion;
        hand.DrawPart(3, WeaponPose.FileToCamera * arm * place);
        hand.DrawPart(4, Matrix4x4.CreateTranslation(hand.Rig.Pivots[4] - hand.Rig.Pivots[3]) * WeaponPose.FileToCamera * arm * place);

        var turned = WeaponPose.FileToCamera * Matrix4x4.CreateFromQuaternion(bend) * place;
        DrawHand(turned, Math.Clamp(row[7], 0f, 2f));
        if (holds)
        {
            DrawKnife(inHand[0] * turned);
        }

        for (var i = 1; i < inHand.Count && i <= spare; i++)
        {
            DrawKnife(inHand[i] * turned);
        }
    }

    // The fingers between two of the three postures of the file: the corners blended, drawn with the nearer one's shading.
    private void DrawHand(Matrix4x4 frame, float open)
    {
        var from = Math.Min((int)open, 1);
        var u = open - from;
        var a = hand.Geometry(from).Positions;
        var b = hand.Geometry(from + 1).Positions;
        for (var i = 0; i < _bent.Length; i++)
        {
            _bent[i] = Vector3.Lerp(a[i], b[i], u);
        }

        hand.DrawBent(u < 0.5f ? from : from + 1, frame, _bent);
    }

    private void DrawKnife(Matrix4x4 pose)
    {
        knife.Rig.Pose(_still, pose, _knifeFrame);
        knife.DrawPart(0, _knifeFrame[0]);
    }

    // The table read at a tick, soft through every row (Hermite, the slope from the rows beside it, flat where a value turns).
    private static float[] Sample(float[][] rows, float at)
    {
        var i = 0;
        while (i < rows.Length - 2 && at >= rows[i + 1][0])
        {
            i++;
        }

        var (p, q) = (rows[i], rows[i + 1]);
        var h = q[0] - p[0];
        var u = Math.Clamp((at - p[0]) / h, 0f, 1f);
        var result = new float[p.Length];
        for (var c = 1; c < p.Length; c++)
        {
            var (m0, m1) = (Slope(rows, i, c) * h, Slope(rows, i + 1, c) * h);
            var (u2, u3) = (u * u, u * u * u);
            result[c] = (((2f * u3) - (3f * u2) + 1f) * p[c]) + ((u3 - (2f * u2) + u) * m0) + (((-2f * u3) + (3f * u2)) * q[c]) + ((u3 - u2) * m1);
        }

        return result;
    }

    private static float Slope(float[][] rows, int i, int c)
    {
        if (i == rows.Length - 1)
        {
            return 0f;
        }

        var after = (rows[i + 1][c] - rows[i][c]) / (rows[i + 1][0] - rows[i][0]);
        // The first row is the release: the hand is already on its way.
        if (i == 0)
        {
            return after;
        }

        var before = (rows[i][c] - rows[i - 1][c]) / (rows[i][0] - rows[i - 1][0]);
        return before * after <= 0f ? 0f : 2f * before * after / (before + after);
    }

    private static float[] Mix(float[] a, float[] b, float u) => [.. a.Select((value, i) => value + ((b[i] - value) * u))];

    private static Matrix4x4 Turn(Vector3 from, Vector3 to)
    {
        var axis = Vector3.Cross(from, to);
        return axis.LengthSquared() < 1e-10f
            ? Matrix4x4.Identity
            : Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(Math.Clamp(Vector3.Dot(from, to), -1f, 1f)));
    }

    private static float Smooth(float u)
    {
        u = Math.Clamp(u, 0f, 1f);
        return u * u * (3f - (2f * u));
    }

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;

    public void Dispose()
    {
        hand.Dispose();
        knife.Dispose();
    }
}
