using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The settings no longer scroll (issue #1805, the judgement of 2026-12-30: "as pages of their own with a choice at the
/// top?"): three pages with tabs, each of them in view as a whole, "Back" on every one at the same place. Q, E and a
/// click on a tab change the page. These tests stand for the earlier ones of the turning list (issue #1030).
/// </summary>
public sealed class SettingsScrollTests
{
    private static readonly PixelFont Font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));
    private static readonly MenuLayout Layout = MenuLayout.For(Font, new HudLayout(
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), Font));
    private static readonly MenuCanvas Canvas = MenuCanvas.For(1920, 1080);

    private static int Total => MenuLayout.SettingsLabels.Count;

    // "Back" is the last entry and stands on every page.
    private static int Back => Total - 1;

    private static int Pages => SettingsRows.Pages.Count;

    private static int Entry(string label) => MenuLayout.SettingsLabels.ToList().IndexOf(label);

    private static MenuPicture Settings(int selected, int? page = null) =>
        Layout.Settings(Canvas, selected, new GameSettings(), page);

    private static Vector2 Middle(MenuRect rect) => new(rect.CentreX, rect.CentreY);

    [Fact]
    public void Thirteen_settings_stand_on_three_pages_each_in_view_as_a_whole()
    {
        Assert.Equal("Back", MenuLayout.SettingsLabels[Back]);
        Assert.Equal(13, Back); // the minimap is the thirteenth (issue #1805)
        Assert.Equal([9, 3, 1], SettingsRows.Pages.Select(page => page.Rows.Count));
        for (var page = 0; page < Pages; page++)
        {
            var picture = Settings(selected: Back, page);
            Assert.Equal(SettingsRows.Pages[page].Rows.Count + 1, picture.Rows.Count);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void The_selected_row_of_a_page_is_in_the_cursor(int page)
    {
        foreach (var selected in SettingsRows.EntriesOf(page))
        {
            var picture = Settings(selected, page);

            Assert.Equal(SettingsRows.EntriesOf(page), picture.RowEntries);
            var around = Assert.Single(picture.Cursors, cursor => !cursor.Small);   // the small one frames the display
            Assert.Equal(picture.RowOf(selected), around.Rect);
            var label = Assert.Single(picture.Texts, text => text.Text == MenuLayout.SettingsLabels[selected]);
            Assert.Equal(MenuTextColor.Selected, label.Color);
        }
    }

    [Fact]
    public void Back_stands_at_the_same_place_below_the_rows_of_every_page()
    {
        var first = Settings(selected: Back, page: 0).RowOf(Back);

        for (var page = 0; page < Pages; page++)
        {
            var picture = Settings(selected: Back, page);
            var back = picture.RowOf(Back);
            Assert.Equal(first, back);
            Assert.Equal(back, picture.Rows[^1]);
            Assert.True(back.Y >= picture.Rows[^2].Bottom, "below the rows");
            var label = Assert.Single(picture.Texts, text => text.Text == "Back");
            Assert.True(back.Encloses(Layout.Bounds(label)));
        }
    }

    [Fact]
    public void Without_a_page_the_layout_shows_the_one_of_the_selected_entry()
    {
        Assert.Equal(0, SettingsRows.PageOf(0));
        Assert.Equal(0, SettingsRows.PageOf(Entry("Display")));
        Assert.Equal(1, SettingsRows.PageOf(Entry("Master volume")));
        Assert.Equal(1, SettingsRows.PageOf(Entry("Ambience volume")));
        Assert.Equal(2, SettingsRows.PageOf(Entry("Mouse sensitivity")));
        Assert.Equal(0, SettingsRows.PageOf(Back));   // on every page: the first
        Assert.Equal(SettingsRows.EntriesOf(1), Settings(Entry("Effects volume")).RowEntries);
        Assert.Equal(1, SettingsRows.PlaceOnPage(1, Entry("Effects volume")));
        Assert.Equal(-1, SettingsRows.PlaceOnPage(0, Entry("Effects volume")));
        Assert.Equal(3, SettingsRows.PlaceOnPage(1, Back));
    }

    /// <summary>
    /// The window as a frame runs it: the menu steps through the rows of the open page and "Back" and wraps
    /// (<see cref="MenuPicture.Rows"/>).
    /// </summary>
    [Fact]
    public void The_arrows_go_from_the_last_row_of_a_page_to_Back_and_on_to_the_first()
    {
        for (var page = 0; page < Pages; page++)
        {
            var entries = SettingsRows.EntriesOf(page);
            var rows = Settings(entries[0], page).Rows;

            Assert.Equal(entries.Count, rows.Count);
            Assert.Equal(Back, entries[^1]);
            Assert.Equal(SettingsRows.Pages[page].Rows.Select(SettingsRows.IndexOf).Append(Back), entries);
            Assert.All(rows.Zip(rows.Skip(1)), pair => Assert.True(pair.Second.Y >= pair.First.Bottom, "from top to bottom"));
        }

        var menu = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/Rendering/MenuView.cs"));
        Assert.Contains("Selected = (Selected + 1) % buttons.Length;", menu);
        Assert.Contains("Selected = (Selected + buttons.Length - 1) % buttons.Length;", menu);
    }

    [Theory]
    [InlineData(854, 480)]
    [InlineData(1920, 1080)]
    public void The_panel_the_tabs_and_the_rows_keep_their_places_from_page_to_page(int width, int height)
    {
        var canvas = MenuCanvas.For(width, height);
        var pictures = Enumerable.Range(0, Pages)
            .Select(page => Layout.Settings(canvas, Back, new GameSettings(), page))
            .ToArray();
        var first = pictures[0];

        Assert.All(pictures, picture =>
        {
            Assert.Equal(first.Panels, picture.Panels);
            Assert.Equal(first.Tabs.Select(tab => (tab.Index, tab.Left, tab.Top)), picture.Tabs.Select(tab => (tab.Index, tab.Left, tab.Top)));
            Assert.All(picture.Rows, row =>
            {
                Assert.Equal(22f, row.Height);
                Assert.Equal(first.Rows[0].X, row.X);
                Assert.Equal(first.Rows[0].Width, row.Width);
            });
            // The rows above "Back" stand on the places of the fullest page, from the top.
            Assert.Equal(first.Rows.Take(picture.Rows.Count - 1), picture.Rows.Take(picture.Rows.Count - 1));
            Assert.All(picture.Rows.Take(picture.Rows.Count - 1).Zip(picture.Rows.Skip(1).Take(picture.Rows.Count - 2)),
                pair => Assert.Equal(MenuLayout.SettingsRowPitch, pair.Second.Y - pair.First.Y));
        });
    }

    [Theory]
    [InlineData(640, 360)]
    [InlineData(854, 480)]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    [InlineData(1280, 1024)]
    [InlineData(600, 900)]
    [InlineData(3840, 1080)]
    public void No_page_scrolls_everything_lies_in_the_panel_one_below_the_other(int width, int height)
    {
        var canvas = MenuCanvas.For(width, height);
        for (var page = 0; page < Pages; page++)
        {
            var picture = Layout.Settings(canvas, Back, new GameSettings(), page);
            var panel = Assert.Single(picture.Panels).Rect;
            var heading = Layout.Bounds(Assert.Single(picture.Texts, text => text.Text == "Settings"));
            var hint = Layout.Bounds(Assert.Single(picture.Texts, text => text.Text.Contains("Q/E: page", StringComparison.Ordinal)));
            var tabs = Enumerable.Range(0, Pages).Select(i => MenuLayout.SettingsTabTarget(canvas, i)).ToArray();

            Assert.All(tabs, tab =>
            {
                Assert.True(panel.Encloses(tab), "the tab in the panel");
                Assert.True(tab.Y >= heading.Bottom, "under the heading");
                Assert.True(tab.Bottom <= picture.Rows[0].Y, "over the rows");
            });
            Assert.All(tabs.Zip(tabs.Skip(1)), pair => Assert.True(pair.Second.X > pair.First.Right, "side by side"));
            Assert.All(picture.Rows, row => Assert.True(panel.Encloses(row), "the row in the panel"));
            Assert.True(picture.Rows[^1].Bottom <= hint.Y, "\"Back\" over the hint");
            Assert.True(panel.Encloses(hint), "the hint in the panel");
        }
    }

    [Theory]
    [InlineData(0, false, false, null, 0)]
    [InlineData(0, false, true, null, 1)]
    [InlineData(1, false, true, null, 2)]
    [InlineData(2, false, true, null, 0)]   // round the end
    [InlineData(0, true, false, null, 2)]
    [InlineData(1, true, false, null, 0)]
    [InlineData(2, true, false, null, 1)]
    [InlineData(1, true, true, null, 1)]    // both at once stay
    [InlineData(0, false, false, 2, 2)]     // a click on a tab
    [InlineData(2, false, false, 2, 2)]     // on the open one: nothing changes
    [InlineData(2, false, true, 1, 1)]      // the click comes before the keys
    public void Q_and_E_turn_the_pages_round_the_ends_and_a_click_opens_its_tab(
        int page, bool q, bool e, int? clicked, int open) =>
        Assert.Equal(open, SettingsRows.PageAfter(page, previous: q, next: e, clicked));

    /// <summary>What the window tests the pointer against: a tab on its outline, an entry on its own row.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Each_tab_and_each_row_has_its_own_area_for_the_pointer(int page)
    {
        var picture = Settings(selected: Back, page);

        for (var tab = 0; tab < Pages; tab++)
        {
            var target = MenuLayout.SettingsTabTarget(Canvas, tab);
            Assert.Equal(tab, MenuLayout.SettingsTabAt(Canvas, Middle(target)));
            Assert.DoesNotContain(picture.Rows, row => row.Overlaps(target));
        }

        Assert.All(picture.Rows, row => Assert.Null(MenuLayout.SettingsTabAt(Canvas, Middle(row))));
        Assert.All(picture.Rows, row => Assert.Single(picture.Rows, other => other.Contains(Middle(row))));
        Assert.Null(MenuLayout.SettingsTabAt(Canvas, new Vector2(float.NaN, float.NaN)));

        // A click on "Back" is one on "Back" on every page: the menu chooses the row under the pointer.
        var back = Middle(picture.RowOf(Back));
        var chosen = Assert.Single(Enumerable.Range(0, picture.Rows.Count), row => picture.Rows[row].Contains(back));
        Assert.True(SettingsRows.IsBack(page, chosen));
        Assert.Equal(Back, SettingsRows.EntryAt(page, chosen));
    }

    /// <summary>The window counts the rows of the open page; what a row changes and whether it is "Back" (issue #1805).</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Each_row_of_a_page_changes_its_own_entry_and_only_the_last_one_is_Back(int page)
    {
        var entries = SettingsRows.EntriesOf(page);
        var settings = new GameSettings();
        for (var row = 0; row < entries.Count; row++)
        {
            Assert.Equal(entries[row], SettingsRows.EntryAt(page, row));
            foreach (var step in new[] { -1, 0, 1 })
            {
                Assert.Equal(SettingsRows.All[entries[row]].Changed(settings, step), SettingsRows.ChangedAt(settings, page, row, step));
            }

            Assert.Equal(row == entries.Count - 1, SettingsRows.IsBack(page, row));
        }

        Assert.False(SettingsRows.IsBack(page, -1));   // nothing chosen this frame
    }

    [Fact]
    public void Left_in_the_first_row_of_the_audio_page_turns_the_master_volume_down()
    {
        var changed = SettingsRows.ChangedAt(new GameSettings(), page: 1, row: 0, step: -1);

        Assert.True(changed.MasterVolume < GameSettings.Default.MasterVolume);
        Assert.Equal(GameSettings.Default.CameraShake, changed.CameraShake);
    }

    /// <summary>Q or E with the button still down on a slider (issue #1805): the drag ends with the page.</summary>
    [Fact]
    public void A_page_change_ends_a_drag_and_the_held_button_changes_nothing_on_the_new_page()
    {
        var master = Entry("Master volume");
        var audio = Settings(selected: master);
        var slider = Assert.Single(audio.Sliders, s => s.Row == master);
        var point = new Vector2(slider.Left, slider.CentreY);
        var drag = new SettingsSliderDrag();
        var settings = drag.Update(new GameSettings(), audio.Sliders, point, pressed: true, held: true);

        Assert.False(drag.TurnPage(1, 1));
        Assert.Equal(master, drag.Row);   // the same page: the drag goes on

        Assert.True(drag.TurnPage(1, 2));
        Assert.Null(drag.Row);

        var controls = Settings(selected: Entry("Mouse sensitivity"));
        var after = drag.Update(settings, controls.Sliders, point, pressed: false, held: true);
        Assert.Equal(settings, after);
        Assert.Null(drag.Row);
    }

    /// <summary>The menu click for a page change (issue #1805), and the selection on the first row of the new page.</summary>
    [Fact]
    public void A_page_change_selects_the_first_row_and_clicks_and_the_settings_open_on_the_first_page()
    {
        var menu = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/Rendering/SettingsMenu.cs"));
        var view = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/Rendering/MenuView.cs"));

        Assert.Contains("menu.ShowTab(page);", menu);
        Assert.Matches(@"public void ShowTab\(int tab\)\s*\{\s*Tab = tab;\s*Selected = 0;\s*_tabShown = true;\s*\}", view);
        Assert.Contains("Clicked = Selected != before || _tabShown || step != 0 || chosen >= 0;", view);
        Assert.Contains("_tabShown = false;", view);
        Assert.Matches(@"public void Open\(\)\s*\{[^}]*Selected = 0;[^}]*Tab = 0;", view);
    }

    [Fact]
    public void On_every_page_a_slider_is_the_one_of_its_row()
    {
        var master = Entry("Master volume");
        var picture = Settings(selected: master);
        var effects = Entry("Effects volume");
        var slider = Assert.Single(picture.Sliders, s => s.Row == effects);
        Assert.Equal(picture.RowOf(effects).CentreY, slider.CentreY);
        Assert.Equal([master, effects, Entry("Ambience volume")], picture.Sliders.Select(s => s.Row));
        Assert.Equal([Entry("Mouse sensitivity")], Settings(Entry("Mouse sensitivity")).Sliders.Select(s => s.Row));

        var drag = new SettingsSliderDrag();
        var settings = drag.Update(new GameSettings(), picture.Sliders, new Vector2(slider.Left, slider.CentreY),
            pressed: true, held: true);

        Assert.Equal(effects, drag.Row);
        Assert.Equal(0f, settings.EffectsVolume);
        Assert.Equal(GameSettings.Default.CameraShake, settings.CameraShake);
        Assert.Equal(GameSettings.Default.MasterVolume, settings.MasterVolume);
    }

    /// <summary>The window has no tests of its own, so its wiring is read from the source.</summary>
    [Fact]
    public void The_window_lays_out_draws_and_points_at_the_rows_of_the_open_page()
    {
        var menu = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/Rendering/SettingsMenu.cs"));

        Assert.Contains("MenuArt.Layout.Settings(canvas, SettingsRows.EntryAt(menu.Tab, menu.Selected), settings, menu.Tab)", menu);
        Assert.Contains("var selected = SettingsRows.EntryAt(menu.Tab, menu.Selected);", menu);
        Assert.Contains("MenuArt.Draw(MenuArt.Layout.Settings(canvas, selected, settings, menu.Tab), canvas)", menu);
        Assert.Matches(@"if \(drag\.TurnPage\(menu\.Tab, page\)\)\s*\{\s*menu\.ShowTab\(page\);\s*\}", menu);
        Assert.Contains("SettingsRows.ChangedAt(settings, menu.Tab, menu.Selected, step);", menu);
        Assert.Contains("return SettingsRows.IsBack(menu.Tab, chosen) ? Back : -1;", menu);
        Assert.Contains("menu.Update(picture.Rows, canvas, out var step)", menu);
        Assert.Contains("previous: Controls.IsKeyPressed(KeyboardKey.Q),", menu);
        Assert.Contains("next: Controls.IsKeyPressed(KeyboardKey.E),", menu);
        Assert.Contains("MenuLayout.SettingsTabAt(canvas, canvas.ToCanvas(Controls.GetMousePosition()))", menu);
        Assert.Contains("menu.Hold(drag.Row is { } held ? SettingsRows.PlaceOnPage(menu.Tab, held) : null);", menu);
        Assert.DoesNotContain("GetMouseWheelMove", menu);   // nothing turns
    }
}
