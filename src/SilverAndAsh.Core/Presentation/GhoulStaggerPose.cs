using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The pose of the staggering ghoul (issue #1089, variant B of the probe: torn round): the struck shoulder is thrown back, its arm flies
/// out, head and jaw follow. It is laid over the pose the ghoul has anyway, together with what is left of a hit reaction
/// (<see cref="GhoulRecoilPose.Pose"/>). What carries stays on the floor: a claw or foot that was lifted is set down, a claw the
/// shoulder can no longer reach steps nearer.
/// </summary>
internal static class GhoulStaggerPose
{
    // The full pose (degrees; metres for the figure): for the struck side +1, the other side is its mirror image.
    private const float FigureSide = -0.07f;
    private const float FigureUp = 0.03f;
    private const float FigureBack = 0.09f;
    private const float TorsoPitch = 12f;
    private const float TorsoYaw = 36f;
    private const float TorsoRoll = 14f;
    private const float HeadPitch = 8f;
    private const float HeadYaw = 34f;
    private const float HeadRoll = 18f;
    private const float Jaw = -30f;

    // The flying claw: where it hangs, how high it arcs there, and how far out and forward it swings on its way back.
    private const float ArmLift = 0.05f;
    private const float ArmBulgeSide = 0.12f;
    private const float ArmBulgeFront = 0.10f;
    private const float StepLift = 0.06f;

    // Torn round, the forearm stands steeper on its claw than in the crawl and would push the finger tips into the floor.
    private const float CarryingLift = 0.015f;

    // From the shoulder to the claw: nearer the arm folds up, farther it cannot reach.
    private const float Nearest = 0.60f;
    private const float Farthest = 0.83f;

    private static readonly Vector3 FlyingClaw = new(0.80f, 0.42f, 0.04f);

    /// <summary>Trunk, head and jaw of <paramref name="posture"/> torn round.</summary>
    internal static GhoulPosture Torn(GhoulPosture posture, in GhoulStaggerFrame frame)
    {
        var (body, head, side) = (frame.Body, frame.Head, frame.Side);
        var values = posture.CopyValues();
        values[GhoulBody.Torso] += body * TorsoPitch;
        values[GhoulPosture.TorsoYawAt] += body * side * TorsoYaw;
        values[GhoulPosture.TorsoRollAt] += body * side * TorsoRoll;
        values[GhoulBody.Head] += head * HeadPitch;
        values[GhoulPosture.HeadYawAt] += head * side * HeadYaw;
        values[GhoulPosture.HeadRollAt] += head * side * HeadRoll;
        values[GhoulRecoilPose.JawPart] += head * (Jaw - values[GhoulRecoilPose.JawPart]);
        return GhoulPosture.FromValues(values);
    }

    /// <summary>How far the whole figure is thrown, in its own space.</summary>
    internal static Vector3 Offset(in GhoulStaggerFrame frame) =>
        frame.Body * new Vector3(frame.Side * FigureSide, FigureUp, frame.Front * FigureBack);

    /// <summary>
    /// Moves the places of the claws and toes (<paramref name="stand"/>, in the order of <see cref="GhoulLimbs.All"/>) from where the pose
    /// <paramref name="posture"/> has them to where they are in this frame.
    /// </summary>
    internal static void Step(GhoulPosture posture, in GhoulStaggerFrame frame, IReadOnlyList<Vector3> pivots, Span<Vector3> stand)
    {
        // Where the shoulders are in the full pose: from there the claws must reach the floor.
        var full = frame with { Body = 1f, Head = 1f };
        var torn = Torn(posture, full);
        Span<Matrix4x4> turns = stackalloc Matrix4x4[GhoulPose.Parts.Count];
        torn.Turns(turns);
        var torso = GhoulLimbs.TorsoFrame(turns, torn.Figure(0f, 0f) * Matrix4x4.CreateTranslation(Offset(full)), pivots);
        var struck = frame.Side < 0f ? 0 : 1;
        for (var i = 0; i < stand.Length; i++)
        {
            var place = stand[i];
            var there = i == struck ? FlyingClaw with { X = frame.Side * FlyingClaw.X } : place with { Y = MathF.Min(place.Y, 0f) + (i < 2 ? CarryingLift : 0f) };
            var lift = i == struck ? ArmLift : 0f;
            if (i < 2)
            {
                var shoulder = Vector3.Transform(pivots[GhoulLimbs.All[i].Upper] - pivots[GhoulBody.Torso], torso);
                var reachable = Reachable(shoulder, there);
                lift = Vector3.DistanceSquared(reachable, there) > 1e-6f ? MathF.Max(lift, StepLift) : lift;
                there = reachable;
            }

            var bulge = i == struck ? new Vector3(frame.Side * ArmBulgeSide, 0f, ArmBulgeFront) : Vector3.Zero;
            var now = frame.Back > 0f ? Stepping(there, place, frame.Back, lift, bulge) : Stepping(place, there, frame.Out, lift, Vector3.Zero);
            stand[i] = Vector3.Lerp(place, now, frame.Weight);
        }
    }

    // The nearest place at the same height that the arm reaches from this shoulder.
    private static Vector3 Reachable(Vector3 shoulder, Vector3 place)
    {
        var way = (place - shoulder) with { Y = 0f };
        var height = place.Y - shoulder.Y;
        var far = way.Length();
        var want = Math.Clamp(far, Level(Nearest), Level(Farthest));
        return far < 1e-5f ? place : (shoulder + (way * (want / far))) with { Y = place.Y };

        float Level(float reach) => MathF.Sqrt(MathF.Max((reach * reach) - (height * height), 0f));
    }

    // One step: it moves over the floor only while it is lifted, so what carries never slides.
    private static Vector3 Stepping(Vector3 from, Vector3 to, float amount, float lift, Vector3 bulge)
    {
        if (amount is <= 0f or >= 1f)
        {
            return amount <= 0f ? from : to;
        }

        var arc = MathF.Sin(MathF.PI * amount);
        var level = Vector3.Lerp(from, to, HitRecoilProfile.Smooth((amount - 0.15f) / 0.7f));
        var height = from.Y + ((to.Y - from.Y) * HitRecoilProfile.Smooth(amount)) + (lift * MathF.Sqrt(arc));
        return (level with { Y = height }) + (bulge * arc);
    }
}
