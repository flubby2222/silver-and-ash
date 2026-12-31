using SilverAndAsh.Core.Discovery;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The breath of the chest before every strike of the reveal (issue #1801, accepted trial piece "E1", round 4 of
/// design/proben/animation/truhe-astra-1801): the light gathers into a cone of rays and is drawn back into the chest, two
/// trails of single cells circle into it, and the strike follows. Only numbers and times stand here, no drawing;
/// <see cref="ChestBreathView"/> draws them. A "stage" is the number of strikes that have struck, so the breath of a stage
/// is the one before strike <c>stage + 1</c>. Lengths are metres, times are ticks, progress runs from 0 to 1.
/// </summary>
internal static class ChestBreath
{
    /// <summary>The edge of one dot of the cone and the trails, the same as that of a ray.</summary>
    public const float Cell = 0.018f;

    /// <summary>Cells from one gap on a ray of the cone to the next, and the cells a gap is long.</summary>
    public const int GapPeriod = 15;

    /// <inheritdoc cref="GapPeriod"/>
    public const int GapLength = 4;

    /// <summary>Cells at the tip of a ray of the cone over which it thins out.</summary>
    private const int TipCells = 8;

    /// <summary>Cells at the foot of a ray of the cone over which it fades in.</summary>
    private const int FootCells = 5;

    /// <summary>Ticks in which the rays of the last strike are pulled back before the next breath begins.</summary>
    private const float ReleaseTicks = 5f;

    /// <summary>How long the breath of <paramref name="stage"/> is: longer with every strike, longest before the one that reveals.</summary>
    public static int Span(ItemTier tier, int stage) => stage + 1 >= ChestReveal.StrikeCount(tier) ? 29 : 14 + (3 * stage);

    /// <summary>How far the breath of <paramref name="stage"/> is at <paramref name="time"/>: 0 before it and after the last strike.</summary>
    public static float Progress(ItemTier tier, int stage, float time) =>
        stage >= ChestReveal.StrikeCount(tier)
            ? 0f
            : Math.Clamp(1f - ((ChestReveal.StrikeTick(stage + 1) - time) / Span(tier, stage)), 0f, 1f);

    /// <summary>
    /// How strong the breath of <paramref name="stage"/> is, 1 to 5: one more with every strike, 5 before the one that
    /// reveals. Common has only one small strike, its breath is 2 so that it does not tower over it.
    /// </summary>
    public static int Strength(ItemTier tier, int stage)
    {
        if (tier == ItemTier.Common)
        {
            return 2;
        }

        return stage + 1 >= ChestReveal.StrikeCount(tier) ? 5 : stage + 1;
    }

    /// <summary>The share of the rays of <paramref name="stage"/> that still stands at <paramref name="time"/>: gone when the next breath begins.</summary>
    public static float RayRelease(ItemTier tier, int stage, float time) =>
        stage >= ChestReveal.StrikeCount(tier)
            ? 1f
            : Math.Clamp((ChestReveal.StrikeTick(stage + 1) - time - Span(tier, stage)) / ReleaseTicks, 0f, 1f);

    /// <summary>
    /// How far the light in the chest is lifted towards white during a breath: three hard steps to the light of a ray's
    /// core instead of one, so it gathers instead of switching over.
    /// </summary>
    public static float PlaneLift(float progress) => progress switch
    {
        >= 0.85f => 0.55f,
        >= 0.7f => 0.36f,
        >= 0.55f => 0.18f,
        _ => 0f,
    };

    /// <summary>How many rays the cone of a breath of <paramref name="strength"/> is made of.</summary>
    public static int ConeRays(int strength) => 3 + (2 * (strength / 2));

    /// <summary>The angle from upright of ray <paramref name="ray"/> of the cone, in radians.</summary>
    public static float ConeAngle(int strength, int ray)
    {
        var half = MathF.Atan2(0.17f + (0.045f * strength), 0.5f + (0.085f * strength));
        return half * ((2f * ray / (ConeRays(strength) - 1)) - 1f);
    }

    /// <summary>The width of each ray of the cone.</summary>
    public static float ConeWidth(int strength) => 0.1f + (0.01f * strength);

    /// <summary>The cells ray <paramref name="ray"/> has when the cone is full; the rays end at different heights.</summary>
    public static int ConeFullRows(int strength, int ray)
    {
        var height = (0.5f + (0.085f * strength)) * (1f - (0.2f * ChestReveal.Hash(ray, 29)));
        return (int)(height / MathF.Cos(ConeAngle(strength, ray)) / Cell);
    }

    /// <summary>The share of its full length the cone has: it shoots out of the chest, stands, and is drawn back ever faster.</summary>
    public static float ConeShare(float progress)
    {
        var grow = 1f - MathF.Pow(1f - Math.Clamp(progress / 0.4f, 0f, 1f), 3f);
        var drawn = MathF.Pow(Math.Clamp((progress - 0.55f) / 0.45f, 0f, 1f), 2f);
        return grow * (1f - (0.92f * drawn));
    }

    /// <summary>
    /// How densely row <paramref name="row"/> of a ray with <paramref name="rows"/> cells (of <paramref name="fullRows"/>)
    /// is dotted. It hangs on the full ray, not on the present one, and thins only near the foot and the tip: so a dot
    /// comes once while the ray grows and goes once while it shrinks, it never jumps to and fro.
    /// </summary>
    public static float ConeDensity(int row, int rows, int fullRows)
    {
        var fraction = row / (float)Math.Max(fullRows, 1);
        var tip = Math.Clamp((rows - row) / (float)TipCells, 0.25f, 1f);
        var foot = Math.Min(1f, (row + 1) / (float)FootCells);
        return (1f - (0.8f * fraction * fraction)) * tip * foot;
    }

    /// <summary>
    /// How many whole cells the gaps have run down towards the chest: at most two a tick and less than a gap is long, so
    /// no dot blinks for a single tick.
    /// </summary>
    public static int GapShift(int span, float progress) =>
        (int)(span * ((0.012f * progress) + (0.008f * progress * progress * progress)) / Cell);

    /// <summary>Whether row <paramref name="row"/> of ray <paramref name="ray"/> lies in a gap (none before a fifth of the breath).</summary>
    public static bool InGap(int span, float progress, int ray, int row)
    {
        if (progress <= 0.2f)
        {
            return false;
        }

        var offset = (int)(5f * ChestReveal.Hash(ray, 31));
        return (row + GapShift(span, progress) + offset) % GapPeriod < GapLength;
    }

    /// <summary>How far along its path (0 to 1 and past it) the head of a trail is: it goes into the chest before the strike.</summary>
    public static float TrailHead(float progress) => MathF.Pow(progress, 1.35f) * 1.3f;

    /// <summary>
    /// The place of trail <paramref name="side"/> (0 or 1) at <paramref name="along"/> its path, from the middle of the
    /// chest's mouth: a spiral that narrows downwards. X is across the chest, Z towards its front.
    /// </summary>
    public static (float X, float Y, float Z) TrailAt(int strength, int side, float along)
    {
        var turns = 0.85f + (0.17f * strength);
        var tall = 0.55f + (0.075f * strength);
        var reach = 0.4f + (0.055f * strength);
        var angle = (side * MathF.PI) + (turns * MathF.Tau * MathF.Pow(along, 1.3f));
        var radius = 0.06f + (reach * MathF.Pow(1f - along, 0.75f));
        return (radius * MathF.Cos(angle), tall * MathF.Pow(1f - along, 1.15f), radius * 0.55f * MathF.Sin(angle));
    }

    /// <summary>The most dots a trail of <paramref name="strength"/> has.</summary>
    public static int TrailDots(int strength) => 6 + strength;
}
