namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The shape of the recording of the last seconds (issue #1038): how large each kept picture is and how many there are per
/// second.
/// </summary>
public readonly record struct ClipFormat(int Width, int Height, int FramesPerSecond)
{
    /// <summary>How far back the recording goes.</summary>
    public const int Seconds = 5;

    /// <summary>Red, green, blue and alpha, one byte each. The alpha byte means nothing.</summary>
    public const int BytesPerPixel = 4;

    public int FrameCount => Seconds * FramesPerSecond;

    public int BytesPerFrame => Width * Height * BytesPerPixel;

    /// <summary>The memory a full recording takes.</summary>
    public long TotalBytes => (long)BytesPerFrame * FrameCount;

    /// <summary>
    /// The pictures of a screen of <paramref name="screenWidth"/> x <paramref name="screenHeight"/>:
    /// <paramref name="wantedHeight"/> lines high (never more than the screen has), as wide as the screen's shape gives,
    /// rounded to an even number. Null while the screen has no size (minimised window).
    /// </summary>
    public static ClipFormat? For(int screenWidth, int screenHeight, int wantedHeight, int framesPerSecond)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(wantedHeight);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(framesPerSecond);
        if (screenWidth <= 0 || screenHeight <= 0)
        {
            return null;
        }

        var height = Math.Min(wantedHeight, screenHeight);
        var width = (int)Math.Round((double)height * screenWidth / screenHeight / 2d, MidpointRounding.AwayFromZero) * 2;
        return new ClipFormat(Math.Max(2, width), height, framesPerSecond);
    }
}

/// <summary>
/// The recording as it is handed over (issue #1038, the GIF writer of issue #1039 takes this): the pictures, oldest first,
/// each <see cref="ClipFormat.BytesPerFrame"/> bytes in rows from top to bottom. The receiver owns them.
/// </summary>
public sealed record ClipSnapshot(ClipFormat Format, IReadOnlyList<byte[]> Frames);
