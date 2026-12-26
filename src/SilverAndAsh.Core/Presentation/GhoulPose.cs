using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What a ghoul is doing at the moment, as far as its drawing needs it (all 0: resting).
/// </summary>
/// <param name="WindUp">How far it has wound up for a blow, 0..1 (Ghoul.WindUpProgress).</param>
/// <param name="Lunge">The old jerk of a blow, 1 right when it strikes: the game draws the blow by <see cref="GhoulStrike"/> (issue #1481) and leaves it 0; the falls of <see cref="GhoulDeathTable"/> were made with it.</param>
/// <param name="CrawlPhase">Where in the crawling cycle it is, in radians (one cycle: 2 pi, one stride of <see cref="GhoulCrawlTable.StrideMetres"/>).</param>
/// <param name="Crawl">How much it crawls, 0 (stands still) .. 1 (crawling): eased in and out by the drawing, the pose smooths it once more.</param>
public readonly record struct GhoulMotion(float WindUp, float Lunge, float CrawlPhase, float Crawl)
{
    /// <summary>The pose as the picture last showed the ghoul (issue #1481), for what sits on its body; null when it was not drawn.</summary>
    public GhoulPosture? Shown { get; init; }

    /// <summary>What a hit reaction shows in place of <see cref="Shown"/> (issue #1022), turned against the ghoul's facing; null without one.</summary>
    public GhoulRecoilBody? Recoil { get; init; }
}

/// <summary>
/// What the crawling does to the figure as a whole and besides the lift of the parts: the hips are raised (it crawls on hands and
/// toes, not on its knees) and sway, the shoulders and the head turn and roll with each step (design probe #981).
/// </summary>
/// <param name="RootLift">The whole figure up, in metres.</param>
/// <param name="RootYaw">The whole figure turned about the up axis, in degrees.</param>
/// <param name="TorsoYaw">Degrees about the up axis (turning the shoulders against the hips).</param>
/// <param name="TorsoRoll">Degrees about the forward axis (the shoulders lean to the side that carries).</param>
/// <param name="HeadYaw">As the torso, for the head.</param>
/// <param name="HeadRoll">As the torso, for the head.</param>
public readonly record struct GhoulSway(float RootLift, float RootYaw, float TorsoYaw, float TorsoRoll, float HeadYaw, float HeadRoll);

/// <summary>
/// The parts of the ghoul model (assets/models/ghoul.glb) and how far each is lifted (degrees, see
/// <see cref="Rig.Lift"/>) for a <see cref="GhoulMotion"/>. The angles are the grafikdesigner's poses
/// (design hand-over of 2026-11-16): the model in the file is the resting pose with the jaw closed.
/// </summary>
public static class GhoulPose
{
    public const string Torso = "torso";
    public const string Head = "head";
    public const string Jaw = "jaw";
    public const string UpperArmLeft = "upper_arm_nx";
    public const string ForearmLeft = "forearm_nx";
    public const string UpperArmRight = "upper_arm_px";
    public const string ForearmRight = "forearm_px";
    public const string ThighLeft = "thigh_nx";
    public const string ShinLeft = "shin_nx";
    public const string ThighRight = "thigh_px";
    public const string ShinRight = "shin_px";

    /// <summary>Resting: the jaw hangs open a little.</summary>
    public const float JawResting = -12f;

    /// <summary>Fully wound up (WindUp = 1): rears up around the hip, the head keeps looking at the player, mouth wide open.</summary>
    public const float TorsoWoundUp = 34f;
    public const float HeadWoundUp = -24f;
    public const float JawWoundUp = -38f;
    public const float UpperArmRightWoundUp = 120f;
    public const float UpperArmLeftWoundUp = 128f;
    public const float ForearmRightWoundUp = -25f;
    public const float ForearmLeftWoundUp = -20f;

    /// <summary>The blow (Lunge = 1): the torso slams forward and down, the arms with it.</summary>
    public const float TorsoLunge = -14f;
    public const float UpperArmLunge = 55f;

    /// <summary>
    /// Crawling: on hands and toes (hips about 0.57 m high, knees free), hands and toes stay where they land while the body moves
    /// over them. One cycle is <see cref="GhoulCrawlTable"/>; the elbows bend backward, the knees forward - the way of the resting
    /// pose. Of two solutions for a joint the one of the resting pose is kept.
    /// </summary>
    public const float CrawlStrideMetres = GhoulCrawlTable.StrideMetres;

    /// <summary>The parts, parents before children - the order of <see cref="Angles"/>.</summary>
    public static IReadOnlyList<RigPart> Parts { get; } =
    [
        new(Torso, null),
        new(Head, Torso),
        new(Jaw, Head),
        new(UpperArmLeft, Torso),
        new(ForearmLeft, UpperArmLeft),
        new(UpperArmRight, Torso),
        new(ForearmRight, UpperArmRight),
        new(ThighLeft, null),
        new(ShinLeft, ThighLeft),
        new(ThighRight, null),
        new(ShinRight, ThighRight),
    ];

