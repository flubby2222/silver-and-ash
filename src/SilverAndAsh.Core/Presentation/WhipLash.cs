using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>What <see cref="WhipLash.Place"/> placed.</summary>
/// <param name="Strike">The parts are those of the strike file (whip_strike.glb), otherwise those of the rest file.</param>
/// <param name="InWorld">The lash is behind the hand or thrown into the world, metres long: it belongs into the world's depth, so walls in front of it hide it. Otherwise it is drawn with the weapons.</param>
public readonly record struct WhipPicture(bool Strike, bool InWorld);

/// <summary>
/// Where the links of the whip's lash are (issue #1379, the accepted round 9), one per pair of hands. The turns of the links
/// come from <see cref="WhipPose"/>; here the lash is hung on the tip of the handle in the fist and, while it strikes, laid
/// along a curve: a loop that rides forward from the handle to the target, a flick at the crack, then it drops and is drawn
/// back into the coil. Everything in camera space (x right, y up, z forward, the eye at 0), soft movements included.
/// <para>
/// At rest and in the first and last moments of a swing the lash is a coil within <see cref="WeaponPose.Reach"/>, drawn with
/// the weapons. In between it reaches metres into the world and is not shrunk: the same picture, but walls hide it.
/// </para>
/// </summary>
public sealed class WhipLash
{
    /// <summary>
    /// The share of the swing from which the lash is put behind the hand: every link near it further from the eye and as much
    /// larger. That is the same picture, but opening the coil sinks past the fist and the sleeve, and beside them it would pierce
    /// both (rule W7 of the art bible, tested). From here on the lash belongs into the world's depth.
    /// </summary>
    public const float BehindTheHand = 0.05f;

    /// <summary>The share of the swing at which the lash leaves the coil for the world ...</summary>
    public const float LeavesCoil = 0.12f;

    /// <summary>... and from which it is back in it.</summary>
    public const float BackInCoil = 0.9f;

    /// <summary>How far from the eye any link of the coil is at most (metres).</summary>
    public const float CoilReach = 0.27f;

    /// <summary>
    /// The strike file's lash is this much stouter than the rest file's (tools/models/whip.py). Drawn small in the coil its
    /// links are kept as stout as the rest file's, so the lash stays as thick as the handle's neck (issue #984, tested).
    /// </summary>
    public const float StrikeFileStoutness = 1.45f;

    // How many times as far a link at the hand is put behind it (BehindTheHand); from BehindEnds metres on it stays where it is.
    private const float Behind = 1.8f;
    private const float BehindStarts = 0.3f;
    private const float BehindEnds = 1.2f;

    // Charged, the handle is raised out of the picture: the loop swings this far round its tip into the view.
    private const float HangDegrees = 45f;

    // Where the thrown lash goes, as picture slopes (x/z, y/z) and depth: out of the handle's tip, up and over to the right and
    // down onto the target beside the crosshair. Straight ahead it would be seen end-on, as a stub.
    private static readonly (float U, float V, float Z)[] Path =
    [
        (0.08f, 0.49f, 1.2f), (0.43f, 0.43f, 2.2f), (0.35f, 0.14f, 3.4f), (0.054f, -0.03f, 4.8f),
    ];

    private const int Last = WhipPose.SegmentCount;   // the link with the dagger; the handle is part 0

    private readonly Matrix4x4[] _turns = new Matrix4x4[WhipPose.Parts.Count];
    private readonly Matrix4x4[] _onReference = new Matrix4x4[WhipPose.Parts.Count];
    private readonly Vector3[] _coil = new Vector3[WhipPose.Parts.Count];   // the links as last placed at rest
    private bool _coiled;

