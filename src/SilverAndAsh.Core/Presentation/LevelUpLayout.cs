using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The colours of the texts of the level up window (palette rows of the design, issue #1262).</summary>
public enum LevelUpTone
{
    /// <summary>Names and values.</summary>
    Main,

    /// <summary>Row names that do not change.</summary>
    Second,

    /// <summary>Old values, keys and counts.</summary>
    Muted,

    /// <summary>Gold: the targeted card, new values.</summary>
    Gold,

    /// <summary>The brightest gold: the new level and the new skill point.</summary>
    Bright,

    /// <summary>The darker gold of arrows and counts on the targeted card.</summary>
    DeepGold,
}

/// <summary>A text of the window: left edge, top of the capitals, whole-number enlargement, colour.</summary>
public readonly record struct LevelUpText(string Text, int X, int Top, int Scale, LevelUpTone Tone);

/// <summary>The picture on a card.</summary>
public enum LevelUpIcon
{
    /// <summary>A heart (vitality).</summary>
    Heart,

    /// <summary>The blade of the HUD (strength).</summary>
    Blade,

    /// <summary>The eye of the HUD (wisdom).</summary>
    Eye,

    /// <summary>Five rising stamina bars.</summary>
    StaminaBars,

    /// <summary>A target ring round a drop of blood (precision, issue #1551).</summary>
    Target,

    /// <summary>The burst of a blow that lands (impact, issue #1595).</summary>
    Burst,
}

/// <summary>What a card shows, before any placing: the boon and its texts.</summary>
public sealed record LevelUpCardText(Boon Boon, string Key, string Name, string Effect, string Count, LevelUpIcon Icon);

/// <summary>
/// What the window shows for <see cref="Cards"/> (one per boon on offer): the values without any preview and with each
/// boon previewed. Built from the real rules (<see cref="LevelUpSheet"/>).
/// </summary>
public sealed record LevelUpContent(
    IReadOnlyList<LevelUpCardText> Cards,
    LevelUpValues Plain,
    IReadOnlyList<LevelUpValues> Previews)
{
    /// <summary>The content for <paramref name="player"/>'s waiting offer in <paramref name="world"/>.</summary>
    public static LevelUpContent Of(GameWorld world, Player player)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        var boons = world.Balance.Boons;
        var offer = player.CurrentOffer;
        var cards = offer
            .Select((boon, i) => new LevelUpCardText(
                boon,
                CharacterSheetText($"[{i + 1}]"),
                BoonTexts.Name(boon),
                BoonTexts.Effect(boon, boons).ToUpperInvariant(),
                CharacterSheetText($"{player.BoonCount(boon)} > {player.BoonCount(boon) + 1}"),
                IconOf(boon)))
            .ToList();
        var previews = offer.Select(boon => LevelUpSheet.For(world, player, boon)).ToList();
        return new LevelUpContent(cards, LevelUpSheet.For(world, player, null), previews);
    }

    private static string CharacterSheetText(FormattableString text) => text.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static LevelUpIcon IconOf(Boon boon) => boon switch
    {
        Boon.Health => LevelUpIcon.Heart,
        Boon.Damage => LevelUpIcon.Blade,
        Boon.Experience => LevelUpIcon.Eye,
        Boon.CritDamage => LevelUpIcon.Target,
        Boon.Stagger => LevelUpIcon.Burst,
        _ => LevelUpIcon.StaminaBars,
    };
}

/// <summary>A card placed: its frame, texts, picture and whether the mouse points at it.</summary>
public sealed record LevelUpCardPlace(
    MenuRect Rect,
    bool Targeted,
    LevelUpText Key,
    LevelUpText Name,
    LevelUpText Effect,
    LevelUpText Count,
    LevelUpIcon Icon,
    int IconX,
    int IconY);

/// <summary>A row of the value panel placed: its band, texts and the dotted leader between name and value.</summary>
public sealed record LevelUpRowPlace(
    LevelUpRow Row,
    MenuRect Band,
    LevelUpText Label,
    LevelUpText Before,
    LevelUpText? After,
    (int X, int Y)? Arrow,
    (int From, int To, int Y) Leader);

