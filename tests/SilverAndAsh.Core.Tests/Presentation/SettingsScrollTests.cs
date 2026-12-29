using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The settings are longer than their panel (issue #1030, "Regel für die Einstellungsliste"): thirteen settings under
/// three headings (issue #1805), ten lines of them in view. The list turns with the wheel and follows the selection,
/// "Back" stands fixed below it, and the bar of the inventory reaches beside the list only.
/// </summary>
public sealed class SettingsScrollTests
{
    private const int Shown = MenuLayout.SettingsRowsShown;

    private static readonly PixelFont Font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));
    private static readonly MenuLayout Layout = MenuLayout.For(Font, new HudLayout(
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), Font));
    private static readonly MenuCanvas Canvas = MenuCanvas.For(1920, 1080);

    private static int Total => MenuLayout.SettingsLabels.Count;

    // "Back" is the last entry and no part of the list.
    private static int Back => Total - 1;

    private static int LastSetting => Back - 1;

    // How far the list can turn: its lines are the settings and the headings of their groups (issue #1805).
    private static int Turns => SettingsRows.Lines.Count - Shown;

    // The entries whose lines are in view with `first` on top, without "Back".
    private static IEnumerable<int> InView(int first) =>
        SettingsRows.Lines.Skip(first).Take(Shown).Where(line => line.Heading is null).Select(line => line.Entry);

    private static MenuPicture Settings(int selected, int first = 0) =>
        Layout.Settings(Canvas, selected, new GameSettings(), first);

    private static Vector2 Middle(MenuRect rect) => new(rect.CentreX, rect.CentreY);

    [Fact]
    public void Thirteen_settings_and_three_headings_turn_with_ten_lines_in_view()
    {
        Assert.Equal("Back", MenuLayout.SettingsLabels[Back]);
        Assert.Equal(13, Back); // the minimap is the thirteenth (issue #1805)
        Assert.Equal(16, SettingsRows.Lines.Count);
        Assert.Equal(10, Shown);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-5)]
    [InlineData(99)]
    public void The_selected_row_is_always_in_view_in_the_cursor(int first)
    {
        for (var selected = 0; selected < Total; selected++)
        {
            var picture = Settings(selected, first);

            Assert.InRange(picture.FirstRow, 0, Turns);
            Assert.Equal([.. InView(picture.FirstRow), Back], picture.RowEntries);
            Assert.Equal(InView(picture.FirstRow).Count() + 1, picture.Rows.Count);
            var around = Assert.Single(picture.Cursors, cursor => !cursor.Small);   // the small one frames the display
            Assert.Equal(picture.RowOf(selected), around.Rect);
            var label = Assert.Single(picture.Texts, text => text.Text == MenuLayout.SettingsLabels[selected]);
            Assert.Equal(MenuTextColor.Selected, label.Color);
        }
    }

    [Fact]
    public void Back_stands_fixed_below_the_list_wherever_the_list_stands()
    {
        var top = Settings(selected: 3);
        var turned = Settings(selected: 3, first: Turns);

        foreach (var picture in new[] { top, turned, Settings(selected: Back), Settings(selected: Back, first: Turns) })
        {
            var back = picture.RowOf(Back);
            Assert.Equal(top.Rows[^1], back);
            Assert.True(back.Y >= picture.Rows[^2].Bottom, "below the list");
            var label = Assert.Single(picture.Texts, text => text.Text == "Back");
            Assert.True(back.Encloses(Layout.Bounds(label)));
        }
    }

    [Fact]
    public void The_list_turns_only_as_far_as_the_selection_asks()
    {
        Assert.Equal(6, Turns);   // six lines more than the panel holds today

        // The nine rows of "Gameplay" fill the panel with their heading; "Audio" and "Controls" turn the list, their
        // headings counting as lines (issue #1805).
        Assert.Equal(0, Settings(selected: 0).FirstRow);
        Assert.Equal(0, Settings(selected: 8).FirstRow);
        Assert.Equal(2, Settings(selected: 9).FirstRow);
        Assert.Equal(3, Settings(selected: 10).FirstRow);
        Assert.Equal(Turns, Settings(selected: LastSetting).FirstRow);
        Assert.Equal(1, Settings(selected: 3, first: 1).FirstRow);   // turned by the wheel: it stays
        Assert.Equal(1, Settings(selected: 0, first: 2).FirstRow);
        Assert.Equal(0, Settings(selected: Back).FirstRow);          // "Back" is in view anyway and turns nothing
        Assert.Equal(1, Settings(selected: Back, first: 1).FirstRow);
    }

    /// <summary>
    /// The window as a frame runs it: the menu steps through all entries and wraps, then the list turns as far as the new
    /// selection asks (<see cref="MenuLayout.SettingsFirstInView"/>).
    /// </summary>
    [Fact]
    public void The_arrows_go_from_the_last_setting_to_Back_and_on_to_the_first()
    {
        var (first, selected) = (Settings(LastSetting).FirstRow, LastSetting);

        (first, selected) = Step(first, selected, +1);
        Assert.Equal((Turns, Back), (first, selected));

        (first, selected) = Step(first, selected, +1);
        Assert.Equal((0, 0), (first, selected));

        (first, selected) = Step(first, selected, -1);
        Assert.Equal((0, Back), (first, selected));

        (first, selected) = Step(first, selected, -1);
        Assert.Equal((Turns, LastSetting), (first, selected));

        var menu = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/Rendering/MenuView.cs"));
        Assert.Contains("Selected = (Selected + 1) % buttons.Length;", menu);
        Assert.Contains("Selected = (Selected + buttons.Length - 1) % buttons.Length;", menu);

        static (int First, int Selected) Step(int first, int selected, int down)
        {
            var next = (selected + down + Total) % Total;
            return (MenuLayout.SettingsFirstInView(first, next, withHeading: true), next);
        }
    }

    [Fact]
    public void The_rows_keep_their_places_and_size_as_the_list_turns()
    {
        var top = Settings(selected: 3);
        // Selected is the display, which is in view at both ends and so turns nothing back.
        top = Settings(selected: 8);
        var turned = Settings(selected: 8, first: Turns);
        Assert.Equal(Turns, turned.FirstRow);

        // The places are fixed; which of them hold a row and which a heading changes with the turn (issue #1805).
        var places = Enumerable.Range(-1, Shown + 1).Select(slot => top.Rows[0].Y + (slot * MenuLayout.SettingsRowPitch)).ToArray();
        Assert.All(top.Rows.Concat(turned.Rows), row =>
        {
            Assert.Equal(24f, row.Height);
            Assert.Equal(top.Rows[0].X, row.X);
            Assert.Equal(top.Rows[0].Width, row.Width);
            Assert.Contains(row.Y, places);
        });
        Assert.All(top.Rows.Zip(top.Rows.Skip(1)), pair => Assert.Equal(MenuLayout.SettingsRowPitch, pair.Second.Y - pair.First.Y));
        Assert.Equal(top.Rows[^1], turned.Rows[^1]);
        Assert.Contains(top.Texts, text => text.Text == "Camera shake");
        Assert.DoesNotContain(turned.Texts, text => text.Text == "Camera shake");
        Assert.DoesNotContain(top.Texts, text => text.Text == "Mouse sensitivity");
        Assert.Contains(turned.Texts, text => text.Text == "Mouse sensitivity");
    }

    [Fact]
    public void The_bar_reaches_beside_the_list_only_and_shows_where_the_view_stands()
    {
        var top = Settings(selected: 0);
        var turned = Settings(selected: LastSetting);
        var upper = Assert.NotNull(top.ScrollBar);
        var lower = Assert.NotNull(turned.ScrollBar);
        var panel = Assert.Single(top.Panels).Rect;

        Assert.Equal(upper.Track, lower.Track);
        Assert.True(upper.Track.X >= top.Rows[0].Right, "right of the rows");
        Assert.True(upper.Track.Right < panel.Right, "inside the panel");
        // From the first line, the heading over the first row, to the last one (issue #1805).
        Assert.Equal(top.Rows[0].Y - MenuLayout.SettingsRowPitch, upper.Track.Y);
        Assert.Equal(top.Rows[^2].Bottom, upper.Track.Bottom);
        Assert.True(upper.Track.Bottom < top.RowOf(Back).Y, "not beside \"Back\"");
        Assert.Equal(upper.Track.Y, upper.Thumb.Y);
        Assert.Equal(lower.Track.Bottom, lower.Thumb.Bottom, 1.0);
        Assert.Equal(MathF.Floor(upper.Track.Height * Shown / SettingsRows.Lines.Count), upper.Thumb.Height);
    }

    [Fact]
    public void The_wheel_turns_one_row_a_notch_over_the_list_and_stops_at_the_ends()
    {
        var picture = Settings(selected: 3);
        var third = Middle(picture.Rows[2]);
        var bar = Middle(Assert.NotNull(picture.ScrollBar).Track);
        var back = Middle(picture.RowOf(Back));
        var outside = new Vector2(Canvas.OffsetX + 40, third.Y);

        Assert.Equal((1, 3), MenuLayout.TurnSettings(Canvas, third, -1f, 0, 2));   // the row that came under the pointer
        Assert.Equal((1, 3), MenuLayout.TurnSettings(Canvas, third, -3f, 0, 2));   // one row a notch
        Assert.Equal((2, 4), MenuLayout.TurnSettings(Canvas, third, -1f, 1, 3));
        Assert.Equal((Turns, 8), MenuLayout.TurnSettings(Canvas, third, -1f, Turns, 8));   // the end
        Assert.Equal((0, 2), MenuLayout.TurnSettings(Canvas, third, +1f, 1, 3));
        Assert.Equal((0, 3), MenuLayout.TurnSettings(Canvas, third, +1f, 0, 3));
        Assert.Equal((0, 2), MenuLayout.TurnSettings(Canvas, outside, -1f, 0, 2));
        Assert.Equal((0, 2), MenuLayout.TurnSettings(Canvas, back, -1f, 0, 2));    // "Back" is no part of the list
        Assert.Equal((0, 2), MenuLayout.TurnSettings(Canvas, third, 0f, 0, 2));

        // Over the bar no row is under the pointer: the selection moves just far enough to stay in view.
        Assert.Equal((1, 0), MenuLayout.TurnSettings(Canvas, bar, -1f, 0, 0));      // still in view
        Assert.Equal((2, 1), MenuLayout.TurnSettings(Canvas, bar, -1f, 1, 0));
        // The line that would be next is a heading, which is never selected: the row over it (issue #1805).
        Assert.Equal((Turns - 1, LastSetting - 1), MenuLayout.TurnSettings(Canvas, bar, +1f, Turns, LastSetting));

        // "Back" is always in view, so it stays selected.
        Assert.Equal((1, Back), MenuLayout.TurnSettings(Canvas, bar, -1f, 0, Back));
        Assert.Equal((0, Back), MenuLayout.TurnSettings(Canvas, bar, +1f, 1, Back));
    }

    /// <summary>What the window tests the pointer against: an entry is met on its own row only.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Each_entry_has_the_area_of_its_own_row_for_the_pointer(int first)
    {
        var picture = Settings(selected: Back, first);
        var areas = picture.EntryAreas(Total);
        bool Hidden(int entry) => entry != Back && !InView(first).Contains(entry);

        Assert.Equal(Total, areas.Count);
        for (var entry = 0; entry < Total; entry++)
        {
            Assert.Equal(Hidden(entry) ? default : picture.RowOf(entry), areas[entry]);
        }

        // A click on "Back" is one on "Back" wherever the list stands, not on the setting whose place in the list it took.
        var back = Middle(picture.RowOf(Back));
        Assert.Equal(Back, Assert.Single(Enumerable.Range(0, Total), entry => areas[entry].Contains(back)));
    }

    /// <summary>
    /// The menu click for the wheel (issue #1030, preliminary): it sounds when the selection moves with the list, not when
    /// the selection stays or the list is at its end.
    /// </summary>
    [Fact]
    public void The_wheel_clicks_only_when_it_moves_the_selection()
    {
        var picture = Settings(selected: 3);
        var third = Middle(picture.Rows[2]);
        var bar = Middle(Assert.NotNull(picture.ScrollBar).Track);

        Assert.NotEqual(2, MenuLayout.TurnSettings(Canvas, third, -1f, 0, 2).Selected);   // another row comes under the pointer
        Assert.Equal(4, MenuLayout.TurnSettings(Canvas, third, -1f, Turns, 4).Selected);  // the list is at its end
        Assert.Equal(Back, MenuLayout.TurnSettings(Canvas, bar, -1f, 0, Back).Selected);  // turns, "Back" stays selected

        var menu = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/Rendering/SettingsMenu.cs"));
        var view = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/Rendering/MenuView.cs"));
        Assert.Contains("menu.Turn(first, selected);", menu);
        Assert.Contains("_turnedOnto = selected != Selected;", view);
        Assert.Contains("Clicked = Selected != before || _turnedOnto || step != 0 || chosen >= 0;", view);
        Assert.Contains("_turnedOnto = false;", view);
    }

    [Fact]
    public void On_a_turned_list_a_slider_is_still_the_one_of_its_row()
    {
        var master = MenuLayout.SettingsLabels.ToList().IndexOf("Master volume");
        var picture = Settings(selected: master);
        var hitStop = MenuLayout.SettingsLabels.ToList().IndexOf("Hit-stop");
        var slider = Assert.Single(picture.Sliders, s => s.Row == hitStop);
        Assert.Equal(picture.RowOf(hitStop).CentreY, slider.CentreY);
        Assert.Equal([hitStop, master], picture.Sliders.Select(s => s.Row));   // the camera shake has turned out of view

        var drag = new SettingsSliderDrag();
        var settings = drag.Update(new GameSettings(), picture.Sliders, new Vector2(slider.Left, slider.CentreY),
            pressed: true, held: true);

        Assert.Equal(hitStop, drag.Row);
        Assert.Equal(0f, settings.HitStop);
        Assert.Equal(GameSettings.Default.CameraShake, settings.CameraShake);
        Assert.Equal(GameSettings.Default.MasterVolume, settings.MasterVolume);
    }

    /// <summary>The window has no tests of its own, so its wiring is read from the source.</summary>
    [Fact]
    public void The_window_lays_out_draws_and_points_at_the_rows_in_view()
    {
        var menu = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/Rendering/SettingsMenu.cs"));

        Assert.Equal(2, menu.Split("MenuArt.Layout.Settings(canvas, menu.Selected, settings, menu.FirstRow)").Length - 1);
        Assert.Contains("menu.Update(picture.EntryAreas(SettingsRows.All.Count), canvas, out var step)", menu);
        Assert.Contains("MenuLayout.TurnSettings(canvas,", menu);
        Assert.Contains("Controls.GetMouseWheelMove()", menu);
        Assert.Contains("MenuArt.DrawScrollBar(picture.ScrollBar)", menu);
    }
}
