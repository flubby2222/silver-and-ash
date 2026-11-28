using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// "[F] Open" under the crosshair while the player looks at something they can use - or, if F would do nothing for
/// them right now, only the reason in a dimmer colour ("Locked - needs a key"). Equipment is named with its tier
/// ("[F] Take Rifle (Forged)", issue #317) but in the same neutral bone white as every other offer, with a dark shadow:
/// it lies over the glow of the piece, which has the colour of the tier (issue #832). The colours are
/// <see cref="InteractionPromptLook"/>'s. It has a line of its own under the reload hint (issue #340).
/// </summary>
internal static class InteractionPrompt
{
    public static void Draw(IInteractable? target, Player player)
    {
        if (target is null)
        {
            return;
        }

        var offer = target.OfferFor(player);
        var key = offer.IsPossible ? "[F] " : string.Empty;
        var line = HudTextLines.Of(HudText.InteractionPrompt, Raylib.GetScreenHeight());
        var keyWidth = PixelText.Measure(key, line.FontSize);
        var total = keyWidth + PixelText.Measure(offer.Text, line.FontSize);
        var x = (Raylib.GetScreenWidth() - total) / 2;

        // The shadow first, one pixel of the font below and right of the whole line.
        var shadow = PixelFont.ScaleFor(line.FontSize);
        PixelText.Draw(key + offer.Text, x + shadow, line.Top + shadow, line.FontSize, ColorOf(InteractionPromptLook.Shadow));
        PixelText.Draw(key, x, line.Top, line.FontSize, ColorOf(InteractionPromptLook.Key));
        PixelText.Draw(offer.Text, x + keyWidth, line.Top, line.FontSize, ColorOf(InteractionPromptLook.TextOf(offer)));
    }

    private static Color ColorOf(HudColor colour) => new(colour.R, colour.G, colour.B, (byte)255);
}
