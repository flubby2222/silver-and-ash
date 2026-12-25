using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>Which of the menu colours of <see cref="MenuParts"/> a text is drawn in.</summary>
public enum MenuTextColor
{
    /// <summary>Headings and values.</summary>
    Main,

    /// <summary>Entries that are not selected.</summary>
    Second,

    /// <summary>Gold: only the selection.</summary>
    Selected,

    /// <summary>Hints and closed tabs.</summary>
    Quiet,
}

/// <summary>
/// A text on the menu canvas in the pixel font: left edge, top of the capitals, whole-number enlargement and colour.
/// The game draws a dark shadow one pixel below and right of it.
/// </summary>
public readonly record struct MenuText(string Text, int X, int Top, int Scale, MenuTextColor Color)
{
    /// <summary>The weapon effect whose name ends this text (issue #1580): the name is marked in its colour. Else null.</summary>
    public StatusKind? Effect { get; init; }
}

/// <summary>A panel (with the gable over its upper edge or without).</summary>
public readonly record struct MenuPanel(MenuRect Rect, bool Gable)
{
    /// <summary>
    /// The arched panel every window but the inventory has (issue #1631): <see cref="Rect"/> is its straight part, the
    /// arch rises above it (<see cref="TafelParts.Panel"/>).
    /// </summary>
    public bool Arched { get; init; }
}

/// <summary>The cursor around a selected entry, a gold lance (issue #1631); the small one for a short word in a row.</summary>
public readonly record struct MenuCursor(MenuRect Rect, bool Small);

/// <summary>A slider whose trough starts at <paramref name="Left"/>, filled to <paramref name="Fraction"/> (0 to 1).</summary>
public readonly record struct MenuSlider(float Left, float CentreY, float Fraction);

/// <summary>Tab <paramref name="Index"/> (0 map, 1 equipment) of a row of tabs starting at <paramref name="Left"/>, <paramref name="Top"/>.</summary>
public readonly record struct MenuTab(int Index, bool Open, float Left, float Top);

/// <summary>
/// One menu screen in drawing order: panels, cursors, sliders, tabs, texts. <paramref name="Rows"/> are the entries the
/// mouse can point at, in the order of the menu.
/// </summary>
public sealed record MenuPicture(
    IReadOnlyList<MenuPanel> Panels,
    IReadOnlyList<MenuCursor> Cursors,
    IReadOnlyList<MenuSlider> Sliders,
    IReadOnlyList<MenuTab> Tabs,
    IReadOnlyList<MenuText> Texts,
    IReadOnlyList<MenuRect> Rows)
{
    /// <summary>The silver rules under headings (issue #1631): their ends, their middle line.</summary>
    public IReadOnlyList<MenuRect> Rules { get; init; } = [];

    /// <summary>The share of a player's life (0 to 1) shown in the windows of the first panel; null without windows.</summary>
    public float? Life { get; init; }
}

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
public sealed record EquipmentPage(
    MenuPicture Frame,
    IReadOnlyList<MenuRect> Hands,
    IReadOnlyList<MenuRect> Bag,
    MenuRect Divider,
    IReadOnlyList<ItemLine> Items,
    int FirstItem,
    int ItemCapacity);

/// <summary>
/// The player's values and boons on both pages of the menu (issue #390): a see-through frame (no dark ground) under the
/// HUD's experience zone, its texts with their shadow.
/// </summary>
public sealed record ValuesSheet(MenuRect Frame, IReadOnlyList<MenuText> Texts);

/// <summary>The map page (issue #390): its tabs and hint, and the area the map is drawn in.</summary>
public sealed record MapPage(MenuPicture Frame, MenuRect MapArea);

