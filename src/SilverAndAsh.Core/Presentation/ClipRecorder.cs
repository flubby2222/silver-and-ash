namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Takes the pictures of the screen for the recording (issue #1038). The game does this with the graphics card, the tests
/// with a stand-in. A picture is ordered first and fetched later, so that reading it back need not stall the frame.
/// </summary>
public interface IClipCamera
{
    /// <summary>Orders a picture of the screen as drawn right now, scaled to this size. It replaces one not fetched.</summary>
    void Shoot(int width, int height);

    /// <summary>Writes the ordered picture into <paramref name="target"/> (RGBA, rows from top to bottom).</summary>
    void Fetch(Span<byte> target);
}

/// <summary>
/// Keeps the last <see cref="ClipFormat.Seconds"/> seconds of play (issue #1038): when a picture is due, and what goes into
/// the <see cref="ClipBuffer"/>. Presentation only; the simulation never sees it.
/// </summary>
public sealed class ClipRecorder(IClipCamera camera)
{
    // Sums of frame times end a hair short of the interval; without this a picture would come a frame late.
    private const float Tolerance = 0.001f;

    private ClipBuffer? buffer;
    private object? run;
    private float waited;
    private bool ordered;

    /// <summary>How many pictures are kept (an ordered one not yet fetched does not count).</summary>
    public int Count => buffer?.Count ?? 0;

    /// <summary>The shape of the recording, null while there is none.</summary>
    public ClipFormat? Format => buffer?.Format;

    /// <summary>
    /// Once per drawn frame of play, after drawing. A new <paramref name="playing"/> run starts the recording afresh, and
    /// so does a new <paramref name="format"/> (the window changed its shape). <paramref name="frameSeconds"/> is the real
    /// time the frame stood for. Frames that are not passed in (menu, end screen) leave the recording as it is.
    /// </summary>
    public void Frame(object playing, ClipFormat format, float frameSeconds)
    {
        ArgumentNullException.ThrowIfNull(playing);
        var interval = 1f / format.FramesPerSecond;
        if (buffer is null || buffer.Format != format)
        {
            buffer = new ClipBuffer(format);
            Restart();
        }
        else if (!ReferenceEquals(run, playing))
        {
            buffer.Clear();
            Restart();
        }

        run = playing;
        waited += frameSeconds;
        if (waited < interval - Tolerance)
        {
            return;
        }

        Collect();
        camera.Shoot(format.Width, format.Height);
        ordered = true;

        // What is over counts towards the next picture; after a long stall there is no catching up.
        waited = waited >= 2 * interval ? 0f : waited - interval;
    }

    /// <summary>Hands over the recording, oldest picture first, and starts afresh; null if there is nothing.</summary>
    public ClipSnapshot? Take()
    {
        Collect();
        return buffer is null || buffer.Count == 0 ? null : buffer.Take();
    }

    /// <summary>The recording is switched off: forgets everything and lets the memory go.</summary>
    public void Stop()
    {
        buffer = null;
        run = null;
        ordered = false;
    }

    // The first picture of a fresh recording is due at once, and the wait counts from it.
    private void Restart()
    {
        waited = float.PositiveInfinity;
        ordered = false;
    }

    private void Collect()
    {
        if (!ordered || buffer is null)
        {
            return;
        }

        camera.Fetch(buffer.NextPlace());
        buffer.Keep();
        ordered = false;
    }
}