    /// <summary>
    /// Places every part of the whip (in the order of <see cref="WhipPose.Parts"/>).
    /// </summary>
    /// <param name="rest">The rig of the rest file.</param>
    /// <param name="strike">The rig of the strike file.</param>
    /// <param name="handle">The handle in the fist, file to camera space, without soft movements.</param>
    /// <param name="soft">The soft movements of the hands (<see cref="HandsMotion.Soft"/>).</param>
    /// <param name="swing">How much of the swing is gone (1 = over).</param>
    /// <param name="windUp">How far the arm is drawn back (0 to 1).</param>
    /// <param name="charge">The charge of the whip.</param>
    /// <param name="frames">Gets, per part, corner relative to its pivot to camera space.</param>
    public WhipPicture Place(
        Rig rest, Rig strike, Matrix4x4 handle, Matrix4x4 soft, float swing, float windUp, WhipCharge charge, Span<Matrix4x4> frames)
    {
        ArgumentNullException.ThrowIfNull(rest);
        ArgumentNullException.ThrowIfNull(strike);
        ArgumentNullException.ThrowIfNull(charge);
        var reference = WhipPose.LashReference(WeaponPose.SwingCurve(swing), windUp);
        var inCoil = HandsMotion.LoopMotion(soft);
        var hang = HangDegrees * windUp;
        var coiled = swing >= BackInCoil;
        if (coiled)
        {
            // Swinging back, this is where the coil at rest will be: the lash closes into it without a jump.
            WhipPose.RestTurns(charge.Loop, _turns);
            Hang(rest, handle * inCoil, reference * inCoil, 0f, hang, frames);
            KeepCoil(frames);
        }

        var picture = new WhipPicture(Strike: swing < 1f, InWorld: swing is >= BehindTheHand and < BackInCoil);
        var thrown = swing is >= LeavesCoil and < BackInCoil;
        if (picture.Strike)
        {
            var aim = WhipPose.LashTurns(swing, charge.Released, _turns);
            var stout = Math.Max(1f, 1f / (StrikeFileStoutness * WhipPose.LashSize(swing)));
            var motion = thrown ? soft : inCoil;
            Hang(strike, handle * motion, reference * motion, thrown ? aim : 0f, hang, frames);
            Thicken(stout, frames);
            if (thrown)
            {
                Throw(swing, frames);
            }
            else if (_coiled)
            {
                Close(swing < LeavesCoil ? 1f - Soft(swing / LeavesCoil) : Soft((swing - BackInCoil) / (1f - BackInCoil)), frames);
            }
        }

        if (!thrown)
        {
            KeepInReach(frames);
        }

        if (picture.InWorld)
        {
            for (var part = 1; part <= Last; part++)
            {
                var far = Math.Clamp((frames[part].Translation.Z - BehindStarts) / (BehindEnds - BehindStarts), 0f, 1f);
                frames[part] *= Matrix4x4.CreateScale(Behind + ((1f - Behind) * far));
            }
        }

        frames[0] = Matrix4x4.CreateTranslation((picture.Strike ? strike : rest).Pivots[0]) * handle * HandsMotion.ModelMotion(soft);
        return picture;
    }

    // Every link posed on the reference handle, then moved so the lash starts at the tip of the handle in the fist and,
    // as far as it is aimed, still ends at the same point.
    private void Hang(Rig whip, Matrix4x4 handle, Matrix4x4 reference, float aim, float hangDegrees, Span<Matrix4x4> frames)
    {
        whip.Pose(_turns, handle, frames);
        var root = frames[1].Translation;
        whip.Pose(_turns, reference, _onReference);
        var from = _onReference[1].Translation;
        var tip = _onReference[Last].Translation;
        var place = Matrix4x4.CreateTranslation(-from) *
            ShortestTurn(tip - from, tip - root, aim) *
            Matrix4x4.CreateRotationZ(FistGrip.Radians(hangDegrees * (1f - aim))) *
            Matrix4x4.CreateTranslation(root);
        for (var part = 1; part <= Last; part++)
        {
            frames[part] = _onReference[part] * place;
        }
    }

    // The thrown lash along its curve.
    private static void Throw(float swing, Span<Matrix4x4> frames)
    {
        var weight = Soft((swing - LeavesCoil) / 0.12f) * (1f - Soft((swing - 0.56f) / 0.34f));
        if (weight <= 0f)
        {
            return;
        }

        // The loop runs from the handle to the tip and is there when the blow lands.
        var front = 0.2f + (0.8f * Soft((swing - 0.14f) / (WeaponPose.HoldEnd - 0.14f)));
        var crack = MathF.Sin(MathF.PI * Math.Clamp((swing - 0.40f) / 0.09f, 0f, 1f));
        var sag = Soft((swing - 0.43f) / 0.25f);
        Span<Vector3> moved = stackalloc Vector3[Last + 1];
        Span<float> thick = stackalloc float[Last + 1];
        var root = frames[1].Translation;
        for (var part = 1; part <= Last; part++)
        {
            var along = (part - 1) / (float)(Last - 1);
            var point = part == 1 ? root : Vector3.Lerp(frames[part].Translation, OnCurve(root, along, front, crack, sag), weight);
            moved[part] = point;

            // Far off, the model's own links are a thread: drawn thicker the further they are.
            var far = Math.Clamp((point.Z - 1.2f) / 2.5f, 0f, 1f);
            thick[part] = 1f + ((part == Last ? 0.6f : 1.8f) * far * weight);
        }

        LayAlong(moved, thick, frames);
    }

    // The coil opening out of the one last seen at rest, or closing into the one at rest (kept: how much of that one).
    private void Close(float kept, Span<Matrix4x4> frames)
    {
        Span<Vector3> moved = stackalloc Vector3[Last + 1];
        Span<float> thick = stackalloc float[Last + 1];
        thick.Fill(1f);
        for (var part = 1; part <= Last; part++)
        {
            moved[part] = Vector3.Lerp(frames[part].Translation, _coil[part], kept);
        }

        LayAlong(moved, thick, frames);
    }