    /// <summary>
    /// Writes how far each part is lifted, in degrees, in the order of <see cref="Parts"/>. Winding up blends linearly
    /// from the rest to the wound-up pose; crawling and the blow add on top.
    /// </summary>
    public static void Angles(GhoulMotion motion, Span<float> degrees)
    {
        if (degrees.Length != Parts.Count)
        {
            throw new ArgumentException($"The ghoul has {Parts.Count} parts.", nameof(degrees));
        }

        var windUp = Math.Clamp(motion.WindUp, 0f, 1f);
        var lunge = Math.Clamp(motion.Lunge, 0f, 1f);
        var gait = GaitWeight(motion);
        var phase = motion.CrawlPhase;

        // Each part: the crawling cycle (blended in with the gait, resting otherwise) fades out while it winds up; then the blow adds on top.
        degrees[0] = Wound(Gait(GhoulCrawlTable.TorsoPitch, phase, gait, 0f), TorsoWoundUp, windUp) + (TorsoLunge * lunge);
        degrees[1] = Wound(Gait(GhoulCrawlTable.HeadPitch, phase, gait, 0f), HeadWoundUp, windUp);
        degrees[2] = Wound(Gait(GhoulCrawlTable.Jaw, phase, gait, JawResting), JawWoundUp, windUp);
        degrees[3] = Wound(Gait(GhoulCrawlTable.UpperArmLeft, phase, gait, 0f), UpperArmLeftWoundUp, windUp) + (UpperArmLunge * lunge);
        degrees[4] = Wound(Gait(GhoulCrawlTable.ForearmLeft, phase, gait, 0f), ForearmLeftWoundUp, windUp);
        degrees[5] = Wound(Gait(GhoulCrawlTable.UpperArmRight, phase, gait, 0f), UpperArmRightWoundUp, windUp) + (UpperArmLunge * lunge);
        degrees[6] = Wound(Gait(GhoulCrawlTable.ForearmRight, phase, gait, 0f), ForearmRightWoundUp, windUp);
        degrees[7] = Wound(Gait(GhoulCrawlTable.ThighLeft, phase, gait, 0f), 0f, windUp);
        degrees[8] = Wound(Gait(GhoulCrawlTable.ShinLeft, phase, gait, 0f), 0f, windUp);
        degrees[9] = Wound(Gait(GhoulCrawlTable.ThighRight, phase, gait, 0f), 0f, windUp);
        degrees[10] = Wound(Gait(GhoulCrawlTable.ShinRight, phase, gait, 0f), 0f, windUp);
    }

    /// <summary>
    /// What the crawling does to the figure as a whole and to the turn of the shoulders and head (zero while it stands still; the
    /// lift and turn of the whole figure and the turns of the shoulders and head fade out while it winds up, so it faces the player without swaying).
    /// </summary>
    public static GhoulSway Sway(GhoulMotion motion)
    {
        var windUp = Math.Clamp(motion.WindUp, 0f, 1f);
        var gait = GaitWeight(motion);
        var phase = motion.CrawlPhase;
        var fade = 1f - windUp;
        return new GhoulSway(
            gait * Cycle(GhoulCrawlTable.RootLift, phase) * fade,
            gait * Cycle(GhoulCrawlTable.RootYaw, phase) * fade,
            gait * Cycle(GhoulCrawlTable.TorsoYaw, phase) * fade,
            gait * Cycle(GhoulCrawlTable.TorsoRoll, phase) * fade,
            gait * Cycle(GhoulCrawlTable.HeadYaw, phase) * fade,
            gait * Cycle(GhoulCrawlTable.HeadRoll, phase) * fade);
    }

    /// <summary>
    /// The turn of each part about its pivot, in the order of <see cref="Parts"/>: the lift of <see cref="Angles"/>, for the torso and the
    /// head also the yaw and roll of <see cref="Sway"/> (first roll, then yaw, then lift - the order of the design probe).
    /// </summary>
    public static void Turns(GhoulMotion motion, Span<Matrix4x4> turns)
    {
        if (turns.Length != Parts.Count)
        {
            throw new ArgumentException($"The ghoul has {Parts.Count} parts.", nameof(turns));
        }

        Span<float> degrees = stackalloc float[Parts.Count];
        Angles(motion, degrees);
        var sway = Sway(motion);
        for (var i = 0; i < turns.Length; i++)
        {
            turns[i] = Rig.Lift(degrees[i]);
        }

        turns[0] = Turn(sway.TorsoRoll, sway.TorsoYaw, turns[0]);
        turns[1] = Turn(sway.HeadRoll, sway.HeadYaw, turns[1]);
    }

    internal static Matrix4x4 Turn(float rollDegrees, float yawDegrees, Matrix4x4 lift) =>
        Matrix4x4.CreateRotationZ(Radians(rollDegrees)) * Matrix4x4.CreateRotationY(Radians(yawDegrees)) * lift;

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;

    /// <summary>How strongly the crawling cycle counts: 0 resting .. 1, eased (smoothstep) so it neither starts nor stops with a jerk.</summary>
    private static float GaitWeight(GhoulMotion motion)
    {
        var x = Math.Clamp(motion.Crawl, 0f, 1f);
        return x * x * (3f - (2f * x));
    }

    private static float Gait(float[] cycle, float phase, float gait, float rest) => rest + (gait * (Cycle(cycle, phase) - rest));

    /// <summary>While winding up, the crawling fades out and the part goes to its wound-up angle.</summary>
    private static float Wound(float gait, float woundUp, float windUp) => (gait * (1f - windUp)) + (woundUp * windUp);

    /// <summary>The value of a one-cycle table at a phase (radians, any size, also negative), between the two samples around it.</summary>
    private static float Cycle(float[] table, float phase)
    {
        var count = GhoulCrawlTable.Count;
        var position = phase / (2f * MathF.PI) % 1f;
        if (position < 0f)
        {
            position += 1f;
        }

        position *= count;
        var index = (int)MathF.Floor(position) % count;
        var blend = position - MathF.Floor(position);
        return table[index] + ((table[(index + 1) % count] - table[index]) * blend);
    }
}
