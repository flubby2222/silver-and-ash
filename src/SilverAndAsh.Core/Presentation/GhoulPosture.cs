using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The whole pose of a ghoul at one moment (issue #1481): how far each part is lifted, how far the upper arms are spread away from the body,
/// how the figure and its shoulders and head are turned, how high it stands and how far forward it is carried. Values only, so two poses can
/// be mixed. A posture never changes.
/// </summary>
public sealed class GhoulPosture
{
    // The values: first the lift of every part (in the order of GhoulPose.Parts), then the rest.
    private const int SpreadLeftAt = 11;
    private const int SpreadRightAt = 12;
    internal const int RootLiftAt = 13;
    private const int RootYawAt = 14;
    internal const int TorsoYawAt = 15;
    internal const int TorsoRollAt = 16;
    internal const int HeadYawAt = 17;
    internal const int HeadRollAt = 18;
    private const int ForwardAt = 19;
    private const int Values = 20;

    // How far the figure rolls onto its side and sinks when it dies without a fall of its own.
    private const float CollapseDegrees = 75f;
    private const float CollapseSink = 0.2f;

    private readonly float[] _values;

    private GhoulPosture(float[] values) => _values = values;

    /// <summary>The upper arm on the left turned away from the body, degrees.</summary>
    public float SpreadLeft => _values[SpreadLeftAt];

    /// <summary>The upper arm on the right turned away from the body, degrees.</summary>
    public float SpreadRight => _values[SpreadRightAt];

    /// <summary>How far the figure is carried forward, metres.</summary>
    public float Forward => _values[ForwardAt];

    /// <summary>What turns and lifts the figure as a whole and its shoulders and head.</summary>
    public GhoulSway Sway => new(
        _values[RootLiftAt], _values[RootYawAt], _values[TorsoYawAt], _values[TorsoRollAt], _values[HeadYawAt], _values[HeadRollAt]);

    /// <summary>How far part <paramref name="part"/> (an index of <see cref="GhoulPose.Parts"/>) is lifted, degrees.</summary>
    public float Lift(int part) => part < GhoulPose.Parts.Count ? _values[part] : throw new ArgumentOutOfRangeException(nameof(part));

    /// <summary>The pose of <see cref="GhoulPose"/> for <paramref name="motion"/>: crawling, winding up, resting.</summary>
    public static GhoulPosture Of(GhoulMotion motion)
    {
        var values = new float[Values];
        GhoulPose.Angles(motion, values.AsSpan(0, GhoulPose.Parts.Count));
        var sway = GhoulPose.Sway(motion);
        (values[RootLiftAt], values[RootYawAt]) = (sway.RootLift, sway.RootYaw);
        (values[TorsoYawAt], values[TorsoRollAt]) = (sway.TorsoYaw, sway.TorsoRoll);
        (values[HeadYawAt], values[HeadRollAt]) = (sway.HeadYaw, sway.HeadRoll);
        return new GhoulPosture(values);
    }

    /// <summary>
    /// The pose <paramref name="progress"/> (0 the tick the blow lands, 1 at rest) into the rest after a blow, between the two rows of
    /// <see cref="GhoulRecoverTable"/> around it, for the model of the stronger or of the ordinary ghoul.
    /// </summary>
    public static GhoulPosture Recovering(float progress, bool strong)
    {
        var at = Math.Clamp(progress, 0f, 1f) * (GhoulRecoverTable.Count - 1);
        var row = Math.Min((int)at, GhoulRecoverTable.Count - 2);
        return Mix(Row(row, strong), Row(row + 1, strong), at - row);
    }

    /// <summary>The pose between <paramref name="from"/> (<paramref name="amount"/> 0) and <paramref name="to"/> (1).</summary>
    public static GhoulPosture Mix(GhoulPosture from, GhoulPosture to, float amount)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        var values = new float[Values];
        for (var i = 0; i < Values; i++)
        {
            values[i] = from._values[i] + ((to._values[i] - from._values[i]) * amount);
        }

        return new GhoulPosture(values);
    }

    /// <summary>
    /// This pose moved by <paramref name="amount"/> times the way from <paramref name="target"/> to <paramref name="origin"/> (what is left
    /// of a pose that broke off, fading out on top of the new one).
    /// </summary>
    public GhoulPosture CarryingOver(GhoulPosture origin, GhoulPosture target, float amount)
    {
        ArgumentNullException.ThrowIfNull(origin);
        ArgumentNullException.ThrowIfNull(target);
        var values = new float[Values];
        for (var i = 0; i < Values; i++)
        {
            values[i] = _values[i] + ((origin._values[i] - target._values[i]) * amount);
        }

        return new GhoulPosture(values);
    }

    /// <summary>The values of the pose, to be changed and given back to <see cref="FromValues"/>.</summary>
    internal float[] CopyValues() => [.. _values];

    /// <summary>A pose of its own with these values (as <see cref="CopyValues"/> gives them).</summary>
    internal static GhoulPosture FromValues(float[] values) => new(values);

    /// <summary>The turn of each part about its pivot, in the order of <see cref="GhoulPose.Parts"/>.</summary>
    public void Turns(Span<Matrix4x4> turns)
    {
        if (turns.Length != GhoulPose.Parts.Count)
        {
            throw new ArgumentException($"The ghoul has {GhoulPose.Parts.Count} parts.", nameof(turns));
        }

        for (var i = 0; i < turns.Length; i++)
        {
            turns[i] = Rig.Lift(_values[i]);
        }

        var sway = Sway;
        turns[GhoulBody.Torso] = GhoulPose.Turn(sway.TorsoRoll, sway.TorsoYaw, turns[GhoulBody.Torso]);
        turns[GhoulBody.Head] = GhoulPose.Turn(sway.HeadRoll, sway.HeadYaw, turns[GhoulBody.Head]);
        // Spread: the hanging arm swings outward, on the left toward -x, on the right toward +x.
        turns[GhoulBody.UpperArmLeft] = GhoulPose.Turn(-SpreadLeft, 0f, turns[GhoulBody.UpperArmLeft]);
        turns[GhoulBody.UpperArmRight] = GhoulPose.Turn(SpreadRight, 0f, turns[GhoulBody.UpperArmRight]);
    }

    /// <summary>
    /// The whole figure in its own space (before size, facing and place): turned and raised by the pose, jerked back by a hit
    /// (<paramref name="flinch"/>, <see cref="HitReaction.EasedFlinch"/>), carried forward, and rolled onto its side when it dies without a
    /// fall of its own (<paramref name="collapse"/> 0..1).
    /// </summary>
    public Matrix4x4 Figure(float flinch, float collapse) =>
        Matrix4x4.CreateRotationY(Radians(_values[RootYawAt])) *
        Matrix4x4.CreateTranslation(0f, _values[RootLiftAt], 0f) *
        Matrix4x4.CreateRotationX(Radians(HitReaction.FlinchPitchDegrees * flinch)) *
        Matrix4x4.CreateTranslation(0f, 0f, Forward) *
        Matrix4x4.CreateRotationZ(Radians(CollapseDegrees * collapse)) *
        Matrix4x4.CreateTranslation(0f, -CollapseSink * collapse, -HitReaction.FlinchBack * flinch);

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;

    // One row of the table: trunk and figure the same for both models, arms and legs of this one.
    private static GhoulPosture Row(int row, bool strong)
    {
        var limbs = strong ? GhoulRecoverTable.Strong : GhoulRecoverTable.Ordinary;
        var values = new float[Values];
        ReadOnlySpan<float> lifts =
        [
            GhoulRecoverTable.TorsoPitch[row], GhoulRecoverTable.HeadPitch[row], GhoulRecoverTable.Jaw[row],
            limbs.UpperArmLeft[row], limbs.ForearmLeft[row], limbs.UpperArmRight[row], limbs.ForearmRight[row],
            limbs.ThighLeft[row], limbs.ShinLeft[row], limbs.ThighRight[row], limbs.ShinRight[row],
        ];
        lifts.CopyTo(values);
        (values[SpreadLeftAt], values[SpreadRightAt]) = (limbs.SpreadLeft[row], limbs.SpreadRight[row]);
        (values[RootLiftAt], values[ForwardAt]) = (GhoulRecoverTable.RootLift[row], GhoulRecoverTable.Forward[row]);
        (values[HeadYawAt], values[HeadRollAt]) = (GhoulRecoverTable.HeadYaw[row], GhoulRecoverTable.HeadRoll[row]);
        return new GhoulPosture(values);
    }
}