    private void KeepCoil(ReadOnlySpan<Matrix4x4> frames)
    {
        for (var part = 1; part <= Last; part++)
        {
            _coil[part] = frames[part].Translation;
        }

        _coiled = true;
    }

    // The place of a link that is `along` the lash (0 handle, 1 tip) while its loop has come as far as `front`.
    private static Vector3 OnCurve(Vector3 root, float along, float front, float crack, float sag)
    {
        var point = OnPath(root, along <= front ? along : front - (0.8f * (along - front)));
        var depth = point.Z;
        if (along > front)
        {
            // The part still coming trails back above the part already laid out.
            var lift = depth * Soft((along - front) / 0.15f);
            point += new Vector3(0.07f, 0.12f, 0f) * lift;
        }

        point.Y += depth * ((0.13f * crack * Soft((along - 0.7f) / 0.3f)) - (sag * ((0.16f * along) + (0.20f * along * (1f - along)))));
        point.X -= depth * 0.05f * crack * MathF.Sin(MathF.PI * along);
        return point;
    }

    // A point on the curve from the root of the lash through Path (Catmull-Rom), run from 0 to 1.
    private static Vector3 OnPath(Vector3 root, float run)
    {
        var way = Math.Clamp(run, 0f, 1f) * Path.Length;
        var k = Math.Min((int)way, Path.Length - 1);
        var x = way - k;
        Vector3 p0 = At(k - 1), p1 = At(k), p2 = At(k + 1), p3 = At(k + 2);
        return 0.5f * ((2f * p1) + ((p2 - p0) * x) + (((2f * p0) - (5f * p1) + (4f * p2) - p3) * x * x) +
            (((3f * p1) - p0 - (3f * p2) + p3) * x * x * x));

        Vector3 At(int i)
        {
            if (i <= 0)
            {
                return root;
            }

            var (u, v, z) = Path[Math.Min(i, Path.Length) - 1];
            return new Vector3(u * z, v * z, z);
        }
    }

    // The links moved to new places, each turned and stretched to reach the next one.
    private static void LayAlong(ReadOnlySpan<Vector3> moved, ReadOnlySpan<float> thick, Span<Matrix4x4> frames)
    {
        Span<Vector3> old = stackalloc Vector3[Last + 1];
        for (var part = 1; part <= Last; part++)
        {
            old[part] = frames[part].Translation;
        }

        for (var part = 1; part <= Last; part++)
        {
            var link = Math.Min(part, Last - 1);
            var have = old[link + 1] - old[link];
            var want = moved[link + 1] - moved[link];
            var stretch = have.LengthSquared() > 1e-12f ? want.Length() / have.Length() : 1f;
            frames[part] = Matrix4x4.CreateScale(thick[part], thick[part], stretch) * frames[part] *
                Matrix4x4.CreateTranslation(-old[part]) * ShortestTurn(have, want, 1f) * Matrix4x4.CreateTranslation(moved[part]);
        }
    }

    // Every link made thicker, not longer; the dagger at the end only by a part of it.
    private static void Thicken(float stout, Span<Matrix4x4> frames)
    {
        for (var part = 1; part <= Last; part++)
        {
            var by = part == Last ? 1f + ((Math.Min(stout, DaggerStoutest) - 1f) * 0.4f) : stout;
            frames[part] = Matrix4x4.CreateScale(by, by, 1f) * frames[part];
        }
    }

    private const float DaggerStoutest = 2.3f;

    // The coil keeps within the weapons' reach (rule W11): scaled towards the eye as a whole, which leaves the picture as it is.
    private static void KeepInReach(Span<Matrix4x4> frames)
    {
        // Drawn tight, the coil swings its dagger nearer than the handle: smaller, so it does not loom before the eye.
        frames[Last] = Matrix4x4.CreateScale(Math.Clamp(1f - ((0.2f - frames[Last].Translation.Z) * 6f), 0.5f, 1f)) * frames[Last];
        var far = 0f;
        for (var part = 1; part <= Last; part++)
        {
            far = MathF.Max(far, frames[part].Translation.Length());
        }

        if (far <= CoilReach)
        {
            return;
        }

        var nearer = Matrix4x4.CreateScale(CoilReach / far);
        for (var part = 1; part <= Last; part++)
        {
            frames[part] *= nearer;
        }
    }

    // The shortest turn from one direction to another, gone by `way` (0 to 1).
    private static Matrix4x4 ShortestTurn(Vector3 from, Vector3 to, float way)
    {
        var axis = Vector3.Cross(from, to);
        if (way <= 0f || axis.LengthSquared() <= 1e-12f)
        {
            return Matrix4x4.Identity;
        }

        var cosine = Math.Clamp(Vector3.Dot(Vector3.Normalize(from), Vector3.Normalize(to)), -1f, 1f);
        return Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(cosine) * way);
    }

    private static float Soft(float u) => ArmSwing.Soft(u);
}
