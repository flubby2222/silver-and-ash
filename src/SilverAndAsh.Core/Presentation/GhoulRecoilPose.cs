using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The turns of the parts and the figure (in its own space, before size, facing and place) as a hit reaction shows them.</summary>
public sealed record GhoulRecoilBody(Matrix4x4[] Turns, Matrix4x4 Figure);

/// <summary>
/// The hit reaction of the ghoul (issue #1022, variant B of the probe: the head is thrown back, the jaw drops, the trunk rears a
/// little) on top of the pose it has anyway - the crawl goes on underneath. Arms and legs are solved so that claws and toes stay
/// where they are without the hit (art bible rule 35). Its times are <see cref="HitRecoilProfile.Ghoul"/>.
/// </summary>
public static class GhoulRecoilPose
{
    // How far the parts are thrown at the full pose (degrees; metres for Push and Rise) - and on top by the kick of a further hit.
    private const float TorsoFromFront = -9f;
    private const float TorsoFromBehind = -11f;
    private const float TorsoRoll = -10f;
    private const float TorsoYaw = 6f;
    private const float Rise = 0.005f;
    private const float Head = 32f;
    private const float HeadYaw = 22f;
    private const float HeadRoll = -10f;
    private const float Jaw = -28f;
    private const float KickHead = 16f;
    private const float KickHeadRoll = 10f;
    private const float KickJaw = -14f;
    private const float Push = 0.06f;

    // While it wheels round to the attacker, body and claws come off the floor a little.
    private const float HopBody = 0.10f;
    private const float HopClaws = 0.08f;

    // Elbows and knees stay at least this high (metres), unless the pose without the hit already has them lower.
    private const float JointClear = 0.085f;

    // The index of the jaw in GhoulPose.Parts.
    private const int JawPart = 2;

    // Upper part, lower part, hangs on the torso.
    private static readonly (int Upper, int Lower, bool Arm)[] Limbs =
    [
        (GhoulBody.UpperArmLeft, GhoulBody.ForearmLeft, true),
        (GhoulBody.UpperArmRight, GhoulBody.ForearmRight, true),
        (7, 8, false),
        (9, 10, false),
    ];

