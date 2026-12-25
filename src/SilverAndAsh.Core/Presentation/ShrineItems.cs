using System.Numerics;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The bar beside the item niches: its whole height and the part of it that stands for the rows in view.</summary>
public readonly record struct ItemScrollBar(MenuRect Track, MenuRect Thumb);

/// <summary>
/// The items on the equipment page, built like the bag (issue #1632): four niches in a row, two rows in view, turned row
/// by row where a player carries more kinds. How far it is turned is kept by the view; this only answers for a given row,
/// and stays right when the number of items has changed meanwhile.
/// </summary>
public sealed partial class MenuLayout
{
    /// <summary>Item niches in a row.</summary>
    public const int ItemColumns = 4;

    /// <summary>Rows of item niches in view.</summary>
    public const int ItemRowsShown = 2;

    private const int ScrollBarGap = 3;
    private const int ScrollBarWidth = 4;

    /// <summary>The first row in view with <paramref name="count"/> items, when <paramref name="row"/> is asked for.</summary>
    public static int ItemTopRow(int row, int count) => InventoryItems.First(row, ItemRows(count), ItemRowsShown);

    /// <summary>The first row in view after the wheel turned <paramref name="steps"/> rows (positive: further down).</summary>
    public static int ScrollItems(int row, int steps, int count) =>
        InventoryItems.Scroll(row, steps, ItemRows(count), ItemRowsShown);

    /// <summary>
    /// The first row in view after a frame's mouse <paramref name="wheel"/> (negative: towards you, further down) with the
    /// pointer at <paramref name="pointer"/>: it turns only over the items (<see cref="ItemArea"/>).
    /// </summary>
    public static int TurnItems(EquipmentPage page, Vector2 pointer, float wheel, int row, int count) =>
        ScrollItems(row, ItemArea(page).Contains(pointer) ? -Math.Sign(wheel) : 0, count);

    /// <summary>The item (its number in the list) in niche <paramref name="niche"/> with <paramref name="row"/> on top, or null.</summary>
    public static int? ItemIn(int niche, int count, int row)
    {
        var index = (ItemTopRow(row, count) * ItemColumns) + niche;
        return index < count ? index : null;
    }

    /// <summary>The item under <paramref name="point"/>, its number among all <paramref name="count"/>, or null.</summary>
    public static int? ItemAt(EquipmentPage page, Vector2 point, int count, int row = 0)
    {
        ArgumentNullException.ThrowIfNull(page);
        for (var i = 0; i < page.Items.Count; i++)
        {
            if (page.Items[i].Contains(point))
            {
                return ItemIn(i, count, row);
            }
        }

        return null;
    }

    /// <summary>Where the wheel turns the items: all their niches and the room of the bar beside them.</summary>
    public static MenuRect ItemArea(EquipmentPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var (first, last) = (page.Items[0], page.Items[^1]);
        return MenuRect.FromEdges(first.X, first.Y, last.Right + ScrollBarGap + ScrollBarWidth, last.Bottom);
    }

    /// <summary>The bar with <paramref name="row"/> on top, or null while all <paramref name="count"/> items are in view.</summary>
    public static ItemScrollBar? ScrollBar(EquipmentPage page, int count, int row)
    {
        ArgumentNullException.ThrowIfNull(page);
        var rows = ItemRows(count);
        if (rows <= ItemRowsShown)
        {
            return null;
        }

        var area = ItemArea(page);
        var track = new MenuRect(area.Right - ScrollBarWidth, area.Y, ScrollBarWidth, area.Height);
        var height = MathF.Floor(track.Height * ItemRowsShown / rows);
        var top = track.Y + MathF.Floor((track.Height - height) * ItemTopRow(row, count) / (rows - ItemRowsShown));
        return new ItemScrollBar(track, new MenuRect(track.X, top, ScrollBarWidth, height));
    }

    private static int ItemRows(int count) => (count + ItemColumns - 1) / ItemColumns;
}
