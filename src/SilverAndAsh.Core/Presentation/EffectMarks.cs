using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>How the name of an effect stands out in a text (issue #1580).</summary>
public enum EffectMarkStyle
{
    /// <summary>A stripe in the colour of the effect behind the name, the name in dark ink on it. Readable on any ground.</summary>
    Stripe,

    /// <summary>The letters of the name in the colour of the effect.</summary>
    Ink,
}

/// <summary>
/// The name of an effect inside a line of text that is drawn already: the word, where its capitals start
/// (<paramref name="X"/>, <paramref name="Top"/>, enlarged <paramref name="Scale"/> times), the stripe behind it and the
/// colour of its effect.
/// </summary>
public readonly record struct EffectMark(StatusKind Kind, string Word, int X, int Top, int Scale, HudRect Stripe, HudColor Colour);

/// <summary>Finds the name of an effect in a line of the pixel font. Pure arithmetic - the Game project draws the mark.</summary>
public static class EffectMarks
{
    /// <summary>How far the stripe reaches past the name on each side, in pixels of the font.</summary>
    public const int Padding = 2;

    /// <summary>
    /// The mark of <paramref name="effect"/> in <paramref name="line"/>, drawn at <paramref name="x"/>,
    /// <paramref name="top"/>: the name of the effect if the line ends with it ("Club - Marked", or "- Marked" as the
    /// second line of a long name), else null - so is a text without an effect.
    /// </summary>
    public static EffectMark? AtEnd(PixelFont font, string line, int x, int top, StatusKind? effect, int scale = 1)
    {
        ArgumentNullException.ThrowIfNull(line);
        return effect is { } kind && line.EndsWith(WeaponEffects.NameOf(kind), StringComparison.Ordinal)
            ? At(font, line, line.Length - WeaponEffects.NameOf(kind).Length, x, top, kind, scale)
            : null;
    }

    /// <summary>The mark of the name of <paramref name="kind"/> that starts at character <paramref name="start"/> of <paramref name="line"/>.</summary>
    public static EffectMark At(PixelFont font, string line, int start, int x, int top, StatusKind kind, int scale = 1)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(line);
        var word = WeaponEffects.NameOf(kind);
        if (start < 0 || start + word.Length > line.Length || string.CompareOrdinal(line, start, word, 0, word.Length) != 0)
        {
            throw new ArgumentException($"'{word}' does not stand at {start} of '{line}'.", nameof(start));
        }

        var left = x + (start == 0 ? 0 : (font.Width(line[..start]) + font.Gap) * scale);
        var stripe = new HudRect(
            left - (Padding * scale), top - (Padding * scale), font.Width(word, scale) + (2 * Padding * scale), (font.CapHeight + (2 * Padding)) * scale);
        return new EffectMark(kind, word, left, top, scale, stripe, WeaponEffectLooks.Of(kind).Colour);
    }
}
