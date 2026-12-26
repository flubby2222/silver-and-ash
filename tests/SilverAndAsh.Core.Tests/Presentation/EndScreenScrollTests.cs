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
