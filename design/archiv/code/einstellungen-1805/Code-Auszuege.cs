// Entfallene Teile aus Dateien, die weiterleben (Stand 1fc9278d1). Nicht kompiliert.

// ---- MenuLayout.cs: MenuPicture.FirstRow, EntryAreas, ScrollBar
{
    /// <summary>
    /// Which line of a list is on top: above 0 only on a list that has turned - the settings (issue #1030), whose lines are
    /// the rows and the headings of their groups (<see cref="SettingsRows.Lines"/>, issue #1805).
    /// </summary>
    public int FirstRow { get; init; }

    /// <summary>
    /// Which entry of the menu each of <see cref="Rows"/> is, in their order - the settings, where a list turns above a
    /// fixed "Back" (issue #1030). Empty: the i-th row is the i-th entry.
    /// </summary>
    public IReadOnlyList<int> RowEntries { get; init; } = [];

    /// <summary>The row of entry <paramref name="entry"/> of the menu; it has to be in view.</summary>
    public MenuRect RowOf(int entry) =>
        RowEntries.Count == 0 ? Rows[entry] : Rows.Zip(RowEntries).Single(pair => pair.Second == entry).First;

    /// <summary>
    /// What the pointer is tested against, by entry, for a menu of <paramref name="entries"/>: each entry has the row it
    /// stands in, one that is not in view (issue #1030) an empty area, so the pointer never meets it.
    /// </summary>
    public IReadOnlyList<MenuRect> EntryAreas(int entries)
    {
        var areas = new MenuRect[entries];
        for (var row = 0; row < Rows.Count; row++)
        {
            areas[RowEntries.Count == 0 ? row : RowEntries[row]] = Rows[row];
        }

        return areas;
    }

    /// <summary>The bar beside a list with more entries than are in view (issue #1030), or null.</summary>
    public ItemScrollBar? ScrollBar { get; init; }

// ---- MenuLayout.cs: Masse der blaetternden Liste und der Zwischenueberschriften
    /// list turns (issue #1030), as the items of the inventory do.
    /// </summary>
    public const int SettingsRowsShown = 10;

    /// <summary>The distance between two rows of the settings.</summary>
    public const int SettingsRowPitch = 33;

    // The heading of a group (issue #1805): the silver rule on both sides of its word.
    private const int GroupRuleLength = 90;
    private const int GroupRuleGap = 10;

    // Eleven rows in view (ten lines of the list and "Back") in the panel as approved with eight: a pitch of 33, so the rows and their cursor are lower than
    // on the other screens (24 instead of CursorHeight) and keep 9 units of air (issues #1038, #1579, #343).
    private const int SettingsRowHeight = 24;

    // "Settings" hangs free under the arch (issue #1631). The rows below moved down with it, a little further than the
    // heading, so that the notice after F9 still finds room between the two or above (issue #1436). A heading below 23
    // would reach into that notice's usual line in the wide windows.
    private const int SettingsHeadingTop = 23;

    // The middle of the first row in view.
    private const int SettingsFirstCentre = 94;

    private readonly Func<string, int, int> _width;
    private readonly int _capHeight;

    /// <summary>
    /// A layout measuring texts with <paramref name="width"/> (text, enlargement) and capitals
    /// <paramref name="capHeight"/> pixels high at 1x, its frame of values starting on line <paramref name="sheetTop"/>
    /// (<see cref="SheetTopUnder"/> with a HUD).
    /// </summary>
    public MenuLayout(Func<string, int, int> width, int capHeight, int sheetTop)
    {
        _width = width ?? throw new ArgumentNullException(nameof(width));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capHeight);
        ArgumentOutOfRangeException.ThrowIfNegative(sheetTop);
        _capHeight = capHeight;

// ---- MenuLayout.cs: Settings() mit Ueberschriften und Blaettern

    /// <summary>
    /// The settings: one row per entry of <see cref="SettingsRows.All"/> - sliders, switches, window or full screen - under
    /// the headings of their groups (issue #1805) in a wide panel under the heading, "Back" fixed below them, then the
    /// hint. <see cref="SettingsRowsShown"/> lines of <see cref="SettingsRows.Lines"/> are in view, with
    /// <paramref name="first"/> on top where <paramref name="selected"/> allows it (issue #1030): the selected row is
    /// always in view. <see cref="MenuPicture.Rows"/> holds the rows in view and "Back" - no headings, the pointer never
    /// meets them -, <see cref="MenuPicture.RowEntries"/> says which entries they are and
    /// <see cref="MenuPicture.FirstRow"/> which line is on top.
    /// </summary>
    public MenuPicture Settings(MenuCanvas canvas, int selected, GameSettings settings, int first = 0)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var picture = new Builder(this);
        var dx = canvas.OffsetX;
        var dy = canvas.OffsetY;
        var panel = new MenuRect(200 + dx, 10 + dy, 454, 456);
        picture.Panels.Add(Arched(panel));
        picture.Centred("Settings", panel.CentreX, SettingsHeadingTop + dy, 3, MenuTextColor.Main);

        first = SettingsFirstInView(first, selected);
        var lines = SettingsRows.Lines;
        var inView = Math.Min(lines.Count, SettingsRowsShown);
        var entries = new List<int>();

        void Row(int entry, MenuRect area)
        {
            entries.Add(entry);
            picture.Rows.Add(area);
            if (entry == selected)
            {
                picture.Cursors.Add(new MenuCursor(area, Small: false));
            }

            AddSettingsRow(picture, entry, area, (int)area.CentreY, dx, entry == selected, settings);
        }

        for (var slot = 0; slot < inView; slot++)
        {
            var line = lines[first + slot];
            if (line.Heading is { } heading)
            {
                AddGroupHeading(picture, heading, SettingsSlot(canvas, slot));
            }
            else
            {
                Row(line.Entry, SettingsSlot(canvas, slot));
            }
        }

        Row(SettingsBackEntry, SettingsSlot(canvas, inView));
        picture.Centred("Left/Right: change    Esc: back", panel.CentreX, 446 + dy, 1, MenuTextColor.Quiet);
        return picture.Build() with
        {
            FirstRow = first,
            RowEntries = entries,
            ScrollBar = ScrollBar(SettingsTrack(canvas), lines.Count, SettingsRowsShown, first),
        };
    }

    // "Back", which comes last and stands fixed below the list.

