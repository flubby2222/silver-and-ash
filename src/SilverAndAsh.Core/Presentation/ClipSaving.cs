using SilverAndAsh.Core.Logging;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What F9 does with the recording of the last seconds (issue #1039): takes the pictures from the recorder, writes them as
/// a GIF on a thread of its own and says in the game what became of it. Only one recording is written at a time. All
/// members are for the thread of the game.
/// </summary>
public sealed class ClipSaving
{
    /// <summary>How long a notice stays on the screen.</summary>
    public const float NoticeSeconds = 6f;

    private readonly ClipRecorder recorder;
    private readonly string folder;
    private readonly string localAppData;
    private readonly FileLog? log;
    private readonly Func<ClipSnapshot, string, bool> write;
    private readonly Func<DateTime> now;

    private Thread? writer;
    private ClipSnapshot? inWriting;
    private volatile bool written;

    /// <summary><paramref name="write"/> and <paramref name="now"/> are for tests; the game writes with <see cref="ClipFiles.Save"/>.</summary>
    public ClipSaving(
        ClipRecorder recorder, string folder, string localAppData, FileLog? log,
        Func<ClipSnapshot, string, bool>? write = null, Func<DateTime>? now = null)
    {
        this.recorder = recorder;
        this.folder = folder;
        this.localAppData = localAppData;
        this.log = log;
        this.write = write ?? ((clip, path) => ClipFiles.Save(clip, path, log));
        this.now = now ?? (() => DateTime.Now);
    }

    /// <summary>Whether a GIF is being written right now.</summary>
    public bool Writing => writer is { IsAlive: true };

    /// <summary>The file of the recording taken last; empty before the first one.</summary>
    public string Target { get; private set; } = string.Empty;

    /// <summary>The first line of the notice.</summary>
    public string Headline { get; private set; } = string.Empty;

    /// <summary>The second line of the notice, may be empty.</summary>
    public string Detail { get; private set; } = string.Empty;

    public float NoticeSecondsLeft { get; private set; }

    /// <summary>
    /// Once per frame of the run. <paramref name="asked"/>: the key for the recording was pressed. Never waits for the
    /// writing.
    /// </summary>
    public void Update(bool asked, float frameSeconds)
    {
        NoticeSecondsLeft = MathF.Max(0f, NoticeSecondsLeft - frameSeconds);
        if (writer is { IsAlive: false })
        {
            Collect();
        }

        if (asked)
        {
            HandOver();
        }
    }

    /// <summary>Waits until a GIF that is being written is whole; the game does that after its window is gone.</summary>
    public void Finish() => writer?.Join();

    private void HandOver()
    {
        if (writer is not null)
        {
            ClipFiles.Tell(() => log?.Info("Clip: the last recording is still being written."));
            Say("Still saving the last GIF");
            return;
        }

        if (recorder.Take() is not { } clip)
        {
            ClipFiles.Tell(() => log?.Info("Clip: nothing recorded."));
            Say("Nothing recorded");
            return;
        }

        var target = Path.Combine(folder, ClipFiles.NameFor(now()));
        Target = target;
        inWriting = clip;
        written = false;

        // A thread of its own, below the game's: the pictures of play come first. Not a background thread, so the
        // process does not end in the middle of a file.
        writer = new Thread(() => written = TryWrite(clip, target)) { Name = "GIF writer", Priority = ThreadPriority.BelowNormal };
        writer.Start();
        Say("Saving GIF...");
    }

    // Runs on the thread of the writer. Nothing may leave it: an exception there would end the game.
    private bool TryWrite(ClipSnapshot clip, string target)
    {
        try
        {
            return write(clip, target);
        }
        catch (Exception exception)
        {
            ClipFiles.Tell(() => log?.Error($"Clip: could not write '{target}'.", exception));
            return false;
        }
    }

    private void Collect()
    {
        writer = null;

        // The memory of the written pictures serves the next ones, so pressing the key again and again costs no more.
        recorder.GiveBack(inWriting!);
        inWriting = null;

        if (written)
        {
            Say("GIF saved", ClipFiles.Shown(Target, localAppData));
        }
        else
        {
            Say("GIF could not be saved", "See the log file.");
        }
    }

    private void Say(string headline, string detail = "")
    {
        Headline = headline;
        Detail = detail;
        NoticeSecondsLeft = NoticeSeconds;
    }
}
