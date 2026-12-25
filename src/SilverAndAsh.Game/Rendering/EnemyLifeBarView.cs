using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The health bars over the enemies' heads (issues #1279, #1315) in the approved style B "gothic" of sample piece #1308:
/// an ordinary enemy has the plain pointed bar of <see cref="NormalLifeBarShape"/> (issue #1630); an elite has a gold frame with pointed ends and a blue gem hanging from its
/// bottom edge, an elite plus a wider one with finials and wings at the gem and an orange gem. Which bars there are, how wide,
/// how far from the head - all from <see cref="EnemyLifeBarLayout"/>; here they are only drawn, pixel by pixel, into the small
/// picture, the farthest first.
/// </summary>
internal static class EnemyLifeBarView
{
    // Rows of the palette (assets/palette/hauptpalette.json), counted from 1 as in the sample piece.
    private static readonly Color[] Gold =
    [
        new(38, 21, 13, 255), new(74, 44, 23, 255), new(111, 70, 31, 255), new(149, 100, 39, 255),
        new(188, 135, 45, 255), new(214, 170, 64, 255), new(227, 202, 111, 255), new(238, 228, 160, 255),
    ];

    private static readonly Color BloodFirst = new(
        NormalLifeBarShape.BloodLight.R, NormalLifeBarShape.BloodLight.G, NormalLifeBarShape.BloodLight.B, (byte)255);
    private static readonly Color Blood = new(200, 30, 40, 255);
    private static readonly Color BloodRim = new(27, 9, 15, 255);
    private static readonly Color EmptyFirst = new(16, 11, 20, 255);
    private static readonly Color Empty = new(38, 34, 40, 255);
    private static readonly Color Dark = new(20, 14, 24, 255);

    /// <summary>
    /// Draws <paramref name="bars"/> in the order they come (the farthest first, so a nearer bar covers a farther one) over the
    /// picture of <paramref name="pictureWidth"/> x <paramref name="pictureHeight"/> pixels seen by <paramref name="camera"/>.
    /// </summary>
    public static void Draw(IReadOnlyList<EnemyLifeBar> bars, Camera3D camera, int pictureWidth, int pictureHeight)
    {
        foreach (var bar in bars)
        {
            var point = Raylib.GetWorldToScreenEx(bar.Anchor, camera, pictureWidth, pictureHeight);
            var (centre, bottom) = ((int)MathF.Round(point.X), (int)point.Y - bar.BottomLiftPx);
            if (bar.Class == EnemyClass.Normal)
            {
                DrawNormalBar(bar, centre, bottom);
            }
            else
            {
                DrawEliteBar(bar, centre, bottom);
            }
        }
    }

    // The plain bar of an ordinary enemy with its middle at x and the lowest row of its frame at bottom.
    private static void DrawNormalBar(EnemyLifeBar bar, int centre, int bottom)
    {
        var (left, top) = (centre - (bar.WidthPx / 2), bottom - bar.HeightPx + 1);
        foreach (var pixel in NormalLifeBarShape.Pixels(bar.WidthPx, bar.Share))
        {
            Plot(left + pixel.X, top + pixel.Y, new Color(pixel.Colour.R, pixel.Colour.G, pixel.Colour.B, (byte)255));
        }
    }

