using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The colour of each item tier (issue #1305), in one place: green, blue, purple, orange and blood red, as is usual for
/// loot - wherever equipment shows (its glow on the floor, the card after taking it, the inventory, the weapon picture)
/// its frame or name has this colour. The chests keep their own colours (wood, steel, gold, red); since issue #1305 a
/// tier no longer looks like the chest it comes from. The same values stand in the palette
/// (<c>assets/palette/hauptpalette.json</c>, <c>stufenfarben</c>). Provisional until the designer has looked at them.
/// </summary>
public static class TierLooks
{
    /// <summary>The colour of each tier; for Vampiric the darker end of its pulse.</summary>
    public static IReadOnlyDictionary<ItemTier, HudColor> Colours { get; } = new Dictionary<ItemTier, HudColor>
    {
        [ItemTier.Common] = new(84, 140, 72),
        [ItemTier.Rare] = new(64, 112, 190),
        [ItemTier.Epic] = new(128, 72, 176),
        [ItemTier.Legendary] = new(214, 120, 40),
        [ItemTier.Vampiric] = new(150, 20, 30),
    };

    /// <summary>The brighter end of the Vampiric pulse - the same blood red as the Vampire's chest.</summary>
    public static HudColor VampiricBright { get; } = new(200, 30, 40);

    /// <summary>The colour of <paramref name="tier"/>.</summary>
    public static HudColor Of(ItemTier tier) =>
        Colours.TryGetValue(tier, out var colour)
            ? colour
            : throw new ArgumentOutOfRangeException(nameof(tier), tier, "This tier has no colour.");

    /// <summary>
    /// The colour of <paramref name="tier"/> after <paramref name="seconds"/>: Vampiric pulses between its two reds like the
    /// Vampire's chest (twice a second round, 0.5 + 0.5 sin 2s), every other tier stays still.
    /// </summary>
    public static HudColor At(ItemTier tier, float seconds)
    {
        var colour = Of(tier);
        if (tier != ItemTier.Vampiric)
        {
            return colour;
        }

        var amount = 0.5f + 0.5f * MathF.Sin(seconds * 2f);
        return new HudColor(
            (byte)(colour.R + (VampiricBright.R - colour.R) * amount),
            (byte)(colour.G + (VampiricBright.G - colour.G) * amount),
            (byte)(colour.B + (VampiricBright.B - colour.B) * amount));
    }
}
