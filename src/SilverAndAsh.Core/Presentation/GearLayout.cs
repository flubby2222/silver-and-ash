namespace SilverAndAsh.Core.Presentation;

/// <summary>Where the card is drawn: the frame, the picture window and the top of every text line (canvas pixels).</summary>
/// <param name="Bounds">The whole card, frame included.</param>
/// <param name="Picture">The window with the picture of the piece.</param>
/// <param name="NameBand">The band behind the name.</param>
/// <param name="NameLines">The name, wrapped to the width of the band.</param>
/// <param name="NameTop">The top of the first line of the name.</param>
/// <param name="TierTop">The top of the tier line.</param>
/// <param name="Rows">The value rows with the top of each.</param>
/// <param name="Description">The description lines.</param>
/// <param name="DescriptionTop">The top of the first description line.</param>
/// <param name="NoteLines">The note lines (empty without a note).</param>
/// <param name="NoteTop">The top of the first note line.</param>
/// <param name="OfferTop">The top of the line with the key (meaningless when the card has none).</param>
public sealed record GearCardPlace(
    HudRect Bounds,
    HudRect Picture,
    HudRect NameBand,
    IReadOnlyList<string> NameLines,
    int NameTop,
    int TierTop,
    IReadOnlyList<(SheetLine Line, int Top)> Rows,
    IReadOnlyList<string> Description,
    int DescriptionTop,
    IReadOnlyList<string> NoteLines,
    int NoteTop,
    int OfferTop)
{
    /// <summary>The top of the line with the effect's name and chance (issue #1580); 0 on a card without an effect.</summary>
    public int EffectTop { get; init; }

    /// <summary>The lines that say what the effect does (empty without an effect).</summary>
    public IReadOnlyList<string> EffectLines { get; init; } = [];

    /// <summary>The top of the first of <see cref="EffectLines"/>.</summary>
    public int EffectLinesTop { get; init; }
}

/// <summary>Where the stat panel is drawn.</summary>
/// <param name="Bounds">The whole panel, frame included.</param>
/// <param name="TitleTop">The top of the title.</param>
/// <param name="Stats">The stat lines with the top of each.</param>
/// <param name="DividerY">The row of the line between stats and boons, or -1 without boons.</param>
/// <param name="Boons">The boon lines with the top of each.</param>
public sealed record GearPanelPlace(
    HudRect Bounds,
    int TitleTop,
    IReadOnlyList<(SheetLine Line, int Top)> Stats,
    int DividerY,
    IReadOnlyList<(SheetLine Line, int Top)> Boons);

/// <summary>
/// Where the card and the stat panel stand on the HUD canvas (issue #1311), by the approved look C1 of the probe: the
/// card on the left under the corner display, the panel on the right, both at the same height and both
/// <see cref="HudLayout.Spacing"/> from the edge. Pure arithmetic - the Game project draws the result.
/// </summary>
public static class GearLayout
{
    /// <summary>The width of the card.</summary>
    public const int CardWidth = 140;

    /// <summary>The narrowest the stat panel is.</summary>
    public const int PanelMinimumWidth = 128;

    /// <summary>The distance between the outer edge of a frame and its contents, sideways.</summary>
    public const int Inset = 9;

    /// <summary>The distance from the top of a frame to its contents.</summary>
    public const int InsetTop = 9;

    /// <summary>Height of the picture window of the card.</summary>
    public const int PictureHeight = 44;

    /// <summary>The pitch of a value row.</summary>
    public const int RowPitch = 10;

    /// <summary>The pitch of a line of running text.</summary>
    public const int TextPitch = 9;

    /// <summary>The pitch of the line with the effect's name and chance, with room for the stripe behind the name.</summary>
    public const int EffectPitch = 13;

    /// <summary>The least space between a label and its value, for the dot leaders.</summary>
    public const int LeaderGap = 12;

    /// <summary>Height of the title of the panel.</summary>
    public const int TitleHeight = 14;

    /// <summary>The panel's title.</summary>
    public const string Title = "STATS";

    /// <summary>The top of both: under the display in the top left corner of <paramref name="hud"/>.</summary>
    public static int Top(HudLayout hud)
    {
        ArgumentNullException.ThrowIfNull(hud);
        return hud.TopLeftBottom + HudLayout.Spacing;
    }

