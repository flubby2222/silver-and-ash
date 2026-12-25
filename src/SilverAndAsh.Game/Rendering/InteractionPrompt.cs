using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// "[F] Open" under the crosshair while the player looks at something they can use - or, if F would do nothing for
/// them right now, only the reason in a dimmer colour ("Locked - needs a key"). Equipment is named with its tier
/// ("[F] Take Rifle (Rare)", issue #317) but in the same neutral bone white as every other offer, with a dark shadow:
/// it lies over the glow of the piece, which has the colour of the tier (issue #832). The colours are
/// <see cref="InteractionPromptLook"/>'s. It has a line of its own under the reload hint (issue #340).
/// </summary>
internal static class InteractionPrompt
{
    public static void Draw(GameWorld world, Player player, IInteractable? target, EffectMarkStyle markStyle)
    {
        if (target is null)
        {
            return;
        }

        var line = HudTextLines.Of(HudText.InteractionPrompt, Raylib.GetScreenHeight());
        var prompt = EffectPrompt.Of(world, player, target);
        var parts = InteractionPromptLook.Parts(prompt.Offer, Raylib.GetScreenWidth(), line, PixelText.Measure);
        Draw(parts, line);
        if (PixelText.Font is not { } font)
        {
            return;
        }

        // The text of the offer is the last part; the names of the effects in it get their marks (issue #1580).
        var text = parts[^1];
        foreach (var (kind, start) in prompt.Effects)
        {
            var mark = EffectMarks.At(
                font, text.Text, start, text.X, text.Y + font.TopOffset(line.FontSize), kind, PixelFont.ScaleFor(line.FontSize));
            EffectMarkPainter.Draw(mark, markStyle);
        }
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