/// <summary>The whole window placed on the menu canvas.</summary>
public sealed record LevelUpPage(
    MenuRect Header,
    LevelUpText Title,
    LevelUpText FromLevel,
    LevelUpText ToLevel,
    (int X, int Y) LevelArrow,
    IReadOnlyList<LevelUpCardPlace> Cards,
    (int X, int Y)? Pointer,
    MenuRect Panel,
    LevelUpText PanelTitle,
    (int From, int To, int Y)[] TitleLines,
    (int X, int Y) TitleDiamond,
    IReadOnlyList<LevelUpRowPlace> Rows,
    (int From, int To, int Y) FooterLine,
    LevelUpText Footer,
    LevelUpText Hint)
{
    /// <summary>The index of the card under <paramref name="canvasPoint"/>, or null.</summary>
    public int? CardAt(System.Numerics.Vector2 canvasPoint)
    {
        for (var i = 0; i < Cards.Count; i++)
        {
            var rect = Cards[i].Rect;
            if (canvasPoint.X >= rect.X && canvasPoint.X < rect.Right && canvasPoint.Y >= rect.Y && canvasPoint.Y < rect.Bottom)
            {
                return i;
            }
        }

        return null;
    }
}

/// <summary>
/// Where the level up window (issue #1326, design A mirrored of #1262) draws what, in canvas pixels of 854 x 480 kept in
/// the middle of the canvas: the header band on top, the boon cards on the left, the panel of values on the right (its
/// width follows the widest value of any preview, so it never jumps while the mouse moves) and the hint below. Pure
/// arithmetic - the Game project draws the result and asks it which card lies under the mouse.
/// </summary>
public sealed class LevelUpLayout
{
    /// <summary>The enlargement of the title and the value rows.</summary>
    public const int RowScale = 2;

    /// <summary>The width of a card.</summary>
    public const int CardWidth = 196;

    /// <summary>The distance between the cards and the panel.</summary>
    public const int Gap = 8;

    /// <summary>The distance between two cards.</summary>
    public const int CardGap = 6;

    /// <summary>Width and height of the arrow between an old and a new value, in pixels at <see cref="RowScale"/>.</summary>
    public const int ArrowWidth = 7 * RowScale;

    /// <summary>Height of the arrow in pixels at <see cref="RowScale"/>.</summary>
    public const int ArrowHeight = 5 * RowScale;

    private const int Padding = 9;
    private const int HeaderHeight = 34;
    private const int HeaderRise = 42;
    private const int Space = 3 * RowScale;
    private const int NameValueGap = 22;
    private const int HeaderGap = 10;
    private const int PanelMargin = 18;

    private readonly Func<string, int, int> _measure;
    private readonly int _cap;

    /// <summary>A layout measuring texts with <paramref name="measure"/> (text, scale -> width) and capitals <paramref name="capHeight"/> high at scale 1.</summary>
    public LevelUpLayout(Func<string, int, int> measure, int capHeight)
    {
        ArgumentNullException.ThrowIfNull(measure);
        _measure = measure;
        _cap = capHeight;
    }

    /// <summary>Height of one value row.</summary>
    public int RowPitch => (_cap * RowScale) + 3;

