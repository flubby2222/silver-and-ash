using System.Buffers.Binary;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Writes a recording as an animated GIF that repeats for ever (issue #1039): one table of 256 colours for all pictures
/// (<see cref="GifPalette"/>), every picture whole and compressed (<see cref="GifLzw"/>). Needs no window.
/// </summary>
public static class GifWriter
{
    /// <summary>The largest width and height a GIF can name.</summary>
    private const int LargestSide = ushort.MaxValue;

    /// <summary>
    /// Writes <paramref name="clip"/> into <paramref name="target"/>, oldest picture first. The pictures are only read;
    /// their alpha means nothing.
    /// </summary>
    public static void Write(ClipSnapshot clip, Stream target)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(target);
        var (width, height, framesPerSecond) = clip.Format;
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, LargestSide);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, LargestSide);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(framesPerSecond);
        if (clip.Frames.Count == 0 || clip.Frames.Any(frame => frame.Length != clip.Format.BytesPerFrame))
        {
            throw new ArgumentException("A GIF needs at least one picture, each of the size of the recording.", nameof(clip));
        }

        var palette = GifPalette.For(clip.Frames);
        WriteStart(target, width, height, palette);

        var indices = new byte[width * height];
        var compression = new GifLzw();
        for (var frame = 0; frame < clip.Frames.Count; frame++)
        {
            WriteFrameStart(target, width, height, DelayOf(frame, framesPerSecond));
            palette.Map(clip.Frames[frame], indices);
            compression.Write(indices, target);
        }

        target.WriteByte(0x3B);
    }

    /// <summary>
    /// How long picture <paramref name="frame"/> is shown, in the hundredths of a second a GIF counts in. Where those do
    /// not divide, the pictures take turns, so that the whole recording keeps its length.
    /// </summary>
    public static int DelayOf(int frame, int framesPerSecond)
    {
        long Start(long picture) => ((picture * 100) + (framesPerSecond / 2)) / framesPerSecond;
        return (int)(Start(frame + 1L) - Start(frame));
    }

    // Header, size of the picture, the colour table and "repeat for ever".
    private static void WriteStart(Stream target, int width, int height, GifPalette palette)
    {
        target.Write("GIF89a"u8);
        WriteNumber(target, width);
        WriteNumber(target, height);
        target.Write([0xF7, 0, 0]);
        target.Write(palette.Colours);
        target.Write([0x21, 0xFF, 11]);
        target.Write("NETSCAPE2.0"u8);
        target.Write([3, 1, 0, 0, 0]);
    }

    // How long the picture stays and where it goes: the whole screen, over the one before.
    private static void WriteFrameStart(Stream target, int width, int height, int delay)
    {
        target.Write([0x21, 0xF9, 4, 0x04]);
        WriteNumber(target, delay);
        target.Write([0, 0]);
        target.Write([0x2C, 0, 0, 0, 0]);
        WriteNumber(target, width);
        WriteNumber(target, height);
        target.WriteByte(0);
    }

    private static void WriteNumber(Stream target, int value)
    {
        Span<byte> bytes = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, (ushort)value);
        target.Write(bytes);
    }
}
