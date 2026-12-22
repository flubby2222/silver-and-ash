namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The part of the reveal of a chest's contents (issue #1339) that is a rule: how long the piece hovers over the chest before it
/// can be taken, and where. The rest of the table - the rays, the flash, the colours - is <c>Presentation.ChestReveal</c>,
/// which builds on these numbers. Higher tiers run through all the lower ones first: each tier adds one strike.
/// </summary>
public static class ChestRevealTiming
{
    /// <summary>The tick (counted from the open lid) of the first strike; half a second more than in round 4 of the trial.</summary>
    public const int FirstStrike = 50;

    /// <summary>Ticks between two strikes.</summary>
    public const int StrikeGap = 54;

    /// <summary>Ticks from the last strike until the piece hovers and can be taken.</summary>
    public const int SettleTicks = 46;

    /// <summary>Height of the hovering piece's bottom above the chest's floor cell centre.</summary>
    public const float HoverHeight = 0.75f;

    /// <summary>How many strikes the reveal of a piece of <paramref name="tier"/> has: one for Common, five for Vampiric.</summary>
    public static int StrikeCount(ItemTier tier) => (int)tier + 1;

    /// <summary>The tick of strike <paramref name="strike"/> (1-based); the same for every tier that has it.</summary>
    public static int StrikeTick(int strike) => FirstStrike + (StrikeGap * (strike - 1));

    /// <summary>Ticks after the lid is open until the piece of <paramref name="tier"/> can be taken.</summary>
    public static int TotalTicks(ItemTier tier) => StrikeTick(StrikeCount(tier)) + SettleTicks;

    /// <summary>How many ticks before the end of the reveal the black filter of a piece found for the first time bursts (issue #1312).</summary>
    public const int BurstBeforeEnd = 10;

    /// <summary>The tick the filter of a new piece of <paramref name="tier"/> bursts: shortly before the piece hovers, so taking it is never later than without the filter.</summary>
    public static int BurstTick(ItemTier tier) => TotalTicks(tier) - BurstBeforeEnd;
}
