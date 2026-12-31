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
    internal const int JawPart = 2;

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
    /// How far the wind-up or the leap of <paramref name="ghoul"/> is, null without one; a blow struck before it may still show
    /// (<see cref="HitRecoils"/>). The opening after a blow stays as ever.
    /// </summary>
    public static float? WarningOf(Ghoul ghoul)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        return !ghoul.IsAnnouncingBlow ? null
            : ghoul.State == GhoulState.Leaping ? (float)ghoul.Leap!.Ticks / GhoulLeapMotion.StrikesAt : ghoul.WindUpProgress;
    }

    /// <summary>
    /// Writes <paramref name="turns"/> and returns the figure in its own space for the pose <paramref name="posture"/> thrown by the
    /// hit of <paramref name="frame"/> and torn round by the stagger of <paramref name="stagger"/> (issue #1089), each only as far as it is there.
    /// <paramref name="pivots"/>: those of the model drawn (the stronger ghoul has its own).
    /// </summary>
    public static Matrix4x4 Pose(
        GhoulPosture posture, in RecoilFrame frame, IReadOnlyList<Vector3> pivots, Span<Matrix4x4> turns, in GhoulStaggerFrame stagger = default)
    {
        ArgumentNullException.ThrowIfNull(posture);
        ArgumentNullException.ThrowIfNull(pivots);

        // Where the claws, toes, elbows and knees are without the hit.
        Span<Vector3> stand = stackalloc Vector3[4];
        Span<float> joint = stackalloc float[4];
        posture.Turns(turns);
        var before = posture.Figure(0f, 0f);
        var beforeTorso = GhoulLimbs.TorsoFrame(turns, before, pivots);
        for (var i = 0; i < GhoulLimbs.All.Count; i++)
        {
            var (upper, lower, arm) = GhoulLimbs.All[i];
            var shin = GhoulLimbs.LowerFrame(turns[upper], turns[lower], upper, lower, arm ? beforeTorso : before, arm, pivots);
            stand[i] = Vector3.Transform(GhoulLimbs.Contact(i), shin);
            joint[i] = shin.Translation.Y;
        }

        var moved = Thrown(posture, frame);
        if (stagger.Active)
        {
            moved = GhoulStaggerPose.Torn(moved, stagger);
            GhoulStaggerPose.Step(posture, stagger, pivots, stand);
        }

        moved.Turns(turns);
        var push = frame.Push.LengthSquared() > 1e-8f ? Vector3.Normalize(frame.Push) : -Vector3.UnitZ;
        var figure = moved.Figure(0f, 0f) * Matrix4x4.CreateTranslation((push * (Push * frame.Body)) + GhoulStaggerPose.Offset(stagger));

        var torso = GhoulLimbs.TorsoFrame(turns, figure, pivots);
        for (var i = 0; i < GhoulLimbs.All.Count; i++)
        {
            var (upper, lower, arm) = GhoulLimbs.All[i];
            var target = stand[i] + new Vector3(0f, frame.Hop * HopClaws, 0f);
            GhoulLimbs.Reach(turns, GhoulLimbs.All[i], GhoulLimbs.Contact(i), target, moved.Lift(lower), arm ? torso : figure, MathF.Min(JointClear, joint[i]), pivots);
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
}
