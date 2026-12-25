using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The equipment page as a shrine (issue #1632, design A of #1577): the board with its tabs, headings and help, the
/// niches of the hands (melee, then the three ranged places) and of the bag at the left, the arched window in the middle,
/// and at the right the niches in view for the items, built like the bag, with the values below.
/// </summary>
public sealed record EquipmentPage(
    MenuPicture Frame,
    IReadOnlyList<MenuRect> Hands,
    IReadOnlyList<MenuRect> Bag,
    IReadOnlyList<MenuRect> Items,
    MenuRect Window);

/// <summary>A line of values in the window: the name left, the value, the difference (null without one).</summary>
public readonly record struct WindowRow(MenuText Label, MenuText Value, MenuText? Delta, bool? Better);

/// <summary>The texts of the window: the name (drawn in the colour of its tier), the other lines and the value rows.</summary>
public sealed record WindowTexts(MenuText Name, MenuText? NameRest, IReadOnlyList<MenuText> Lines, IReadOnlyList<WindowRow> Rows)
{
    /// <summary>All texts.</summary>
    public IEnumerable<MenuText> All => Rows
        .SelectMany(row => row.Delta is { } delta ? [row.Label, row.Value, delta] : new[] { row.Label, row.Value })
        .Concat(Lines).Concat(NameRest is { } rest ? [rest] : Array.Empty<MenuText>()).Prepend(Name);
}

public sealed partial class MenuLayout
{
    /// <summary>The help at the bottom left of the equipment page.</summary>
    public static readonly IReadOnlyList<string> EquipmentHelp = ["Left click: equip", "[G]/[Esc] close", "[Tab] map"];

    /// <summary>The height of the board of the equipment page, ending above the HUD's weapon row.</summary>
    public const int ShrineHeight = 380;

    // How far the frame of the board and its rivets reach into its rectangle.
    private const int BoardFrameReach = 7;

    private const int ShrineMargin = 28;
    private const int ShrineTop = 66;
    private const int ShrinePadding = 12;
    private const int NicheWidth = 60;        // of the bag and of the items alike
    private const int NicheHeight = 70;
    private const int NicheStepX = NicheWidth + 4;
    private const int NicheStepY = NicheHeight + 4;
    private const int ItemSpan = (ItemColumns * NicheStepX) - 4;
    private const int WindowWidth = 190;
    private const int WindowHeight = 178;

    /// <summary>The board of the equipment page on <paramref name="canvas"/>.</summary>
    public static MenuRect ShrineBoard(MenuCanvas canvas) =>
        new(ShrineMargin, ShrineTop + canvas.OffsetY, canvas.Width - (2 * ShrineMargin), ShrineHeight);

    /// <summary>The equipment page with <paramref name="bagUsed"/> places of the bag taken.</summary>
    public EquipmentPage Equipment(MenuCanvas canvas, int bagUsed)
    {
        var picture = new Builder(this);
        var board = ShrineBoard(canvas);
        picture.Panels.Add(new MenuPanel(board, Gable: false) { Board = true });
        var panel = PagePanel(canvas);
        Tabs(picture, PlayerMenuPage.Equipment, TabsLeft(panel), panel.Y - TabsAbovePanel);

        var left = board.X + ShrinePadding;
        var right = board.Right - ShrinePadding - ItemSpan;
        var top = board.Y;
        var hands = Enumerable.Range(0, 1 + Player.RangedSlotCount)
            .Select(i => new MenuRect(left + (i * 60), top + 36, 56, 66)).ToArray();
        var bag = Enumerable.Range(0, Player.InventorySlotCount)
            .Select(i => new MenuRect(left + (i % 3 * NicheStepX), top + 142 + (i / 3 * NicheStepY), NicheWidth, NicheHeight)).ToArray();
        var items = Enumerable.Range(0, ItemColumns * ItemRowsShown)
            .Select(i => new MenuRect(
                right + (i % ItemColumns * NicheStepX), top + 36 + (i / ItemColumns * NicheStepY), NicheWidth, NicheHeight))
            .ToArray();

        picture.Text("IN HAND", (int)left, (int)top + 14, 2, MenuTextColor.Quiet);
        picture.Text(string.Create(CultureInfo.InvariantCulture, $"BAG  {bagUsed} / {Player.InventorySlotCount}"),
            (int)left, (int)top + 120, 2, MenuTextColor.Quiet);
        for (var i = 0; i < EquipmentHelp.Count; i++)
        {
            picture.Text(EquipmentHelp[i], (int)left, (int)top + 320 + (i * 14), 1, MenuTextColor.Quiet);
        }

        // Over the middle of its niches: further in, the GIF notice of a small window would lie on it.
        picture.Text("ITEMS", (int)(items[0].X + items[3].Right - _width("ITEMS", 2)) / 2, (int)top + 14, 2, MenuTextColor.Quiet);

        // Under the tabs: on a narrow canvas they are pushed down, over the upper edge of the board (PagePanel).
        // In the middle of the board; on a narrow one it gives way to the four columns of the items.
        var windowLeft = MathF.Min(MathF.Floor(board.CentreX - (WindowWidth / 2f)), right - 4 - WindowWidth);
        var window = new MenuRect(windowLeft, MathF.Max(top + 18, panel.Y), WindowWidth, WindowHeight);
        return new EquipmentPage(picture.Build(), hands, bag, items, window);
    }

    /// <summary>The width of the picture of a weapon in a niche of a hand, in pixels; four to three.</summary>
    public const int HandPictureWidth = 48;

    /// <summary>The width of the picture of a weapon in a niche of the bag, in pixels; four to three.</summary>
    public const int BagPictureWidth = 52;

    /// <summary>Where the picture of the weapon stands in the niche of <paramref name="place"/>: in its middle, on whole pixels.</summary>
    public static MenuRect NichePicture(EquipmentPage page, InventoryClick place)
    {
        var niche = NicheOf(page, place);
        var width = place.Place == InventoryPlace.Bag ? BagPictureWidth : HandPictureWidth;
        var height = width * 3 / 4;
        return new MenuRect(MathF.Floor(niche.CentreX - (width / 2)), MathF.Floor(niche.CentreY - (height / 2)), width, height);
    }

    /// <summary>The key of a hand, written at the foot of its niche (none for the bag).</summary>
    public static MenuText? NicheKey(EquipmentPage page, InventoryClick place, bool inUse)
    {
        if (place.Place == InventoryPlace.Bag)
        {
            return null;
        }

        var niche = NicheOf(page, place);
        var key = place.Place == InventoryPlace.Melee ? "LMB" : (place.Index + 1).ToString(CultureInfo.InvariantCulture);
        return new MenuText(key, (int)niche.X + 5, (int)niche.Bottom - 13, 1, inUse ? MenuTextColor.Selected : MenuTextColor.Second);
    }

    /// <summary>The niche of <paramref name="place"/> on <paramref name="page"/>.</summary>
    public static MenuRect NicheOf(EquipmentPage page, InventoryClick place)
    {
        ArgumentNullException.ThrowIfNull(page);
        return place.Place switch
        {
            InventoryPlace.Melee => page.Hands[0],
            InventoryPlace.Ranged => page.Hands[place.Index + 1],
            _ => page.Bag[place.Index],
        };
    }

    /// <summary>The weapon places of the page, in the order of their pictures: the hands, then the bag.</summary>
    public static IEnumerable<InventoryClick> Places =>
        Enumerable.Repeat(new InventoryClick(InventoryPlace.Melee, 0), 1)
            .Concat(Enumerable.Range(0, Player.RangedSlotCount).Select(i => new InventoryClick(InventoryPlace.Ranged, i)))
            .Concat(Enumerable.Range(0, Player.InventorySlotCount).Select(i => new InventoryClick(InventoryPlace.Bag, i)));

    /// <summary>The weapon place under <paramref name="point"/>, or null.</summary>
    public static InventoryClick? PlaceAt(EquipmentPage page, Vector2 point) =>
        Places.Where(place => NicheOf(page, place).Contains(point)).Select(place => (InventoryClick?)place).FirstOrDefault();

    /// <summary>
    /// The texts under the picture in the window of <paramref name="page"/>: the name (large where it fits), the tier
    /// line, the value rows with their differences, and the note, broken into lines.
    /// </summary>
    public WindowTexts Window(EquipmentPage page, ShrineDetail detail)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(detail);
        var window = page.Window;
        var top = (int)window.Bottom + 8;
        // Large where it fits, else small on one line, else broken before its effect (or at its last space).
        var room = (int)window.Width - 8;
        var scale = _width(detail.Name, 2) < window.Width ? 2 : 1; // its shadow is one pixel more
        var broken = scale == 1 && _width(detail.Name, 1) > room ? SplitName(detail.Name) : null;
        var name = CentredText(broken?.Head ?? detail.Name, window.CentreX, top, scale, MenuTextColor.Main);
        MenuText? rest = null;
        if (broken is { } parts)
        {
            rest = CentredText(parts.Tail, window.CentreX, top + 11, 1, MenuTextColor.Main) with { Effect = detail.Effect?.Kind };
            top += 11;
        }
        else
        {
            name = name with { Effect = detail.Effect?.Kind };
        }

        var lines = new List<MenuText> { CentredText(detail.TierLine, window.CentreX, top + 22, 1, MenuTextColor.Second) };
        var y = top + 38;
        var rows = new List<WindowRow>();
        foreach (var row in detail.Rows)
        {
            var value = new MenuText(row.Value, (int)window.X + 126 - _width(row.Value, 1), y, 1, MenuTextColor.Main);
            MenuText? delta = row.Delta.Length == 0
                ? null
                : new MenuText(row.Delta, (int)window.Right - 12 - _width(row.Delta, 1), y, 1, MenuTextColor.Main);
            rows.Add(new WindowRow(new MenuText(row.Label, (int)window.X + 14, y, 1, MenuTextColor.Second), value, delta, row.Better));
            y += 12;
        }

        y += rows.Count > 0 ? 4 : 0;
        foreach (var line in Wrap(detail.Note, (int)window.Width - 8))
        {
            lines.Add(CentredText(line, window.CentreX, y, 1, MenuTextColor.Selected));
            y += 11;
        }

        // The effect under it all: how often it lands, then what it does (issue #1580).
        if (detail.Effect is { } effect)
        {
            lines.Add(CentredText(effect.Chance, window.CentreX, y, 1, MenuTextColor.Second));
            foreach (var line in Wrap(effect.Summary, (int)window.Width - 8))
            {
                y += 11;
                lines.Add(CentredText(line, window.CentreX, y, 1, MenuTextColor.Quiet));
            }
        }

        return new WindowTexts(name, rest, lines, rows);
    }

    /// <summary>
    /// The values under the item niches: "HUNTER" with <paramref name="stats"/> and "BOONS" with
    /// <paramref name="boons"/>, the names left and the values ending at the right edge of the column.
    /// </summary>
    public IReadOnlyList<MenuText> Values(EquipmentPage page, IReadOnlyList<SheetLine> stats, IReadOnlyList<SheetLine> boons)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(boons);
        var left = (int)page.Items[0].X;
        var right = left + ItemSpan - 1;
        var y = (int)page.Items[^1].Bottom + 4;

        // With every effect and every boon the lines close up by a pixel, so the last one stays on the board.
        var board = page.Frame.Panels[0].Rect;
        var headings = 2 * ((2 * _capHeight) + 3);
        var needed = headings + 2 + ((stats.Count + Math.Max(1, boons.Count)) * SheetLinePitch);
        var pitch = y + needed <= board.Bottom ? SheetLinePitch : SheetLinePitch - 1;

        // Only the fullest column would still reach the frame and its rivets: there the gaps close, the lines stay.
        var end = y + headings + 2 + ((stats.Count + Math.Max(1, boons.Count) - 1) * pitch) + _capHeight + 1;
        var tight = end > board.Bottom - BoardFrameReach ? 1 : 0;
        y -= 2 * tight;
        var texts = new List<MenuText>();

        void Heading(string text)
        {
            texts.Add(new MenuText(text, left, y, 2, MenuTextColor.Quiet));
            y += (2 * _capHeight) + 3 - tight;
        }

        void Lines(IEnumerable<SheetLine> lines)
        {
            foreach (var line in lines)
            {
                texts.Add(new MenuText(line.Label, left, y, 1, MenuTextColor.Second));
                texts.Add(new MenuText(line.Value, right - _width(line.Value, 1), y, 1, MenuTextColor.Main) { Effect = line.Effect });
                y += pitch;
            }
        }

        Heading("HUNTER");
        Lines(stats);
        y += 2 - tight;
        Heading("BOONS");
        if (boons.Count == 0)
        {
            texts.Add(new MenuText("No boons yet", left, y, 1, MenuTextColor.Quiet));
        }

        Lines(boons);
        return texts;
    }

    private MenuText CentredText(string text, float centreX, int top, int scale, MenuTextColor color) =>
        new(text, (int)MathF.Round(centreX - (_width(text, scale) / 2f)), top, scale, color);

    // A name in two lines: broken before its status effect (" - "), else at its last space; null if it has neither.
    private static (string Head, string Tail)? SplitName(string name)
    {
        var dash = name.LastIndexOf(" - ", StringComparison.Ordinal);
        if (dash > 0)
        {
            return (name[..dash], name[(dash + 1)..]);
        }

        var space = name.LastIndexOf(' ');
        return space > 0 ? (name[..space], name[(space + 1)..]) : null;
    }

    // The words of a text in lines no wider than `room`; a single word too wide keeps its own line.
    private IEnumerable<string> Wrap(string text, int room)
    {
        var line = string.Empty;
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var longer = line.Length == 0 ? word : $"{line} {word}";
            if (line.Length > 0 && _width(longer, 1) > room)
            {
                yield return line;
                line = word;
            }
            else
            {
                line = longer;
            }
        }

        if (line.Length > 0)
        {
            yield return line;
        }
    }
}
