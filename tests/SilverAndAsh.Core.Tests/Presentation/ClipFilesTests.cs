using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Tests.Logging;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The GIF files of the recording: writing one, what the log says and what is deleted (issues #1038, #1039).</summary>
public sealed class ClipFilesTests : IDisposable
{
    private readonly TemporaryDirectory folder = new();

    public void Dispose() => folder.Dispose();

    // Two pixels a picture, see-through as the screen may leave them; the first byte tells the pictures apart.
    private static ClipSnapshot Clip(int pictures) => new(
        new ClipFormat(2, 1, 15),
        [.. Enumerable.Range(0, pictures).Select(number => new byte[] { (byte)(number * 16), 40, 80, 0, 120, 160, 200, 8 })]);

    private (bool Saved, string Said) Save(ClipSnapshot clip, string target, Func<string, Stream>? create = null)
    {
        string file;
        bool saved;
        using (var log = FileLog.Start(Path.Combine(folder.Path, "logs")))
        {
            saved = ClipFiles.Save(clip, target, log, create);
            file = log.FilePath;
        }

        return (saved, File.ReadAllText(file));
    }

    private static string Name(int day) => ClipFiles.NameFor(new DateTime(2026, 11, day, 12, 30, 0));

    private static IEnumerable<string?> Names(string directory) =>
        Directory.GetFiles(directory).Select(Path.GetFileName).Order(StringComparer.Ordinal);

    [Fact]
    public void The_pictures_are_in_the_GIF_oldest_first_and_their_alpha_does_not_count()
    {
        var target = Path.Combine(folder.Path, "clip", Name(1));

        var (saved, said) = Save(Clip(3), target);

        Assert.True(saved);
        Assert.Equal([Name(1)], Names(Path.Combine(folder.Path, "clip")));
        var gif = GifReading.Read(File.ReadAllBytes(target));
        Assert.Equal((2, 1), (gif.Width, gif.Height));
        Assert.Equal(3, gif.Frames.Count);
        for (var picture = 0; picture < 3; picture++)
        {
            Assert.Equal(new byte[] { (byte)(picture * 16), 40, 80, 120, 160, 200 }, gif.Pixels(picture));
        }

        Assert.Contains("[INFO ] Clip: 3 pictures of 2 x 1, 15 per second", said);
    }

    [Fact]
    public void A_path_with_characters_beyond_the_code_page_is_written()
    {
        var target = Path.Combine(folder.Path, "Łukasz 山田", "clip", Name(1));

        var (saved, said) = Save(Clip(2), target);

        Assert.True(saved);
        Assert.Equal(2, GifReading.Read(File.ReadAllBytes(target)).Frames.Count);
        Assert.Contains("[INFO ] Clip: 2 pictures", said);
    }

    [Fact]
    public void A_picture_that_cannot_be_written_is_an_error_and_no_success()
    {
        var target = Path.Combine(folder.Path, "clip", Name(1));
        var broken = new ClipSnapshot(new ClipFormat(2, 1, 15), [new byte[3]]);

        var (saved, said) = Save(broken, target);

        Assert.False(saved);
        Assert.Empty(Directory.GetFiles(Path.Combine(folder.Path, "clip")));
        Assert.Contains("[ERROR] Clip: could not write", said);
        Assert.DoesNotContain("[INFO ]", said);
    }

    // A disk that runs full while the file is being written: the file is there, the first write into it fails.
    private sealed class FullDisk : MemoryStream
    {
        public static Stream At(string path)
        {
            File.WriteAllText(path, "half a picture");
            return new FullDisk();
        }

        public override void Write(byte[] buffer, int offset, int count) => throw Full();

        public override void Write(ReadOnlySpan<byte> buffer) => throw Full();

        public override void WriteByte(byte value) => throw Full();

        private static IOException Full() => new("There is not enough space on the disk.");
    }

    [Fact]
    public void A_write_that_fails_half_way_is_an_error_and_leaves_no_half_file()
    {
        var target = Path.Combine(folder.Path, "clip", Name(1));

        var (saved, said) = Save(Clip(3), target, FullDisk.At);

        Assert.False(saved);
        Assert.Empty(Directory.GetFiles(Path.Combine(folder.Path, "clip")));
        Assert.Contains("[ERROR] Clip: could not write", said);
        Assert.Contains("not enough space", said);
        Assert.DoesNotContain("[INFO ]", said);
    }

    // The log lies on the same disk (review of PR #1422). The half file goes first: that makes room for the line.
    [Fact]
    public void On_a_full_disk_the_half_file_goes_before_the_line_in_the_log()
    {
        var target = Path.Combine(folder.Path, "clip", Name(1));
        var disk = new FullLogDisk();
        var halfFileAtTheLine = new List<bool>();
        disk.Asked = () => halfFileAtTheLine.Add(File.Exists(target + ".part"));
        using var log = FileLog.Start(Path.Combine(folder.Path, "logs"), time: disk);
        disk.Full = true;

        var saved = ClipFiles.Save(Clip(3), target, log, FullDisk.At);

        Assert.False(saved);
        Assert.Empty(Directory.GetFiles(Path.Combine(folder.Path, "clip")));
        Assert.Equal([false], halfFileAtTheLine);
    }

    [Fact]
    public void A_GIF_that_is_whole_counts_as_saved_even_if_the_log_takes_no_line()
    {
        for (var day = 1; day <= 25; day++)
        {
            folder.CreateFile(Name(day));
        }

        var disk = new FullLogDisk();
        using var log = FileLog.Start(Path.Combine(folder.Path, "logs"), time: disk);
        disk.Full = true;

        var saved = ClipFiles.Save(Clip(1), Path.Combine(folder.Path, Name(26)), log);

        Assert.True(saved);
        Assert.Equal(Enumerable.Range(7, 20).Select(Name), folder.FileNames());
    }

    [Fact]
    public void A_folder_that_cannot_be_made_costs_the_recording_only()
    {
        var taken = Path.Combine(folder.Path, "taken");
        File.WriteAllText(taken, "a file, not a folder");

        var (saved, said) = Save(Clip(1), Path.Combine(taken, Name(1)));

        Assert.False(saved);
        Assert.Contains("[ERROR] Clip: could not write", said);
        Assert.DoesNotContain("[INFO ]", said);
    }

    [Fact]
    public void A_file_that_is_already_there_is_not_overwritten()
    {
        var target = folder.CreateFile(Name(1));

        var (saved, _) = Save(Clip(1), target);

        Assert.False(saved);
        Assert.Equal(Name(1), File.ReadAllText(target));
        Assert.Equal([Name(1)], folder.FileNames());
    }

    [Fact]
    public void The_folder_keeps_the_newest_recordings()
    {
        for (var day = 1; day <= 25; day++)
        {
            folder.CreateFile(Name(day));
        }

        Save(Clip(1), Path.Combine(folder.Path, Name(26)));

        Assert.Equal(20, ClipFiles.FilesToKeep);
        Assert.Equal(Enumerable.Range(7, 20).Select(Name), folder.FileNames());
    }

    [Fact]
    public void Nothing_the_recorder_did_not_make_is_ever_deleted()
    {
        var own = Path.GetFileNameWithoutExtension(Name(1));
        string[] others =
        [
            "holiday.gif", "clip.gif", $"{own} (copy).gif", $"my-{own}.gif", $"{own}.GIF", $"{own}.gif.bak",
            "clip-20261399-101010-123.gif", "notes.part", "holiday.gif.part",
        ];
        foreach (var name in others)
        {
            folder.CreateFile(name);
        }

        // What the stand-in of issue #1038 wrote: a folder of pictures; and a folder that looks like a recording.
        var pictures = Directory.CreateDirectory(Path.Combine(folder.Path, "20261101-123000-000")).FullName;
        File.WriteAllText(Path.Combine(pictures, "frame-000.png"), "picture");
        Directory.CreateDirectory(Path.Combine(folder.Path, Name(2)));
        folder.CreateFile(Name(3));
        folder.CreateFile(Name(4));

        var deleted = ClipFiles.DeleteOldest(folder.Path, 1, Path.Combine(folder.Path, Name(4)));

        Assert.Equal([Path.Combine(folder.Path, Name(3))], deleted);
        Assert.Equal(others.Append(Name(4)).Order(StringComparer.Ordinal), folder.FileNames());
        Assert.True(File.Exists(Path.Combine(pictures, "frame-000.png")));
        Assert.True(Directory.Exists(Path.Combine(folder.Path, Name(2))));
    }

    [Fact]
    public void An_unfinished_file_of_an_earlier_run_is_removed()
    {
        folder.CreateFile(Name(1) + ".part");
        folder.CreateFile(Name(2));

        ClipFiles.DeleteOldest(folder.Path, 20, Path.Combine(folder.Path, Name(2)));

        Assert.Equal([Name(2)], folder.FileNames());
    }

    [Fact]
    public void The_recording_just_written_stays_even_if_the_clock_went_back()
    {
        folder.CreateFile(Name(1));
        folder.CreateFile(Name(8));
        folder.CreateFile(Name(9));

        ClipFiles.DeleteOldest(folder.Path, 2, Path.Combine(folder.Path, Name(1)));

        Assert.Equal([Name(1), Name(9)], folder.FileNames());
    }

    [Fact]
    public void A_file_that_cannot_be_deleted_is_skipped()
    {
        folder.CreateFile(Name(1));
        folder.CreateFile(Name(2));
        folder.CreateFile(Name(3));

        var deleted = ClipFiles.DeleteOldest(folder.Path, 1, Path.Combine(folder.Path, Name(3)), delete: path =>
        {
            if (path.EndsWith(Name(2), StringComparison.Ordinal))
            {
                throw new UnauthorizedAccessException("read-only");
            }

            File.Delete(path);
        });

        Assert.Equal([Path.Combine(folder.Path, Name(1))], deleted);
        Assert.Equal([Name(2), Name(3)], folder.FileNames());
    }

    [Fact]
    public void A_name_says_when_the_recording_was_taken()
    {
        var name = ClipFiles.NameFor(new DateTime(2026, 12, 22, 9, 5, 3, 7));

        Assert.Equal("clip-20261222-090503-007.gif", name);
        Assert.True(ClipFiles.IsOwnName(name));
    }

    [Fact]
    public void The_game_shows_the_path_without_the_name_of_the_user()
    {
        var appData = Path.Combine(folder.Path, "Local");
        var path = Path.Combine(appData, "SilverAndAsh", "recordings", Name(1));

        Assert.Equal("%LOCALAPPDATA%" + path[appData.Length..], ClipFiles.Shown(path, appData));
        Assert.Equal(path, ClipFiles.Shown(path, Path.Combine(folder.Path, "Loc")));
        Assert.Equal(path, ClipFiles.Shown(path, string.Empty));
    }
}
