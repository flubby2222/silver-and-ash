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
}
