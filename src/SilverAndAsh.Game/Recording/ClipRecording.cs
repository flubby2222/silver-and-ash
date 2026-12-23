using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Game.Input;

namespace SilverAndAsh.Game.Recording;

/// <summary>
/// The recording of the last seconds in the running game (issue #1038): follows the settings, keeps the pictures of play and
/// hands them over at F9. <see cref="ClipRecorder"/> in Core decides what is kept, <see cref="ClipSaving"/> writes the GIF
/// (issue #1039).
/// </summary>
internal sealed class ClipRecording : IDisposable
{
    /// <summary>The key that hands the recording over.</summary>
    public const KeyboardKey Key = KeyboardKey.F9;

    private readonly ScreenCamera camera = new();
    private readonly ClipRecorder recorder;

    public ClipRecording(string folder, FileLog? log)
    {
        recorder = new ClipRecorder(camera, log);
        Saving = new ClipSaving(recorder, folder, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), log);
    }

    /// <summary>What F9 does, and the notice about it.</summary>
    public ClipSaving Saving { get; }

    /// <summary>For the bench (--bench), which writes its GIF into a folder of its own.</summary>
    public ClipRecorder Recorder => recorder;

    /// <summary>The memory a full recording in its present shape takes; 0 while there is none.</summary>
    public long MemoryBytes => recorder.Format?.TotalBytes ?? 0;

    /// <summary>
    /// Once per drawn frame of the run, at the moment <see cref="ClipFrameOrder"/> gives. While the world stands still
    /// (menu, end screen) nothing is added, so the recording keeps the last seconds of play.
    /// </summary>
    public void Record(GameSettings settings, object run, bool playing, float frameSeconds)
    {
        if (!settings.RecordClips)
        {
            recorder.Stop();
            camera.Dispose();
            return;
        }

        // Also while paused: the old pictures go the moment the setting changes (issue #1040).
        recorder.LeaveOutHud(settings.ClipWithoutHud);
        if (playing && ClipFormat.For(
                Raylib.GetRenderWidth(), Raylib.GetRenderHeight(), settings.ClipHeight, settings.ClipFramesPerSecond) is { } format)
        {
            recorder.Frame(run, format, frameSeconds);
        }
    }

    /// <summary>Once per frame of the run: F9 writes the recording as a GIF beside the game.</summary>
    public void HandOverWhenAsked() => Saving.Update(Controls.IsKeyPressed(Key), Raylib.GetFrameTime());

    /// <summary>Lets the card's memory go; the window must still be open. A GIF still being written goes on.</summary>
    public void Dispose() => camera.Dispose();

    /// <summary>
    /// Waits for a GIF still being written. The game calls this after its window is closed, so quitting right after F9
    /// shows no frozen window (issue #1039).
    /// </summary>
    public void FinishWriting() => Saving.Finish();
}