    /// <summary>The page for <paramref name="content"/> with card <paramref name="target"/> pointed at (null: none).</summary>
    public LevelUpPage Build(MenuCanvas canvas, LevelUpContent content, int? target)
    {
        ArgumentNullException.ThrowIfNull(content);
        var shown = target is { } t && t >= 0 && t < content.Previews.Count ? content.Previews[t] : content.Plain;
        var rowCount = shown.Rows.Count;
        var panelWidth = PanelWidth(content);
        var panelHeight = Padding + (_cap * RowScale) + 2 + 6 + (rowCount * RowPitch) + 1 + 5 + _cap + 8;
        var total = CardWidth + Gap + panelWidth;
        var left = canvas.OffsetX + ((MenuCanvas.DesignWidth - total) / 2);
        var top = canvas.OffsetY + Math.Max(HeaderRise + 2, ((MenuCanvas.DesignHeight - 40 - panelHeight) / 2) + 12);
        var panel = new MenuRect(left + CardWidth + Gap, top, panelWidth, panelHeight);

        var header = new MenuRect(left, top - HeaderRise, total, HeaderHeight);
        var headerTop = (int)header.Y;
        var toText = shown.ToLevel.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var fromText = shown.FromLevel.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var toX = left + total - 14 - _measure(toText, RowScale);
        var arrowX = toX - HeaderGap - ArrowWidth;
        var fromX = arrowX - HeaderGap - _measure(fromText, RowScale);
        var levelTop = headerTop + 8;

        var cards = PlaceCards(left, top, panelHeight, content, target);
        var pointer = target is { } hit && hit >= 0 && hit < cards.Count
            ? (left + CardWidth + 3, (int)cards[hit].Rect.CentreY)
            : ((int, int)?)null;

        var (rows, footerLine, footer, titleLines, diamond, panelTitle) = PlacePanel(panel, shown);
        var hint = Hint(content.Cards.Count);
        var hintX = left + ((total - _measure(hint, 1)) / 2);
        return new LevelUpPage(
            header,
            new LevelUpText("LEVEL UP", left + 14, headerTop + 10, RowScale, LevelUpTone.Gold),
            new LevelUpText(fromText, fromX, levelTop, RowScale, LevelUpTone.Muted),
            new LevelUpText(toText, toX, levelTop, RowScale, LevelUpTone.Bright),
            (arrowX, levelTop + 3),
            cards,
            pointer,
            panel,
            panelTitle,
            titleLines,
            diamond,
            rows,
            footerLine,
            footer,
            new LevelUpText(hint, hintX, top + panelHeight + 8, 1, LevelUpTone.Muted));
    }

    /// <summary>The hint line for <paramref name="cards"/> cards: the keys, the click and the key to close.</summary>
    public static string Hint(int cards) =>
        string.Join(' ', Enumerable.Range(1, cards).Select(i => $"[{i}]")) + " or click to choose    [X] later";

    // The panel is as wide as its widest row of any preview: name, a gap, old value and - when it changes - arrow and new.
    private int PanelWidth(LevelUpContent content)
    {
        var need = 0;
        foreach (var values in content.Previews.Append(content.Plain))
        {
            foreach (var row in values.Rows)
            {
                var width = _measure(row.Label, RowScale) + NameValueGap + _measure(row.Before, RowScale);
                if (row.After is { } after)
                {
                    width += Space + ArrowWidth + Space + _measure(after, RowScale);
                }

                need = Math.Max(need, width);
            }
        }

        return need + PanelMargin;
    }

    // The long blade of the HUD sprite ends at the right edge of its picture: moved left so its tip keeps the distance of
    // the design (about 8 pixels) to the effect text.
    private static int IconShift(LevelUpIcon icon) => icon == LevelUpIcon.Blade ? 8 : 0;

    private List<LevelUpCardPlace> PlaceCards(int left, int top, int height, LevelUpContent content, int? target)
    {
        var count = content.Cards.Count;
        var cards = new List<LevelUpCardPlace>(count);
        if (count == 0)
        {
            return cards;
        }

        var cardHeight = (height - (CardGap * (count - 1))) / count;
        for (var i = 0; i < count; i++)
        {
            var card = content.Cards[i];
            var targeted = target == i;
            var y = top + (i * (cardHeight + CardGap));
            var textLeft = left + 58;
            var countTone = targeted ? LevelUpTone.DeepGold : LevelUpTone.Muted;
            cards.Add(new LevelUpCardPlace(
                new MenuRect(left, y, CardWidth, cardHeight),
                targeted,
                new LevelUpText(card.Key, left + 8, y + 8, 1, targeted ? LevelUpTone.Gold : LevelUpTone.Muted),
                new LevelUpText(card.Name, textLeft, y + 8, RowScale, LevelUpTone.Main),
                new LevelUpText(card.Effect, textLeft, y + 8 + 17, 1, targeted ? LevelUpTone.Gold : LevelUpTone.Second),
                new LevelUpText(card.Count, left + CardWidth - 9 - _measure(card.Count, 1), y + cardHeight - 14, 1, countTone),
                card.Icon,
                left + 40 - IconShift(card.Icon),
                y + (cardHeight / 2) - 1));
        }

        return cards;
    }