    /// <summary>
    /// The place of <paramref name="card"/>, its left at <paramref name="left"/> (at the floor: the left edge of the
    /// canvas) and its top at <paramref name="top"/>. A card without a line with the key (<see cref="GearCard.Offer"/> empty, the card after taking) is that line shorter.
    /// </summary>
    public static GearCardPlace Card(GearCard card, PixelFont font, int top, int left = HudLayout.Spacing)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(font);
        var inner = CardWidth - (2 * Inset);
        var y = top + InsetTop;
        var picture = new HudRect(left + Inset - 2, y, CardWidth - (2 * (Inset - 2)), PictureHeight);
        y += PictureHeight + 2;

        var nameLines = Wrap(font, card.Name, inner);
        var band = new HudRect(picture.X, y, picture.Width, 3 + (TextPitch * nameLines.Count));
        var nameTop = y + 3;
        y = band.Bottom + 2;
        var tierTop = y;
        y += TextPitch + 3;

        var rows = new List<(SheetLine, int)>();
        foreach (var row in card.Values)
        {
            rows.Add((row, y));
            y += RowPitch;
        }

        y += 3;
        var effectTop = 0;
        var effectLinesTop = 0;
        var effectLines = card.Effect is null ? [] : Wrap(font, card.Effect.Summary, inner);
        if (card.Effect is not null)
        {
            effectTop = y + EffectMarks.Padding;
            effectLinesTop = effectTop + EffectPitch - EffectMarks.Padding;
            y = effectLinesTop + (effectLines.Count * TextPitch) + 3;
        }

        var description = Wrap(font, card.Description, inner);
        var descriptionTop = y;
        y += description.Count * TextPitch;
        var noteLines = card.Note is null ? [] : Wrap(font, card.Note, inner);
        var noteTop = y;
        y += noteLines.Count * TextPitch;
        var offerTop = y + 3;
        var bottom = card.Offer.Length == 0 ? y + 4 : offerTop + TextPitch + 4;
        return new GearCardPlace(
            new HudRect(left, top, CardWidth, bottom - top + 4),
            picture, band, nameLines, nameTop, tierTop, rows, description, descriptionTop, noteLines, noteTop, offerTop)
        {
            EffectTop = effectTop,
            EffectLines = effectLines,
            EffectLinesTop = effectLinesTop,
        };
    }

    /// <summary>The place of the stat panel at the right edge of <paramref name="canvas"/>, its top at <paramref name="top"/>.</summary>
    public static GearPanelPlace Panel(GearFocus focus, PixelFont font, HudCanvas canvas, int top)
    {
        ArgumentNullException.ThrowIfNull(focus);
        ArgumentNullException.ThrowIfNull(font);
        var widest = focus.Stats.Concat(focus.Boons).Max(line => font.Width(line.Label) + font.Width(line.Value) + LeaderGap);
        var width = Math.Max(PanelMinimumWidth, widest + (2 * Inset));
        var left = canvas.Width - HudLayout.Spacing - width;

        var y = top + InsetTop;
        var titleTop = y;
        y += TitleHeight;
        var stats = new List<(SheetLine, int)>();
        foreach (var line in focus.Stats)
        {
            stats.Add((line, y));
            y += RowPitch;
        }

        var dividerY = -1;
        var boons = new List<(SheetLine, int)>();
        if (focus.Boons.Count > 0)
        {
            y += 2;
            dividerY = y;
            y += 4;
            foreach (var line in focus.Boons)
            {
                boons.Add((line, y));
                y += RowPitch;
            }
        }

        return new GearPanelPlace(new HudRect(left, top, width, y - top + 6), titleTop, stats, dividerY, boons);
    }

    /// <summary>Breaks <paramref name="text"/> at spaces into lines no wider than <paramref name="width"/>; a single longer word stays whole.</summary>
    public static IReadOnlyList<string> Wrap(PixelFont font, string text, int width)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(text);
        var lines = new List<string>();
        var line = string.Empty;
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var longer = line.Length == 0 ? word : $"{line} {word}";
            if (line.Length > 0 && font.Width(longer) > width)
            {
                lines.Add(line);
                line = word;
            }
            else
            {
                line = longer;
            }
        }

        if (line.Length > 0)
        {
            lines.Add(line);
        }

        return lines;
    }
}
