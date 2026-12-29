using System.Globalization;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// Issue #1591 (review of PR #1663): docs/design/musik-architektur.md names the bars and the length of the boss piece by
/// hand; both follow the table in Core.
/// </summary>
public class MusicDocTableTests
{
    private static readonly string[] Doc = File.ReadAllLines(RepositoryFiles.Find("docs/design/musik-architektur.md"));

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    // The cells of the only table row in lines[from..] that starts with the given first cell.
    private static string[] Row(string first, int from = 0) =>
        Doc.Skip(from).First(line => line.StartsWith($"| {first} |", StringComparison.Ordinal))
            .Split('|', StringSplitOptions.TrimEntries)[1..^1];

    [Fact]
    public void The_length_of_the_boss_piece_in_the_documentation_is_that_of_the_table_in_core()
    {
        var piece = MusicPieces.BossR43;
        var seconds = (double)piece.Bars * piece.TicksPerBar / SimulationClock.TicksPerSecond;

        Assert.Equal(piece.Bars.ToString(German), Row("Takte")[1]);
        var row = Row("`boss-r43`");
        Assert.Equal($"{seconds.ToString("0.000", German)} s", row[4]);
        Assert.Equal(piece.Bars.ToString(German), row[5]);
    }

    [Theory]
    [InlineData("Phase 1", BossSections.Phase1)]
    [InlineData("Percussion", BossSections.Percussion)]
    [InlineData("Phase-1-Schleife", BossSections.Phase1Loop)]
    [InlineData("Riser", BossSections.Riser)]
    [InlineData("Drop", BossSections.Drop)]
    [InlineData("Phase-2-Schleife", BossSections.Phase2)]
    [InlineData("Ausklang", BossSections.Outro)]
    public void The_cut_plan_in_the_documentation_names_the_bars_and_seconds_of_the_section_in_core(string name, string section)
    {
        var piece = MusicPieces.BossR43;
        var expected = piece.Section(section);
        var last = expected.FirstBar + expected.Bars - 1;
        var secondsPerBar = piece.TicksPerBar / SimulationClock.TicksPerSecond;
        var heading = Array.FindIndex(Doc, line => line.StartsWith("### Schnittplan für `boss-r43`", StringComparison.Ordinal));
        Assert.True(heading >= 0, "The cut plan is gone.");

        var row = Row(name, heading);

        Assert.Equal($"{expected.FirstBar}–{last}", row[1]);
        Assert.Equal($"{(expected.FirstBar - 1) * secondsPerBar}–{last * secondsPerBar} s", row[2]);
    }
}
