using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The colour of each tier (issue #1305, <see cref="TierLooks"/>): Common green, Rare blue, Epic purple, Legendary orange,
/// Vampiric blood red (pulsing). Wherever equipment shows, its frame or name has this colour.
/// </summary>
internal static class TierColours
{
    /// <summary>The colour of <paramref name="tier"/>; <paramref name="seconds"/> makes the Vampiric one pulse.</summary>
    public static Color Of(ItemTier tier, float seconds)
    {
        var colour = TierLooks.At(tier, seconds);
        return new Color(colour.R, colour.G, colour.B, (byte)255);
    }

    /// <summary>
    /// The colour for lettering of <paramref name="tier"/> that would otherwise be drawn in <paramref name="colour"/>
    /// (<see cref="TierLooks.Lettering"/>): brighter where the tier's colour is too dark to read.
    /// </summary>
    public static Color Lettering(ItemTier tier, Color colour)
    {
        var lettering = TierLooks.Lettering(tier, new HudColor(colour.R, colour.G, colour.B));
        return new Color(lettering.R, lettering.G, lettering.B, colour.A);
    }
}
