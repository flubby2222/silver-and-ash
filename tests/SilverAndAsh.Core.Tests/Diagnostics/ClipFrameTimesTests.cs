using System.Globalization;
using SilverAndAsh.Core.Diagnostics;

namespace SilverAndAsh.Core.Tests.Diagnostics;

/// <summary>
/// Issue #1860: the file and the lines of <c>--clip-times</c>. The measuring itself needs a window and is shown in the pull
/// request with a stutter of 50 ms built into a copy of the game.
/// </summary>
public class ClipFrameTimesTests
{
    [Fact]
    public void A_stutter_of_50_ms_is_named_with_its_picture_and_tick()
    {
        var times = new ClipFrameTimes();
        for (var picture = 0; picture < 60; picture++)
        {
            times.Add(picture * 2, picture == 37 ? 52.5 : 2.0, 0.5);
        }

        var summary = times.Summary();

        Assert.Equal("longest picture: frame-0037 (tick 74) with 52.500 ms", summary[1]);
        Assert.DoesNotContain(summary, line => line.StartsWith("longest picture after", StringComparison.Ordinal));
        Assert.StartsWith("drawing: 60 frames: mean 2.842 ms", summary[0]);
    }

    [Fact]
    public void A_longest_first_picture_does_not_hide_the_stutter_after_it()
    {
        var times = new ClipFrameTimes();
        times.Add(0, 180.0, 0);
        times.Add(2, 2.0, 0.4);
        times.Add(4, 52.0, 0.4);
        times.Add(6, 2.0, 0.4);

        var summary = times.Summary();

        Assert.Equal("longest picture: frame-0000 (tick 0) with 180.000 ms", summary[1]);
        Assert.Equal("longest picture after the first: frame-0002 (tick 4) with 52.000 ms", summary[2]);
    }

    [Fact]
    public void A_stutter_between_two_pictures_is_named_as_the_longest_update()
    {
        var times = new ClipFrameTimes();
        times.Add(0, 3.0, 0);
        times.Add(2, 2.0, 0.4);
        times.Add(4, 2.0, 50.25);

        Assert.Equal("longest update: before frame-0002 (tick 4) with 50.250 ms", times.Summary()[^1]);
    }

    [Fact]
    public void A_longest_first_update_does_not_hide_the_stutter_after_it()
    {
        var times = new ClipFrameTimes();
        times.Add(0, 3.0, 0);
        times.Add(2, 2.0, 115.0);
        times.Add(4, 2.0, 0.4);
        times.Add(6, 2.0, 50.5);

        var summary = times.Summary();

        Assert.Equal("longest update: before frame-0001 (tick 2) with 115.000 ms", summary[^2]);
        Assert.Equal("longest update after the first: before frame-0003 (tick 6) with 50.500 ms", summary[^1]);
    }

    [Fact]
    public void One_picture_has_neither_a_second_longest_nor_an_update()
    {
        var times = new ClipFrameTimes();
        times.Add(0, 3.0, 0);

        Assert.Equal(2, times.Summary().Count);
    }

    [Fact]
    public void The_file_says_what_is_measured_and_has_one_line_per_picture()
    {
        var before = CultureInfo.CurrentCulture;
        string csv;
        try
        {
            // A German computer writes a decimal comma unless told otherwise.
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var times = new ClipFrameTimes();
            times.Add(0, 180.5, 0);
            times.Add(2, 2.25, 0.125);
            csv = times.Csv();
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }

        var lines = csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(ClipFrameTimes.Notes.Select(note => "# " + note), lines.TakeWhile(line => line.StartsWith('#')));
        Assert.Equal(["picture,tick,draw_ms,update_ms", "0,0,180.500,0.000", "1,2,2.250,0.125"], lines.Skip(ClipFrameTimes.Notes.Count));
        Assert.Contains(ClipFrameTimes.Notes, note => note.StartsWith("Debug build, hidden window", StringComparison.Ordinal));
        Assert.Contains(ClipFrameTimes.Notes, note => note.Contains("saving it as PNG is not counted", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(-1.0, 0.0)]
    [InlineData(double.NaN, 0.0)]
    [InlineData(1.0, double.PositiveInfinity)]
    public void A_time_that_is_none_is_refused(double draw, double update) =>
        Assert.Throws<ArgumentException>(() => new ClipFrameTimes().Add(0, draw, update));

    [Fact]
    public void Without_a_picture_there_is_no_summary() => Assert.Throws<InvalidOperationException>(() => new ClipFrameTimes().Summary());
}
