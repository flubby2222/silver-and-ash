using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>What the hit reaction adds to the bat's figure: rolled about its long axis (degrees) and moved in its own space.</summary>
public readonly record struct BatRecoil(float RollDegrees, Vector3 Move);

/// <summary>
/// The hit reaction of the bat (issue #1022, variant A of the probe: the wings flip over like an umbrella in a gust, the nose
/// comes up) on top of the angles it has anyway - the wing beat goes on underneath. Its times are <see cref="HitRecoilProfile.Bat"/>.
/// </summary>
public static class BatRecoilPose
{
    private const float Roll = -25f;
    private const float KickRoll = 18f;
    private const float KickInnerUp = 20f;
    private const float KickHead = 15f;
    private const float Push = 0.07f;
    private const float Drop = 0.04f;
    private const float KickDrop = 0.03f;

    private static readonly BatAngles Umbrella = new(35f, 25f, -35f, 55f, -60f, 15f, 10f);

    /// <summary>Whether <paramref name="bat"/> reacts to a hit now: not while it screeches, dives or spits.</summary>
    public static bool Reacts(Bat bat)
    {
        ArgumentNullException.ThrowIfNull(bat);
        return !bat.IsDead && BatMotion.StanceOf(bat) == BatStance.Hovering && bat.SpitWindUpProgress <= 0f;
    }

    /// <summary>
    /// The reaction of <paramref name="bat"/> in this frame, drawn as <paramref name="look"/> says and turned to the eyes at
    /// <paramref name="viewerYaw"/>. A bat that a blow on its way has killed (<see cref="BatMotion.Doom"/>) hangs as it was until its
    /// death is told (<paramref name="deathTold"/>): a reaction it was in stands with it.
    /// </summary>
    public static RecoilFrame Show(HitRecoils recoils, Bat bat, in BatLook look, float viewerYaw, float seconds, bool deathTold)
    {
        ArgumentNullException.ThrowIfNull(recoils);
        ArgumentNullException.ThrowIfNull(bat);
        var hanging = bat.IsDead && !deathTold;
        return recoils.Show(
            bat.Id, look.Place, viewerYaw, hanging ? 0f : seconds, hanging || Reacts(bat), canTurn: !Stun.Holds(bat.Status), deathTold,
            WarningOf(bat));
    }

    /// <summary>
    /// How far the screech or the spit wind-up of <paramref name="bat"/> is, null without one; a blow struck before it may still show
    /// (<see cref="HitRecoils"/>). A dive has none left to read.
    /// </summary>
    public static float? WarningOf(Bat bat)
    {
        ArgumentNullException.ThrowIfNull(bat);
        return bat.IsDead ? null
            : bat.State == BatState.Screeching ? bat.ScreechProgress
            : bat.State != BatState.Diving && bat.SpitWindUpProgress > 0f ? bat.SpitWindUpProgress
            : null;
    }

    /// <summary>
    /// Writes the turns of the parts for the posture's <paramref name="angles"/> thrown by the hit of <paramref name="frame"/>
    /// and returns how the figure is rolled and moved.
    /// </summary>
    public static BatRecoil Pose(BatAngles angles, in RecoilFrame frame, Span<Matrix4x4> turns)
    {
        var (body, head, kick, side) = (frame.Body, frame.Head, frame.Kick, frame.Side);
        var p = frame.Push.LengthSquared() > 1e-8f ? Vector3.Normalize(frame.Push) : -Vector3.UnitZ;
        var thrown = BatAngles.Blend(angles, Umbrella, body) with { Head = float.Lerp(angles.Head, Umbrella.Head, head) };
        BatPose.Turns(thrown with { InnerUp = thrown.InnerUp + (kick * KickInnerUp), Head = thrown.Head + (kick * KickHead) }, turns);
        var move = (p * (Push * body)) + new Vector3(0f, -(Drop * body) - (KickDrop * kick), 0f);
        return new BatRecoil((Roll * p.X * body) + (KickRoll * side * kick), move);
    }
}
