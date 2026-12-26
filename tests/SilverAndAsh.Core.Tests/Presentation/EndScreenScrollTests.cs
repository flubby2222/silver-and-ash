using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The end screen with more lines than fit turns above its two buttons (issue #1690).</summary>
public class EndScreenScrollTests
{
    // 854x480 holds 12 lines 18 apart; 813x457 holds exactly 11, the second button ending on the last row of the window.
    [Theory]
    [InlineData(854, 480, 12)]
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
    [InlineData(854, 480, 13, 10)]
    [InlineData(813, 457, 12, 9)]
    [InlineData(1920, 1080, 50, 39)]
    [InlineData(640, 360, 11, 4)]
    public void One_line_too_many_shows_the_bar_and_keeps_the_buttons_in_the_window(int width, int height, int lines, int shown)
    {
        var place = EndScreenLayout.For(width, height, lines);

        Assert.Equal(shown, place.RowsShown);
        Assert.NotNull(EndScreenLayout.ScrollBar(place, width, lines, 0));
        Assert.True(place.Buttons[^1].Bottom <= height);
        Assert.True(place.Buttons[0].Y >= EndScreenLayout.List(place, width).Bottom);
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