/// <summary>
/// The canvas the menus are laid out on, in design pixels - the same as the HUD's (<see cref="HudCanvas"/>): 480 lines
/// over the picture of the 3D world, never narrower than 768. <see cref="Screen"/> is where it lies in the window.
/// The design is 854 x 480; on another canvas the menus keep to its middle (<see cref="OffsetX"/>, <see cref="OffsetY"/>).
/// </summary>
public readonly record struct MenuCanvas(int Width, int Height, ScreenRect Screen)
{
    /// <summary>Width of the approved design.</summary>
    public const int DesignWidth = 854;

    /// <summary>Height of the approved design.</summary>
    public const int DesignHeight = HudCanvas.DesignHeight;

    /// <summary>How far the design's middle moves to the right on this canvas (negative on a narrow one).</summary>
    public int OffsetX => (Width - DesignWidth) / 2;

    /// <summary>How far the design's middle moves down on this canvas (on a 4:3 or 5:4 one).</summary>
    public int OffsetY => (Height - DesignHeight) / 2;

    /// <summary>Window pixels per canvas pixel.</summary>
    public float Scale => Width > 0 ? Screen.Width / Width : 0f;

    /// <summary>The whole canvas.</summary>
    public MenuRect Bounds => new(0, 0, Width, Height);

    /// <summary>The canvas in a window <paramref name="windowWidth"/> x <paramref name="windowHeight"/>, placed like the 3D picture.</summary>
    public static MenuCanvas For(int windowWidth, int windowHeight)
    {
        var pictureWidth = PictureWidth.For(windowWidth, windowHeight, DesignHeight);
        var size = HudCanvas.For(pictureWidth);
        return new MenuCanvas(size.Width, size.Height, Letterbox.Fit(pictureWidth, DesignHeight, windowWidth, windowHeight));
    }

    /// <summary>The canvas point under the window point <paramref name="windowPoint"/> (both NaN in a minimised window).</summary>
    public Vector2 ToCanvas(Vector2 windowPoint) => Scale > 0f
        ? (windowPoint - new Vector2(Screen.X, Screen.Y)) / Scale
        : new Vector2(float.NaN, float.NaN);

    /// <summary>The window line of the canvas line <paramref name="canvasY"/>.</summary>
    public float ToWindowY(float canvasY) => Screen.Y + (canvasY * Scale);
}

/// <summary>
/// Where the menus draw what (issue #371), on 854 x 480 (art bible, section "Menus"): the windows in the gothic panel
/// (issue #1631), kept in the middle of the canvas, and the map and equipment pages in the design "C2 Slim" (issue
/// #390), which stand left of the frame of values at the right edge of the canvas (issue #1261), with their tabs at
/// the same place on both. Pure arithmetic - the Game project draws the result with the parts of
/// <see cref="TafelParts"/> and <see cref="MenuParts"/>. Texts are measured with the width function given, so the
/// layout works with any font.
/// </summary>
public sealed class MenuLayout
{
    /// <summary>The entries of the title screen.</summary>
    public static readonly IReadOnlyList<string> TitleItems = ["Start", "Settings", "Quit"];

    /// <summary>The entries of the Esc menu.</summary>
    public static readonly IReadOnlyList<string> PauseItems = ["Resume", "Settings", "Back to title", "Quit"];

    /// <summary>The entries of the question before quitting; "Cancel" first, so a hasty Enter keeps the game open.</summary>
    public static readonly IReadOnlyList<string> QuitItems = ["Cancel", "Quit"];

    /// <summary>The labels of the settings rows.</summary>
    public static readonly IReadOnlyList<string> SettingsLabels =
        ["Mouse sensitivity", "Master volume", "Effects volume", "Ambience volume", "Camera shake", "Enemy health bars",
            "Damage numbers", "Fast walk out of combat", "Clip recorder (F9)", "Display", "Back"];

    /// <summary>The labels of the two tabs (map, equipment), with their keys.</summary>
    public static readonly IReadOnlyList<string> TabLabels = ["[Tab] Map", "[G] Equipment"];

    /// <summary>The help line of the equipment page.</summary>
    public const string EquipmentHelp = "Left click: equip   [G] or [Esc] close   [Tab] map";

    /// <summary>The hint under the tabs of the map page.</summary>
    public const string MapHint = "Tab or Esc: close   G: equipment";

    /// <summary>Space between the frame of values and the canvas's right edge (issue #1261), and to the top without a HUD.</summary>
    public const int SheetMargin = 8;

    /// <summary>
    /// Top of the frame of values: <see cref="HudLayout.Spacing"/> under the HUD's top left group - level, experience,
    /// waiting boons and the yellow hint to level up (<see cref="SheetTopUnder"/>, issue #387) - so the hint stays
    /// readable with a menu open. The HUD keeps that group at the top left on every canvas, so the frame does not move
    /// with the menus' middle. Since issue #1261 the frame stands at the right and keeps this top line.
    /// </summary>
    public int SheetTop { get; }

