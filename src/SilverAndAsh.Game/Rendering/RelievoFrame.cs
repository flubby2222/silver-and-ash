using Raylib_cs;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The relief frames of the level up window (issue #1326), a port of <c>rahmen</c> and <c>fassung</c> of the design piece
/// <c>levelaufstieg.py</c> (#1262): a shadow line outside, then light on top and left, dark below and right, the innermost
/// ring darker, the ground inside; optionally a rivet in each corner and a fine bevel line inside. Each size is built
/// once into a small picture and drawn from it (point filter, so it stays crisp when the canvas is enlarged).
/// </summary>
internal static class RelievoFrame
{
    private static readonly Color Shadow = new(10, 8, 12, 255);
    private static readonly Color InnerLight = new(110, 114, 120, 255);
    private static readonly Color InnerDark = new(63, 64, 69, 255);

    private static readonly Dictionary<string, Texture2D> Cache = [];

    /// <summary>
    /// Draws the frame at (<paramref name="x"/>, <paramref name="y"/>), <paramref name="width"/> x <paramref name="height"/>:
    /// <paramref name="ramp"/> are five tones from dark to light, <paramref name="thickness"/> rings (plus the shadow
    /// line), <paramref name="bevel"/> the cut of the corners; <paramref name="tint"/> (white: none) fades it (issue #1311).
    /// </summary>
    public static void Draw(int x, int y, int width, int height, Color[] ramp, int thickness, Color ground, int bevel, bool rivets, Color? tint = null)
    {
        var key = $"{width}x{height}/{thickness}/{bevel}/{rivets}/{Id(ramp[2])}/{Id(ground)}";
        if (!Cache.TryGetValue(key, out var texture))
        {
            texture = Build(width, height, ramp, thickness, ground, bevel, rivets);
            Cache[key] = texture;
        }

        Raylib.DrawTexture(texture, x, y, tint ?? Color.White);
    }

    private static string Id(Color colour) => $"{colour.R}.{colour.G}.{colour.B}";

    /// <summary>Frees the pictures before the window closes.</summary>
    public static void Unload()
    {
        foreach (var texture in Cache.Values)
        {
            Raylib.UnloadTexture(texture);
        }

        Cache.Clear();
    }

    private static Texture2D Build(int width, int height, Color[] ramp, int thickness, Color ground, int bevel, bool rivets)
    {
        var pixels = new Color[height, width];
        var region = Mask(width, height, bevel);
        var middle = (width - 1) / 2.0;
        for (var ring = 0; ring <= thickness; ring++)
        {
            var next = Erode(region);
            for (var py = 0; py < height; py++)
            {
                for (var px = 0; px < width; px++)
                {
                    if (region[py, px] && !next[py, px])
                    {
                        pixels[py, px] = ring == 0 ? Shadow : RingColour(next, px, py, ring, thickness, ramp, middle);
                    }
                }
            }

            region = next;
        }

        for (var py = 0; py < height; py++)
        {
            for (var px = 0; px < width; px++)
            {
                if (region[py, px])
                {
                    pixels[py, px] = ground;
                }
            }
        }

        if (rivets)
        {
            foreach (var (rx, ry) in new[] { (3, 3), (width - 4, 3), (3, height - 4), (width - 4, height - 4) })
            {
                pixels[ry, rx] = ramp[4];
            }
        }

        if (rivets && thickness >= 4)
        {
            BevelLines(pixels, width, height);
        }

        return ToTexture(pixels, width, height);
    }

    // Lit from the top left: the top edge is light on its left half, dark on its right half (as in the design piece).
    private static Color RingColour(bool[,] next, int px, int py, int ring, int thickness, Color[] ramp, double middle)
    {
        var rows = next.GetLength(0);
        var columns = next.GetLength(1);
        var top = py == 0 || !next[py - 1, px];
        var bottom = py + 1 >= rows || !next[py + 1, px];
        var left = px == 0 || !next[py, px - 1];
        var right = px + 1 >= columns || !next[py, px + 1];
        var light = left || (top && px < middle);
        var dark = right || bottom || (top && px >= middle);
        var (lightTone, darkTone) = ring switch { 1 => (4, 2), 2 => (3, 1), 3 => (2, 1), _ => (3, 1) };
        var colour = light && !dark ? ramp[lightTone] : dark && !light ? ramp[darkTone] : ramp[2];
        return ring == thickness ? (light && !dark ? ramp[2] : ramp[1]) : colour;
    }

    private static void BevelLines(Color[,] pixels, int width, int height)
    {
        int left = 5, top = 5, innerWidth = width - 10, innerHeight = height - 10;
        for (var i = 0; i < innerWidth; i++)
        {
            pixels[top, left + i] = InnerLight;
            pixels[top + innerHeight - 1, left + i] = InnerDark;
        }

        for (var j = 0; j < innerHeight; j++)
        {
            pixels[top + j, left] = InnerLight;
            pixels[top + j, left + innerWidth - 1] = InnerDark;
        }
    }

    // A rectangle with its corners cut away: the pixels whose distances from the corner add up to less than the bevel.
    private static bool[,] Mask(int width, int height, int bevel)
    {
        var mask = new bool[height, width];
        for (var py = 0; py < height; py++)
        {
            for (var px = 0; px < width; px++)
            {
                var dx = Math.Min(px, width - 1 - px);
                var dy = Math.Min(py, height - 1 - py);
                mask[py, px] = dx + dy >= bevel;
            }
        }

        return mask;
    }

    private static bool[,] Erode(bool[,] mask)
    {
        var rows = mask.GetLength(0);
        var columns = mask.GetLength(1);
        var result = new bool[rows, columns];
        for (var py = 1; py < rows - 1; py++)
        {
            for (var px = 1; px < columns - 1; px++)
            {
                result[py, px] = mask[py, px] && mask[py - 1, px] && mask[py + 1, px] && mask[py, px - 1] && mask[py, px + 1];
            }
        }

        return result;
    }

    private static Texture2D ToTexture(Color[,] pixels, int width, int height)
    {
        var image = Raylib.GenImageColor(width, height, Color.Blank);
        for (var py = 0; py < height; py++)
        {
            for (var px = 0; px < width; px++)
            {
                Raylib.ImageDrawPixel(ref image, px, py, pixels[py, px]);
            }
        }

        var texture = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        Raylib.SetTextureFilter(texture, TextureFilter.Point);
        return texture;
    }
}
