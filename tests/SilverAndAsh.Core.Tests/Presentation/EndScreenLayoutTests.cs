using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Where the end screen puts its heading, its numbers and its buttons (issues #1436, #1438, #1461): as before wherever
/// that fits, and closed up in a low window, so "New run" and "Title" are both inside it. In a window at 16:9 and wider
/// with fewer than 457 rows even that is not enough for all eleven lines: the list turns above the buttons (issue #1690).
/// </summary>
public class EndScreenLayoutTests
{
    // A lost run in a dungeon with Gorm: the most lines the end screen writes.
    private const int MostLines = 11;

    // 7 cap rows of the font at the scale of the numbers (size 24) and of the heading (size 72).
    private static readonly int NumberLetters = 7 * PixelFont.ScaleFor(EndScreenLayout.FontSize);
    private static readonly int HeadingLetters = 7 * PixelFont.ScaleFor(EndScreenLayout.TitleSize);

    [Theory]
    [InlineData(1280, 720, 90, 190, 572)]
    [InlineData(1366, 768, 96, 196, 578)]
    [InlineData(1920, 1080, 135, 235, 617)]
    [InlineData(2560, 1440, 180, 280, 662)]
    [InlineData(3440, 1440, 180, 280, 662)]
    public void At_16_to_9_and_wider_the_end_screen_stands_where_it_always_did(
        int width, int height, int heading, int statsTop, int newRun)
    {
        var place = EndScreenLayout.For(width, height, MostLines);

        Assert.Equal(heading, place.Heading);
        Assert.Equal(statsTop, place.StatsTop);
        Assert.Equal(32, place.LineHeight);
        Assert.Equal(
            [new MenuRect((width - 380) / 2f, newRun, 380, 50), new MenuRect((width - 380) / 2f, newRun + 64, 380, 50)],
            place.Buttons);
    }

    [Theory]
    [InlineData(1024, 768, MostLines, 96, 196, 32, 578)]
    [InlineData(1280, 1024, MostLines, 128, 228, 32, 610)]
    [InlineData(800, 600, 8, 75, 175, 32, 461)] // Without the lines on Gorm there is room.
    [InlineData(800, 600, MostLines, 60, 144, 28, 468)]
    [InlineData(640, 480, MostLines, 48, 132, 18, 346)]
    [InlineData(900, 600, MostLines, 60, 144, 28, 468)] // 3:2
    [InlineData(960, 640, MostLines, 64, 148, 31, 505)]
    [InlineData(1080, 720, MostLines, 90, 190, 32, 572)]
    [InlineData(1280, 800, MostLines, 100, 200, 32, 582)] // 16:10
    public void A_narrower_window_closes_the_end_screen_up_only_where_it_does_not_fit(
        int width, int height, int lines, int heading, int statsTop, int lineHeight, int newRun)
    {
        var place = EndScreenLayout.For(width, height, lines);

        Assert.Equal(heading, place.Heading);
        Assert.Equal(statsTop, place.StatsTop);
        Assert.Equal(lineHeight, place.LineHeight);
        Assert.Equal(newRun, place.Buttons[0].Y);
        Assert.Equal(newRun + 64, place.Buttons[1].Y);
    }

    // 4:3, 5:4, 3:2 and 16:10, every height from 480 up: both buttons inside the window, under the last number, and nothing
    // on anything.
    [Theory]
    [InlineData(4, 3)]
    [InlineData(5, 4)]
    [InlineData(3, 2)]
    [InlineData(16, 10)]
    public void In_a_window_narrower_than_16_to_9_both_buttons_are_inside_it_and_clear_of_the_numbers(int wide, int high)
    {
        for (var height = 480; height <= 1440; height++)
        {
            var width = height * wide / high;
            var place = EndScreenLayout.For(width, height, MostLines);
            var window = new MenuRect(0, 0, width, height);
            var size = $"{width}x{height}";

            Assert.True(place.Buttons.Count == 2, size);
            Assert.True(window.Encloses(place.Buttons[0]) && window.Encloses(place.Buttons[1]), $"{size}: a button leaves the window");
            Assert.False(place.Buttons[0].Overlaps(place.Buttons[1]), $"{size}: the buttons lie on each other");
            Assert.True(place.Buttons[0].Y >= place.StatsTop + (MostLines * place.LineHeight), $"{size}: a button lies on the numbers");
            Assert.True(place.LineHeight > NumberLetters, $"{size}: the lines of numbers run into each other");
            Assert.True(place.StatsTop > place.Heading + HeadingLetters, $"{size}: the numbers run into the heading");
        }
    }

    // Issue #1438: a maximised window on a small screen is wider than 16:9 and too low for the screen as it was. The
    // heading moves up and the gaps close; the numbers keep their distance. From 681 rows on nothing has to move.
    [Theory]
    [InlineData(1280, 646, 64, 148, 516)]
    [InlineData(1280, 657, 65, 149, 517)]
    [InlineData(1280, 680, 68, 152, 520)]
    [InlineData(1280, 681, 85, 185, 567)]
    public void A_wide_window_that_is_a_little_too_low_closes_the_gaps_and_keeps_the_lines(
        int width, int height, int heading, int statsTop, int newRun)
    {
        var place = EndScreenLayout.For(width, height, MostLines);

        Assert.Equal(heading, place.Heading);
        Assert.Equal(statsTop, place.StatsTop);
        Assert.Equal(32, place.LineHeight);
        Assert.Equal(
            [new MenuRect(450, newRun, 380, 50), new MenuRect(450, newRun + 64, 380, 50)],
            place.Buttons);
    }

    // Issue #1461: under 646 rows the gaps alone are not enough in a wide window, so the numbers stand closer together too.
    // Under 457 rows even that does not fit (as at 640x360): the heading stays and the list turns above the buttons, which
    // are inside the window (issue #1690; before, they stood below it).
    [Theory]
    [InlineData(813, 457, 45, 129, 18, 343)]
    [InlineData(854, 480, 48, 132, 18, 346)]
    [InlineData(960, 540, 54, 138, 23, 407)]
    [InlineData(1280, 600, 60, 144, 28, 468)]
    [InlineData(1147, 645, 64, 148, 31, 505)]
    [InlineData(811, 456, 57, 141, 18, 301)] // Eight rows: the buttons end above the HUD's bar (issue #1690).
    [InlineData(640, 360, 45, 129, 18, 217)]
    public void A_low_wide_window_stands_the_numbers_closer_together_down_to_457_rows(
        int width, int height, int heading, int statsTop, int lineHeight, int newRun)
    {
        var place = EndScreenLayout.For(width, height, MostLines);

        Assert.Equal(heading, place.Heading);
        Assert.Equal(statsTop, place.StatsTop);
        Assert.Equal(lineHeight, place.LineHeight);
        Assert.Equal(
            [new MenuRect((width - 380) / 2f, newRun, 380, 50), new MenuRect((width - 380) / 2f, newRun + 64, 380, 50)],
            place.Buttons);
    }

    // 16:9 and 21:9, every height from 457 up: both buttons inside the window, under the last number.
    [Theory]
    [InlineData(16, 9)]
    [InlineData(21, 9)]
    public void In_a_wide_window_from_457_rows_on_both_buttons_are_inside_it(int wide, int high)
    {
        for (var height = 457; height <= 1440; height++)
        {
            var width = ((height * wide) + high - 1) / high;
            var place = EndScreenLayout.For(width, height, MostLines);
            var window = new MenuRect(0, 0, width, height);
            var size = $"{width}x{height}";

            Assert.True(window.Encloses(place.Buttons[0]) && window.Encloses(place.Buttons[1]), $"{size}: a button leaves the window");
            Assert.True(place.Buttons[0].Y >= place.StatsTop + (MostLines * place.LineHeight), $"{size}: a button lies on the numbers");
            Assert.False(place.Buttons[0].Overlaps(place.Buttons[1]), $"{size}: the buttons lie on each other");
            Assert.True(place.LineHeight > NumberLetters, $"{size}: the lines of numbers run into each other");
            Assert.True(place.StatsTop > place.Heading + HeadingLetters, $"{size}: the numbers run into the heading");
        }
    }
}
