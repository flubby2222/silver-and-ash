using System.Globalization;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

// Retired with the shrine (issue #1632): the boxes of the old equipment page and its list of items that turned with the
// wheel. Nothing in the game draws them any more; they stay only for the tests that have no counterpart on the new page,
// until a person decides to remove those.

/// <summary>The texts in one box of the equipment page: key, name (null for an empty place, which shows "-") and kind.</summary>
public readonly record struct EquipmentBoxTexts(MenuText Key, MenuText Name, MenuText? Kind);

/// <summary>
/// A box of the equipment page with a weapon in it (issue #838): key, name (with <paramref name="NameRest"/> as a
/// second line if it is too long for one), kind and the tile its picture is drawn in.
/// </summary>
public readonly record struct WeaponBoxTexts(MenuText Key, MenuText Name, MenuText? NameRest, MenuText Kind, MenuRect Tile)
{
    /// <summary>All texts of the box.</summary>
    public IEnumerable<MenuText> Texts => NameRest is { } rest ? [Key, Name, rest, Kind] : [Key, Name, Kind];
}

/// <summary>
/// A line of the item list in view (issue #976): the name (the game draws it in the colour of <paramref name="Tier"/>)
/// and the effect beside it.
/// </summary>
public readonly record struct ItemLine(MenuText Name, MenuText Effect, ItemTier Tier);

/// <summary>
/// The equipment page: its frame (panel, tabs, headings, help), the boxes of the hands (melee, then the three ranged
/// places) and of the bag, the line between boxes and items, and where the note on the last ranged weapon goes. Under
/// the line the item list (issue #976): the lines in view (<paramref name="Items"/>), which of all lines the first of
/// them is, and how many the page has room for.
/// </summary>
public sealed record ItemListPage(
    MenuPicture Frame,
    IReadOnlyList<MenuRect> Hands,
    IReadOnlyList<MenuRect> Bag,
    MenuRect Divider,
    IReadOnlyList<ItemLine> Items,
    int FirstItem,
    int ItemCapacity);

public sealed partial class MenuLayout
{
    public const int BoxWidth = 128;
    public const int BoxHeight = 50;

    private const string RetiredHelp = "Left click: equip   [G]/[Esc] close";
    private const int EquipmentPadding = 12;
    private const int BoxGap = 6;
    private const int BoxColumns = 4;
    private const int ItemLinePitch = 12;
    private const int ItemEffectGap = 10;

    /// <summary>
    /// The equipment page with <paramref name="bagUsed"/> places of the bag taken (issue #390): the panel left of the
    /// frame of values (<see cref="PagePanel"/>), the tabs over its right end; the hands on top, the bag below, the items
    /// under a line, the help at the bottom. The note on the last ranged weapon shares its line with the heading of the
    /// items.
    /// </summary>
    /// <param name="canvas">The canvas to lay out on.</param>
    /// <param name="bagUsed">Places of the bag taken.</param>
    /// <param name="items">The lines of the items carried (<see cref="InventoryItems.Rows"/>), none while null.</param>
    /// <param name="firstItem">
    /// The line asked to be the first in view; more lines than the page holds turn with the mouse wheel
    /// (<see cref="InventoryItems.First"/>).
    /// </param>
    public ItemListPage Equipment(MenuCanvas canvas, int bagUsed, IReadOnlyList<InventoryItemRow> items, int firstItem = 0)
    {
        var rows = items;
        var picture = new Builder(this);
        var panel = PagePanel(canvas);
        picture.Panels.Add(new MenuPanel(panel, Gable: false));
        Tabs(picture, PlayerMenuPage.Equipment, TabsLeft(panel), panel.Y - TabsAbovePanel);

        const int gridWidth = (BoxColumns * BoxWidth) + ((BoxColumns - 1) * BoxGap);
        var left = panel.X + MathF.Floor((panel.Width - gridWidth) / 2f);
        var handsTop = panel.Y + 38;
        var bagTop = panel.Y + 126;
        var hands = Enumerable.Range(0, 1 + Player.RangedSlotCount)
            .Select(i => new MenuRect(left + (i * (BoxWidth + BoxGap)), handsTop, BoxWidth, BoxHeight)).ToArray();
        var bag = Enumerable.Range(0, Player.InventorySlotCount)
            .Select(i => new MenuRect(left + (i % BoxColumns * (BoxWidth + BoxGap)), bagTop + (i / BoxColumns * (BoxHeight + BoxGap)), BoxWidth, BoxHeight))
            .ToArray();

        picture.Text("IN HAND", (int)left, (int)handsTop - 20, 2, MenuTextColor.Quiet);
        picture.Text(string.Create(CultureInfo.InvariantCulture, $"BAG  {bagUsed} / {Player.InventorySlotCount}"),
            (int)left, (int)bagTop - 20, 2, MenuTextColor.Quiet);

        var lastBox = bag[^1].Bottom;
        var divider = new MenuRect(left, lastBox + 4, gridWidth, 1);
        var itemsTop = (int)lastBox + 9;
        picture.Text("ITEMS", (int)left, itemsTop, 2, MenuTextColor.Quiet);

        var helpScale = _width(RetiredHelp, 2) <= panel.Width - (2 * EquipmentPadding) ? 2 : 1;
        var helpTop = panel.Bottom - 22 - (_capHeight * helpScale / 2);
        picture.Centred(RetiredHelp, panel.CentreX, helpTop, helpScale, MenuTextColor.Quiet);

        var listTop = itemsTop + (2 * _capHeight) + 6;
        var capacity = Math.Max(1, (((int)helpTop - 4 - listTop - (_capHeight + 1)) / ItemLinePitch) + 1);
        var first = InventoryItems.First(firstItem, rows.Count, capacity);
        var lines = ItemLines(rows, (int)left, listTop, first, capacity);
        if (rows.Count == 0)
        {
            picture.Text("No items yet", (int)left, listTop, 2, MenuTextColor.Second);
        }
        else if (rows.Count > capacity)
        {
            // Not all in view: which ones are, and how to reach the others - at the right end of the heading's line.
            var hint = string.Create(CultureInfo.InvariantCulture, $"Wheel: {first + 1}-{first + lines.Count} of {rows.Count}");
            picture.Text(hint, (int)left + gridWidth - _width(hint, 1) - 1, itemsTop + _capHeight, 1, MenuTextColor.Quiet);
        }

        return new ItemListPage(picture.Build(), hands, bag, divider, lines, first, capacity);
    }