// ---- MenuLayout.cs: Blaettern, Rad, Zwischenueberschrift, Leiste
    private static int SettingsBackEntry => SettingsRows.All.Count - 1;

    /// <summary>
    /// The first line in view when <paramref name="first"/> is asked for and <paramref name="selected"/> is the selected
    /// entry: turned no further than needed to show it. With <paramref name="withHeading"/> - the selection has just been
    /// moved by the keys - the heading over the first row of a group comes into view with it. "Back" is always in view and
    /// turns nothing.
    /// </summary>
    public static int SettingsFirstInView(int first, int selected, bool withHeading = false)
    {
        var lines = SettingsRows.Lines;
        if (selected < SettingsBackEntry)
        {
            var line = SettingsRows.LineOf(selected);
            var top = withHeading && lines[line - 1].Heading is not null ? line - 1 : line;
            first = Math.Clamp(first, line - SettingsRowsShown + 1, top);
        }

        return InventoryItems.First(first, lines.Count, SettingsRowsShown);
    }

    /// <summary>Where the wheel turns the settings: the lines in view and the room of the bar beside them, not "Back".</summary>
    public static MenuRect SettingsList(MenuCanvas canvas)
    {
        var (top, bar) = (SettingsSlot(canvas, 0), SettingsTrack(canvas));
        return MenuRect.FromEdges(top.X, top.Y, bar.Right, bar.Bottom);
    }

    /// <summary>
    /// The first line in view and the selected entry after a frame's mouse <paramref name="wheel"/> (negative: towards you,
    /// further down) with the pointer at <paramref name="pointer"/>: it turns only over the list. The selection stays in
    /// view - it goes to the row that has come under the pointer, else to the nearest row in view.
    /// </summary>
    public static (int First, int Selected) TurnSettings(MenuCanvas canvas, Vector2 pointer, float wheel, int first, int selected)
    {
        var lines = SettingsRows.Lines;
        var steps = SettingsList(canvas).Contains(pointer) ? -Math.Sign(wheel) : 0;
        var turned = InventoryItems.Scroll(first, steps, lines.Count, SettingsRowsShown);
        if (turned == first)
        {
            return (first, selected);
        }

        for (var slot = 0; slot < SettingsRowsShown; slot++)
        {
            if (SettingsSlot(canvas, slot).Contains(pointer) && lines[turned + slot].Heading is null)
            {
                return (turned, lines[turned + slot].Entry);
            }
        }

        if (selected >= SettingsBackEntry)
        {
            return (turned, selected);   // "Back" does not turn out of view
        }

        var line = Math.Clamp(SettingsRows.LineOf(selected), turned, turned + SettingsRowsShown - 1);
        if (lines[line].Heading is not null)
        {
            line += line == turned ? 1 : -1;   // a heading is never selected
        }

        return (turned, lines[line].Entry);
    }

    // The heading of a group: its word in the middle of the line, the silver rule on both sides of it.
    private void AddGroupHeading(Builder picture, string title, MenuRect area)
    {
        var centreY = (int)area.CentreY;
        picture.Centred(title, area.CentreX, TopFor(centreY, 2), 2, MenuTextColor.Quiet);
        var reach = (_width(title, 2) / 2f) + GroupRuleGap;
        var top = centreY - (RuleThickness / 2f);
        picture.Rules.Add(new MenuRect(MathF.Floor(area.CentreX - reach) - GroupRuleLength, top, GroupRuleLength, RuleThickness));
        picture.Rules.Add(new MenuRect(MathF.Ceiling(area.CentreX + reach), top, GroupRuleLength, RuleThickness));
    }

    // The row in place `slot` of the rows in view, counted from 0.
    private static MenuRect SettingsSlot(MenuCanvas canvas, int slot)
    {
        var centreY = SettingsFirstCentre + (slot * SettingsRowPitch) + canvas.OffsetY;
        return new MenuRect(214 + canvas.OffsetX, centreY - (SettingsRowHeight / 2), 426, SettingsRowHeight);
    }

    // The bar beside the rows in view, from the top of the first to the bottom of the last.
    private static MenuRect SettingsTrack(MenuCanvas canvas)
    {
        var (first, last) = (SettingsSlot(canvas, 0), SettingsSlot(canvas, SettingsRowsShown - 1));
        return new MenuRect(first.Right + ScrollBarGap, first.Y, ScrollBarWidth, last.Bottom - first.Y);
    }


// ---- MenuView.cs: die Raddrehung klickt
    public bool Clicked { get; private set; }

    /// <summary>
    /// Turns the list to <paramref name="first"/> with <paramref name="selected"/> selected, as the mouse wheel asks
    /// (issue #1030). A selection that moves with it clicks in the next <see cref="Update(IReadOnlyList{MenuRect}, MenuCanvas, out int)"/>.
    /// </summary>
    public void Turn(int first, int selected)
    {
        _turnedOnto = selected != Selected;
        FirstRow = first;
        Selected = selected;
    }