    // The framed bar of an elite, with its middle at x and the lowest row of its frame at bottom.
    private static void DrawEliteBar(EnemyLifeBar bar, int centre, int bottom)
    {
        var width = bar.WidthPx;
        var height = bar.HeightPx;
        var top = bottom - height + 1;
        var left = centre - (width / 2);
        var body = Body(width, height);
        var inner = Erode(body);
        var core = Erode(inner);
        var (firstRow, firstColumn, lastColumn) = Extent(core);
        var filledTo = firstColumn + (int)MathF.Round((lastColumn - firstColumn + 1) * bar.Share);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (body[y, x])
                {
                    Plot(left + x, top + y, BodyColour(inner, core, x, y, y - firstRow, x - firstColumn < filledTo - firstColumn));
                }
            }
        }

        if (bar.Class == EnemyClass.ElitePlus)
        {
            foreach (var x in new[] { left + 4, left + width - 5 })
            {
                Plot(x, top - 1, Gold[4]);
                Plot(x, top - 2, Gold[6]);
            }
        }

        if (EnemyLifeBarLayout.GemColour(bar.Class) is { } gem)
        {
            var radius = bar.GemRadiusPx;
            var gemY = bottom + radius - 2;
            if (bar.Class == EnemyClass.ElitePlus)
            {
                DrawWings(centre, gemY, radius);
            }

            DrawGem(centre, gemY, radius, gem);
        }
    }

    // The colour of one pixel of the body: the frame, or the fill and its empty part.
    private static Color BodyColour(bool[,] inner, bool[,] core, int x, int y, int fillRow, bool filled)
    {
        if (!inner[y, x])
        {
            return Gold[0];
        }

        if (!core[y, x])
        {
            return GoldFrame(inner, x, y);
        }

        return filled ? (fillRow == 0 ? BloodFirst : Blood) : (fillRow == 0 ? EmptyFirst : Empty);
    }

    // The gold frame of an elite: light on top and left, dark below.
    private static Color GoldFrame(bool[,] inner, int x, int y)
    {
        var onTop = y - 1 < 0 || !inner[y - 1, x];
        var below = y + 1 >= inner.GetLength(0) || !inner[y + 1, x];
        var onLeft = x - 1 < 0 || !inner[y, x - 1];
        return onTop && onLeft ? Gold[7]
            : onTop ? Gold[6]
            : onLeft ? Gold[5]
            : below ? Gold[2]
            : Gold[3];
    }

    // The wings of the setting at both sides of the gem of an elite plus.
    private static void DrawWings(int centre, int y, int radius)
    {
        foreach (var side in new[] { -1, 1 })
        {
            for (var k = 1; k <= 3; k++)
            {
                Plot(centre + (side * (radius + k)), y, k == 1 ? Gold[6] : Gold[4]);
            }

            Plot(centre + (side * (radius + 2)), y - 1, Gold[5]);
            Plot(centre + (side * (radius + 2)), y + 1, Gold[2]);
        }
    }

    // A diamond of radius r: dark rim, a gold setting from radius 3 on, inside the stone in three tones and one glint.
    private static void DrawGem(int centreX, int centreY, int radius, HudColor colour)
    {
        var mid = new Color(colour.R, colour.G, colour.B, (byte)255);
        var shade = Mix(mid, Color.Black, 0.4f);
        var light = Mix(mid, Color.White, 0.35f);
        var glint = Mix(mid, Color.White, 0.75f);
        var bezel = radius >= 3;
        for (var dy = -radius; dy <= radius; dy++)
        {
            for (var dx = -radius; dx <= radius; dx++)
            {
                var d = Math.Abs(dx) + Math.Abs(dy);
                if (d > radius)
                {
                    continue;
                }

                Plot(centreX + dx, centreY + dy, GemPixel(dx, dy, d, radius, bezel, shade, mid, light));
            }
        }

        var k = Math.Max(radius - (bezel ? 3 : 2), 0);
        Plot(centreX - k, centreY - k, glint);
    }

    private static Color GemPixel(int dx, int dy, int d, int radius, bool bezel, Color shade, Color mid, Color light)
    {
        if (d == radius)
        {
            return Dark;
        }

        if (bezel && d == radius - 1)
        {
            return dy > 0 && dx >= 0 ? Gold[2]
                : dx + dy < 0 ? Gold[6]
                : dx - dy <= 0 ? Gold[4]
                : Gold[2];
        }

        return dx + dy == 0 ? mid : (dx + dy < 0 && dx <= 0 && dy <= 0) ? light : (dx + dy > 0 ? shade : mid);
    }

    // The shape of an elite's bar: pointed at both ends (a pointed arch).
    private static bool[,] Body(int width, int height)
    {
        var body = new bool[height, width];
        var mid = height / 2;
        for (var x = 0; x < width; x++)
        {
            var half = Math.Min(mid, Math.Min(x, width - 1 - x));
            for (var y = mid - half; y <= mid + half; y++)
            {
                body[y, x] = true;
            }
        }

        return body;
    }

    // The shape one pixel smaller on every side.
    private static bool[,] Erode(bool[,] shape)
    {
        var rows = shape.GetLength(0);
        var columns = shape.GetLength(1);
        var eroded = new bool[rows, columns];
        for (var y = 1; y < rows - 1; y++)
        {
            for (var x = 1; x < columns - 1; x++)
            {
                eroded[y, x] = shape[y, x] && shape[y - 1, x] && shape[y + 1, x] && shape[y, x - 1] && shape[y, x + 1];
            }
        }

        return eroded;
    }

    // The first row and the first and last column that hold anything.
    private static (int FirstRow, int FirstColumn, int LastColumn) Extent(bool[,] shape)
    {
        int firstRow = int.MaxValue, firstColumn = int.MaxValue, lastColumn = -1;
        for (var y = 0; y < shape.GetLength(0); y++)
        {
            for (var x = 0; x < shape.GetLength(1); x++)
            {
                if (shape[y, x])
                {
                    firstRow = Math.Min(firstRow, y);
                    firstColumn = Math.Min(firstColumn, x);
                    lastColumn = Math.Max(lastColumn, x);
                }
            }
        }

        return lastColumn < 0 ? (0, 0, 0) : (firstRow, firstColumn, lastColumn);
    }

    private static Color Mix(Color from, Color to, float amount) => new(
        (byte)(from.R + ((to.R - from.R) * amount)),
        (byte)(from.G + ((to.G - from.G) * amount)),
        (byte)(from.B + ((to.B - from.B) * amount)),
        (byte)255);

    private static void Plot(int x, int y, Color colour) => Raylib.DrawRectangle(x, y, 1, 1, colour);
}
