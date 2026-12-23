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

    [Fact]
    public void As_delivered_the_recording_shows_the_hud()
    {
        Assert.False(GameSettings.Default.ClipWithoutHud);
        Assert.Equal(ClipRecorderChoice.On, GameSettings.Default.ClipChoice);
    }

    // Way D of issue #1040: one row, three values. Right and Enter (step 0) go forward, Left goes back.
    [Theory]
    [InlineData(ClipRecorderChoice.Off, 1, ClipRecorderChoice.On)]
    [InlineData(ClipRecorderChoice.On, 1, ClipRecorderChoice.NoHud)]
    [InlineData(ClipRecorderChoice.NoHud, 1, ClipRecorderChoice.Off)]
    [InlineData(ClipRecorderChoice.Off, -1, ClipRecorderChoice.NoHud)]
    [InlineData(ClipRecorderChoice.NoHud, -1, ClipRecorderChoice.On)]
    [InlineData(ClipRecorderChoice.On, -1, ClipRecorderChoice.Off)]
    [InlineData(ClipRecorderChoice.Off, 0, ClipRecorderChoice.On)]
    [InlineData(ClipRecorderChoice.On, 0, ClipRecorderChoice.NoHud)]
    [InlineData(ClipRecorderChoice.NoHud, 0, ClipRecorderChoice.Off)]
    public void The_clip_recorder_steps_through_its_three_values(ClipRecorderChoice from, int step, ClipRecorderChoice to)
    {
        var settings = With(from).ChangedClipRecorder(step);

        Assert.Equal(to, settings.ClipChoice);
        Assert.Equal(to != ClipRecorderChoice.Off, settings.RecordClips);
        Assert.Equal(to == ClipRecorderChoice.NoHud, settings.ClipWithoutHud);
    }

    [Theory]
    [InlineData(ClipRecorderChoice.Off, true, false)]
    [InlineData(ClipRecorderChoice.On, true, false)]
    [InlineData(ClipRecorderChoice.NoHud, true, true)]
    public void Each_value_is_saved_in_fields_of_its_own_and_read_again(ClipRecorderChoice choice, bool written, bool withoutHud)
    {
        var saved = With(choice);

        Assert.Equal(written, SettingsFile.Save(saved, FilePath));

        var file = File.ReadAllText(FilePath);
        Assert.Contains($"\"recordClips\": {(choice == ClipRecorderChoice.Off ? "false" : "true")}", file);
        Assert.Contains($"\"clipWithoutHud\": {(withoutHud ? "true" : "false")}", file);
        var loaded = SettingsFile.Load(FilePath);
        Assert.Equal(choice, loaded.ClipChoice);
        Assert.Equal(saved, loaded);
    }

    [Theory]
    [InlineData("true", ClipRecorderChoice.On)]
    [InlineData("false", ClipRecorderChoice.Off)]
    public void An_older_file_keeps_its_off_or_on(string recordClips, ClipRecorderChoice choice) =>
        Assert.Equal(choice, Load($$"""{ "recordClips": {{recordClips}} }""").ClipChoice);

    // Only a file edited by hand holds this: off stays off.
    [Fact]
    public void Without_hud_means_nothing_while_the_recorder_is_off() =>
        Assert.Equal(ClipRecorderChoice.Off, Load("""{ "recordClips": false, "clipWithoutHud": true }""").ClipChoice);

    private static GameSettings With(ClipRecorderChoice choice) => new()
    {
        RecordClips = choice != ClipRecorderChoice.Off,
        ClipWithoutHud = choice == ClipRecorderChoice.NoHud,
    };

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
