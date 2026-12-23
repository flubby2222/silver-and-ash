using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Tests.Logging;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>What F9 does: one GIF at a time, beside the game, and a notice about it (issue #1039).</summary>
public sealed class ClipSavingTests : IDisposable
{
    private const float At60 = 1f / 60f;

    private static readonly ClipFormat Format = new(4, 2, 15);
    private static readonly DateTime Now = new(2026, 12, 22, 10, 11, 12, 345);

    private readonly TemporaryDirectory folder = new();
    private readonly ClipRecorder recorder = new(new Camera());
    private readonly object run = new();

    // The writing waits here until the test lets it go on.
    private readonly ManualResetEventSlim gate = new();
    private readonly List<(ClipSnapshot Clip, string Path, int Thread)> written = [];

    private bool writeSucceeds = true;
    private bool writeThrows;

    private sealed class Camera : IClipCamera
    {
        public void Shoot(int width, int height)
        {
        }

        public void Fetch(Span<byte> target) => target.Fill(40);
    }

    public void Dispose()
    {
        // Not disposed: after a failed test a writing thread may still wait at it.
        gate.Set();
        folder.Dispose();
    }

    private ClipSaving Saving(FileLog? log = null) => new(
        recorder, Path.Combine(folder.Path, "recordings"), folder.Path, log,
        write: (clip, path) =>
        {
            written.Add((clip, path, Environment.CurrentManagedThreadId));
            gate.Wait(TimeSpan.FromSeconds(30));
            return writeThrows ? throw new IOException("There is not enough space on the disk.") : writeSucceeds;
        },
        now: () => Now);

    private void Draw(int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            recorder.Frame(run, Format, At60);
        }
    }

    // Lets the writing end and lets the saving notice that it did.
    private void Complete(ClipSaving saving)
    {
        gate.Set();
        saving.Finish();
        saving.Update(asked: false, At60);
    }

    [Fact]
    public void F9_returns_while_the_GIF_is_still_being_written_and_says_where_it_went()
    {
        var saving = Saving();
        Draw(20);

        saving.Update(asked: true, At60);

        // The write is held back, yet Update has returned: the game goes on.
        Assert.True(saving.Writing);
        Assert.Equal("Saving GIF...", saving.Headline);
        Complete(saving);
        Assert.False(saving.Writing);
        Assert.Equal("GIF saved", saving.Headline);
        var target = Path.Combine(folder.Path, "recordings", "clip-20261222-101112-345.gif");
        Assert.Equal(target, Assert.Single(written).Path);
        Assert.NotEqual(Environment.CurrentManagedThreadId, written[0].Thread);
        Assert.Equal("%LOCALAPPDATA%" + target[folder.Path.Length..], saving.Detail);
        Assert.Equal(ClipSaving.NoticeSeconds, saving.NoticeSecondsLeft);
    }

    [Fact]
    public void While_one_GIF_is_being_written_no_second_one_starts()
    {
        var saving = Saving();
        Draw(20);
        saving.Update(asked: true, At60);
        Draw(20);
        var kept = recorder.Count;

        saving.Update(asked: true, At60);

        Assert.Equal("Still saving the last GIF", saving.Headline);
        Assert.Equal(kept, recorder.Count);   // nothing was taken: the recording goes on
        Assert.True(kept > 0);
        Complete(saving);
        Assert.Single(written);
        saving.Update(asked: true, At60);
        saving.Finish();
        Assert.Equal(2, written.Count);
    }

    [Fact]
    public void A_GIF_that_could_not_be_written_is_said()
    {
        var saving = Saving();
        writeSucceeds = false;
        Draw(20);
        saving.Update(asked: true, At60);

        Complete(saving);

        Assert.Equal("GIF could not be saved", saving.Headline);
        Assert.Equal("See the log file.", saving.Detail);
    }

    // An exception that leaves the thread of the writer ends the game (review of PR #1422).
    [Fact]
    public void A_write_that_throws_is_said_and_the_next_recording_works()
    {
        string file;
        using (var log = FileLog.Start(Path.Combine(folder.Path, "logs")))
        {
            file = log.FilePath;
            var saving = Saving(log);
            writeThrows = true;
            Draw(20);
            saving.Update(asked: true, At60);

            Complete(saving);

            Assert.Equal("GIF could not be saved", saving.Headline);
            Assert.Equal("See the log file.", saving.Detail);
            writeThrows = false;
            Draw(20);
            saving.Update(asked: true, At60);
            Complete(saving);
            Assert.Equal("GIF saved", saving.Headline);
            Assert.Equal(2, written.Count);
        }

        Assert.Contains("[ERROR] Clip: could not write", File.ReadAllText(file));
    }

    // The log lies on the same full disk: neither thread may die of a line it cannot write.
    [Fact]
    public void A_log_that_takes_no_line_does_not_end_the_game()
    {
        var disk = new FullLogDisk();
        using var log = FileLog.Start(Path.Combine(folder.Path, "logs"), time: disk);
        disk.Full = true;
        var saving = Saving(log);
        writeThrows = true;

        saving.Update(asked: true, At60);
        Assert.Equal("Nothing recorded", saving.Headline);
        Draw(20);
        saving.Update(asked: true, At60);
        saving.Update(asked: true, At60);
        Assert.Equal("Still saving the last GIF", saving.Headline);
        Complete(saving);

        Assert.Equal("GIF could not be saved", saving.Headline);
    }

    [Fact]
    public void With_nothing_recorded_nothing_is_written()
    {
        var saving = Saving();

        saving.Update(asked: true, At60);

        Assert.Equal("Nothing recorded", saving.Headline);
        Assert.False(saving.Writing);
        Assert.Empty(written);
    }

    [Fact]
    public void The_notice_goes_away_after_a_while()
    {
        var saving = Saving();
        Assert.Equal(0f, saving.NoticeSecondsLeft);
        saving.Update(asked: true, At60);

        saving.Update(asked: false, ClipSaving.NoticeSeconds - 1f);
        Assert.Equal(1f, saving.NoticeSecondsLeft, 3);
        saving.Update(asked: false, 2f);
        Assert.Equal(0f, saving.NoticeSecondsLeft);
    }

    // Pressing F9 again and again must not cost the memory of one recording each time (issue #1039).
    [Fact]
    public void The_memory_of_a_written_recording_serves_the_next_one()
    {
        var saving = Saving();
        Draw(400);
        saving.Update(asked: true, At60);
        Complete(saving);

        Draw(400);
        saving.Update(asked: true, At60);
        saving.Finish();

        var (first, second) = (written[0].Clip.Frames, written[1].Clip.Frames);
        Assert.Equal(Format.FrameCount, first.Count);
        Assert.Equal(Format.FrameCount, second.Count);
        Assert.All(second, picture => Assert.Contains(first, other => ReferenceEquals(other, picture)));
    }

    [Fact]
    public void The_game_writes_a_real_GIF()
    {
        var target = Path.Combine(folder.Path, "recordings");
        var saving = new ClipSaving(recorder, target, folder.Path, log: null, now: () => Now);
        Draw(20);

        saving.Update(asked: true, At60);
        saving.Finish();
        saving.Update(asked: false, At60);

        Assert.Equal("GIF saved", saving.Headline);
        var gif = GifReading.Read(File.ReadAllBytes(Path.Combine(target, "clip-20261222-101112-345.gif")));
        Assert.Equal((4, 2), (gif.Width, gif.Height));
        Assert.Equal(5, gif.Frames.Count);
    }
}
