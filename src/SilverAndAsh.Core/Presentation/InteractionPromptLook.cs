using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The colours of the prompt under the crosshair ("[F] Open", "[F] Take Rifle (Rare)", "Locked - needs a key"), in
/// one place (issue #832). The text of an offer never takes the colour of a tier: since loot shimmers in the colour of
/// its tier (issue #825, <see cref="LootShimmer"/>) the prompt lies over a glow of that very colour - red on red, blue
/// on blue. The tier shows in the shimmer and stands in the text by name.
/// </summary>
public static class InteractionPromptLook
{
    /// <summary>The ramp of the text: the bone white of the HUD's texts is its lightest step.</summary>
    public const string TextRamp = "Haut/Knochen";

    /// <summary>The ramp of the shadow: its darkest step, the shadow of the HUD's texts.</summary>
    public const string ShadowRamp = "Stein";

    /// <summary>The key in front of an offer that is possible ("[F] ").</summary>
    public static HudColor Key { get; } = new(230, 190, 90);

    /// <summary>
    /// What F would do, whatever is offered - a door, a chest or equipment of any tier: Haut/Knochen 7, the bone white of
    /// the HUD's numbers and names (<see cref="HudParts.TextMain"/>). Neutral and lighter than every tier colour.
    /// </summary>
    public static HudColor Text { get; } = new(216, 210, 192);

    /// <summary>Why F would do nothing right now ("Locked - needs a key"): dimmer.</summary>
    public static HudColor NotPossible { get; } = new(160, 150, 150);

    /// <summary>
    /// The dark shadow below and right of the whole prompt: Stein 0, as under the HUD's texts
    /// (<see cref="HudParts.TextShadow"/>). It keeps the light text apart from a light glow behind it.
    /// </summary>
    public static HudColor Shadow { get; } = new(16, 11, 20);

    /// <summary>The colour of the text of <paramref name="offer"/>: by whether it is possible, never by its tier.</summary>
    public static HudColor TextOf(InteractionOffer offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        return offer.IsPossible ? Text : NotPossible;
    }

    /// <summary>The key in front of what F would do.</summary>
    public const string InteractKey = "[F] ";

    /// <summary>
    /// What to draw for <paramref name="offer"/>, in order: the key only if F would do something.
    /// See <see cref="Parts(string, string, HudColor, int, HudTextLine, Func{string, int, int})"/>.
    /// </summary>
    public static IReadOnlyList<PromptPart> Parts(InteractionOffer offer, int screenWidth, HudTextLine line, Func<string, int, int> width)
    {
        ArgumentNullException.ThrowIfNull(offer);
        return Parts(offer.IsPossible ? InteractKey : string.Empty, offer.Text, TextOf(offer), screenWidth, line, width);
    }

    /// <summary>
    /// What to draw for a prompt of a <paramref name="key"/> ("[F] ", "[T] " or none) and a <paramref name="text"/>,
    /// in order, centred in a window <paramref name="screenWidth"/> pixels wide on <paramref name="line"/>: first the
    /// shadow of each piece, one pixel of the font below and right of that very piece, then the pieces. The text starts
    /// where the key ends by <paramref name="width"/> (text, font size) - the shadows are placed piece by piece too, or
    /// the shadow of the text would stand off by the gap a joined line has between the key and the text.
    /// </summary>
    public static IReadOnlyList<PromptPart> Parts(string key, string text, HudColor colour, int screenWidth, HudTextLine line, Func<string, int, int> width)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(width);
        var keyWidth = width(key, line.FontSize);
        var keyX = (screenWidth - keyWidth - width(text, line.FontSize)) / 2;
        var textX = keyX + keyWidth;
        var offset = PixelFont.ScaleFor(line.FontSize);
        PromptPart[] parts =
        [
            new(key, keyX + offset, line.Top + offset, Shadow),
            new(text, textX + offset, line.Top + offset, Shadow),
            new(key, keyX, line.Top, Key),
            new(text, textX, line.Top, colour),
        ];
        return [.. parts.Where(part => part.Text.Length > 0)];
    }
}

/// <summary>One piece of a prompt to draw: <paramref name="Text"/> with its left edge at <paramref name="X"/> in the line whose top is <paramref name="Y"/>.</summary>
public readonly record struct PromptPart(string Text, int X, int Y, HudColor Colour);