    /// <summary>Width of the frame of values - the same for every player, so the tabs never move.</summary>
    public const int SheetWidth = 184;

    /// <summary>Distance between two entries of a column (art bible: 62 px).</summary>
    public const int RowPitch = 62;

    /// <summary>Height of the cursor around an entry (art bible: 36 px).</summary>
    public const int CursorHeight = 36;

    /// <summary>Width and height of a box on the equipment page.</summary>
    public const int BoxWidth = 128;

    /// <summary>Height of a box on the equipment page.</summary>
    public const int BoxHeight = 50;

    /// <summary>The two tabs as the design draws them (left, top, right, bottom); the parts table holds the same (tested).</summary>
    public static readonly IReadOnlyList<MenuRect> TabShapes =
        [MenuRect.FromEdges(40, 8, 160, 58), MenuRect.FromEdges(168, 8, 358, 58)];

    /// <summary>Left and right end of a slider's trough in the settings (the parts table holds the same, tested).</summary>
    public const float SliderLeft = 420f;

    /// <summary>Right end of a slider's trough.</summary>
    public const float SliderRight = 580f;

    private const int ColumnWidth = 240;
    private const int ColumnCursorWidth = 208;
    private const int ColumnPadding = 18;
    private const int PauseLeft = 46;
    private const int PauseTop = 174;
    private const int PauseHeight = 292;
    private const int PauseRowPitch = 48;
    private const int RuleWidth = 180;
    private const int RuleThickness = 3;
    private const int EquipmentPadding = 12;
    private const int BoxGap = 6;
    private const int BoxColumns = 4;
    private const int TabsAbovePanel = 54;
    private const int PagePanelWidth = 774;
    private const int PagePanelTop = 62;
    private const int PagePanelHeight = 390;
    private const int PageMargin = 12;

    // The item list under the boxes (issue #976): a small line each, the effect a gap right of the widest name.
    private const int ItemLinePitch = 12;
    private const int ItemEffectGap = 10;
    private const int PageMinWidth = (BoxColumns * BoxWidth) + ((BoxColumns - 1) * BoxGap) + (2 * EquipmentPadding);
    private const int SheetGap = 6;
    private const int SheetPadding = 8;

    // What the pages keep clear of at the HUD's top left (tested against the HUD): the column right of the yellow hint
    // to level up and, on a canvas too narrow to stand beside it, the line under the hint (SheetTopUnder of the HUD).
    private const int HudColumnRight = 88;
    private const int HudColumnBottom = 101;
    private const int SheetLinePitch = 11;
    private const int SettingsValueRight = 622;

    // The design's sliders start at 420; at full value the knob (to 587) would then cover "100%" at 584, so they sit
    // 8 px further left (the longest label ends at 401).
    private const float SettingsSliderShift = -8f;

    /// <summary>The row of "Enemy health bars" (issue #1279): On or Off as text, no slider. The rows before it are sliders.</summary>
    public const int HealthBarsRow = 5;

    /// <summary>The row of "Damage numbers" (issue #343): On or Off as text.</summary>
    public const int DamageNumbersRow = 6;

    /// <summary>The row of "Fast walk out of combat" (issue #1579): On or Off as text.</summary>
    public const int FastWalkRow = 7;

    /// <summary>The row of the clip recorder (issue #1038): Off, On or No HUD as text (issue #1040).</summary>
    public const int ClipRecorderRow = 8;

    // By ClipRecorderChoice.
    private static readonly string[] ClipRecorderValues = ["Off", "On", "No HUD"];

    // Eleven rows in the panel as approved with eight: a pitch of 33, so the rows and their cursor are lower than on the
    // other screens (24 instead of CursorHeight) and keep 9 units of air (issues #1038, #1579, #343).
    private const int SettingsRowHeight = 24;

