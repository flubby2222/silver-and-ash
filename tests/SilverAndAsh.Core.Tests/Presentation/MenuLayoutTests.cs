using System.Buffers.Binary;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Where the menus draw what (issue #371): the approved design "C2 Slim" (854 x 480), kept whole and in the middle on
/// every window shape, built from the parts of <c>assets/menu/menu_parts.png</c>.
/// </summary>
public class MenuLayoutTests
{
    private static readonly MenuParts Parts =
        MenuParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/menu/menu_parts.json")));

    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private static readonly HudLayout HudLayout = new(
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), Font);

    private static readonly MenuLayout Layout = MenuLayout.For(Font, HudLayout);

    /// <summary>16:9 (the photo window), 16:10, 21:9, 32:9, 4:3, 5:4, a large 16:9 and one dragged upright.</summary>
    public static TheoryData<int, int> Windows => new()
    {
        { 854, 480 }, { 1280, 800 }, { 2240, 960 }, { 3840, 1080 }, { 1024, 768 }, { 1280, 1024 }, { 1920, 1080 }, { 600, 900 },
        { 800, 600 }, { 1280, 720 },
    };

    private static IEnumerable<WeaponKind> AllWeapons => Enum.GetValues<WeaponKind>();

    // ---------------------------------------------------------------- the parts

    [Fact]
    public void The_table_matches_the_parts_picture()
    {
        var png = File.ReadAllBytes(RepositoryFiles.Find("assets/menu/" + Parts.Image));
        var width = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4));
        var atlas = new MenuRect(0, 0, width, height);

        // Eleven before the two tabs of the settings (issue #1805).
        Assert.Equal(13, Parts.All.Count);
        foreach (var part in Parts.All)
        {
            Assert.True(atlas.Encloses(part.Source), $"{part.Name} lies outside the picture");
            Assert.All(Parts.All.Where(other => other.Name != part.Name),
                other => Assert.False(part.Source.Overlaps(other.Source), $"{part.Name} overlaps {other.Name}"));
        }
    }

    [Fact]
    public void The_layout_uses_the_shapes_the_parts_were_drawn_for()
    {
        Assert.Equal(MenuLayout.TabShapes, Parts.TabShapes);
        Assert.Equal(MenuLayout.SliderLeft, Parts.SliderLeft);
        Assert.Equal(MenuLayout.SliderRight, Parts.SliderRight);
        Assert.Equal(MenuLayout.CursorHeight, Parts.CursorShape.Height);
        Assert.Equal(Parts["slider_empty"].Width, Parts["slider_full"].Width);
        Assert.Equal(Parts["slider_empty"].Height, Parts["slider_full"].Height);
    }

    [Theory]
    [InlineData(307, 204, 240, 196)]
    [InlineData(200, 88, 454, 336)]
    [InlineData(40, 62, 774, 390)]
    [InlineData(12.5f, 30, 17, 17)]
    public void A_stretched_panel_covers_its_place_exactly_and_keeps_its_corners(float x, float y, float width, float height)
    {
        var panel = new MenuRect(x, y, width, height);
        var pieces = Parts.Panel(panel);
        var part = Parts["panel"];
        var target = new MenuRect(
            x + (part.LayoutX - Parts.PanelShape.X), y + (part.LayoutY - Parts.PanelShape.Y),
            part.Width + (width - Parts.PanelShape.Width), part.Height + (height - Parts.PanelShape.Height));

        Assert.Equal(9, pieces.Count);
        Assert.Equal(target.Width * target.Height, pieces.Sum(piece => piece.Target.Width * piece.Target.Height), 2);
        Assert.All(pieces, piece => Assert.True(target.Encloses(piece.Target), $"{piece.Target} sticks out of {target}"));
        Assert.All(pieces, piece => Assert.True(part.Source.Encloses(piece.Source), $"{piece.Source} is not part of the panel"));
        for (var i = 0; i < pieces.Count; i++)
        {
            for (var j = i + 1; j < pieces.Count; j++)
            {
                Assert.False(pieces[i].Target.Overlaps(pieces[j].Target), $"pieces {i} and {j} overlap");
            }
        }

        foreach (var corner in new[] { pieces[0], pieces[2], pieces[6], pieces[8] })
        {
            Assert.Equal(corner.Source.Width, corner.Target.Width);
            Assert.Equal(corner.Source.Height, corner.Target.Height);
        }
    }

    [Fact]
    public void The_panel_at_its_own_size_is_drawn_one_to_one()
    {
        var pieces = Parts.Panel(Parts.PanelShape);

        Assert.All(pieces, piece => Assert.Equal(piece.Source with { X = 0, Y = 0 }, piece.Target with { X = 0, Y = 0 }));
        Assert.Equal(new Vector2(Parts["panel"].LayoutX, Parts["panel"].LayoutY), new Vector2(pieces[0].Target.X, pieces[0].Target.Y));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_stretched_cursor_keeps_its_points(bool small)
    {
        var row = new MenuRect(214, 108, 426, small ? 30 : 36);
        var pieces = Parts.Cursor(row, small);
        var part = Parts[small ? "cursor_small" : "cursor"];

        Assert.Equal(3, pieces.Count);
        Assert.Equal(pieces[0].Source.Width, pieces[0].Target.Width);
        Assert.Equal(pieces[2].Source.Width, pieces[2].Target.Width);
        Assert.Equal(pieces[0].Target.Right, pieces[1].Target.X);
        Assert.Equal(pieces[1].Target.Right, pieces[2].Target.X);
        Assert.Equal(part.Width + (row.Width - (small ? Parts.CursorSmallShape : Parts.CursorShape).Width),
            pieces.Sum(piece => piece.Target.Width), 3);
    }

    [Fact]
    public void A_panel_too_small_for_its_corners_is_refused() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Parts.Panel(new MenuRect(0, 0, 4, 4)));

    [Fact]
    public void The_gable_sits_over_the_middle_of_the_panel_as_in_the_design()
    {
        var gable = Parts.Gable(new MenuRect(307, 204, 240, 196));

        Assert.Equal(Parts["gable"].LayoutX, gable.Target.X);
        Assert.Equal(Parts["gable"].LayoutY, gable.Target.Y);
        Assert.Equal(427f, gable.Target.CentreX, 0);
    }

    [Theory]
    [InlineData(208)] // the question before quitting
    [InlineData(454)] // the settings
    public void The_gable_sits_over_the_middle_of_a_panel_of_any_width(int width)
    {
        var panel = new MenuRect(100, 150, width, 190);

        Assert.Equal(panel.CentreX, Parts.Gable(panel).Target.CentreX, 0);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.25f)]
    [InlineData(0.5f)]
    [InlineData(1f)]
    public void A_slider_is_filled_up_to_its_value_and_the_knob_sits_on_it(float fraction)
    {
        var slider = Parts.Slider(420, 138, fraction);
        var edge = 420 + (160 * fraction);

        Assert.Equal(edge, slider.EdgeX, 3);
        Assert.Equal(MathF.Round(edge) + 0.5f, slider.Knob.Target.CentreX, 3);
        if (fraction == 0f)
        {
            Assert.Null(slider.Full);
        }
        else
        {
            var full = slider.Full!.Value;
            Assert.Equal(full.Source.Width, full.Target.Width);
            Assert.Equal(fraction == 1f ? Parts["slider_full"].Width : MathF.Round(edge) - full.Target.X, full.Target.Width, 3);
        }
    }

    [Fact]
    public void The_knob_at_half_sits_where_the_design_drew_it()
    {
        var knob = Parts.Slider(420, 138, 0.5f).Knob;

        Assert.Equal(new MenuRect(Parts["knob"].LayoutX, Parts["knob"].LayoutY, Parts["knob"].Width, Parts["knob"].Height), knob.Target);
    }

    // ---------------------------------------------------------------- the canvas

    [Theory]
    [InlineData(854, 480, 854, 480, 0, 0, 1f)]
    [InlineData(1920, 1080, 1920 / 2.25f, 480, 0, 0, 2.25f)]
    [InlineData(1280, 800, 768, 480, -43, 0, 1280 / 768f)]
    [InlineData(1280, 1024, 768, 614, -43, 67, 1280 / 768f)]
    [InlineData(2240, 960, 1120, 480, 133, 0, 2f)]
    public void The_canvas_follows_the_picture_and_keeps_the_design_in_its_middle(
        int windowWidth, int windowHeight, float width, int height, int offsetX, int offsetY, float scale)
    {
        var canvas = MenuCanvas.For(windowWidth, windowHeight);

        Assert.Equal(MathF.Round(width / 2f) * 2f, canvas.Width);
        Assert.Equal(height, canvas.Height);
        Assert.Equal((canvas.Width - 854) / 2, canvas.OffsetX);
        Assert.Equal(offsetY, canvas.OffsetY);
        Assert.Equal(scale, canvas.Scale, 2);
        if (canvas.Width == 768)
        {
            Assert.Equal(offsetX, canvas.OffsetX);
        }
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void A_window_point_turns_into_the_canvas_point_under_it(int windowWidth, int windowHeight)
    {
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var point = new Vector2(123, 45);
        var window = new Vector2(canvas.Screen.X + (point.X * canvas.Scale), canvas.ToWindowY(point.Y));

        var back = canvas.ToCanvas(window);

        Assert.Equal(point.X, back.X, 2);
        Assert.Equal(point.Y, back.Y, 2);
    }

    [Fact]
    public void A_minimised_window_points_at_nothing()
    {
        var canvas = MenuCanvas.For(0, 0);
        var point = canvas.ToCanvas(new Vector2(10, 10));

        Assert.True(float.IsNaN(point.X) && float.IsNaN(point.Y));
        Assert.DoesNotContain(Layout.Title(canvas, 0, "1.0").Rows, row => row.Contains(point));
    }

    // ---------------------------------------------------------------- the screens

    public static TheoryData<string, int, int> ScreensAndWindows
    {
        get
        {
            var data = new TheoryData<string, int, int>();
            foreach (var screen in new[] { "title", "pause", "quit", "settings", "settings-full", "settings-audio", "settings-controls", "map", "equipment" })
            {
                foreach (var (width, height) in new[] { (854, 480), (1280, 800), (2240, 960), (3840, 1080), (1280, 1024), (600, 900) })
                {
                    data.Add(screen, width, height);
                }
            }

            return data;
        }
    }

    private static MenuPicture Screen(string name, MenuCanvas canvas, int selected = 0) => name switch
    {
        "title" => Layout.Title(canvas, selected, "0.9.0-dev+4f2a1c3"),
        "pause" => Layout.Pause(canvas, selected),
        "quit" => Layout.Quit(canvas, selected),
        "settings" => Layout.Settings(canvas, selected, new GameSettings()),
        // The three pages (issue #1805), each with its widest values among what is checked.
        "settings-full" => Layout.Settings(canvas, MenuLayout.SettingsLabels.ToList().IndexOf("Display"),
            new GameSettings { FullScreen = true, ClipWithoutHud = true }),
        "settings-audio" => Layout.Settings(canvas, MenuLayout.SettingsLabels.ToList().IndexOf("Master volume"),
            new GameSettings { MasterVolume = 1f, EffectsVolume = 1f, AmbienceVolume = 1f }),
        "settings-controls" => Layout.Settings(canvas, MenuLayout.SettingsLabels.ToList().IndexOf("Mouse sensitivity"),
            new GameSettings { MouseSensitivity = GameSettings.MaxMouseSensitivity }),
        "map" => Layout.Map(canvas).Frame,
        _ => Layout.Equipment(canvas).Frame,
    };

    [Fact]
    public void The_screens_checked_for_overlaps_show_the_display_setting_too()
    {
        var picture = Screen("settings-full", MenuCanvas.For(854, 480));

        Assert.Contains(picture.Texts, text => text.Text == "Display");
    }

    [Theory]
    [MemberData(nameof(ScreensAndWindows))]
    public void Everything_of_a_screen_lies_on_the_canvas(string screen, int windowWidth, int windowHeight)
    {
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var picture = Screen(screen, canvas);

        Assert.All(picture.Panels, panel => Assert.True(canvas.Bounds.Encloses(Outline(panel)), $"panel {panel} leaves the canvas"));
        Assert.All(picture.Texts, text => Assert.True(canvas.Bounds.Encloses(Layout.Bounds(text)), $"'{text.Text}' leaves the canvas"));
        Assert.All(picture.Tabs, tab => Assert.True(canvas.Bounds.Encloses(Parts.Tab(tab.Index, tab.Open, tab.Left, tab.Top).Target),
            $"tab {tab.Index} leaves the canvas"));
    }

    [Theory]
    [MemberData(nameof(ScreensAndWindows))]
    public void Entries_lie_in_their_panel_one_under_the_other(string screen, int windowWidth, int windowHeight)
    {
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var picture = Screen(screen, canvas);

        foreach (var row in picture.Rows)
        {
            Assert.Contains(picture.Panels, panel => panel.Rect.Encloses(row));
        }

        for (var i = 1; i < picture.Rows.Count; i++)
        {
            Assert.True(picture.Rows[i - 1].Bottom <= picture.Rows[i].Y, $"rows {i - 1} and {i} overlap");
        }
    }

    [Theory]
    [MemberData(nameof(ScreensAndWindows))]
    public void Entries_keep_air_between_them(string screen, int windowWidth, int windowHeight)
    {
        var picture = Screen(screen, MenuCanvas.For(windowWidth, windowHeight));

        for (var i = 1; i < picture.Rows.Count; i++)
        {
            Assert.True(picture.Rows[i].Y - picture.Rows[i - 1].Bottom >= MinRowGap,
                $"rows {i - 1} and {i} are only {picture.Rows[i].Y - picture.Rows[i - 1].Bottom} px apart");
        }
    }

    [Theory]
    [MemberData(nameof(ScreensAndWindows))]
    public void A_screen_keeps_to_the_middle_of_the_canvas_as_in_the_design(string screen, int windowWidth, int windowHeight)
    {
        // The design is 854 x 480; on any other canvas the whole screen moves with it into the middle - on a tall
        // canvas (5:4, a window dragged upright) down by OffsetY, on a wide one sideways.
        var design = MenuCanvas.For(MenuCanvas.DesignWidth, MenuCanvas.DesignHeight);
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var expected = Hull(screen, design);
        var actual = Hull(screen, canvas);

        var shiftX = (actual.CentreX - (canvas.Width / 2f)) - (expected.CentreX - (design.Width / 2f));
        var shiftY = (actual.CentreY - canvas.OffsetY) - (expected.CentreY - design.OffsetY);
        var page = screen is "map" or "equipment";
        if (page && windowWidth == 1280 && windowHeight == 800)
        {
            // Issue #1261, "Bewusst geänderte Regeln": on 16:10 the pages begin under the hint "[X] to level up" (#387)
            // instead of in the middle. The tabs and the map's hint move down by 39 px; the equipment panel keeps its
            // bottom edge, so the middle of that page moves by half as much.
            Assert.Equal(screen == "map" ? 39f : 19.5f, shiftY, 1.5f);
        }
        else
        {
            Assert.True(MathF.Abs(shiftY) <= 1.5f, $"{screen} sits {shiftY} px off the middle upright ({actual} on {canvas.Width} x {canvas.Height})");
        }

        if (page)
        {
            // Since issue #390 both pages leave the frame of values free (since #1261 it stands at the right edge):
            // sideways they fill the room left of it - tested in The_pages_stand_left_of_the_frame_of_values.
            return;
        }

        Assert.True(MathF.Abs(shiftX) <= 1.5f, $"{screen} sits {shiftX} px off the middle sideways ({actual} on {canvas.Width} x {canvas.Height})");
    }

    [Theory]
    [MemberData(nameof(ScreensAndWindows))]
    public void No_two_texts_run_into_each_other(string screen, int windowWidth, int windowHeight)
    {
        var picture = Screen(screen, MenuCanvas.For(windowWidth, windowHeight));
        var bounds = picture.Texts.Select(Layout.Bounds).ToArray();

        for (var i = 0; i < bounds.Length; i++)
        {
            for (var j = i + 1; j < bounds.Length; j++)
            {
                Assert.False(bounds[i].Overlaps(bounds[j]), $"'{picture.Texts[i].Text}' runs into '{picture.Texts[j].Text}'");
            }
        }
    }

    [Theory]
    [InlineData("title", 3)]
    [InlineData("pause", 4)]
    [InlineData("quit", 2)]
    [InlineData("settings", 14)] // every entry with "Back"; issue #1805: "Minimap" is new, and the settings have pages
    public void Only_the_selected_entry_is_gold_and_in_the_cursor(string screen, int rows)
    {
        var canvas = MenuCanvas.For(854, 480);
        for (var selected = 0; selected < rows; selected++)
        {
            var picture = Screen(screen, canvas, selected);
            var row = picture.RowOf(selected);

            // The settings show the page of the selected entry: its rows and "Back" (issue #1805).
            var expected = screen == "settings"
                ? SettingsRows.Pages[SettingsRows.PageOf(selected)].Rows.Count + 1
                : rows;
            Assert.Equal(expected, picture.Rows.Count);
            Assert.Contains(picture.Cursors, cursor => !cursor.Small && cursor.Rect == row);
            Assert.Single(picture.Cursors, cursor => !cursor.Small);
            var inRows = picture.Texts.Where(text => picture.Rows.Any(other => other.Encloses(Layout.Bounds(text)))).ToArray();
            var label = inRows.Where(text => row.Encloses(Layout.Bounds(text))).MinBy(text => text.X)!;
            Assert.Equal(MenuTextColor.Selected, label.Color);

            // Elsewhere only the display in use is gold (it has its own small cursor).
            Assert.All(inRows.Where(text => text.Color == MenuTextColor.Selected && !row.Encloses(Layout.Bounds(text))),
                text => Assert.Equal("Window", text.Text));
            Assert.All(picture.Rows.Where(other => other != row), other => Assert.DoesNotContain(inRows,
                text => text.Text != "Window" && text.Color == MenuTextColor.Selected && other.Encloses(Layout.Bounds(text))));
        }
    }

    [Fact]
    public void The_title_column_matches_the_design()
    {
        var picture = Layout.Title(MenuCanvas.For(854, 480), 0, "1.0");

        Assert.Equal(new MenuRect(307, 204, 240, 196), picture.Panels.Single().Rect);
        Assert.Equal([new MenuRect(323, 222, 208, 36), new MenuRect(323, 284, 208, 36), new MenuRect(323, 346, 208, 36)], picture.Rows);
        var start = picture.Texts.Single(text => text.Text == "Start");
        Assert.Equal(233, start.Top);
        Assert.Equal(2, start.Scale);
    }

    [Fact]
    public void The_title_screen_shows_only_the_name_the_entries_and_the_version()
    {
        // Issue #432: the line "a hunt in the catacombs" under the name is gone.
        var picture = Layout.Title(MenuCanvas.For(854, 480), 0, "1.0");

        Assert.Equal(["Quit", "Settings", "Silver & Ash", "Start", "v1.0"],
            picture.Texts.Select(text => text.Text).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Every_settings_label_ends_before_its_slider_and_every_value_after_it()
    {
        var canvas = MenuCanvas.For(854, 480);
        var settings = new GameSettings { MouseSensitivity = GameSettings.MaxMouseSensitivity, MasterVolume = 1f, EffectsVolume = 1f, AmbienceVolume = 1f };
        // All three pages: two sliders in "Gameplay", three in "Audio", one in "Controls" (issue #1805).
        foreach (var (selected, sliders) in new[]
            { (0, 2), (MenuLayout.SettingsLabels.ToList().IndexOf("Master volume"), 3), (MenuLayout.SettingsLabels.ToList().IndexOf("Mouse sensitivity"), 1) })
        {
            var picture = Layout.Settings(canvas, selected, settings);

            Assert.Equal(sliders, picture.Sliders.Count);
            foreach (var slider in picture.Sliders)
            {
                var row = picture.Rows.Single(r => r.Y <= slider.CentreY && slider.CentreY < r.Bottom);
                var texts = picture.Texts.Where(text => row.Encloses(Layout.Bounds(text))).Select(Layout.Bounds).ToArray();
                Assert.Equal(2, texts.Length);
                Assert.True(texts[0].Right + 8 <= slider.Left, "label runs into the slider");
                var knobAtFull = Parts.Slider(slider.Left, slider.CentreY, 1f).Knob.Target;
                Assert.True(texts[1].X >= knobAtFull.Right + 4, "value runs into the knob at full value");
                // The cursor narrows to its point over the last 18 px of the row (as in the design: values end at 622, the row at 640).
                Assert.True(texts[1].Right <= row.Right - 17, "value runs into the cursor's point");
            }
        }
    }

    [Theory]
    [InlineData(false, "Window")]
    [InlineData(true, "Full screen")]
    public void The_small_cursor_frames_the_display_in_use(bool fullScreen, string inUse)
    {
        // The display closes the page "Gameplay" (issue #1805).
        var display = MenuLayout.SettingsLabels.ToList().IndexOf("Display");
        var picture = Layout.Settings(MenuCanvas.For(854, 480), display, new GameSettings { FullScreen = fullScreen });
        var small = Assert.Single(picture.Cursors, cursor => cursor.Small);
        var text = picture.Texts.Single(t => t.Text == inUse);

        Assert.True(small.Rect.Encloses(Layout.Bounds(text)));
        Assert.Equal(MenuTextColor.Selected, text.Color);
        Assert.False(small.Rect.Overlaps(Layout.Bounds(picture.Texts.Single(t => t.Text == (fullScreen ? "Window" : "Full screen")))));
    }

    [Theory]
    [InlineData(true, "On")]
    [InlineData(false, "Off")]
    public void The_enemy_health_bars_row_shows_on_or_off_without_a_slider_or_a_small_cursor(bool on, string shown)
    {
        var picture = Layout.Settings(MenuCanvas.For(854, 480), MenuLayout.HealthBarsRow, new GameSettings { EnemyHealthBars = on });
        // Since issue #1038 there is a second On/Off row (the clip recorder), so only this row's texts are looked at.
        var row = picture.Rows[MenuLayout.HealthBarsRow];
        var texts = picture.Texts.Where(t => row.Encloses(Layout.Bounds(t))).ToArray();
        Assert.Equal(["Enemy health bars", shown], texts.Select(t => t.Text));
        Assert.Equal(texts[0].Top, texts[1].Top);
        Assert.Equal(MenuTextColor.Selected, texts[0].Color);
        Assert.Equal(2, picture.Sliders.Count);
        Assert.DoesNotContain(picture.Sliders, slider => slider.Row == MenuLayout.HealthBarsRow);
        // The one small cursor frames the display (on the same page, issue #1805), not this row.
        Assert.False(Assert.Single(picture.Cursors, cursor => cursor.Small).Rect.Overlaps(row));
    }

    [Theory]
    [InlineData(true, "On")]
    [InlineData(false, "Off")]
    public void The_clip_recorder_row_shows_on_or_off(bool on, string shown)
    {
        var picture = Layout.Settings(MenuCanvas.For(854, 480), MenuLayout.ClipRecorderRow, new GameSettings { RecordClips = on });
        var row = picture.RowOf(MenuLayout.ClipRecorderRow);
        var texts = picture.Texts.Where(t => row.Encloses(Layout.Bounds(t))).ToArray();

        // The label names the key (issue #1038).
        Assert.Equal(["Clip recorder (F9)", shown], texts.Select(t => t.Text));
        Assert.Equal(texts[0].Top, texts[1].Top);
        Assert.Equal(MenuTextColor.Selected, texts[0].Color);
        // It stands on the page "Gameplay", which the settings open with (issue #1805).
        Assert.Equal(SettingsRows.EntriesOf(0), picture.RowEntries);
        Assert.Equal(2, picture.Sliders.Count);
    }

    // Issue #1040: the third value of the same row. The row is lit and not, on the windows 640 x 360 and 854 x 480 and on the
    // narrowest and the widest screen.
    [Theory]
    [InlineData(640, 360)]
    [InlineData(854, 480)]
    [InlineData(600, 900)]
    [InlineData(3840, 1080)]
    public void The_clip_recorder_value_without_hud_fits_beside_its_label(int windowWidth, int windowHeight)
    {
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var settings = new GameSettings { ClipWithoutHud = true };
        foreach (var selected in new[] { MenuLayout.ClipRecorderRow, MenuLayout.RotatingMinimapRow })
        {
            // Both rows stand on the same page, so the row is in view while the other one is lit too (issue #1463).
            var picture = Layout.Settings(canvas, selected, settings);
            var row = picture.RowOf(MenuLayout.ClipRecorderRow);
            var texts = picture.Texts.Where(t => row.Encloses(Layout.Bounds(t))).ToArray();

            Assert.Equal(["Clip recorder (F9)", "No HUD"], texts.Select(t => t.Text));
            var label = Layout.Bounds(texts[0]);
            var value = Layout.Bounds(texts[1]);
            Assert.True(value.X - label.Right >= 8, $"only {value.X - label.Right} px between label and value");
            Assert.True(value.Right <= row.Right, $"the value ends {value.Right - row.Right} px past its row");
        }
    }

    [Theory]
    [InlineData(0.2f, 0f)]
    [InlineData(1f, 0.8f / 2.8f)]
    [InlineData(3f, 1f)]
    public void The_sensitivity_slider_runs_from_the_lowest_to_the_highest_value(float sensitivity, float fraction)
    {
        var row = MenuLayout.SettingsLabels.ToList().IndexOf("Mouse sensitivity");
        var picture = Layout.Settings(MenuCanvas.For(854, 480), row, new GameSettings { MouseSensitivity = sensitivity });

        Assert.Equal(fraction, Assert.Single(picture.Sliders, slider => slider.Row == row).Fraction, 3);
    }

    // ---------------------------------------------------------------- tabs and the equipment page

    [Theory]
    [MemberData(nameof(Windows))]
    public void Tab_labels_fit_their_tabs(int windowWidth, int windowHeight)
    {
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        foreach (var picture in new[] { Layout.Map(canvas).Frame, Layout.Equipment(canvas).Frame })
        {
            Assert.Equal(2, picture.Tabs.Count);
            foreach (var tab in picture.Tabs)
            {
                var outline = MenuLayout.TabOutline(tab.Index, tab.Left, tab.Top);
                var label = picture.Texts.Single(text => text.Text == MenuLayout.TabLabels[tab.Index]);
                var bounds = Layout.Bounds(label);
                Assert.True(bounds.X >= outline.X + 12 && bounds.Right <= outline.Right - 12, $"'{label.Text}' is too wide for its tab");
                Assert.True(outline.Encloses(bounds), $"'{label.Text}' leaves its tab");
                Assert.Equal(tab.Open ? MenuTextColor.Selected : MenuTextColor.Quiet, label.Color);
            }

            Assert.Single(picture.Tabs, tab => tab.Open);
        }
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_tabs_stand_at_the_same_place_on_both_pages(int windowWidth, int windowHeight)
    {
        // Issue #390: turning the page must not move the tabs - each tab covers the same rectangle on both pages, and the
        // mouse clicks it there.
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var map = Layout.Map(canvas).Frame.Tabs;
        var equipment = Layout.Equipment(canvas).Frame.Tabs;

        Assert.Equal(0, map.Single(tab => tab.Open).Index);
        Assert.Equal(1, equipment.Single(tab => tab.Open).Index);
        for (var i = 0; i < MenuLayout.TabLabels.Count; i++)
        {
            var onMap = map.Single(tab => tab.Index == i);
            var onEquipment = equipment.Single(tab => tab.Index == i);
            Assert.Equal((onMap.Left, onMap.Top), (onEquipment.Left, onEquipment.Top));
            Assert.Equal(MenuLayout.TabOutline(i, onMap.Left, onMap.Top), MenuLayout.TabOutline(i, onEquipment.Left, onEquipment.Top));
            Assert.Equal(MenuLayout.TabTarget(canvas, i), MenuLayout.TabOutline(i, onMap.Left, onMap.Top));
        }
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void A_click_on_a_tab_turns_to_its_page(int windowWidth, int windowHeight)
    {
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var map = MenuLayout.TabTarget(canvas, 0);
        var equipment = MenuLayout.TabTarget(canvas, 1);

        Assert.Equal(MenuKey.MapTab, MenuLayout.TabAt(canvas, new Vector2(map.CentreX, map.CentreY)));
        Assert.Equal(MenuKey.EquipmentTab, MenuLayout.TabAt(canvas, new Vector2(equipment.CentreX, equipment.CentreY)));
        Assert.Null(MenuLayout.TabAt(canvas, new Vector2(map.CentreX, map.Bottom + 4)));
        Assert.Null(MenuLayout.TabAt(canvas, new Vector2(float.NaN, float.NaN)));
        Assert.False(map.Overlaps(equipment));
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_map_lies_under_the_tabs_and_the_hint(int windowWidth, int windowHeight)
    {
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var page = Layout.Map(canvas);
        var hint = page.Frame.Texts.Single(text => text.Text == MenuLayout.MapHint);

        Assert.True(canvas.Bounds.Encloses(page.MapArea), $"{page.MapArea} leaves the canvas");
        Assert.True(page.MapArea.Width > 300 && page.MapArea.Height > 250, $"{page.MapArea} is too small for a map");
        Assert.True(page.MapArea.Y >= Layout.Bounds(hint).Bottom + 4, "the map runs into the hint");
        Assert.All(page.Frame.Tabs, tab => Assert.True(Parts.Tab(tab.Index, tab.Open, tab.Left, tab.Top).Target.Bottom <= Layout.Bounds(hint).Y,
            $"tab {tab.Index} runs into the hint"));
    }

    // ---------------------------------------------------------------- the frame of values (issue #390)

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_frame_of_values_lies_under_the_experience_zone_and_off_the_hud(int windowWidth, int windowHeight)
    {
        // The HUD stays visible behind the menu: the frame of values starts under the level, the experience bar, the
        // waiting boon and the yellow hint to level up under them (top left), and touches no other part of the HUD
        // either - with everything shown at its widest.
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var hud = HudLayout.Arrange(BusyHud(), "Picked up Hunter's Eye", new HudCanvas(canvas.Width, canvas.Height));
        var frame = WidestSheet(canvas).Frame;
        string[] zone = ["frame_shield", "frame_badge", "frame_life", "life_frame_end", "frame_level", "frame_xp", "xp_empty", "xp_full",
            "frame_skill_0", "frame_skill_1", "icon_skillpoint"];

        var zoneParts = hud.Parts.Where(part => zone.Contains(part.Name)).ToList();
        var hint = Assert.Single(hud.Texts, text => text.Text == HudLayout.LevelUpHint);
        Assert.Contains(zoneParts, part => part.Name == "icon_skillpoint");
        Assert.All(zoneParts, part => Assert.True(frame.Y >= HudLayout.Bounds(part).Y + HudLayout.Bounds(part).Height,
            $"the frame of values starts above the end of {part.Name}"));
        Assert.True(frame.Y >= HudLayout.Bounds(hint).Y + HudLayout.Bounds(hint).Height + HudLayout.Spacing,
            $"the frame of values starts less than the spacing under '{hint.Text}'");
        Assert.All(hud.Parts, part => Assert.False(frame.Overlaps(ToMenu(HudLayout.Bounds(part))), $"the frame of values covers {part.Name}"));
        Assert.All(hud.Texts, text => Assert.False(frame.Overlaps(ToMenu(HudLayout.Bounds(text))), $"the frame of values covers '{text.Text}'"));
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_frame_of_values_stands_at_the_right_edge(int windowWidth, int windowHeight)
    {
        // Issue #1261.
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var frame = WidestSheet(canvas).Frame;

        Assert.Equal(canvas.Width - MenuLayout.SheetMargin, frame.Right);
        Assert.True(canvas.Bounds.Encloses(frame));
        Assert.True(Layout.Map(canvas).MapArea.Right <= frame.X - 4, "the map stands left of the frame of values");

        // Issue #1632, rule 1: on the equipment page the values lie in the board, at its right.
        var equipment = Layout.Equipment(canvas);
        var board = equipment.Frame.Panels.Single().Rect;
        Assert.Equal(canvas.Width - board.X, board.Right);
        Assert.All(InventoryValues(equipment), text =>
        {
            Assert.True(board.Encloses(Layout.Bounds(text)), $"'{text.Text}' leaves the board");
            Assert.True(Layout.Bounds(text).X >= equipment.Window.Right, $"'{text.Text}' stands left of the right column");
        });
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_pages_stay_off_the_top_of_the_hud(int windowWidth, int windowHeight)
    {
        // Issue #1261: with the frame of values gone from the left, the pages may reach there - but not onto the level,
        // the life and experience bars, the waiting boon, the hint to level up (#387) or the silver and keys. The boss
        // frame at the top middle and the bottom HUD lie behind the menu pages.
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var readout = BusyHud() with { MaxLife = 400, SkillPoints = 9, Boss = null };
        var hud = HudLayout.Arrange(readout, null, new HudCanvas(canvas.Width, canvas.Height));
        var top = hud.Parts.Select(part => (What: part.Name, Rect: ToMenu(HudLayout.Bounds(part))))
            .Concat(hud.Texts.Select(text => (What: text.Text, Rect: ToMenu(HudLayout.Bounds(text)))))
            .Where(thing => thing.Rect.Y < canvas.Height / 2f && thing.What != "crosshair")
            .ToList();
        var map = Layout.Map(canvas);
        var equipment = Layout.Equipment(canvas);
        var pages = new List<MenuRect> { map.MapArea, equipment.Frame.Panels.Single().Rect };
        pages.AddRange(map.Frame.Tabs.Concat(equipment.Frame.Tabs).Select(tab => Parts.Tab(tab.Index, tab.Open, tab.Left, tab.Top).Target));
        pages.AddRange(map.Frame.Texts.Concat(equipment.Frame.Texts).Select(Layout.Bounds));

        Assert.Contains(top, thing => thing.What == "icon_skillpoint");
        Assert.Contains(top, thing => thing.What == HudLayout.LevelUpHint);
        Assert.All(pages, rect => Assert.True(canvas.Bounds.Encloses(rect), $"{rect} leaves the canvas"));
        Assert.All(top, thing => Assert.All(pages, rect =>
            Assert.False(rect.Overlaps(thing.Rect), $"the page {rect} covers '{thing.What}' {thing.Rect}")));
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_pickup_message_stays_off_an_open_page_and_off_the_rest_of_the_hud(int windowWidth, int windowHeight)
    {
        // Issue #1261: the pages moved to the left, over the corner the toast keeps. With a page open every message the
        // game can show stands elsewhere - clear of the open page and all of the HUD, lower half too. Issue #1632,
        // rule 2: with the inventory open it stands under the board, so each page is checked with what is open with it.
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var hudCanvas = new HudCanvas(canvas.Width, canvas.Height);
        var open = BusyHud() with { MaxLife = 400, SkillPoints = 9, Boss = null, IsMenuPageOpen = true };
        var map = Layout.Map(canvas);
        var equipment = Layout.Equipment(canvas);
        var mapPages = new List<MenuRect> { map.MapArea, WidestSheet(canvas).Frame };
        mapPages.AddRange(map.Frame.Tabs.Select(tab => Parts.Tab(tab.Index, tab.Open, tab.Left, tab.Top).Target));
        mapPages.AddRange(map.Frame.Texts.Select(Layout.Bounds));
        var board = new List<MenuRect> { equipment.Frame.Panels.Single().Rect };
        board.AddRange(equipment.Frame.Tabs.Select(tab => Parts.Tab(tab.Index, tab.Open, tab.Left, tab.Top).Target));
        board.AddRange(equipment.Frame.Texts.Select(Layout.Bounds));
        board.AddRange(InventoryValues(equipment).Select(Layout.Bounds));

        foreach (var (readout, pages) in new[] { (open, mapPages), (open with { IsInventoryOpen = true }, board) })
        {
            var bare = HudLayout.Arrange(readout, null, hudCanvas);
            var others = bare.Parts.Where(part => part.Name != "crosshair").Select(part => (What: part.Name, Rect: ToMenu(HudLayout.Bounds(part))))
                .Concat(bare.Texts.Select(text => (What: text.Text, Rect: ToMenu(HudLayout.Bounds(text)))))
                .ToList();

            Assert.All(PickupToast.AllTexts(), toast =>
            {
                var hud = HudLayout.Arrange(readout, toast, hudCanvas);
                var message = hud.Parts.Except(bare.Parts).Select(part => ToMenu(HudLayout.Bounds(part)))
                    .Concat(hud.Texts.Except(bare.Texts).Select(text => ToMenu(HudLayout.Bounds(text))))
                    .ToList();

                Assert.Equal(3, message.Count); // the frame, the eye and the words
                Assert.All(message, rect =>
                {
                    Assert.True(canvas.Bounds.Encloses(rect), $"'{toast}' {rect} leaves the canvas");
                    Assert.All(pages, page => Assert.False(page.Overlaps(rect), $"'{toast}' {rect} lies on the page {page}"));
                    Assert.All(others, thing =>
                        Assert.False(thing.Rect.Overlaps(rect), $"'{toast}' {rect} lies on '{thing.What}' {thing.Rect}"));
                });
            });
        }
    }

    [Fact]
    public void The_settings_hint_stays_off_the_hud_at_720p()
    {
        // The HUD stays visible behind the menu; the line under the settings panel must not lie on its bottom bar.
        var canvas = MenuCanvas.For(1280, 720);
        var hud = HudLayout.Arrange(BusyHud(), null, new HudCanvas(canvas.Width, canvas.Height));
        var hint = Layout.Bounds(Assert.Single(Layout.Settings(canvas, 0, new GameSettings()).Texts,
            text => text.Text.StartsWith("Left/Right", StringComparison.Ordinal)));

        Assert.All(hud.Parts, part => Assert.False(hint.Overlaps(ToMenu(HudLayout.Bounds(part))), $"the hint lies on {part.Name}"));
        Assert.All(hud.Texts, text => Assert.False(hint.Overlaps(ToMenu(HudLayout.Bounds(text))), $"the hint lies on '{text.Text}'"));
    }

    [Fact]
    public void The_frame_of_values_holds_the_widest_lines_and_its_texts_keep_apart()
    {
        var canvas = MenuCanvas.For(854, 480);
        foreach (var sheet in new[] { WidestSheet(canvas), Layout.Sheet(canvas, SheetLines(8), []) })
        {
            var bounds = sheet.Texts.Select(Layout.Bounds).ToArray();
            Assert.All(bounds, text => Assert.True(Inset(sheet.Frame, 2).Encloses(text), $"{text} leaves the frame {sheet.Frame}"));
            for (var i = 0; i < bounds.Length; i++)
            {
                Assert.All(bounds.Skip(i + 1), other => Assert.False(bounds[i].Overlaps(other), $"'{sheet.Texts[i].Text}' runs into another text"));
            }
        }

        Assert.Contains(Layout.Sheet(canvas, SheetLines(8), []).Texts, text => text.Text == "No boons yet");
    }

    [Fact]
    public void The_frame_of_values_holds_a_real_players_lines()
    {
        var world = new GameWorld(LevelParser.Parse("P"));
        var canvas = MenuCanvas.For(854, 480);
        var sheet = Layout.Sheet(canvas, CharacterSheet.Stats(world, world.Player), CharacterSheet.Boons(world.Player, world.Balance.Boons));

        Assert.Equal(MenuLayout.SheetWidth, sheet.Frame.Width);
        Assert.All(sheet.Texts, text => Assert.True(sheet.Frame.Encloses(Layout.Bounds(text)), $"'{text.Text}' leaves the frame"));
        Assert.All(sheet.Texts.Where(text => text.Scale == 1), text => Assert.NotEqual(MenuTextColor.Selected, text.Color));
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_pages_stand_left_of_the_frame_of_values(int windowWidth, int windowHeight)
    {
        // Issue #1261, "Bewusst geänderte Regeln": the pages used to stand right of the values, now they stand left of
        // them, and the frame of values stands at the right edge.
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var frame = WidestSheet(canvas).Frame;
        var map = Layout.Map(canvas);
        var equipment = Layout.Equipment(canvas);
        var taken = new List<MenuRect> { map.MapArea };
        taken.AddRange(map.Frame.Tabs.Select(tab => Parts.Tab(tab.Index, tab.Open, tab.Left, tab.Top).Target));
        taken.AddRange(map.Frame.Texts.Select(Layout.Bounds));

        Assert.All(taken, rect => Assert.True(rect.Right <= frame.X - 4, $"{rect} runs into the frame of values {frame}"));
        Assert.All(taken, rect => Assert.True(canvas.Bounds.Encloses(rect), $"{rect} leaves the canvas"));
        Assert.True(canvas.Bounds.Encloses(frame));

        // Issue #1632, rule 1: the board of the equipment page takes the whole width, the values lie in it.
        var board = equipment.Frame.Panels.Single().Rect;
        var shown = new List<MenuRect> { board };
        shown.AddRange(equipment.Frame.Tabs.Select(tab => Parts.Tab(tab.Index, tab.Open, tab.Left, tab.Top).Target));
        shown.AddRange(equipment.Frame.Texts.Select(Layout.Bounds));
        Assert.All(shown, rect => Assert.True(canvas.Bounds.Encloses(rect), $"{rect} leaves the canvas"));
        Assert.Equal(canvas.Width - board.X, board.Right);
        Assert.All(InventoryValues(equipment), text =>
            Assert.True(board.Encloses(Layout.Bounds(text)), $"'{text.Text}' leaves the board"));
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_equipment_page_keeps_its_boxes_items_and_help_inside_the_panel(int windowWidth, int windowHeight)
    {
        var canvas = MenuCanvas.For(windowWidth, windowHeight);
        var page = Layout.Equipment(canvas);
        var panel = page.Frame.Panels.Single().Rect;
        var boxes = page.Hands.Concat(page.Items).Append(page.Window).ToArray();

        Assert.Equal(1 + Player.RangedSlotCount, page.Hands.Count);
        Assert.Equal(Math.Min(Enum.GetValues<ItemKind>().Length, 8), page.Items.Count);   // #1632 rule 4: eight niches, the rest scrolls
        Assert.All(boxes, box => Assert.True(panel.Encloses(box), $"box {box} leaves the panel"));
        Assert.All(page.Frame.Texts.Where(text => !MenuLayout.TabLabels.Contains(text.Text)),
            text => Assert.True(panel.Encloses(Layout.Bounds(text)), $"'{text.Text}' leaves the panel"));
        for (var i = 0; i < boxes.Length; i++)
        {
            Assert.All(boxes.Skip(i + 1), other => Assert.False(boxes[i].Overlaps(other), $"box {i} overlaps another"));
            Assert.All(page.Frame.Texts, text => Assert.False(boxes[i].Overlaps(Layout.Bounds(text)), $"'{text.Text}' covers box {i}"));
        }
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_equipment_boxes_and_the_heading_of_the_items_keep_air_between_them(int windowWidth, int windowHeight)
    {
        var page = Layout.Equipment(MenuCanvas.For(windowWidth, windowHeight));
        var boxes = page.Hands.Concat(page.Items).ToArray();
        var heading = Layout.Bounds(page.Frame.Texts.Single(text => text.Text == "ITEMS"));

        for (var i = 0; i < boxes.Length; i++)
        {
            Assert.All(boxes.Skip(i + 1), other => Assert.True(Apart(boxes[i], other, MinBoxGap), $"box {i} touches {other}"));
            Assert.True(Apart(heading, boxes[i], MinBoxGap), $"the heading {heading} runs into box {i} {boxes[i]}");
        }

        Assert.True(page.Items[0].Y >= heading.Bottom + MinBoxGap, "the heading stands under the first row of item niches");
    }

    [Fact]
    public void The_equipment_page_fits_the_narrowest_canvas_that_used_to_cut_it_off()
    {
        // Before issue #371 the page was 932 px wide and was cut off in a window 854 x 480 (and at 16:10).
        foreach (var (width, height) in new[] { (854, 480), (768, 480), (1280, 800) })
        {
            var canvas = MenuCanvas.For(width, height);
            var panel = Layout.Equipment(canvas).Frame.Panels.Single().Rect;

            Assert.True(panel.X >= 12 && panel.Right <= canvas.Width - 12, $"{width} x {height}: {panel}");
        }
    }

    [Fact]
    public void Every_weapon_name_and_kind_fits_its_box()
    {
        foreach (var kind in AllWeapons)
        {
            var info = Weapons.Info(kind);
            foreach (var tier in Enum.GetValues<ItemTier>())
            {
                var (window, texts) = WindowOf(info.Name, $"{tier} - {info.Hand}");

                foreach (var text in texts.All)
                {
                    AssertInColumn(window, text);
                }

                Assert.Equal(2, texts.Name.Scale);
                Assert.Null(texts.NameRest);
                Assert.False(Layout.Bounds(texts.Name).Overlaps(Layout.Bounds(texts.Lines[0])));
            }
        }
    }

    // The window in the middle of the equipment page and its texts for a piece with this name and tier line.
    private static (MenuRect Window, WindowTexts Texts) WindowOf(string name, string tierLine)
    {
        var page = Layout.Equipment(MenuCanvas.For(854, 480));
        return (page.Window, Layout.Window(page, new ShrineDetail(Equipment.Of(WeaponKind.Pistol), name, tierLine, [], string.Empty)));
    }

    // Under the window and no wider than it: the column between the two sides of the board.
    private static void AssertInColumn(MenuRect window, MenuText text)
    {
        var rect = Layout.Bounds(text);
        Assert.True(rect.X >= window.X && rect.Right <= window.Right && rect.Y >= window.Bottom, $"'{text.Text}' leaves the window's column: {rect}");
    }

    // Everything the values can show under the item niches at once: an effect on every weapon and every boon.
    private static IReadOnlyList<MenuText> InventoryValues(EquipmentPage page)
    {
        var world = new GameWorld(LevelParser.Parse("P"));
        foreach (var kind in AllWeapons.Where(world.WeaponEffects.CanCarry))
        {
            world.WeaponEffects.Give(kind, StatusKind.CleansingFlame);
        }

        // Both hands with a weapon that carries an effect: the club in the melee hand, the blunderbuss in the second slot.
        world.Player.Equip(1, WeaponKind.Blunderbuss);
        world.Player.EquipMelee(WeaponKind.Club);
        world.Tick(PlayerInput.None with { PressMenu = MenuKey.Equipment });
        world.Tick(PlayerInput.None with { SelectSlot = 1 });
        Assert.Equal(WeaponKind.Club, world.Player.Melee);
        var boons = Enum.GetValues<Boon>().Select(boon => new SheetLine($"{boon} x99", "+999 % damage")).ToList();
        return Layout.Values(page, CharacterSheet.Stats(world, world.Player), boons);
    }

    [Fact]
    public void Every_weapon_name_with_a_status_effect_fits_its_box()
    {
        // Issue #505: the inventory shows the effect after the name ("Blunderbuss - Marked"), written smaller if needed.
        foreach (var kind in AllWeapons)
        {
            var info = Weapons.Info(kind);
            foreach (var effect in WeaponEffects.Choosable)
            {
                var (window, texts) = WindowOf(WeaponEffects.Label(info.Name, effect), $"{ItemTier.Vampiric} - {info.Hand}");
                var bounds = texts.All.Select(Layout.Bounds).ToList();

                // The window's column, under its picture: AssertInColumn encloses the whole text, shadow included.
                Assert.All(texts.All, text => AssertInColumn(window, text));
                for (var a = 0; a < bounds.Count; a++)
                {
                    Assert.All(bounds.Skip(a + 1), other => Assert.False(bounds[a].Overlaps(other), "two texts overlap"));
                }
            }
        }
    }

    [Fact]
    public void A_name_too_long_for_the_box_is_written_smaller()
    {
        var (window, texts) = WindowOf("Consecrated Blunderbuss", "Royal - Ranged");

        // AssertInColumn: the whole name lies within the window's left and right edge and under its picture.
        Assert.Equal(1, texts.Name.Scale);
        AssertInColumn(window, texts.Name);
    }

    [Fact]
    public void An_empty_place_shows_a_dash()
    {
        var texts = Layout.Box(new MenuRect(0, 0, MenuLayout.BoxWidth, MenuLayout.BoxHeight), "2", null, null);

        Assert.Equal("-", texts.Name.Text);
        Assert.Null(texts.Kind);
    }

    // ---------------------------------------------------------------- the box of a weapon with its picture (issue #838)

    /// <summary>Every name a weapon box can show: each weapon plain and with each status effect.</summary>
    private static IEnumerable<string> EveryWeaponLabel => AllWeapons.SelectMany(kind =>
        WeaponEffects.Choosable.Select(effect => WeaponEffects.Label(Weapons.Info(kind).Name, effect))
            .Prepend(Weapons.Info(kind).Name));

    private static IEnumerable<string> EveryKindLine => Enum.GetValues<WeaponHand>().SelectMany(hand =>
        Enum.GetValues<ItemTier>().Select(tier => $"{hand} - {tier}"));

    [Fact]
    public void The_tile_of_a_weapon_box_has_the_size_of_the_picture_and_lies_inside_the_box()
    {
        var page = Layout.Equipment(MenuCanvas.For(854, 480));
        foreach (var place in MenuLayout.Places)
        {
            var box = MenuLayout.NicheOf(page, place);
            var tile = MenuLayout.NichePicture(page, place);
            var width = MenuLayout.HandPictureWidth;

            Assert.Equal(width, tile.Width);
            Assert.Equal(width * 3 / 4, tile.Height);
            Assert.InRange(tile.CentreX - box.CentreX, -1f, 1f);
            Assert.InRange(tile.CentreY - box.CentreY, -1f, 1f);
            Assert.True(box.Encloses(tile));
            Assert.Equal(tile.X, MathF.Floor(tile.X));
            Assert.Equal(tile.Y, MathF.Floor(tile.Y));
        }
    }

    [Fact]
    public void No_text_of_a_weapon_box_touches_the_tile_or_leaves_the_box()
    {
        // Issue #838: in the trial piece "Hunter's Axe" ran into the picture. Every name, plain and with every effect.
        var page = Layout.Equipment(MenuCanvas.For(854, 480));
        var board = page.Frame.Panels.Single().Rect;

        // The one text in a niche is the key of a hand: inside, and clear of the picture.
        foreach (var place in MenuLayout.Places)
        {
            if (MenuLayout.NicheKey(page, place, inUse: true) is { } key)
            {
                var rect = Layout.Bounds(key);
                Assert.True(MenuLayout.NicheOf(page, place).Encloses(rect), $"'{key.Text}' leaves its niche");
                Assert.True(rect.Y >= MenuLayout.NichePicture(page, place).Bottom + MenuLayout.TileGap,
                    $"'{key.Text}' comes closer than {MenuLayout.TileGap} px to the picture: {rect}");
            }
        }

        foreach (var name in EveryWeaponLabel)
        {
            foreach (var kind in EveryKindLine)
            {
                var (window, texts) = WindowOf(name, kind);
                var bounds = texts.All.Select(Layout.Bounds).ToList();

                Assert.All(bounds, rect => Assert.True(board.Encloses(rect), $"'{name}' / '{kind}' leaves the board"));
                Assert.All(bounds, rect => Assert.False(rect.Overlaps(window), $"'{name}' / '{kind}' lies on the picture: {rect}"));
                for (var a = 0; a < bounds.Count; a++)
                {
                    for (var b = a + 1; b < bounds.Count; b++)
                    {
                        Assert.False(bounds[a].Overlaps(bounds[b]), $"'{name}' / '{kind}': two texts overlap");
                    }
                }
            }
        }
    }

    [Fact]
    public void A_kind_line_too_wide_beside_the_tile_keeps_only_its_tier()
    {
        // Issue #1305: "Ranged - Legendary" is wider than the room left of the picture; "Ranged - Vampiric" fits.
        var box = new MenuRect(0, 0, MenuLayout.BoxWidth, MenuLayout.BoxHeight);

        var wide = Layout.WeaponBox(box, "1", "Pistol", "Ranged - Legendary");
        var fitting = Layout.WeaponBox(box, "1", "Pistol", "Ranged - Vampiric");

        Assert.Equal("Legendary", wide.Kind.Text);
        Assert.Equal("Ranged - Vampiric", fitting.Kind.Text);
        Assert.True(Layout.Bounds(wide.Kind).Right <= wide.Tile.X - MenuLayout.TileGap);
    }

    [Fact]
    public void A_kind_line_too_wide_that_starts_with_its_dash_keeps_what_follows()
    {
        // Issue #1305, Stryker: a dash at the very start still counts - the line is cut to what follows it, so neither a
        // dangling " - " nor a line wider than its room is drawn.
        var box = new MenuRect(0, 0, MenuLayout.BoxWidth, MenuLayout.BoxHeight);

        var texts = Layout.WeaponBox(box, "1", "Pistol", " - Ranged Legendary");

        Assert.Equal("Ranged Legendary", texts.Kind.Text);
        Assert.True(Layout.Bounds(texts.Kind).Right <= texts.Tile.X - MenuLayout.TileGap);
    }

    [Fact]
    public void A_short_weapon_name_stays_large_beside_the_tile()
    {
        var (window, texts) = WindowOf("Pistol", "Worn - Ranged");

        // In the middle under the window, as a name that fits always stands.
        Assert.InRange(Layout.Bounds(texts.Name).CentreX - window.CentreX, -1f, 1f);
        Assert.True(texts.Name.Top >= window.Bottom);
        Assert.Equal("Worn - Ranged", texts.Lines[0].Text);
        Assert.Null(texts.NameRest);
        Assert.Equal(2, texts.Name.Scale);
    }

    [Fact]
    public void A_weapon_name_too_wide_beside_the_tile_is_written_smaller_on_one_line()
    {
        const string Name = "Consecrated Blunderbuss";

        var (window, texts) = WindowOf(Name, "Worn - Melee");

        Assert.True(Font.Width(Name, 2) > window.Width && Font.Width(Name, 1) <= window.Width - 8, "the case this test is for");
        Assert.Equal(Name, texts.Name.Text);
        Assert.Equal(1, texts.Name.Scale);
        Assert.Null(texts.NameRest);
    }

    [Fact]
    public void A_weapon_name_too_wide_even_small_breaks_before_its_effect()
    {
        const string Long = "Consecrated Blunderbuss of the Chapel";
        var name = WeaponEffects.Label(Long, WeaponEffects.Choosable.First());

        var (window, texts) = WindowOf(name, "Worn - Melee");

        Assert.True(Font.Width(name, 1) > window.Width - 8, "the case this test is for");
        Assert.Equal(Long, texts.Name.Text);
        Assert.StartsWith("- ", texts.NameRest!.Value.Text, StringComparison.Ordinal);
        Assert.Equal(name, texts.Name.Text + " " + texts.NameRest.Value.Text);
        Assert.Equal(1, texts.Name.Scale);
        Assert.Equal(1, texts.NameRest.Value.Scale);
        Assert.InRange(Layout.Bounds(texts.NameRest.Value).CentreX - Layout.Bounds(texts.Name).CentreX, -1f, 1f);
        Assert.True(texts.NameRest.Value.Top > Layout.Bounds(texts.Name).Bottom, "a free row between the two lines");
        Assert.True(Layout.Bounds(texts.NameRest.Value).Bottom < texts.Lines[0].Top, "a free row above the kind");
    }

    [Fact]
    public void A_weapon_name_without_an_effect_breaks_at_its_last_space()
    {
        var (_, texts) = WindowOf("Consecrated Blunderbuss of the Old Chapel", "Royal - Ranged");

        Assert.Equal("Consecrated Blunderbuss of the Old", texts.Name.Text);
        Assert.Equal("Chapel", texts.NameRest!.Value.Text);
    }

    // Air that must stay between two entries (rows of a menu) and between two boxes of the equipment page.
    private const float MinRowGap = 8f;
    private const float MinBoxGap = 4f;

    // The version on the title screen keeps to the corner of the canvas, not to the middle.
    private const string TitleVersionText = "v0.9.0-dev+4f2a1c3";

    // True if a and b are at least gap apart (side by side or one over the other) - touching is not apart.
    private static bool Apart(MenuRect a, MenuRect b, float gap) =>
        a.Right + gap <= b.X || b.Right + gap <= a.X || a.Bottom + gap <= b.Y || b.Bottom + gap <= a.Y;

    // The HUD with everything shown at its widest (as HudLayoutTests.Busy): waiting boons, a boss, items, the toast.
    private static HudReadout BusyHud() => new(
        IsDead: false,
        Life: 1f,
        Stamina: 1f,
        Level: 99,
        Experience: 0.4f,
        PendingBoons: 2,
        Silver: 99999,
        Keys: 99,
        Weapons:
        [
            new(WeaponKind.Club, null, false, false),
            new(WeaponKind.Rifle, 12, true, false),
            new(WeaponKind.Blunderbuss, 12, false, true),
            new(WeaponKind.Pistol, 12, false, false),
        ],
        Items: Enum.GetValues<ItemKind>().Concat(Enum.GetValues<ItemKind>()).ToList(),
        Boss: new HudBoss(Gorm.Name, 0.5f),
        ConsecratedSecondsLeft: 12.5f);

    // The values at their widest and every boon chosen nine times - the test of room for the frame of values.
    private static ValuesSheet WidestSheet(MenuCanvas canvas)
    {
        IReadOnlyList<SheetLine> stats =
        [
            new("Level", "99"),
            new("Health", "999 / 999"),
            new("Stamina", "9.9 / 9 bars"),
            new("Stamina regen", "+125 %"),
            new("Melee", "999  Silver Blade"),
            new("Ranged", "99 x 12  Blunderbuss"),
            new("Speed", "99.9 m/s"),
            new("Experience", "199.5 %"),
        ];
        var boons = Enum.GetValues<Boon>()
            .Select(boon => new SheetLine($"{BoonTexts.Name(boon)} x9", $"{BoonTexts.Amount(boon, Balance.Default.Boons, 9)} {BoonTexts.What(boon)}"))
            .ToList();
        return Layout.Sheet(canvas, stats, boons);
    }

    private static IReadOnlyList<SheetLine> SheetLines(int count) =>
        Enumerable.Range(0, count).Select(i => new SheetLine($"Line {i}", $"{i}")).ToList();

    private static MenuRect ToMenu(HudRect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);

    private static MenuRect Inset(MenuRect rect, float by) => new(rect.X + by, rect.Y + by, rect.Width - (2 * by), rect.Height - (2 * by));

    // Everything of a screen that keeps to the middle: panels with gable, tabs, rows, texts (not the version) and, on
    // the equipment page, its boxes and note.
    private static MenuRect Hull(string screen, MenuCanvas canvas)
    {
        var picture = Screen(screen, canvas);
        var rects = picture.Panels.Select(Outline)
            .Concat(picture.Tabs.Select(tab => Parts.Tab(tab.Index, tab.Open, tab.Left, tab.Top).Target))
            .Concat(picture.Rows)
            .Concat(picture.Texts.Where(text => text.Text != TitleVersionText).Select(Layout.Bounds))
            .ToList();
        if (screen == "equipment")
        {
            var page = Layout.Equipment(canvas);
            rects.AddRange(page.Hands);
        }

        return MenuRect.FromEdges(rects.Min(r => r.X), rects.Min(r => r.Y), rects.Max(r => r.Right), rects.Max(r => r.Bottom));
    }

    // The outline a panel covers with its gable.
    private static MenuRect Outline(MenuPanel panel)
    {
        var rect = panel.Rect;
        if (panel.Gable)
        {
            var gable = Parts.Gable(rect).Target;
            rect = MenuRect.FromEdges(rect.X, MathF.Min(rect.Y, gable.Y), rect.Right, rect.Bottom);
        }

        return rect;
    }
}
