using System.Globalization;
using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Draws the damage numbers (issue #343) into the small picture in the game's pixel font with a dark outline. Which numbers
/// there are, how large, how high and in which colour comes from <see cref="DamageNumbers"/>.
/// </summary>
internal static class DamageNumberView
{
    public static void Draw(DamageNumbers numbers, IReadOnlyList<DamageNumber> shown, Camera3D camera, int pictureWidth, int pictureHeight, bool barsOn)
    {
        Vector2 PointOf(DamageNumber number) => Raylib.GetWorldToScreenEx(number.Anchor, camera, pictureWidth, pictureHeight);

        foreach (var number in numbers.Spread(shown, number => (int)MathF.Round(PointOf(number).X), PixelText.MeasureScaled))
        {
            var point = PointOf(number);
            var text = number.Amount.ToString(CultureInfo.InvariantCulture);
            var scale = number.Scale;
            var lift = DamageNumbers.LiftPx(number.Class, Vector3.Distance(camera.Position, number.Anchor), barsOn);
            var x = (int)MathF.Round(point.X) + number.SidePx - (PixelText.MeasureScaled(text, scale) / 2);
            var top = Math.Max(DamageNumbers.TopMarginPx, (int)point.Y - lift - number.RisePx - PixelText.CapHeight(scale));
            var colour = DamageNumbers.ColourOf(number.Kind);
            var shadow = new Color((byte)10, (byte)8, (byte)12, (byte)(number.Opacity * 255f));
            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    PixelText.DrawScaled(text, x + dx, top + dy, scale, shadow);
                }
            }

            PixelText.DrawScaled(text, x, top, scale, new Color(colour.R, colour.G, colour.B, (byte)(number.Opacity * 255f)));
        }
    }
}
