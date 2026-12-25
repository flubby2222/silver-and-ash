using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The settings are longer than their panel (issue #1030): eleven rows are in view, the list turns with the wheel and
/// follows the selection, the bar of the inventory stands beside it.
/// </summary>
public sealed class SettingsScrollTests
{
    private const int Shown = MenuLayout.SettingsRowsShown;

    private static readonly PixelFont Font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));
    private static readonly MenuLayout Layout = MenuLayout.For(Font, new HudLayout(
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), Font));
    private static readonly MenuCanvas Canvas = MenuCanvas.For(1920, 1080);

    private static int Total => MenuLayout.SettingsLabels.Count;

    private static int Last => Total - Shown;

    private static MenuPicture Settings(int selected, int first = 0) =>
        Layout.Settings(Canvas, selected, new GameSettings(), first);

    private static Vector2 Middle(MenuRect rect) => new(rect.CentreX, rect.CentreY);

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

            Assert.InRange(selected, picture.FirstRow, picture.FirstRow + picture.Rows.Count - 1);
            Assert.InRange(picture.FirstRow, 0, Last);
            Assert.Equal(Shown, picture.Rows.Count);
            var around = Assert.Single(picture.Cursors, cursor => !cursor.Small);   // the small one frames the display
            Assert.Equal(picture.Rows[selected - picture.FirstRow], around.Rect);
            var label = Assert.Single(picture.Texts, text => text.Text == MenuLayout.SettingsLabels[selected]);
            Assert.Equal(MenuTextColor.Selected, label.Color);
        }
    }

    [Fact]
    public void The_list_turns_only_as_far_as_the_selection_asks()
    {
        Assert.Equal(1, Last);   // one row more than the panel holds today

        Assert.Equal(0, Settings(selected: 0).FirstRow);
        Assert.Equal(0, Settings(selected: Shown - 1).FirstRow);
        Assert.Equal(1, Settings(selected: Shown).FirstRow);
        Assert.Equal(1, Settings(selected: 3, first: 1).FirstRow);   // turned by the wheel: it stays
        Assert.Equal(0, Settings(selected: 0, first: 1).FirstRow);
    }

    [Fact]
    public void The_rows_keep_their_places_and_size_as_the_list_turns()
    {
        var top = Settings(selected: 3);
        var turned = Settings(selected: 3, first: Last);

        Assert.Equal(top.Rows, turned.Rows);
        Assert.All(top.Rows, row => Assert.Equal(24f, row.Height));
        Assert.All(top.Rows.Zip(top.Rows.Skip(1)), pair => Assert.Equal(MenuLayout.SettingsRowPitch, pair.Second.Y - pair.First.Y));
        Assert.Contains(top.Texts, text => text.Text == "Mouse sensitivity");
        Assert.DoesNotContain(turned.Texts, text => text.Text == "Mouse sensitivity");
        Assert.DoesNotContain(top.Texts, text => text.Text == "Back");
        Assert.Contains(turned.Texts, text => text.Text == "Back");
    }

    [Fact]
    public void The_bar_beside_the_rows_shows_where_the_view_stands()
    {
        var top = Settings(selected: 0);
        var turned = Settings(selected: Total - 1);
        var upper = Assert.NotNull(top.ScrollBar);
        var lower = Assert.NotNull(turned.ScrollBar);
        var panel = Assert.Single(top.Panels).Rect;

        Assert.Equal(upper.Track, lower.Track);
        Assert.True(upper.Track.X >= top.Rows[0].Right, "right of the rows");
        Assert.True(upper.Track.Right < panel.Right, "inside the panel");
        Assert.Equal(top.Rows[0].Y, upper.Track.Y);
        Assert.Equal(top.Rows[^1].Bottom, upper.Track.Bottom);
        Assert.Equal(upper.Track.Y, upper.Thumb.Y);
        Assert.Equal(lower.Track.Bottom, lower.Thumb.Bottom, 1.0);
        Assert.Equal(MathF.Floor(upper.Track.Height * Shown / Total), upper.Thumb.Height);
    }

    [Fact]
    public void The_wheel_turns_one_row_a_notch_over_the_list_and_stops_at_the_ends()
    {
        var picture = Settings(selected: 3);
        var third = Middle(picture.Rows[2]);
        var bar = Middle(Assert.NotNull(picture.ScrollBar).Track);
        var outside = new Vector2(Canvas.OffsetX + 40, third.Y);

        Assert.Equal((1, 3), MenuLayout.TurnSettings(Canvas, third, -1f, 0, 2));   // the row that came under the pointer
        Assert.Equal((1, 3), MenuLayout.TurnSettings(Canvas, third, -3f, 0, 2));   // one row a notch
        Assert.Equal((1, 3), MenuLayout.TurnSettings(Canvas, third, -1f, 1, 3));   // the end
        Assert.Equal((0, 2), MenuLayout.TurnSettings(Canvas, third, +1f, 1, 3));
        Assert.Equal((0, 3), MenuLayout.TurnSettings(Canvas, third, +1f, 0, 3));
        Assert.Equal((0, 2), MenuLayout.TurnSettings(Canvas, outside, -1f, 0, 2));
        Assert.Equal((0, 2), MenuLayout.TurnSettings(Canvas, third, 0f, 0, 2));

        // Over the bar no row is under the pointer: the selection moves just far enough to stay in view.
        Assert.Equal((1, 1), MenuLayout.TurnSettings(Canvas, bar, -1f, 0, 0));
        Assert.Equal((0, Shown - 1), MenuLayout.TurnSettings(Canvas, bar, +1f, 1, Total - 1));
    }

    [Fact]
    public void On_a_turned_list_a_slider_is_still_the_one_of_its_row()
    {
        var picture = Settings(selected: Total - 1);
        var hitStop = MenuLayout.SettingsLabels.ToList().IndexOf("Hit-stop");
        var slider = Assert.Single(picture.Sliders, s => s.Row == hitStop);
        Assert.Equal(picture.Rows[hitStop - picture.FirstRow].CentreY, slider.CentreY);
        Assert.Equal(1, picture.Sliders[0].Row);   // the sensitivity has turned out of view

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
        Assert.Contains("menu.Update(picture.Rows, canvas, out var step, picture.FirstRow, SettingsRows.All.Count)", menu);
        Assert.Contains("MenuLayout.TurnSettings(canvas,", menu);
        Assert.Contains("Controls.GetMouseWheelMove()", menu);
        Assert.Contains("InventoryWindow.DrawScrollBar(picture.ScrollBar)", menu);
    }
}
