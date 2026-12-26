using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The whip in the hand (issue #786, model B "Leder" from the probe of issue #202, its handle from issue #984): a handle and a
/// lash of <see cref="SegmentCount"/> rigid links, each hanging on the one before. It comes in two files with the same parts:
/// whip_rest.glb, the lash laid to a short loop that hangs from the hand, and whip_strike.glb, the lash straight along
/// +z. It is held in the closed fist like the hunter's axe (issue #1379).
/// <para>
/// At rest and while winding up the rest file is drawn; charging swings its loop and curls it tighter
/// (<see cref="WhipCharge"/>, <see cref="RestTurns"/>). A swing shows the strike file, rolled up as the loop was at the release
/// (<see cref="LashTurns"/>): the lash rolls out from the hand to the tip, is out at the hit and rolls up again on the way
/// back. Where its links lie: <see cref="WhipLash"/>. The arm: <see cref="WhipStrike"/>. The swing's time follows the whip's
/// cooldown (<see cref="SwingShareOfCooldown"/>).
/// </para>
/// </summary>
public static class WhipPose
{
    /// <summary>The handle: the root of the whip, its pivot at the grip.</summary>
    public const string Handle = "handle";

    /// <summary>How many links the lash has (seg01 ... seg14).</summary>
    public const int SegmentCount = 14;

    /// <summary>
    /// Which share of the cooldown a swing takes on screen (<see cref="MeleeModelFiles.SwingShareOfCooldown"/>):
    /// most of it - a whip is slower to roll out than a blade is to cut, and is ready again soon after it lies still.
    /// Provisional (issue #786).
    /// </summary>
    public const float SwingShareOfCooldown = 0.9f;

    /// <summary>
    /// The whole whip is drawn this much smaller than its files, around the grip (<see cref="MeleeModelFiles.Scale"/>).
    /// Provisional (issue #786).
    /// </summary>
    public const float Scale = 0.75f;

    /// <summary>
    /// The loop of the rest file (every part but the handle) is shrunk towards the eyes this much more than the other
    /// weapons (<see cref="WeaponPose.ShrinkTowardsEye"/>): the picture stays the same, but the loop, which reaches
    /// farther forward than a club's head, stays within <see cref="WeaponPose.Reach"/> (tested). Only the loop - the
    /// handle stays as near as its cuff, which hides its end.
    /// </summary>
    public const float LoopNearer = 0.8f;

    /// <summary>
    /// The straight lash of the strike file is drawn this much shorter (around the first link's pivot): its tip then
    /// lies about as far from the eyes as the whip reaches in balance.json (6 m), not at the 6.8 m of the file at
    /// <see cref="Scale"/> (tested against the balance value). Provisional (issue #786).
    /// </summary>
    public const float LashScale = 0.88f;

    /// <summary>
    /// The straight lash is turned at the handle this far to the side (degrees, around the first link's up axis) ...
    /// Turned by this and <see cref="AimLiftDegrees"/>, the lash leaves the handle towards the crosshair and lies on the view's
    /// axis at the hit (tested), as the whip hits what it is aimed at. Provisional (issue #786).
    /// </summary>
    public const float AimYawDegrees = 50f;

    /// <summary>... and this far up (degrees; negative: down), see <see cref="AimYawDegrees"/>.</summary>
    public const float AimLiftDegrees = -21f;

    /// <summary>
    /// How far the roll runs behind from the first joint to the last, as a share of the strike: the tip straightens
    /// last.
    /// </summary>
    public const float RollLag = 0.8f;

    /// <summary>Fully charged, every joint of the loop is bent this much tighter (degrees, issue #983).</summary>
    public const float TightDegrees = 14f;

    /// <summary>Rolled up, the strike file is drawn this small, and its joints are bent as in <see cref="CoilCurlDegrees"/>: it then covers the loop of the rest file (tested).</summary>
    public const float CoilScale = 0.156f;

    /// <summary>The bend of every joint of the rolled-up strike file but the first (degrees, down).</summary>
    public const float CoilCurlDegrees = 29.6f;

    // The first joint of the rolled-up strike file: down, and to the side.
    private const float CoilRootDegrees = 38.2f;
    private const float CoilRootYawDegrees = -7.9f;

    // While charging the loop hangs as if the handle were held less steep.
    private const float ChargedLiftDegrees = -24f;
    private const float ChargedYawDegrees = 14f;

    // From here on, for half of the swing, the lash rolls up again.
    private const float RollsUpFrom = 0.45f;

    /// <summary>The parts in the order of the rig: the handle, then every link hanging on the one before.</summary>
    public static IReadOnlyList<RigPart> Parts { get; } = BuildParts();

    /// <summary>The name of link <paramref name="index"/> (1 ... <see cref="SegmentCount"/>) in the files.</summary>
    public static string Segment(int index) => $"seg{index:00}";

    /// <summary>
    /// The turns of the rest file's parts: the whole loop swung to the front or back (<see cref="WhipLoop.Sway"/>), every joint
    /// after the first curled tighter (<see cref="WhipLoop.Tension"/>).
    /// </summary>
    public static void RestTurns(in WhipLoop loop, Span<Matrix4x4> turns)
    {
        CheckLength(turns);
        turns.Fill(Rig.Lift(-TightDegrees * loop.Tension));
        turns[0] = Matrix4x4.Identity;
        turns[1] = Matrix4x4.CreateRotationX(FistGrip.Radians(loop.Sway));
    }

    /// <summary>
    /// The turns of the strike file's parts (in the order of <see cref="Parts"/>, the handle unturned) at
    /// <paramref name="progress"/> (0..1 of the swing's time). The swing comes out of the loop as it was at the release
    /// (<paramref name="released"/>): until the hold ends (<see cref="WeaponPose.HoldEnd"/>) each joint straightens, the ones
    /// nearer the tip later (<see cref="RollLag"/>); then the lash rolls up into the loop at rest, the tip first. The first link
    /// also carries the size (<see cref="LashSize"/>) and the aim (<see cref="AimYawDegrees"/>, <see cref="AimLiftDegrees"/>).
    /// </summary>
    /// <returns>How far the lash is aimed at its target: 0 in the loop, 1 stretched out.</returns>
    public static float LashTurns(float progress, in WhipLoop released, Span<Matrix4x4> turns)
    {
        CheckLength(turns);
        progress = Math.Clamp(progress, 0f, 1f);
        var rolled = progress / WeaponPose.HoldEnd;
        var back = (progress - RollsUpFrom) / 0.5f;
        var aim = Smooth(progress / 0.30f) * (1f - Smooth(back));
        turns[0] = Matrix4x4.Identity;
        for (var link = 1; link <= SegmentCount; link++)
        {
            var along = (link - 1f) / (SegmentCount - 1f);
            var left = 1f - Smooth((rolled * (1f + RollLag)) - (RollLag * along));
            var again = progress > WeaponPose.HoldEnd ? Smooth((back * 1.4f) - (0.4f * (1f - along))) : 0f;
            var curl = MathF.Max(left, again);
            turns[link] = link > 1
                ? Rig.Lift(-(CoilCurlDegrees + (TightDegrees * released.Tension)) * curl)
                : Matrix4x4.CreateScale(LashSize(progress)) *
                    Matrix4x4.CreateRotationY(FistGrip.Radians(CoilRootYawDegrees * curl)) *
                    Rig.Lift(-CoilRootDegrees * curl) *
                    Matrix4x4.CreateRotationX(FistGrip.Radians(released.Sway * (1f - Smooth(progress / 0.25f)))) *
                    Matrix4x4.CreateRotationY(FistGrip.Radians(AimYawDegrees * aim)) *
                    Rig.Lift(AimLiftDegrees * aim);
        }

        return aim;
    }

    /// <summary>How large the strike file's lash is drawn at <paramref name="progress"/> of the swing: <see cref="CoilScale"/> rolled up, <see cref="LashScale"/> thrown.</summary>
    public static float LashSize(float progress) => float.Lerp(
        CoilScale, LashScale, Smooth(progress / 0.25f) * (1f - Smooth((progress - RollsUpFrom) / 0.5f)));

    /// <summary>
    /// The handle against which the links of the lash turn (file to camera space): held as before issue #1379
    /// (<see cref="WeaponPose.MeleeGrip"/>, <see cref="WeaponPose.MeleeBend"/>), where the loop hangs well and the thrown lash
    /// points at the crosshair. <see cref="WhipLash"/> moves the lash from there to the handle in the fist.
    /// <paramref name="swing"/>: the swing value (<see cref="WeaponPose.SwingCurve"/>).
    /// </summary>
    public static Matrix4x4 LashReference(float swing, float windUp)
    {
        var files = WeaponPose.MeleeModel(WeaponKind.Whip)!;
        var hold = WeaponPose.GripHold(swing);
        return WeaponPose.MeleeBend(WeaponKind.Whip, swing, windUp) * WeaponPose.Blade(
            swing,
            windUp,
            tremble: 0f,
            (files.GripLiftDegrees * hold) + (ChargedLiftDegrees * windUp),
            (files.GripYawDegrees * hold) + (ChargedYawDegrees * windUp));
    }

    private static void CheckLength(ReadOnlySpan<Matrix4x4> turns)
    {
        if (turns.Length != Parts.Count)
        {
            throw new ArgumentException($"The whip has {Parts.Count} parts.", nameof(turns));
        }
    }

    private static List<RigPart> BuildParts()
    {
        var parts = new List<RigPart> { new(Handle, null) };
        for (var link = 1; link <= SegmentCount; link++)
        {
            parts.Add(new(Segment(link), link == 1 ? Handle : Segment(link - 1)));
        }

        return parts;
    }

    private static float Smooth(float u) => ArmSwing.Soft(u);
}