    private (List<LevelUpRowPlace> Rows, (int, int, int) FooterLine, LevelUpText Footer, (int, int, int)[] TitleLines, (int, int) Diamond, LevelUpText Title)
        PlacePanel(MenuRect panel, LevelUpValues shown)
    {
        var x = (int)panel.X;
        var y = (int)panel.Y;
        var xl = x + Padding;
        var xr = x + (int)panel.Width - Padding;
        var capScaled = _cap * RowScale;

        const string TitleWord = "STATS";
        var width = (int)panel.Width;
        var middle = x + (width / 2);
        var titleHalf = _measure(TitleWord, RowScale) / 2;
        var titleTop = y + Padding;
        var title = new LevelUpText(TitleWord, middle - titleHalf, titleTop, RowScale, LevelUpTone.Main);

        // Gold lines under the title with a small cross of diamond in the middle.
        var lineY = titleTop + capScaled + 3;
        var lineLength = (width / 2) - Padding - titleHalf - 4;
        var titleLines = new[] { (xl, xl + lineLength, lineY), (middle + titleHalf + 5, middle + titleHalf + 5 + lineLength, lineY) };

        var rowTop = titleTop + capScaled + 2 + 6;
        var rows = new List<LevelUpRowPlace>(shown.Rows.Count);
        foreach (var row in shown.Rows)
        {
            rows.Add(PlaceRow(row, xl, xr, rowTop));
            rowTop += RowPitch;
        }

        rowTop += 1;
        var footerLine = (xl, xr, rowTop);
        var footerTone = shown.NewSkillPoint ? LevelUpTone.Gold : LevelUpTone.Muted;
        var footer = new LevelUpText(shown.Footer, middle - (_measure(shown.Footer, 1) / 2), rowTop + 5, 1, footerTone);
        return (rows, footerLine, footer, titleLines, (middle, lineY), title);
    }

    private LevelUpRowPlace PlaceRow(LevelUpRow row, int xl, int xr, int top)
    {
        var band = new MenuRect(xl - 3, top - 2, xr - xl + 6, RowPitch);
        var labelTone = row.Changed ? LevelUpTone.Main : LevelUpTone.Second;
        var label = new LevelUpText(row.Label, xl, top, RowScale, labelTone);
        var leaderY = top + (6 * RowScale);
        var labelEnd = xl + _measure(row.Label, RowScale) + 3;
        if (row.After is not { } after)
        {
            var before = new LevelUpText(row.Before, xr - _measure(row.Before, RowScale), top, RowScale, LevelUpTone.Main);
            return new LevelUpRowPlace(row, band, label, before, null, null, (labelEnd, before.X - 3, leaderY));
        }

        var bright = row.Label is "Level" or "Skill points";
        var afterText = new LevelUpText(after, xr - _measure(after, RowScale), top, RowScale, bright ? LevelUpTone.Bright : LevelUpTone.Gold);
        var arrowX = afterText.X - Space - ArrowWidth;
        var oldText = new LevelUpText(row.Before, arrowX - Space - _measure(row.Before, RowScale), top, RowScale, LevelUpTone.Muted);
        return new LevelUpRowPlace(
            row, band, label, oldText, afterText, (arrowX, top + RowScale), (labelEnd, oldText.X - 3, leaderY));
    }
}
