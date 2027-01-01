namespace SilverAndAsh.Core.Presentation;

/// <summary>A corner of the picture (issue #1278).</summary>
public enum HudCorner
{
    /// <summary>No corner is left free: the HUD as it always was.</summary>
    None,

    /// <summary>Top left.</summary>
    TopLeft,

    /// <summary>Top right.</summary>
    TopRight,

    /// <summary>Bottom left.</summary>
    BottomLeft,

    /// <summary>Bottom right.</summary>
    BottomRight,
}

/// <summary>
/// The corner the HUD leaves free for a camera (issue #1278). Step 1 is a probe in pictures: for the corners with two
/// sensible arrangements, <paramref name="Second"/> picks the other one; step 2 keeps the one a player chose. The default
/// value leaves nothing free.
/// </summary>
/// <param name="Corner">The corner left free.</param>
/// <param name="Second">The other arrangement of the probe (only top left, bottom left and bottom right have one).</param>
public readonly record struct FreeCorner(HudCorner Corner, bool Second = false)
{
    /// <summary>The free area is a quarter of the width of a 16:9 picture, and 16:9 itself.</summary>
    private const int WidthShare = 4;

    private const int DesignWidth = 854;

    /// <summary>
    /// The area of <paramref name="canvas"/> that stays free, flush into its corner - none while no corner is chosen. A
    /// canvas narrower than 16:9 gets a quarter of its own width, a wider one keeps the size of 16:9: a camera picture
    /// goes by the height of the screen.
    /// </summary>
    public HudRect? Area(HudCanvas canvas)
    {
        var width = Math.Min(canvas.Width, DesignWidth) / WidthShare;
        var height = ((width * 9) + 15) / 16;
        return Corner switch
        {
            HudCorner.TopLeft => new HudRect(0, 0, width, height),
            HudCorner.TopRight => new HudRect(canvas.Width - width, 0, width, height),
            HudCorner.BottomLeft => new HudRect(0, canvas.Height - height, width, height),
            HudCorner.BottomRight => new HudRect(canvas.Width - width, canvas.Height - height, width, height),
            _ => null,
        };
    }

    /// <summary>
    /// The left of a number drawn at window column <paramref name="x"/> near the bottom, moved right of the free area if
    /// that lies bottom left (the number of a heal).
    /// </summary>
    public int ClearOfFreeArea(int x, HudCanvas canvas, ScreenRect screen)
    {
        if (Corner != HudCorner.BottomLeft || Area(canvas) is not { } area)
        {
            return x;
        }

        var right = screen.X + ((area.Right + HudLayout.Spacing) * screen.Width / canvas.Width);
        return Math.Max(x, (int)MathF.Ceiling(right));
    }

    /// <summary>
    /// What the card of a piece of equipment and the stat panel have to go around while a corner is free: the free area
    /// and every display of <paramref name="picture"/>. Empty while no corner is free - then both stand where they always did.
    /// </summary>
    public IReadOnlyList<HudRect> Taken(HudPicture picture, HudCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(picture);
        return Area(canvas) is { } area ? [area, .. picture.Areas.Values] : [];
    }

    /// <summary>
    /// The card on the left, its top at <paramref name="top"/> unless something of <paramref name="taken"/> is there: then
    /// first down past what stands in the upper half, then towards the middle past what is left.
    /// </summary>
    public static GearCardPlace PlaceCard(
        GearCard card, PixelFont font, HudCanvas canvas, int top, IReadOnlyList<HudRect> taken)
    {
        var home = GearLayout.Card(card, font, top);
        var moved = MoveAside(
            home.Bounds, taken, canvas, (box, obstacle) => box with { X = obstacle.Right + HudLayout.Spacing });
        return moved == home.Bounds ? home : GearLayout.Card(card, font, moved.Y, moved.X);
    }

    /// <summary>The stat panel on the right, moved as <see cref="PlaceCard"/> moves the card.</summary>
    public static GearPanelPlace PlacePanel(
        GearFocus focus, PixelFont font, HudCanvas canvas, int top, IReadOnlyList<HudRect> taken)
    {
        var home = GearLayout.Panel(focus, font, canvas, top);
        var moved = MoveAside(
            home.Bounds, taken, canvas, (box, obstacle) => box with { X = obstacle.X - HudLayout.Spacing - box.Width });

        // The panel hangs on the right edge of the canvas it is given.
        return moved == home.Bounds
            ? home
            : GearLayout.Panel(focus, font, canvas with { Width = moved.Right + HudLayout.Spacing }, moved.Y);
    }

    private static HudRect MoveAside(
        HudRect box, IReadOnlyList<HudRect> taken, HudCanvas canvas, Func<HudRect, HudRect, HudRect> beside)
    {
        ArgumentNullException.ThrowIfNull(taken);
        foreach (var obstacle in taken.Where(obstacle => obstacle.Y < canvas.Height / 2).OrderBy(obstacle => obstacle.Y))
        {
            var lower = box with { Y = obstacle.Bottom + HudLayout.Spacing };
            if (box.Overlaps(obstacle) && lower.Bottom <= canvas.Height - HudLayout.Spacing)
            {
                box = lower;
            }
        }

        // Each obstacle moves the box past it at most once, so this ends.
        for (var step = 0; step < taken.Count; step++)
        {
            var hit = taken.Where(box.Overlaps).ToList();
            if (hit.Count == 0)
            {
                break;
            }

            box = beside(box, hit[0]);
        }

        return box;
    }
}
