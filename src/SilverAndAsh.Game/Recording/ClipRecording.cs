using System.Globalization;
using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Input;

namespace SilverAndAsh.Game.Recording;

/// <summary>
/// The recording of the last seconds in the running game (issue #1038): follows the settings, keeps the pictures of play and
/// hands them over at F9. <see cref="ClipRecorder"/> in Core decides what is kept.
/// </summary>
internal sealed class ClipRecording : IDisposable
{
    /// <summary>The key that hands the recording over.</summary>
    public const KeyboardKey Key = KeyboardKey.F9;

    private readonly FileLog? log;
    private readonly string folder;
    private readonly ScreenCamera camera = new();
    private readonly ClipRecorder recorder;
    private Task writing = Task.CompletedTask;

    public ClipRecording(string folder, FileLog? log)
    {
        this.folder = folder;
        this.log = log;
        recorder = new ClipRecorder(camera);
    }

    /// <summary>The memory a full recording in its present shape takes; 0 while there is none.</summary>
    public long MemoryBytes => recorder.Format?.TotalBytes ?? 0;

    /// <summary>
    /// Once per drawn frame of the run, between drawing and Raylib.EndDrawing. While the world stands still (menu, end
    /// screen) nothing is added, so the recording keeps the last seconds of play.
    /// </summary>
    public void AfterDrawing(GameSettings settings, object run, bool playing, float frameSeconds)
    {
        if (!settings.RecordClips)
        {
            recorder.Stop();
            camera.Dispose();
            return;
        }

        if (playing && ClipFormat.For(
                Raylib.GetRenderWidth(), Raylib.GetRenderHeight(), settings.ClipHeight, settings.ClipFramesPerSecond) is { } format)
        {
            recorder.Frame(run, format, frameSeconds);
        }
    }

    /// <summary>F9: the recording is written beside the game.</summary>
    public void HandOverWhenAsked()
    {
        if (!Controls.IsKeyPressed(Key))
        {
            return;
        }

        if (!writing.IsCompleted)
        {
            log?.Info("Clip: the last recording is still being written.");
            return;
        }

        if (recorder.Take() is not { } clip)
        {
            log?.Info("Clip: nothing recorded.");
            return;
        }

        var target = Path.Combine(folder, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture));
        writing = Task.Run(() => Write(clip, target));
    }

    /// <summary>Waits for a recording still being written, then lets the card's memory go.</summary>
    public void Dispose()
    {
        writing.Wait();
        camera.Dispose();
    }

    // A full disk or a locked folder costs the recording, never the game.
    private void Write(ClipSnapshot clip, string target)
    {
        try
        {
            ClipPictures.Write(clip, target);
            log?.Info($"Clip: {clip.Frames.Count} pictures of {clip.Format.Width} x {clip.Format.Height}, "
                + $"{clip.Format.FramesPerSecond} per second, in '{target}'.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            log?.Error($"Clip: could not write the pictures into '{target}'.", exception);
        }
    }
}
