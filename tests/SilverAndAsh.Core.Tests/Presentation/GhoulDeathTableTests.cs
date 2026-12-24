using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Tests.Logging;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The table of the ghoul's falls (issue #1480): whole as checked in, and refused with a warning when anything is wrong with it.</summary>
public sealed class GhoulDeathTableTests : IDisposable
{
    private readonly TemporaryDirectory _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void The_checked_in_table_has_falls_for_every_death_and_body()
    {
        var sets = DyingGhoul.Deaths().Select(row => DyingGhoul.Table.Falls((GhoulDeathStyle)row[0], (bool)row[1])).ToList();

        Assert.Equal(6, sets.Count);
        Assert.Equal(257, sets.Sum(falls => falls.Length));
        Assert.All(sets, falls => Assert.All(falls, fall => Assert.Equal(GhoulDeathTable.Samples, fall.Length)));
    }

    [Fact]
    public void The_checked_in_table_is_loaded_with_its_checksum()
    {
        var (table, log) = Load(DyingGhoul.TablePath);

        Assert.NotNull(table);
        Assert.DoesNotContain("WARN", log, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_missing_table_is_a_warning()
    {
        WriteList(File.ReadAllBytes(DyingGhoul.TablePath));

        AssertRefused(Path.Combine(_folder.Path, GhoulDeathTable.FileName), "missing");
    }

    [Fact]
    public void A_missing_checksum_list_is_a_warning() =>
        AssertRefused(Write(File.ReadAllBytes(DyingGhoul.TablePath)), "could not be read");

    [Fact]
    public void A_damaged_table_is_a_warning()
    {
        var whole = File.ReadAllBytes(DyingGhoul.TablePath);
        WriteList(whole);
        whole[5000] ^= 1;

        AssertRefused(Write(whole), "SHA-256");
    }

    [Theory]
    [InlineData("cut off", "could not be read")]
    [InlineData("a byte too long", "left over")]
    [InlineData("a set missing", "sets of falls")]
    [InlineData("a set twice", "twice")]
    [InlineData("an unknown death", "No such set")]
    [InlineData("an unknown body", "No such set")]
    [InlineData("a set without falls", "No such set")]
    [InlineData("empty", "could not be read")]
    public void A_table_that_makes_no_sense_is_a_warning_even_if_its_checksum_is_right(string what, string warning)
    {
        var whole = File.ReadAllBytes(DyingGhoul.TablePath);
        var broken = what switch
        {
            "cut off" => whole[..^100],
            "a byte too long" => [.. whole, 0],
            "a set missing" => [5, .. whole[1..SetStart(whole, 5)]],
            "a set twice" => [7, .. whole[1..], .. whole[1..SetStart(whole, 1)]],
            "an unknown death" => [whole[0], 9, .. whole[2..]],
            "an unknown body" => [.. whole[..2], 2, .. whole[3..]],
            "a set without falls" => [.. whole[..3], 0, .. whole[4..]],
            _ => Array.Empty<byte>(),
        };
        WriteList(broken);

        AssertRefused(Write(broken), warning);
    }

    // Where the set with this number begins: 3 bytes in front of each, 72 for each tick of a fall.
    private static int SetStart(byte[] table, int set)
    {
        var at = 1;
        for (var i = 0; i < set; i++)
        {
            at += 3 + (table[at + 2] * GhoulDeathTable.Samples * 72);
        }

        return at;
    }

    private void AssertRefused(string path, string warning)
    {
        var (table, log) = Load(path);

        Assert.Null(table);
        var line = Assert.Single(log.Split('\n'), text => text.Contains("Ghoul deaths", StringComparison.Ordinal));
        Assert.Contains("WARN", line, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(warning, line, StringComparison.Ordinal);
    }

    private (GhoulDeathTable? Table, string Log) Load(string path)
    {
        using var log = FileLog.Start(Path.Combine(_folder.Path, "logs"));
        var table = GhoulDeathTable.TryLoad(path, log);
        var file = log.FilePath;
        log.Dispose();
        return (table, File.ReadAllText(file));
    }

    private void WriteList(byte[] content) => File.WriteAllText(
        Path.Combine(_folder.Path, ModelChecksums.FileName), ModelChecksums.LineFor(GhoulDeathTable.FileName, content));

    private string Write(byte[] content)
    {
        var path = Path.Combine(_folder.Path, GhoulDeathTable.FileName);
        File.WriteAllBytes(path, content);
        return path;
    }
}
