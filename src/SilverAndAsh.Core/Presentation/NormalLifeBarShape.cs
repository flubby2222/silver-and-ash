namespace SilverAndAsh.Core.Presentation;

/// <summary>One pixel of a bar, from its left column and the top row of its frame.</summary>
public readonly record struct BarPixel(int X, int Y, HudColor Colour);

/// <summary>
/// The bar over an ordinary enemy's head in the plain form of design A (issues #1577, #1630): the shape of the glass lance
/// without its ornament - pointed at both ends, a steel rim light on top and dark below, red glass of three rows filled from the
/// left, and a dark row under it. Width and height come from <see cref="EnemyLifeBarLayout"/>; the elites keep their own frames.
/// </summary>
public static class NormalLifeBarShape
{
    // Colours of the palette (assets/palette/hauptpalette.json), as in the approved design.
    private static readonly HudColor SteelLight = new(163, 175, 187);
    private static readonly HudColor SteelMiddle = new(126, 144, 165);
    private static readonly HudColor SteelDark = new(73, 83, 112);
    /// <summary>The fresh blood of a life bar, written here alone: the bars of the elites take it from here too.</summary>
    public static readonly HudColor BloodLight = new(225, 58, 48);
    private static readonly HudColor Blood = new(200, 30, 40);
    private static readonly HudColor BloodDark = new(150, 20, 30);
    private static readonly HudColor EmptyFirst = new(16, 11, 20);
    private static readonly HudColor Empty = new(38, 34, 40);
    private static readonly HudColor Shadow = new(10, 8, 12);

    /// <summary>The pixels of a bar <paramref name="width"/> pixels wide of an enemy with <paramref name="share"/> of its life left.</summary>
    public static IEnumerable<BarPixel> Pixels(int width, float share)
    {
        var rows = EnemyLifeBarLayout.HeightPx(Gameplay.EnemyClass.Normal);
        var middle = rows / 2;

        // The fill starts in column 1: the two outermost pixels are the steel points.
        var filled = (int)MathF.Round((width - 2) * share);
        for (var x = 0; x < width; x++)
        {
            var half = Math.Min(middle, Math.Min(x, width - 1 - x));
            for (var y = middle - half; y <= middle + half; y++)
            {
                var onRim = y == middle - half || y == middle + half;
                yield return new BarPixel(x, y, onRim ? Rim(x, y - middle, width) : Glass(y - middle, x - 1 < filled));
            }
        }

        for (var x = middle; x < width - middle; x++)
        {
            yield return new BarPixel(x, rows, Shadow);
        }
    }

    // The rim: light on the upper half up to a little right of the middle, darker to the right, darkest below.
    private static HudColor Rim(int x, int fromMiddle, int width) =>
        fromMiddle > 0 ? SteelDark : x < (width / 2) + 8 ? SteelLight : SteelMiddle;

    private static HudColor Glass(int fromMiddle, bool filled)
    {
        if (!filled)
        {
            return fromMiddle < 0 ? EmptyFirst : Empty;
        }

        return fromMiddle < 0 ? BloodLight : fromMiddle == 0 ? Blood : BloodDark;
    }
}
