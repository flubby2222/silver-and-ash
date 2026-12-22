namespace SilverAndAsh.Core.Tests;

/// <summary>The settings of the recording of the last seconds (issue #1038) in settings.json.</summary>
public sealed class ClipSettingsTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("silver-and-ash-clip-settings").FullName;

    private string FilePath => Path.Combine(folder, "settings.json");

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private GameSettings Load(string json)
    {
        File.WriteAllText(FilePath, json);
        return SettingsFile.Load(FilePath);
    }

    [Fact]
    public void A_file_without_the_entries_records_360_lines_15_times_a_second()
    {
        var settings = Load("""{ "masterVolume": 0.5 }""");

        Assert.True(settings.RecordClips);
        Assert.Equal(360, settings.ClipHeight);
        Assert.Equal(15, settings.ClipFramesPerSecond);
    }

    [Fact]
    public void The_three_entries_are_saved_and_read_again()
    {
        var saved = new GameSettings { RecordClips = false, ClipHeight = 270, ClipFramesPerSecond = 24 };

        Assert.True(SettingsFile.Save(saved, FilePath));

        Assert.Equal(saved, SettingsFile.Load(FilePath));
    }

    [Theory]
    [InlineData("10", "1", 180, 5)]
    [InlineData("4000", "240", 480, 30)]
    [InlineData("-360", "-15", 180, 5)]
    public void Numbers_outside_their_range_are_brought_back_into_it(
        string height, string framesPerSecond, int expectedHeight, int expectedFramesPerSecond)
    {
        var settings = Load($$"""{ "clipHeight": {{height}}, "clipFramesPerSecond": {{framesPerSecond}} }""");

        Assert.Equal(expectedHeight, settings.ClipHeight);
        Assert.Equal(expectedFramesPerSecond, settings.ClipFramesPerSecond);
    }

    [Theory]
    [InlineData("\"large\"")]
    [InlineData("300.5")]
    [InlineData("1e30")]
    public void A_wrong_entry_is_skipped(string height)
    {
        var settings = Load($$"""{ "clipHeight": {{height}}, "clipFramesPerSecond": 20 }""");

        Assert.Equal(360, settings.ClipHeight);
        Assert.Equal(20, settings.ClipFramesPerSecond);
    }
}
