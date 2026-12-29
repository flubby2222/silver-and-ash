using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The end screen with more lines than fit turns above its two buttons (issue #1690).</summary>
public class EndScreenScrollTests
{
    // 813x457 holds exactly the usual 11 lines, the second button ending on the last row of the window.
    [Theory]
    [InlineData(854, 480, 11)]
    [InlineData(813, 457, 11)]
    [InlineData(1920, 1080, 11)]
    public void Lines_that_just_fit_are_all_in_view_and_have_no_bar(int width, int height, int lines)
    {
        var place = EndScreenLayout.For(width, height, lines);

        Assert.Equal(lines, place.RowsShown);
        Assert.True(place.Buttons[^1].Bottom <= height);
        Assert.Null(EndScreenLayout.ScrollBar(place, width, lines, 0));
    }

    [Theory]
    [InlineData(854, 480, 12, 9)]
    [InlineData(813, 457, 12, 8)]
    [InlineData(1920, 1080, 50, 36)]
    [InlineData(640, 360, 11, 4)]
    public void One_line_too_many_shows_the_bar_and_keeps_the_buttons_in_the_window(int width, int height, int lines, int shown)
    {
        var place = EndScreenLayout.For(width, height, lines);

        Assert.Equal(shown, place.RowsShown);
        Assert.NotNull(EndScreenLayout.ScrollBar(place, width, lines, 0));
        Assert.True(place.Buttons[^1].Bottom <= height);
        Assert.True(place.Buttons[0].Y >= EndScreenLayout.List(place, width).Bottom);
    }

    // The HUD's stamina frame, ornament and all, as the HUD places it in this window.
    [Theory]
    [InlineData(854, 480)]
    [InlineData(1920, 1080)]
    [InlineData(640, 360)]
    [InlineData(811, 456)]
    public void With_more_than_the_usual_lines_both_buttons_end_above_the_bar_at_the_foot_of_the_HUD(int width, int height)
    {
        var parts = HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json")));
        var frame = parts["frame_stamina"];
        var canvas = MenuCanvas.For(width, height);
        var barTop = canvas.ToWindowY(canvas.Height - HudLayout.Spacing - frame.Body.Height - frame.Body.Y);

        for (var lines = 12; lines <= 60; lines++)
        {
            var place = EndScreenLayout.For(width, height, lines);

            Assert.True(place.Buttons[^1].Bottom < barTop, $"{lines} lines: {place.Buttons[^1].Bottom} on the bar at {barTop}");
        }
    }

    [Theory]
    [InlineData(false, true, false, false, false, 0, -1)]
    [InlineData(false, false, true, false, false, 0, 1)]
    [InlineData(false, false, false, true, false, 0, 0)]
    [InlineData(false, false, false, false, true, 0, 0)]
    [InlineData(true, true, false, false, false, -1, 0)]
    [InlineData(true, false, true, false, false, 1, 0)]
    [InlineData(true, false, false, true, false, 0, -1)]
    [InlineData(true, false, false, false, true, 0, 1)]
    public void Up_and_down_choose_a_button_until_the_list_turns(
        bool turns, bool up, bool down, bool left, bool right, int turn, int move) =>
        Assert.Equal(new EndScreenKeys(turn, move), EndScreenKeys.For(turns, up, down, left, right));

    // Frame after frame as EndScreen.Update asks: each frame starts where the one before left the list.
    [Fact]
    public void Frames_turn_the_list_to_its_end_and_back_while_left_and_right_choose_the_button()
    {
        const int width = 854;
        const int lines = 14;
        var place = EndScreenLayout.For(width, 480, lines);
        var list = EndScreenLayout.List(place, width);
        var over = new Vector2(list.CentreX, list.CentreY);
        var last = lines - place.RowsShown;
        var first = 0;

        EndScreenFrame Frame(bool up = false, bool down = false, bool left = false, bool right = false, float wheel = 0f)
        {
            var frame = EndScreenFrame.For(place, width, lines, first, over, wheel, up, down, left, right);
            first = frame.FirstRow;
            return frame;
        }

        for (var row = 1; row <= last; row++)
        {
            Assert.Equal(new EndScreenFrame(row, 0), Frame(down: true));
        }

        Assert.Equal(new EndScreenFrame(last, 0), Frame(down: true));
        var bar = Assert.NotNull(EndScreenLayout.ScrollBar(place, width, lines, first));
        Assert.Equal(bar.Track.Bottom, bar.Thumb.Bottom, 2);

        Assert.Equal(new EndScreenFrame(last, 1), Frame(right: true));
        Assert.Equal(new EndScreenFrame(last, -1), Frame(left: true));
        Assert.Equal(new EndScreenFrame(last, 0), Frame());
        Assert.Equal(new EndScreenFrame(last - 1, 0), Frame(up: true));
        Assert.Equal(new EndScreenFrame(last - 2, 0), Frame(wheel: 1f));
    }

    [Fact]
    public void Frames_of_a_list_that_does_not_turn_leave_it_at_the_top_and_move_with_up_and_down()
    {
        var place = EndScreenLayout.For(854, 480, 11);
        var list = EndScreenLayout.List(place, 854);
        var over = new Vector2(list.CentreX, list.CentreY);

        Assert.Equal(new EndScreenFrame(0, 1), EndScreenFrame.For(place, 854, 11, 0, over, -1f, false, true, false, false));
        Assert.Equal(new EndScreenFrame(0, -1), EndScreenFrame.For(place, 854, 11, 0, over, 0f, true, false, false, false));
        Assert.Equal(new EndScreenFrame(0, 0), EndScreenFrame.For(place, 854, 11, 0, over, 0f, false, false, false, true));
    }

    // Game draws with Raylib and no test can call it: the lines that join it to the rule above are held here by their words.
    [Fact]
    public void The_end_screen_hands_its_frame_to_the_menu_and_draws_the_bar_where_the_menu_stands()
    {
        var screen = Code("EndScreen.cs");
        var menu = Code("MenuView.cs");

        Assert.Contains("EndScreenFrame.For( place, Raylib.GetScreenWidth(), lines, menu.FirstRow,", screen, StringComparison.Ordinal);
        Assert.Contains(
            "up: Controls.IsKeyPressed(KeyboardKey.Up), down: Controls.IsKeyPressed(KeyboardKey.Down), "
                + "left: Controls.IsKeyPressed(KeyboardKey.Left), right: Controls.IsKeyPressed(KeyboardKey.Right));",
            screen, StringComparison.Ordinal);
        Assert.Contains(
            "menu.Move = frame.Move; menu.Turn(frame.FirstRow, menu.Selected); return menu.Update(place.Buttons, out _);",
            screen, StringComparison.Ordinal);
        Assert.Contains("InventoryItems.First(menu.FirstRow, rows.Count, place.RowsShown)", screen, StringComparison.Ordinal);
        Assert.Contains(
            "MenuArt.DrawScrollBar(EndScreenLayout.ScrollBar(place, Raylib.GetScreenWidth(), rows.Count, first));",
            screen, StringComparison.Ordinal);
        Assert.Contains("if (Move is null ? Controls.IsKeyPressed(KeyboardKey.Down) : Move > 0)", menu, StringComparison.Ordinal);
        Assert.Contains("if (Move is null ? Controls.IsKeyPressed(KeyboardKey.Up) : Move < 0)", menu, StringComparison.Ordinal);
    }

    // A Game source file with every run of blanks and line breaks as one blank.
    private static string Code(string file) => string.Join(' ', File
        .ReadAllText(Path.Combine(RepositoryFiles.Find("src/SilverAndAsh.Game"), "Rendering", file))
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    [Fact]
    public void The_wheel_stops_at_both_ends()
    {
        const int width = 854;
        const int lines = 14;
        var place = EndScreenLayout.For(width, 480, lines);
        var list = EndScreenLayout.List(place, width);
        var over = new Vector2(list.CentreX, list.CentreY);
        var last = lines - place.RowsShown;

        Assert.Equal(0, EndScreenLayout.Turn(place, width, lines, 0, over, 1f, 0));
        Assert.Equal(last, EndScreenLayout.Turn(place, width, lines, last, over, -1f, 0));
        Assert.Equal(last - 1, EndScreenLayout.Turn(place, width, lines, last, over, 1f, 0));
    }

    [Fact]
    public void The_list_turns_a_line_at_a_time_and_stops_at_both_ends()
    {
        const int width = 854;
        const int lines = 14;
        var place = EndScreenLayout.For(width, 480, lines);
        var last = lines - place.RowsShown;
        var away = new Vector2(float.NaN, float.NaN);

        var first = 0;
        first = EndScreenLayout.Turn(place, width, lines, first, away, 0f, -1);
        Assert.Equal(0, first);

        for (var expected = 1; expected <= last; expected++)
        {
            first = EndScreenLayout.Turn(place, width, lines, first, away, 0f, 1);
            Assert.Equal(expected, first);
        }

        Assert.Equal(last, EndScreenLayout.Turn(place, width, lines, first, away, 0f, 1));
        Assert.Equal(last - 1, EndScreenLayout.Turn(place, width, lines, first, away, 0f, -1));
    }

    [Fact]
    public void The_wheel_turns_only_over_the_list()
    {
        const int width = 854;
        const int lines = 14;
        var place = EndScreenLayout.For(width, 480, lines);
        var list = EndScreenLayout.List(place, width);
        var over = new Vector2(list.CentreX, list.CentreY);
        var onButton = new Vector2(place.Buttons[0].CentreX, place.Buttons[0].CentreY);

        Assert.Equal(1, EndScreenLayout.Turn(place, width, lines, 0, over, -1f, 0));
        Assert.Equal(0, EndScreenLayout.Turn(place, width, lines, 1, over, 1f, 0));
        Assert.Equal(0, EndScreenLayout.Turn(place, width, lines, 0, onButton, -1f, 0));
    }

    [Fact]
    public void The_bar_starts_at_the_top_and_ends_at_the_bottom_of_the_list()
    {
        const int width = 854;
        const int lines = 14;
        var place = EndScreenLayout.For(width, 480, lines);
        var top = EndScreenLayout.ScrollBar(place, width, lines, 0)!.Value;
        var end = EndScreenLayout.ScrollBar(place, width, lines, lines - place.RowsShown)!.Value;

        Assert.Equal(place.StatsTop, top.Thumb.Y);
        Assert.Equal(end.Track.Bottom, end.Thumb.Bottom, 1f);
        Assert.True(top.Thumb.Height < top.Track.Height);
        Assert.True(top.Track.X > (width / 2) + EndScreenLayout.HalfColumns);
    }
}
