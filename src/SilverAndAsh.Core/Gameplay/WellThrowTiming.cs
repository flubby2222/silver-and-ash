using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The part of a throw into Sirius' Relief that is a rule (issue #438, motion of picture 90): when the well takes the next
/// throw, when its piece can be taken and where it rests, when the water stops and when the basin is dry. All times in ticks
/// (60 a second) from the tick of the throw; the throw itself is decided in that tick. The rest of the motion - coins,
/// rings, light, the way of the piece - is <c>Presentation.WellRise</c>, which builds on these numbers.
/// <para>
/// A miss: the coins land, rings run outwards, the glint goes out; from <see cref="MissDone"/> the well takes a throw again.
/// The last miss then runs the well dry. A hit: the spouts break off, light rises in the deep with one ring per tier stage,
/// the piece comes up, floats out over the rim and can be taken; the basin drains behind it.
/// </para>
/// </summary>
public static class WellThrowTiming
{
    /// <summary>The coins fall into the water; the sound of the throw is heard here.</summary>
    public const int CoinLand = 22;

    /// <summary>A hit: the spouts break off and the water stops to be heard.</summary>
    public const int JetsBreak = 40;

    /// <summary>A miss: the glint is gone; after the last one the spouts break off and the basin starts to drain.</summary>
    public const int GlintGone = 62;

    /// <summary>A miss: from here the well takes the next throw.</summary>
    public const int MissDone = 80;

    /// <summary>A hit: the first ring runs inwards; the sound of the luck is heard here.</summary>
    public const int LightStart = 52;

    /// <summary>Ticks between two rings, one for every tier stage.</summary>
    public const int StageGap = 14;

    /// <summary>Ticks a ring needs to the middle.</summary>
    public const int RingTicks = 14;

    /// <summary>Ticks from the last ring to the piece breaking the surface.</summary>
    public const int SurfaceDelay = 4;

    /// <summary>Ticks after breaking the surface at which the piece starts out over the rim, and how long that takes.</summary>
    public const int GlideStart = 30;

    public const int GlideTicks = 36;

    /// <summary>Ticks after the piece broke the surface at which the basin starts to drain.</summary>
    public const int DrainStart = 46;

    /// <summary>Ticks the basin needs to run empty.</summary>
    public const int DrainTicks = 60;

    /// <summary>Angle between the thrower and the point where the coins fall and the piece comes up, in degrees.</summary>
    public const float EmergeAside = 34f;

    /// <summary>
    /// Distance of the resting piece from the middle of the well, for taking it: the picture puts a small piece a little nearer
    /// and a long one a little farther (<c>Presentation.WellRise.RestRadius</c>), both inside the box of the pickup.
    /// </summary>
    public const float RestReach = 0.95f;

    /// <summary>Height of the lowest point of the resting piece above the floor of the well's cell.</summary>
    public const float RestHeight = 0.96f;

    /// <summary>How many rings run inwards for a piece of <paramref name="tier"/>: one for Common, five for Vampiric.</summary>
    public static int Stages(ItemTier tier) => (int)tier + 1;

    /// <summary>The tick at which ring <paramref name="stage"/> (1-based) starts.</summary>
    public static int StageStart(int stage) => LightStart + (StageGap * (stage - 1));

    /// <summary>The tick at which a piece of <paramref name="tier"/> breaks the surface.</summary>
    public static int SurfaceTick(ItemTier tier) => StageStart(Stages(tier)) + RingTicks + SurfaceDelay;

    /// <summary>From this tick the piece rests at the rim and can be taken.</summary>
    public static int SettleTick(ItemTier tier) => SurfaceTick(tier) + GlideStart + GlideTicks;

    /// <summary>The tick the spouts of a well that is used up break off.</summary>
    public static int BreakTick(bool hit) => hit ? JetsBreak : GlintGone;

    /// <summary>The tick the basin of a well that is used up starts to drain (<paramref name="tier"/> only counts for a hit).</summary>
    public static int DrainTick(bool hit, ItemTier tier) => hit ? SurfaceTick(tier) + DrainStart : GlintGone;

    /// <summary>The tick the basin of a well that is used up has run dry (<paramref name="tier"/> only counts for a hit).</summary>
    public static int DryTick(bool hit, ItemTier tier) => DrainTick(hit, tier) + DrainTicks;

    /// <summary>
    /// Where the coins fall and the piece comes up, as an angle round the well (0 is +x), for a thrower standing at
    /// <paramref name="thrower"/>: aside from them, snapped to a diagonal - the four spouts sit on the axes, and a piece
    /// coming up there would run into their heads.
    /// </summary>
    public static float EmergeAngle(float thrower)
    {
        const float Quarter = MathF.PI / 2f;
        var wanted = thrower - (EmergeAside * MathF.PI / 180f);
        return (MathF.Round((wanted - (Quarter / 2f)) / Quarter) * Quarter) + (Quarter / 2f);
    }

    /// <summary>Where the piece of a well at <paramref name="well"/> rests after coming up at <paramref name="angle"/>.</summary>
    public static Vector3 RestPlace(Vector3 well, float angle) =>
        well + new Vector3(MathF.Cos(angle) * RestReach, RestHeight, MathF.Sin(angle) * RestReach);
}
