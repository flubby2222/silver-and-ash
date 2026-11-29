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

        var line = HudTextLines.Of(HudText.InteractionPrompt, Raylib.GetScreenHeight());
        Draw(InteractionPromptLook.Parts(target.OfferFor(player), Raylib.GetScreenWidth(), line, PixelText.Measure), line);
    }

    /// <summary>Draws the pieces of a prompt as <see cref="InteractionPromptLook"/> placed them.</summary>
    public static void Draw(IReadOnlyList<PromptPart> parts, HudTextLine line)
    {
        foreach (var part in parts)
        {
            PixelText.Draw(part.Text, part.X, part.Y, line.FontSize, new Color(part.Colour.R, part.Colour.G, part.Colour.B, (byte)255));
        }
    }
}