    // The lines in view from line first on. The effects start in one column, right of the widest name of all lines, so
    // nothing jumps while the list turns.
    private IReadOnlyList<ItemLine> ItemLines(IReadOnlyList<InventoryItemRow> rows, int left, int top, int first, int capacity)
    {
        var effectLeft = left + rows.Select(row => _width(row.Label, 1)).DefaultIfEmpty(0).Max() + ItemEffectGap;
        return rows.Skip(first).Take(capacity)
            .Select((row, i) => new ItemLine(
                new MenuText(row.Label, left, top + (i * ItemLinePitch), 1, MenuTextColor.Main),
                new MenuText(row.Effect, effectLeft, top + (i * ItemLinePitch), 1, MenuTextColor.Second),
                row.Tier))
            .ToList();
    }

    /// <summary>
    /// The texts in a box of the equipment page: the key small at the top, the name below (smaller if it would not fit,
    /// "-" for an empty place), the kind small at the bottom.
    /// </summary>
    public EquipmentBoxTexts Box(MenuRect box, string key, string? name, string? kind)
    {
        ArgumentNullException.ThrowIfNull(key);
        var x = (int)box.X + 6;
        var keyText = new MenuText(key, x, (int)box.Y + 6, 1, MenuTextColor.Quiet);
        if (name is null)
        {
            return new EquipmentBoxTexts(keyText, new MenuText("-", x, (int)box.Y + 18, 2, MenuTextColor.Quiet), null);
        }

        var nameScale = _width(name, 2) <= box.Width - 12 ? 2 : 1;
        var nameTop = (int)box.Y + 18 + (nameScale == 2 ? 0 : _capHeight / 2);
        MenuText? kindText = kind is null ? null : new MenuText(kind, x, (int)box.Y + 37, 1, MenuTextColor.Quiet);
        return new EquipmentBoxTexts(keyText, new MenuText(name, x, nameTop, nameScale, MenuTextColor.Main), kindText);
    }

    /// <summary>
    /// A box of the equipment page that holds a weapon (issue #838): the texts as in <see cref="Box"/> and, at the
    /// bottom right, the tile for the weapon's picture (<see cref="WeaponPicture.Width"/> x
    /// <see cref="WeaponPicture.Height"/>). No text reaches the tile: all of them end <see cref="TileGap"/> pixels
    /// left of it. A name too wide for that at double size is written smaller, and one still too wide goes onto two
    /// lines, broken before its status effect ("Silver Blade" / "- Marked"). A kind line too wide for that keeps only
    /// what follows its dash: "Ranged - Legendary" becomes "Legendary" (issue #1305; the box's frame and the line
    /// show the tier in its colour).
    /// </summary>
    public WeaponBoxTexts WeaponBox(MenuRect box, string key, string name, string kind)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(kind);
        var x = (int)box.X + 6;
        var tile = new MenuRect(
            box.Right - TileMargin - WeaponPicture.Width, box.Bottom - TileMargin - WeaponPicture.Height,
            WeaponPicture.Width, WeaponPicture.Height);

        // The widest a text may be, its shadow included.
        var room = (int)tile.X - TileGap - x - 1;
        var keyText = new MenuText(key, x, (int)box.Y + 6, 1, MenuTextColor.Quiet);
        var kindText = new MenuText(FitKind(kind, room), x, (int)box.Y + 37, 1, MenuTextColor.Quiet);
        if (_width(name, 2) <= room)
        {
            return new WeaponBoxTexts(keyText, new MenuText(name, x, (int)box.Y + 18, 2, MenuTextColor.Main), null, kindText, tile);
        }

        if (_width(name, 1) <= room || SplitName(name) is not { } lines)
        {
            return new WeaponBoxTexts(
                keyText, new MenuText(name, x, (int)box.Y + 18 + (_capHeight / 2), 1, MenuTextColor.Main), null, kindText, tile);
        }

        var firstTop = (int)box.Y + 16;
        return new WeaponBoxTexts(
            keyText,
            new MenuText(lines.Head, x, firstTop, 1, MenuTextColor.Main),
            new MenuText(lines.Tail, x, firstTop + _capHeight + 3, 1, MenuTextColor.Main),
            kindText,
            tile);
    }

    /// <summary>The air between the tile of a weapon's picture and the rim of its box, in pixels.</summary>
    public const int TileMargin = 3;

    /// <summary>The air every text of a weapon's box keeps to the tile of its picture, in pixels.</summary>
    public const int TileGap = 2;

    // The kind line of a weapon's box as wide as the room allows: whole, else only what follows its dash.
    private string FitKind(string kind, int room)
    {
        var dash = kind.IndexOf(" - ", StringComparison.Ordinal);
        return _width(kind, 1) <= room || dash < 0 ? kind : kind[(dash + 3)..];
    }
}