    // "Settings" hangs free under the arch (issue #1631). The rows below moved down with it, a little further than the
    // heading, so that the notice after F9 still finds room between the two or above (issue #1436). A heading below 23
    // would reach into that notice's usual line in the wide windows.
    private const int SettingsHeadingTop = 23;
    private static readonly int[] SettingsRowCentres = [94, 127, 160, 193, 226, 259, 292, 325, 358, 391, 424];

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
        SheetTop = sheetTop;
    }

    /// <summary>A layout measuring with the pixel font <paramref name="font"/>, its frame of values under <paramref name="hud"/>.</summary>
    public static MenuLayout For(PixelFont font, HudLayout hud)
    {
        ArgumentNullException.ThrowIfNull(font);
        return new MenuLayout(font.Width, font.CapHeight, SheetTopUnder(hud));
    }

    /// <summary>Where the frame of values starts under the HUD <paramref name="hud"/>: the spacing below its top left group.</summary>
    public static int SheetTopUnder(HudLayout hud)
    {
        ArgumentNullException.ThrowIfNull(hud);
        return hud.TopLeftBottom + HudLayout.Spacing;
    }

    /// <summary>The rectangle a text covers, with its shadow one pixel below and right.</summary>
    public MenuRect Bounds(MenuText text) =>
        new(text.X, text.Top, _width(text.Text, text.Scale) + 1, (_capHeight * text.Scale) + 1);

    /// <summary>
    /// Where the heading of the settings page lies in the window of <paramref name="canvas"/>, in window pixels: the notice
    /// after F9 keeps clear of it (<see cref="ClipNoticeLayout.ClipNoticeTop"/>, issue #1436).
    /// </summary>
    public MenuRect SettingsHeading(MenuCanvas canvas) => InWindow(
        canvas, Bounds(Settings(canvas, 0, new GameSettings()).Texts.First(text => text.Text == "Settings")));

    /// <summary>
    /// Where the first row of the settings page ("Mouse sensitivity", with its cursor) lies in the window of
    /// <paramref name="canvas"/>, in window pixels: the notice after F9 ends over it where it moves under the heading.
    /// </summary>
    public MenuRect SettingsFirstRow(MenuCanvas canvas) => InWindow(canvas, Settings(canvas, 0, new GameSettings()).Rows[0]);

    private static MenuRect InWindow(MenuCanvas canvas, MenuRect rect) => new(
        canvas.Screen.X + (rect.X * canvas.Scale), canvas.ToWindowY(rect.Y),
        rect.Width * canvas.Scale, rect.Height * canvas.Scale);

    /// <summary>The title screen: the game's name, a narrow panel with three entries, the version at the bottom right.</summary>
    public MenuPicture Title(MenuCanvas canvas, int selected, string version)
    {
        ArgumentNullException.ThrowIfNull(version);
        var picture = new Builder(this);
        var centre = canvas.Width / 2f;
        Column(picture, canvas, TitleItems, centre, top: 204, selected);
        picture.Centred("Silver & Ash", centre, 140 + canvas.OffsetY, 3, MenuTextColor.Main);
        picture.Rule(centre, 180 + canvas.OffsetY);
        var text = "v" + version;
        picture.Text(text, canvas.Width - 12 - _width(text, 1), canvas.Height - 12 - _capHeight, 1, MenuTextColor.Quiet);
        return picture.Build();
    }

    /// <summary>
    /// The Esc menu (issue #1631, the design "Pause B"): a tall arched panel at the left, the game beside it; in the arch
    /// the windows showing <paramref name="life"/> (a player's share of life, 0 to 1), "Paused", four entries, the hint.
    /// </summary>
    public MenuPicture Pause(MenuCanvas canvas, int selected, float life = 1f)
    {
        var picture = new Builder(this);
        var body = new MenuRect(PauseLeft + canvas.OffsetX, PauseTop + canvas.OffsetY, ColumnWidth, PauseHeight);
        picture.Panels.Add(Arched(body));
        for (var i = 0; i < PauseItems.Count; i++)
        {
            var row = new MenuRect(body.CentreX - (ColumnCursorWidth / 2), body.Y + 51 + (i * PauseRowPitch), ColumnCursorWidth, CursorHeight);
            Entry(picture, row, PauseItems[i], i == selected);
        }

        picture.Centred("Paused", body.CentreX, body.Y, 3, MenuTextColor.Main);
        picture.Rule(body.CentreX, body.Y + 34);
        picture.Centred("Esc: back to the game", body.CentreX, body.Bottom - 28, 1, MenuTextColor.Quiet);
        return picture.Build() with { Life = Math.Clamp(life, 0f, 1f) };
    }

    /// <summary>The question before quitting: "Quit?" in the arch, "Cancel" over "Quit", the hint below.</summary>
    public MenuPicture Quit(MenuCanvas canvas, int selected)
    {
        var picture = new Builder(this);
        var centre = canvas.Width / 2f;
        var body = new MenuRect(centre - (ColumnWidth / 2), 228 + canvas.OffsetY, ColumnWidth, 176);
        picture.Panels.Add(Arched(body));
        picture.Centred("Quit?", centre, body.Y - 40, 3, MenuTextColor.Main);
        picture.Rule(centre, body.Y - 8);
        for (var i = 0; i < QuitItems.Count; i++)
        {
            var row = new MenuRect(centre - (ColumnCursorWidth / 2), body.Y + 16 + (i * 56), ColumnCursorWidth, CursorHeight);
            Entry(picture, row, QuitItems[i], i == selected);
        }

        picture.Centred("Esc: cancel", centre, body.Bottom - 28, 1, MenuTextColor.Quiet);
        return picture.Build();
    }

    /// <summary>
    /// The settings: one row each for the mouse sensitivity, three volumes and the camera shake (with sliders), the enemy health bars, the damage numbers, the fast walk and the clip recorder (On or Off), window or full screen, and
    /// "Back" - in a wide panel under the heading, the hint below.
    /// </summary>
    public MenuPicture Settings(MenuCanvas canvas, int selected, GameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var picture = new Builder(this);
        var dx = canvas.OffsetX;
        var dy = canvas.OffsetY;
        var panel = new MenuRect(200 + dx, 10 + dy, 454, 456);
        picture.Panels.Add(Arched(panel));
        picture.Centred("Settings", panel.CentreX, SettingsHeadingTop + dy, 3, MenuTextColor.Main);

        (float Fraction, string Value)[] values =
        [
            ((settings.MouseSensitivity - GameSettings.MinMouseSensitivity) / (GameSettings.MaxMouseSensitivity - GameSettings.MinMouseSensitivity),
                string.Create(CultureInfo.InvariantCulture, $"{settings.MouseSensitivity:0.0}x")),
            (settings.MasterVolume, Percent(settings.MasterVolume)),
            (settings.EffectsVolume, Percent(settings.EffectsVolume)),
            (settings.AmbienceVolume, Percent(settings.AmbienceVolume)),
            (settings.CameraShake, Percent(settings.CameraShake)),
        ];

        for (var i = 0; i < SettingsRowCentres.Length; i++)
        {
            var centreY = SettingsRowCentres[i] + dy;
            var row = new MenuRect(214 + dx, centreY - (SettingsRowHeight / 2), 426, SettingsRowHeight);
            var isSelected = i == selected;
            picture.Rows.Add(row);
            if (isSelected)
            {
                picture.Cursors.Add(new MenuCursor(row, Small: false));
            }

            if (i == SettingsLabels.Count - 1)
            {
                picture.Centred(SettingsLabels[i], row.CentreX, TopFor(centreY, 2), 2, isSelected ? MenuTextColor.Selected : MenuTextColor.Second);
                continue;
            }

            picture.Text(SettingsLabels[i], 226 + dx, TopFor(centreY, 2), 2, isSelected ? MenuTextColor.Selected : MenuTextColor.Second);
            if (i < values.Length)
            {
                AddSliderRow(picture, dx, centreY, values[i]);
            }
            else if (i == HealthBarsRow)
            {
                AddSwitchRow(picture, dx, centreY, settings.EnemyHealthBars);
            }
            else if (i == DamageNumbersRow)
            {
                AddSwitchRow(picture, dx, centreY, settings.DamageNumbers);
            }
            else if (i == FastWalkRow)
            {
                AddSwitchRow(picture, dx, centreY, settings.FastWalkOutOfCombat);
            }
            else if (i == ClipRecorderRow)
            {
                AddValueRow(picture, dx, centreY, ClipRecorderValues[(int)settings.ClipChoice]);
            }
            else
            {
                AddDisplayRow(picture, dx, centreY, settings.FullScreen);
            }
        }

        picture.Centred("Left/Right: change    Esc: back", panel.CentreX, 446 + dy, 1, MenuTextColor.Quiet);
        return picture.Build();
    }

    // A row with a slider and its value as text on the right.
    private void AddSliderRow(Builder picture, int dx, int centreY, (float Fraction, string Value) row)
    {
        picture.Sliders.Add(new MenuSlider(SliderLeft + SettingsSliderShift + dx, centreY, Math.Clamp(row.Fraction, 0f, 1f)));
        picture.Text(row.Value, SettingsValueRight + dx - _width(row.Value, 2), TopFor(centreY, 2), 2, MenuTextColor.Main);
    }

    // A row that switches something on or off (issue #1279): the state as text on the right, no slider, no small cursor.
    private void AddSwitchRow(Builder picture, int dx, int centreY, bool on) =>
        AddValueRow(picture, dx, centreY, on ? "On" : "Off");

    private void AddValueRow(Builder picture, int dx, int centreY, string value) =>
        picture.Text(value, SettingsValueRight + dx - _width(value, 2), TopFor(centreY, 2), 2, MenuTextColor.Main);

    // Display: both choices side by side, the one in use gold in the small cursor.
    private void AddDisplayRow(Builder picture, int dx, int centreY, bool fullScreen)
    {
        var window = new MenuText("Window", (int)(SliderLeft + SettingsSliderShift) + dx, TopFor(centreY, 2), 2,
            fullScreen ? MenuTextColor.Main : MenuTextColor.Selected);
        var full = new MenuText("Full screen", SettingsValueRight + dx - _width("Full screen", 2), TopFor(centreY, 2), 2,
            fullScreen ? MenuTextColor.Selected : MenuTextColor.Main);
        var chosen = fullScreen ? full : window;
        picture.Cursors.Add(new MenuCursor(
            new MenuRect(chosen.X - 14, centreY - (SettingsRowHeight / 2), _width(chosen.Text, 2) + 28, SettingsRowHeight), Small: true));
        picture.Texts.Add(window);
        picture.Texts.Add(full);
    }

    /// <summary>
    /// The panel of the equipment page (issue #390): left of the frame of values (issue #1261), as wide as the design's (774)
    /// where the canvas has room, its right edge 6 px from the frame. It stands right of the HUD's top left group; on a
    /// canvas too narrow for that it reaches further left and starts under the group instead, so it is lower. The tabs of
    /// both pages stand over its right end.
    /// </summary>
    public static MenuRect PagePanel(MenuCanvas canvas)
    {
        var right = canvas.Width - SheetMargin - SheetWidth - SheetGap;
        var left = Math.Max(PageMargin, Math.Min(HudColumnRight, right - PageMinWidth));
        var width = Math.Min(PagePanelWidth, right - left);
        var top = PagePanelTop + canvas.OffsetY;
        var bottom = top + PagePanelHeight;
        if (left < HudColumnRight)
        {
            top = Math.Max(top, HudColumnBottom);
        }

        return new MenuRect(left + ((right - left - width) / 2), top, width, bottom - top);
    }

    /// <summary>
    /// Where the mouse can click tab <paramref name="index"/> (0 map, 1 equipment): its outline as an open tab, at the same
    /// place on both pages.
    /// </summary>
    public static MenuRect TabTarget(MenuCanvas canvas, int index)
    {
        var panel = PagePanel(canvas);
        return TabOutline(index, open: true, TabsLeft(panel), panel.Y - TabsAbovePanel);
    }

    // The row of the two tabs ends where the page panel ends (issue #1261): the HUD's top left group stays free.
    private static float TabsLeft(MenuRect panel) => panel.Right - (TabShapes[^1].Right - TabShapes[0].X);

    /// <summary>The tab under the canvas point <paramref name="point"/> as the key of its click, or null.</summary>
    public static MenuKey? TabAt(MenuCanvas canvas, Vector2 point)
    {
        for (var i = 0; i < TabLabels.Count; i++)
        {
            if (TabTarget(canvas, i).Contains(point))
            {
                return i == 0 ? MenuKey.MapTab : MenuKey.EquipmentTab;
            }
        }

        return null;
    }

    /// <summary>
    /// The map page: the tabs where the equipment page has them, the hint under them, and the area for the map below -
    /// left of the frame of values.
    /// </summary>
    public MapPage Map(MenuCanvas canvas)
    {
        var picture = new Builder(this);
        var panel = PagePanel(canvas);
        var tabsTop = panel.Y - TabsAbovePanel;
        Tabs(picture, PlayerMenuPage.Map, TabsLeft(panel), tabsTop);
        var hintTop = tabsTop + TabShapes[0].Height + 8;
        picture.Centred(MapHint, panel.CentreX, hintTop, 2, MenuTextColor.Quiet);
        var area = MenuRect.FromEdges(panel.X, hintTop + (2 * _capHeight) + 12, panel.Right, panel.Bottom - 22);
        return new MapPage(picture.Build(), area);
    }

    /// <summary>
    /// The frame of values on both pages (issue #390), at the right edge of <paramref name="canvas"/> (issue #1261):
    /// "HUNTER" over the values, "BOONS" over the chosen boons, names left, values in a second column - small, as the HUD
    /// writes, in a frame without a ground.
    /// </summary>
    public ValuesSheet Sheet(MenuCanvas canvas, IReadOnlyList<SheetLine> stats, IReadOnlyList<SheetLine> boons)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(boons);
        var texts = new List<MenuText>();
        var frameLeft = canvas.Width - SheetMargin - SheetWidth;
        var left = frameLeft + SheetPadding;
        var labelWidth = stats.Concat(boons).Select(line => _width(line.Label, 1)).DefaultIfEmpty(0).Max();
        var valueX = left + labelWidth + SheetPadding;
        var y = SheetTop + SheetPadding;

        void Heading(string text)
        {
            texts.Add(new MenuText(text, left, y, 2, MenuTextColor.Quiet));
            y += (2 * _capHeight) + 6;
        }

        void Lines(IEnumerable<SheetLine> lines)
        {
            foreach (var line in lines)
            {
                texts.Add(new MenuText(line.Label, left, y, 1, MenuTextColor.Second));
                texts.Add(new MenuText(line.Value, valueX, y, 1, MenuTextColor.Main) { Effect = line.Effect });
                y += SheetLinePitch;
            }
        }

        Heading("HUNTER");
        Lines(stats);
        y += 4;
        Heading("BOONS");
        if (boons.Count == 0)
        {
            texts.Add(new MenuText("No boons yet", left, y, 1, MenuTextColor.Quiet));
            y += SheetLinePitch;
        }

        Lines(boons);
        var bottom = y - SheetLinePitch + _capHeight + 1 + SheetPadding;
        return new ValuesSheet(new MenuRect(frameLeft, SheetTop, SheetWidth, bottom - SheetTop), texts);
    }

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
    public EquipmentPage Equipment(MenuCanvas canvas, int bagUsed, IReadOnlyList<InventoryItemRow>? items = null, int firstItem = 0)
    {
        var rows = items ?? [];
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

        var helpScale = _width(EquipmentHelp, 2) <= panel.Width - (2 * EquipmentPadding) ? 2 : 1;
        var helpTop = panel.Bottom - 22 - (_capHeight * helpScale / 2);
        picture.Centred(EquipmentHelp, panel.CentreX, helpTop, helpScale, MenuTextColor.Quiet);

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

        return new EquipmentPage(picture.Build(), hands, bag, divider, lines, first, capacity);
    }

    /// <summary>
    /// The line of the item list of <paramref name="page"/> under <paramref name="point"/>, counted from the first line
    /// of the whole list (the row of <see cref="InventoryItems.Rows"/>), or null.
    /// </summary>
    public int? ItemAt(EquipmentPage page, Vector2 point)
    {
        ArgumentNullException.ThrowIfNull(page);
        for (var i = 0; i < page.Items.Count; i++)
        {
            var top = page.Items[i].Name.Top - 2;
            if (new MenuRect(page.Divider.X, top, page.Divider.Width, ItemLinePitch).Contains(point))
            {
                return page.FirstItem + i;
            }
        }

        return null;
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

    // A narrow arched panel with one entry per row at the design's pitch.
    private void Column(Builder picture, MenuCanvas canvas, IReadOnlyList<string> items, float centre, int top, int selected)
    {
        var height = (2 * ColumnPadding) + ((items.Count - 1) * RowPitch) + CursorHeight;
        var panel = new MenuRect(centre - (ColumnWidth / 2), top + canvas.OffsetY, ColumnWidth, height);
        picture.Panels.Add(Arched(panel));
        for (var i = 0; i < items.Count; i++)
        {
            var row = new MenuRect(centre - (ColumnCursorWidth / 2), panel.Y + ColumnPadding + (i * RowPitch), ColumnCursorWidth, CursorHeight);
            Entry(picture, row, items[i], i == selected);
        }
    }

    // A panel of the windows' common style: its straight part is rect, the arch rises above it (issue #1631).
    private static MenuPanel Arched(MenuRect rect) => new(rect, Gable: false) { Arched = true };

    // One entry: its row for the mouse, the cursor if selected, the word in the middle.
    private void Entry(Builder picture, MenuRect row, string text, bool selected)
    {
        picture.Rows.Add(row);
        if (selected)
        {
            picture.Cursors.Add(new MenuCursor(row, Small: false));
        }

        picture.Centred(text, row.CentreX, TopFor(row.CentreY, 2), 2, selected ? MenuTextColor.Selected : MenuTextColor.Main);
    }

    // Both tabs from left, top (the top of an open tab); the open page's tab lit, its label gold.
    private void Tabs(Builder picture, PlayerMenuPage page, float left, float top)
    {
        for (var i = 0; i < TabLabels.Count; i++)
        {
            var open = (i == 0) == (page == PlayerMenuPage.Map);
            picture.Tabs.Add(new MenuTab(i, open, left, top));
            var outline = TabOutline(i, open, left, top);
            var centreY = outline.Bottom - (open ? 20 : 15);
            picture.Centred(TabLabels[i], outline.CentreX, TopFor(centreY, 2), 2, open ? MenuTextColor.Selected : MenuTextColor.Quiet);
        }
    }

    /// <summary>
    /// The outline of tab <paramref name="index"/> in a row starting at <paramref name="left"/>, <paramref name="top"/>
    /// (without the stud of the open one); a closed tab is 8 pixels lower, as in the design.
    /// </summary>
    public static MenuRect TabOutline(int index, bool open, float left, float top)
    {
        var shape = TabShapes[index];
        var lower = open ? 0f : 8f;
        return new MenuRect(shape.X - TabShapes[0].X + left, shape.Y - TabShapes[0].Y + top + lower, shape.Width, shape.Height - lower);
    }

    // The top of capitals whose middle is at centreY, as in the design (whole pixels).
    private int TopFor(float centreY, int scale) => (int)MathF.Round(centreY - (_capHeight * scale / 2f));

    private static string Percent(float volume) =>
        string.Create(CultureInfo.InvariantCulture, $"{MathF.Round(volume * 100f):0}%");

    private sealed class Builder(MenuLayout layout)
    {
        public List<MenuPanel> Panels { get; } = [];

        public List<MenuCursor> Cursors { get; } = [];

        public List<MenuSlider> Sliders { get; } = [];

        public List<MenuTab> Tabs { get; } = [];

        public List<MenuText> Texts { get; } = [];

        public List<MenuRect> Rows { get; } = [];

        public List<MenuRect> Rules { get; } = [];

        // The silver rule under a heading, centred on centreX with its middle line on centreY.
        public void Rule(float centreX, float centreY) =>
            Rules.Add(new MenuRect(centreX - (RuleWidth / 2), centreY - (RuleThickness / 2f), RuleWidth, RuleThickness));

        public void Text(string text, int x, int top, int scale, MenuTextColor color) =>
            Texts.Add(new MenuText(text, x, top, scale, color));

        // A text centred on centreX (whole pixels), its capitals' top at top.
        public void Centred(string text, float centreX, float top, int scale, MenuTextColor color) =>
            Text(text, (int)MathF.Round(centreX - (layout._width(text, scale) / 2f)), (int)MathF.Round(top), scale, color);

        public MenuPicture Build() => new(Panels, Cursors, Sliders, Tabs, Texts, Rows) { Rules = Rules };
    }
}