    /// <summary>
    /// Whether <paramref name="ghoul"/> reacts to a hit now: not while it announces a blow and not while it lies open after one
    /// (there the jerk of <see cref="HitReaction"/> stays, so the announcement and the opening read as ever).
    /// </summary>
    public static bool Reacts(Ghoul ghoul)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        return !ghoul.IsDead && ghoul.State is GhoulState.Lurking or GhoulState.Chasing;
    }

    /// <summary>
    /// Whether a hit may turn the shown <paramref name="ghoul"/> to the attacker. Not while it is stunned or staggers (issue #1086): the
    /// rules hold its facing then, and the picture would wheel to the attacker, back to that facing and round again.
    /// </summary>
    public static bool MayTurn(Ghoul ghoul)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        return !Stun.Holds(ghoul.Status) && !ghoul.Stagger.IsActive;
    }

    /// <summary>
    /// How far the wind-up of <paramref name="ghoul"/> is, null without one; a blow struck before it may still show
    /// (<see cref="HitRecoils"/>). The opening after a blow stays as ever.
    /// </summary>
    public static float? WarningOf(Ghoul ghoul)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        return ghoul.IsAnnouncingBlow ? ghoul.WindUpProgress : null;
    }

    /// <summary>
    /// Writes <paramref name="turns"/> and returns the figure in its own space for the pose <paramref name="posture"/> thrown by the
    /// hit of <paramref name="frame"/>. <paramref name="pivots"/>: those of the model drawn (the stronger ghoul has its own).
    /// </summary>
    public static Matrix4x4 Pose(GhoulPosture posture, in RecoilFrame frame, IReadOnlyList<Vector3> pivots, Span<Matrix4x4> turns)
    {
        ArgumentNullException.ThrowIfNull(posture);
        ArgumentNullException.ThrowIfNull(pivots);

        // Where the claws, toes, elbows and knees are without the hit.
        Span<Vector3> stand = stackalloc Vector3[4];
        Span<float> joint = stackalloc float[4];
        posture.Turns(turns);
        var before = posture.Figure(0f, 0f);
        var beforeTorso = TorsoFrame(turns, before, pivots);
        for (var i = 0; i < Limbs.Length; i++)
        {
            var (upper, lower, arm) = Limbs[i];
            var shin = LowerFrame(turns[upper], turns[lower], upper, lower, arm ? beforeTorso : before, arm, pivots);
            stand[i] = Vector3.Transform(Contact(i), shin);
            joint[i] = shin.Translation.Y;
        }

        var moved = Thrown(posture, frame);
        moved.Turns(turns);
        var push = frame.Push.LengthSquared() > 1e-8f ? Vector3.Normalize(frame.Push) : -Vector3.UnitZ;
        var figure = moved.Figure(0f, 0f) * Matrix4x4.CreateTranslation(push * (Push * frame.Body));

        var torso = TorsoFrame(turns, figure, pivots);
        for (var i = 0; i < Limbs.Length; i++)
        {
            var (upper, lower, arm) = Limbs[i];
            var target = stand[i] + new Vector3(0f, frame.Hop * HopClaws, 0f);
            Reach(turns, Limbs[i], Contact(i), target, moved.Lift(lower), arm ? torso : figure, MathF.Min(JointClear, joint[i]), pivots);
        }

        return figure;
    }

    // Trunk, head and jaw of the pose thrown away from the blow.
    private static GhoulPosture Thrown(GhoulPosture posture, in RecoilFrame frame)
    {
        var (body, head, kick, side) = (frame.Body, frame.Head, frame.Kick, frame.Side);
        var p = frame.Push.LengthSquared() > 1e-8f ? Vector3.Normalize(frame.Push) : -Vector3.UnitZ;
        var values = posture.CopyValues();
        values[GhoulBody.Torso] += body * p.Z * (p.Z < 0f ? TorsoFromFront : TorsoFromBehind);
        values[GhoulPosture.TorsoRollAt] += body * TorsoRoll * p.X;
        values[GhoulPosture.TorsoYawAt] += body * TorsoYaw * p.X;
        values[GhoulPosture.RootLiftAt] += (body * Rise) + (frame.Hop * HopBody);
        values[GhoulBody.Head] += (head * Head) + (kick * KickHead);
        values[GhoulPosture.HeadYawAt] += (head * HeadYaw * p.X) + (kick * KickHead * side);
        values[GhoulPosture.HeadRollAt] += (head * HeadRoll * p.X) + (kick * KickHeadRoll * side);
        values[JawPart] += (head * Jaw) + (kick * KickJaw);
        return GhoulPosture.FromValues(values);
    }

    private static Vector3 Contact(int limb) => limb < 2 ? GhoulCrawlTable.HandContact[limb] : GhoulCrawlTable.ToeContact[limb - 2];

    private static Matrix4x4 TorsoFrame(ReadOnlySpan<Matrix4x4> turns, Matrix4x4 figure, IReadOnlyList<Vector3> pivots) =>
        turns[GhoulBody.Torso] * Matrix4x4.CreateTranslation(pivots[GhoulBody.Torso]) * figure;

    private static Matrix4x4 LowerFrame(
        Matrix4x4 upperTurn, Matrix4x4 lowerTurn, int upper, int lower, Matrix4x4 parent, bool arm, IReadOnlyList<Vector3> pivots)
    {
        var offset = arm ? pivots[upper] - pivots[GhoulBody.Torso] : pivots[upper];
        var upperFrame = upperTurn * Matrix4x4.CreateTranslation(offset) * parent;
        return lowerTurn * Matrix4x4.CreateTranslation(pivots[lower] - pivots[upper]) * upperFrame;
    }

    // Two bones, solved in closed form so that nothing can flip from one tick to the next: first the elbow or knee bends
    // until the contact is as far from the shoulder or hip as the target, then the whole limb swings there the short way
    // (keeping the twist of the pose), and only an elbow or knee that would dip towards the floor is swivelled up.
    private static void Reach(
        Span<Matrix4x4> turns, (int Upper, int Lower, bool Arm) limb, Vector3 contact, Vector3 target, float bend, Matrix4x4 parent,
        float clear, IReadOnlyList<Vector3> pivots)
    {
        var (upper, lower, arm) = limb;
        if (!Matrix4x4.Invert(parent, out var back))
        {
            return;
        }

        var offset = arm ? pivots[upper] - pivots[GhoulBody.Torso] : pivots[upper];
        var bone = pivots[lower] - pivots[upper];
        var to = Vector3.Transform(target, back) - offset;
        Vector3 Chain(float lift) => bone + Vector3.Transform(contact, Rig.Lift(lift));

        // From the bend of the pose towards the length that is needed, no further than the limb is straight or folded.
        var want = to.Length();
        var z = bend;
        var length = Chain(z).Length();
        var step = Chain(z + 0.5f).Length() - length > 0f == want > length ? 0.5f : -0.5f;
        for (var i = 0; i < 140 && MathF.Abs(want - length) > 1e-5f; i++)
        {
            var next = Chain(z + step).Length();
            if ((want - next) * (want - length) < 0f)
            {
                z += step * (want - length) / (next - length);
                break;
            }

            if (MathF.Abs(want - next) >= MathF.Abs(want - length))
            {
                break;
            }

            z += step;
            length = next;
        }

        var aim = Vector3.Normalize(Vector3.Transform(Chain(z), turns[upper]));
        var goal = Vector3.Normalize(to);
        var axis = Vector3.Cross(aim, goal);
        var swing = axis.LengthSquared() < 1e-10f
            ? Matrix4x4.Identity
            : Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Atan2(axis.Length(), Vector3.Dot(aim, goal)));
        var turned = turns[upper] * swing;

        // The elbow or knee turns about the line from shoulder to contact: its height is middle + size * cos(angle - best).
        float Height(float angle) =>
            Vector3.Transform(Vector3.Transform(bone, turned * Matrix4x4.CreateFromAxisAngle(goal, angle)) + offset, parent).Y;
        var now = Height(0f);
        if (now < clear - 1e-4f)
        {
            var opposite = Height(MathF.PI);
            var middle = (now + opposite) / 2f;
            var cosine = (now - opposite) / 2f;
            var sine = (Height(MathF.PI / 2f) - Height(-MathF.PI / 2f)) / 2f;
            var size = MathF.Sqrt((cosine * cosine) + (sine * sine));
            var best = MathF.Atan2(sine, cosine);
            var short_ = MathF.Acos(Math.Clamp((clear - middle) / MathF.Max(size, 1e-5f), -1f, 1f));
            turned *= Matrix4x4.CreateFromAxisAngle(goal, best - (MathF.Sign(best) * short_));
        }

        turns[upper] = turned;
        turns[lower] = Rig.Lift(z);
    }
}
