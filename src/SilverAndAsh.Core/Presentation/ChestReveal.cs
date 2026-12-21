using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The reveal of what a chest holds (issue #1339; the accepted trial piece is round 6 of issue #1309,
/// design/proben/animation/kiste-oeffnen-1309). It starts in the tick the lid is wide open and runs on while the world
/// goes on. Hidden behind it, a chain of strikes - green, blue, purple, orange, red - one per tier: a piece of tier k is
/// revealed by strike k, and strikes 1 to k-1 are played completely before it, so a higher tier always runs through all
/// the lower ones. Before the first strike the models of the possible pieces flash one after another in the spot above the
/// chest; each strike brings rays out of the chest, one pair more each time; with the last strike the piece itself comes
/// up, rises and hovers above the chest. Only then it can be taken. Every number of the time course stands here, in one
/// table; the game only draws what this class works out. All times are ticks since the lid was open.
/// </summary>
public static class ChestReveal
{
    /// <summary>The tick of the first strike: 0.5 s later than in round 4 of the trial piece (the phase before green was too short).</summary>
    public const int FirstStrike = ChestRevealTiming.FirstStrike;

    /// <summary>Ticks from one strike to the next (0.9 s).</summary>
    public const int StrikeGap = ChestRevealTiming.StrikeGap;

    /// <summary>Ticks before a strike in which everything holds its breath.</summary>
    public const int Hold = 12;

    /// <summary>Ticks from the last strike until the piece hovers and can be taken.</summary>
    public const int SettleTicks = ChestRevealTiming.SettleTicks;

    /// <summary>Ticks after the last strike before the piece begins to rise (until then it lies in the chest, small).</summary>
    public const int RiseDelay = 18;

    /// <summary>Ticks the piece takes to rise.</summary>
    public const int RiseTicks = 28;

    /// <summary>Ticks the rays of a strike take to grow to their full length.</summary>
    public const int RayGrow = 16;

    /// <summary>Ticks in which the rays of a stage fade out before the next strike (they start <see cref="Hold"/> ticks before it).</summary>
    public const int RayFade = 6;

    /// <summary>The share of a ray's length, from its foot, over which it fades in (the cut edge where it meets the contents is hidden).</summary>
    public const float RayFootShare = 0.16f;

    /// <summary>How steeply the foot of a ray fades in (the density grows with this power of the way through the foot).</summary>
    public const float RayFootExponent = 1.5f;

    /// <summary>The density of a ray at <paramref name="fraction"/> of its length (0 at the foot, 1 at the tip): 0 at the foot, full from <see cref="RayFootShare"/> on.</summary>
    public static float RayFootDensity(float fraction) =>
        fraction >= RayFootShare ? 1f : MathF.Pow(Math.Max(fraction, 0f) / RayFootShare, RayFootExponent);

    /// <summary>Ticks the piece itself stands in the flash spot at the end of the flashing.</summary>
    public const int PieceStands = 14;

    /// <summary>Metres from the chest's floor to the bottom of the piece while it hovers.</summary>
    public const float HoverHeight = ChestRevealTiming.HoverHeight;

    /// <summary>Metres above the chest's floor at which the piece begins to rise: the glowing plane in the chest.</summary>
    public const float PlaneHeight = 0.30f;

    /// <summary>The piece is this large (share of its full size) when it begins to rise.</summary>
    public const float RiseStartScale = 0.25f;

    /// <summary>The piece rises 5 cm past its hover height and settles back.</summary>
    public const float RiseOvershoot = 0.05f;

    /// <summary>Degrees the piece turns more than a lying piece does while it rises (a turn and a half).</summary>
    public const float RiseTurnDegrees = 540f;

    /// <summary>Ticks between two flashes at the very start and, growing with the square of the time, at the end.</summary>
    public const int FlashGapFirst = 4;

    /// <summary>The longest gap between two flashes, at the end of the flashing.</summary>
    public const int FlashGapLast = 12;

    /// <summary>The colour before the first strike: pale, warm.</summary>
    public static HudColor Pale { get; } = new(255, 236, 196);

    // Set B of the tier colours (issue #1311, design/proben/grafik/stufenfarben-1311/reihen.json, main colour of each row).
    // TierLooks still has the provisional set of issue #1305; these are the colours of the reveal until the palette moves.
    private static readonly HudColor[] SetB =
    [
        new(96, 170, 104),
        new(40, 82, 170),
        new(174, 119, 209),
        new(234, 128, 38),
        new(175, 25, 35),
    ];

    // The inner particles per stage (round 5 of the trial piece): how many, the edge of one in metres, and how much
    // faster than the slowest they rise.
    private static readonly int[] ParticleCounts = [8, 12, 16, 22, 30];
    private static readonly float[] ParticleEdges = [0.012f, 0.013f, 0.014f, 0.016f, 0.018f];
    private static readonly float[] ParticleSpeeds = [1.0f, 1.3f, 1.6f, 2.0f, 2.5f];

    // The strike sparks: those of a strike on the way, and those of the strike that reveals (by the stage of the piece).
    private static readonly int[] SparksOnTheWay = [12, 18, 26, 36];
    private static readonly int[] SparksRevealing = [26, 40, 58, 80, 110];

    /// <summary>How many strikes the reveal of a piece of <paramref name="tier"/> has: one for Common, five for Vampiric.</summary>
    public static int StrikeCount(ItemTier tier) => ChestRevealTiming.StrikeCount(tier);

    /// <summary>The tick of strike <paramref name="strike"/> (1 = green). The same in every tier.</summary>
    public static int StrikeTick(int strike) => ChestRevealTiming.StrikeTick(strike);

    /// <summary>Ticks from the open lid until a piece of <paramref name="tier"/> hovers and can be taken.</summary>
    public static int TotalTicks(ItemTier tier) => ChestRevealTiming.TotalTicks(tier);

    /// <summary>How many strikes have struck at <paramref name="tick"/> in the reveal of a piece of <paramref name="tier"/> (0 before the first).</summary>
    public static int Stage(ItemTier tier, int tick)
    {
        var stage = 0;
        for (var strike = 1; strike <= StrikeCount(tier); strike++)
        {
            if (tick >= StrikeTick(strike))
            {
                stage = strike;
            }
        }

        return stage;
    }

    /// <summary>The colour of strike <paramref name="strike"/> (1 = green), or <see cref="Pale"/> for 0.</summary>
    public static HudColor StageColour(int strike) =>
        strike <= 0 ? Pale : SetB[Math.Min(strike, SetB.Length) - 1];

    /// <summary>How many rays shine in <paramref name="stage"/>: a pair more with every strike, as many on the left as on the right.</summary>
    public static int RayCount(int stage) => 2 * Math.Clamp(stage, 0, SetB.Length);

    /// <summary>
    /// How far the rays of <paramref name="stage"/> are grown at <paramref name="tick"/>, from 0 (not there) to 1 (full):
    /// they grow in <see cref="RayGrow"/> ticks after the strike and fade out in <see cref="RayFade"/> ticks before the
    /// next strike. The last stage stays.
    /// </summary>
    public static float RayAmount(ItemTier tier, int stage, int tick)
    {
        if (stage <= 0 || stage > StrikeCount(tier))
        {
            return 0f;
        }

        var grown = Math.Clamp((tick - StrikeTick(stage)) / (float)RayGrow, 0f, 1f);
        if (stage == StrikeCount(tier))
        {
            return grown;
        }

        var fade = Math.Clamp((tick - (StrikeTick(stage + 1) - Hold)) / (float)RayFade, 0f, 1f);
        return grown * (1f - fade);
    }

    /// <summary>The number of particles in the chest in <paramref name="stage"/> (before the first strike as in the first).</summary>
    public static int ParticleCount(int stage) => ParticleCounts[Math.Clamp(stage, 1, ParticleCounts.Length) - 1];

    /// <summary>The edge of one such particle, in metres.</summary>
    public static float ParticleEdge(int stage) => ParticleEdges[Math.Clamp(stage, 1, ParticleEdges.Length) - 1];

    /// <summary>How much faster the particles rise in <paramref name="stage"/> than in the first.</summary>
    public static float ParticleSpeed(int stage) => ParticleSpeeds[Math.Clamp(stage, 1, ParticleSpeeds.Length) - 1];

    /// <summary>How many sparks the strike <paramref name="strike"/> throws when it is the last one of a piece of <paramref name="tier"/>, or one on the way.</summary>
    public static int SparkCount(ItemTier tier, int strike) =>
        strike >= StrikeCount(tier) ? SparksRevealing[Math.Min(strike, SparksRevealing.Length) - 1] : SparksOnTheWay[Math.Min(strike, SparksOnTheWay.Length) - 1];

    /// <summary>Whether the piece itself is there at <paramref name="tick"/>: from the last strike on (before it only its flash is).</summary>
    public static bool PieceShown(ItemTier tier, int tick) => tick >= StrikeTick(StrikeCount(tier));

    /// <summary>The progress of the rise at <paramref name="tick"/>, 0 (lying in the chest) to 1 (hovering).</summary>
    public static float RiseProgress(ItemTier tier, int tick) =>
        Math.Clamp((tick - (StrikeTick(StrikeCount(tier)) + RiseDelay)) / (float)RiseTicks, 0f, 1f);

    /// <summary>
    /// The height of the bottom of the piece above the chest's floor at <paramref name="tick"/>: it comes up from the
    /// glowing plane, slides 5 cm past its hover height and settles back.
    /// </summary>
    public static float RiseHeight(ItemTier tier, int tick)
    {
        var progress = RiseProgress(tier, tick);
        var eased = 1f - MathF.Pow(1f - progress, 3f);
        var overshoot = RiseOvershoot * MathF.Sin(MathF.PI * progress) * progress;
        return PlaneHeight + ((HoverHeight - PlaneHeight) * eased) + overshoot;
    }

    /// <summary>The size of the piece at <paramref name="tick"/> as a share of its full size: from <see cref="RiseStartScale"/> to 1.</summary>
    public static float RiseScale(ItemTier tier, int tick)
    {
        var progress = RiseProgress(tier, tick);
        return RiseStartScale + ((1f - RiseStartScale) * (1f - MathF.Pow(1f - progress, 3f)));
    }

    /// <summary>How many degrees the piece is still behind a lying piece's turn: <see cref="RiseTurnDegrees"/> at the start, 0 when it hovers.</summary>
    public static float RiseTurnLeft(ItemTier tier, int tick) =>
        RiseTurnDegrees * MathF.Pow(1f - RiseProgress(tier, tick), 3f);

    /// <summary>The tick the flashing of the models ends (the piece itself has stood in the spot for its last <see cref="PieceStands"/> ticks).</summary>
    public static int FlashEnd(ItemTier tier) => StrikeTick(StrikeCount(tier)) - Hold;

    /// <summary>
    /// Which of the <paramref name="candidates"/> possible pieces flashes in the spot above the chest at <paramref name="tick"/>
    /// (hard swaps: a new one every few ticks, slowing down towards the end, and always one on a strike), or -1 when none
    /// does. At the end of the flashing it is <paramref name="pieceIndex"/> itself, the piece of the chest; before that never.
    /// <paramref name="seed"/> (the id of the drop) makes two chests flash in different order. A pure function of its arguments.
    /// </summary>
    public static int FlashedPiece(ItemTier tier, int tick, int candidates, int pieceIndex, int seed)
    {
        var end = FlashEnd(tier);
        if (tick < 0 || tick >= end || candidates < 1)
        {
            return -1;
        }

        var standing = end - PieceStands;
        if (tick >= standing || candidates < 3)
        {
            return pieceIndex;
        }

        var swaps = 0;
        var at = 0;
        var strike = 1;
        while (true)
        {
            var gap = FlashGapFirst + (int)MathF.Round((FlashGapLast - FlashGapFirst) * MathF.Pow(at / (float)standing, 2f));
            var next = at + gap;
            var strikeAt = StrikeTick(strike);
            if (strike < StrikeCount(tier) && strikeAt < next)
            {
                next = strikeAt;
                strike++;
            }

            if (next > tick)
            {
                break;
            }

            at = next;
            swaps++;
        }

        // Walk through the others with a step that is never a multiple of their number: no two flashes in a row are the same.
        var others = candidates - 1;
        var start = (int)(Hash(seed, 1) * others) % others;
        var step = 1 + ((int)(Hash(seed, 2) * (others - 1)) % (others - 1));
        var index = (start + (swaps * step)) % others;
        return index >= pieceIndex ? index + 1 : index;
    }

    /// <summary>
    /// How big the flash of a model is at <paramref name="ticksSinceSwap"/> (a new one swells from 130 % to 100 % in four
    /// ticks) and how far it has turned (7 degrees a tick); the swap itself is hard.
    /// </summary>
    public static float FlashScale(int ticksSinceSwap) => 1f + (0.3f * (1f - Math.Clamp(ticksSinceSwap / 4f, 0f, 1f)));

    /// <summary>A number from 0 (included) to 1 (excluded) for <paramref name="index"/> and <paramref name="seed"/>; the same every time.</summary>
    public static float Hash(int index, int seed)
    {
        var value = MathF.Sin(((index + 1) * 12.9898f) + (seed * 78.233f)) * 43758.5453f;
        return value - MathF.Floor(value);
    }
}
