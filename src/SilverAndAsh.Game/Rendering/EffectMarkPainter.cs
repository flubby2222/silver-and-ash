using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the mark of an effect's name (issue #1580) over a line of text that is drawn already: on a stripe in the
/// effect's colour in dark ink, or the letters themselves in that colour. Where it stands comes from
/// <see cref="EffectMarks"/>.
/// </summary>
internal static class EffectMarkPainter
{
    /// <summary>Draws <paramref name="mark"/> as <paramref name="style"/>; <paramref name="fade"/> 1 is whole, 0 gone.</summary>
    public static void Draw(in EffectMark mark, EffectMarkStyle style, float fade = 1f)
    {
        var alpha = (byte)(255 * Math.Clamp(fade, 0f, 1f));
        var colour = ColorOf(mark.Colour, alpha);
        if (style == EffectMarkStyle.Ink)
        {
            PixelText.DrawScaled(mark.Word, mark.X, mark.Top, mark.Scale, colour);
            return;
        }

        // A dark shadow below and right of the stripe, as under the texts: it keeps the stripe apart from a light ground.
        var stripe = mark.Stripe;
        var ink = ColorOf(WeaponEffectLooks.Ink, alpha);
        Raylib.DrawRectangle(stripe.X + mark.Scale, stripe.Y + mark.Scale, stripe.Width, stripe.Height, ink);
        Raylib.DrawRectangle(stripe.X, stripe.Y, stripe.Width, stripe.Height, colour);
        PixelText.DrawScaled(mark.Word, mark.X, mark.Top, mark.Scale, ink);
    }

    private static Color ColorOf(HudColor colour, byte alpha) => new(colour.R, colour.G, colour.B, alpha);
}
