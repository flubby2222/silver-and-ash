using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The colour of each item tier, in one place: green, blue, purple, orange and blood red, as is usual for loot - set B of
/// the trial piece of issue #1311 (design/proben/grafik/stufenfarben-1311/reihen.json, the main colour of each row), chosen
/// by the client; it replaces the provisional set of issue #1305 (issue #1556). Wherever a tier shows - a piece lying as
/// loot with its glow on the floor and its sparks, the card, the inventory, the weapon picture, the light of an opening
/// chest (<see cref="ChestReveal"/>), the gems of the life bars (<see cref="EnemyLifeBarLayout"/>) - it has this colour,
/// and nowhere else may the numbers be written again. The chests themselves keep their own colours (wood, steel, gold,
/// red); since issue #1305 a tier no longer looks like the chest it comes from. The same values stand in the palette
/// (<c>assets/palette/hauptpalette.json</c>, <c>stufenfarben</c>). The one exception is small lettering on a dark ground,
/// see <see cref="BrightLettering"/>.
/// </summary>
public static class TierLooks
{
    /// <summary>The colour of each tier; for Vampiric the darker end of its pulse.</summary>
    public static IReadOnlyDictionary<ItemTier, HudColor> Colours { get; } = new Dictionary<ItemTier, HudColor>
    {
        [ItemTier.Common] = new(96, 170, 104),
        [ItemTier.Rare] = new(40, 82, 170),
        [ItemTier.Epic] = new(174, 119, 209),
        [ItemTier.Legendary] = new(234, 128, 38),
        [ItemTier.Vampiric] = new(175, 25, 35),
    };

    /// <summary>
    /// The brighter end of the Vampiric pulse: two steps up the blood red row of the palette from its dark end (step 4),
    /// as far as the pulse has always reached.
    /// </summary>
    public static HudColor VampiricBright { get; } = new(225, 58, 48);

    /// <summary>
    /// The tiers whose colour is too dark to read as small lettering on a dark ground, and the colour their lettering has
    /// instead: the client accepted set B with this one change, the blue lettering brighter (issue #1556). Rare takes the
    /// lightest step of its row of set B; the step below would read like the violet of Epic with protanopia or
    /// deuteranopia. The palette names it as <c>schrift</c>.
    /// </summary>
    public static IReadOnlyDictionary<ItemTier, HudColor> BrightLettering { get; } = new Dictionary<ItemTier, HudColor>
    {
        [ItemTier.Rare] = new(173, 196, 238),
    };

    /// <summary>
    /// The colour of the lettering of <paramref name="tier"/> that would otherwise be drawn in <paramref name="colour"/>:
    /// the one of <see cref="BrightLettering"/>, or <paramref name="colour"/> itself.
    /// </summary>
    public static HudColor Lettering(ItemTier tier, HudColor colour) => BrightLettering.GetValueOrDefault(tier, colour);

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
