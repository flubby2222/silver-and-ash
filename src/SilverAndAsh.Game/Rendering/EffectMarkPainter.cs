using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the name of an effect (issue #1580) once more in the effect's colour over a line of text that is drawn already;
/// the dark shadow of the line stays. Where it stands comes from <see cref="EffectMarks"/>.
/// </summary>
internal static class EffectMarkPainter
{
    /// <summary>Draws <paramref name="mark"/>; <paramref name="fade"/> 1 is whole, 0 gone.</summary>
    public static void Draw(in EffectMark mark, float fade = 1f)
    {
        var colour = mark.Colour;
        PixelText.DrawScaled(mark.Word, mark.X, mark.Top, mark.Scale, new Color(colour.R, colour.G, colour.B, (byte)(255 * Math.Clamp(fade, 0f, 1f))));
    }
}
