using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the squares of the effect of a weapon (issue #1580, <see cref="WeaponEffectPicture"/>), on a canvas already begun
/// and before the picture of the weapon, so the weapon lies over it.
/// </summary>
internal static class WeaponEffectPainter
{
    /// <summary>Draws the effect <paramref name="kind"/> in <paramref name="area"/> at the tick <paramref name="ticks"/>; <paramref name="fade"/> 1 is whole, 0 gone.</summary>
    public static void Draw(StatusKind kind, HudRect area, long ticks, float fade = 1f)
    {
        var alpha = (byte)(255 * Math.Clamp(fade, 0f, 1f));
        foreach (var pixel in WeaponEffectPicture.Of(kind, area, ticks))
        {
            Raylib.DrawRectangle(pixel.X, pixel.Y, pixel.Width, pixel.Height, new Color(pixel.Colour.R, pixel.Colour.G, pixel.Colour.B, alpha));
        }
    }
}
