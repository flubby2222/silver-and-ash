using SilverAndAsh.Core.Logging;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Writes a recording as single PNG pictures, frame-000.png being the oldest (issue #1038). It stands in until the GIF
/// writer of issue #1039 takes its place. The game only turns a picture into the bytes of a PNG; the files are written
/// here by .NET, which reports a write that breaks off and takes any character in a path.
/// </summary>
public static class ClipPictureFiles
{
    /// <summary>
    /// Writes every picture of <paramref name="clip"/> into <paramref name="folder"/> and says in the log how it went. A
    /// full disk or a locked folder costs the recording, never the game. <paramref name="encodePng"/> gets the pixels of a
    /// picture (RGBA), its width and its height, and returns the PNG file, or null if it cannot make one.
    /// </summary>
    public static void Write(ClipSnapshot clip, string folder, Func<byte[], int, int, byte[]?> encodePng, FileLog? log)
    {
        ArgumentNullException.ThrowIfNull(clip);
        ArgumentNullException.ThrowIfNull(encodePng);
        var (width, height, framesPerSecond) = clip.Format;
        var written = 0;
        try
        {
            Directory.CreateDirectory(folder);
            foreach (var frame in clip.Frames)
            {
                // The screen's alpha means nothing; a picture with it would be see-through in places.
                for (var alpha = ClipFormat.BytesPerPixel - 1; alpha < frame.Length; alpha += ClipFormat.BytesPerPixel)
                {
                    frame[alpha] = byte.MaxValue;
                }

                var path = Path.Combine(folder, $"frame-{written:000}.png");
                var png = encodePng(frame, width, height) ?? throw new IOException($"Could not encode '{path}'.");
                File.WriteAllBytes(path, png);
                written++;
            }

            log?.Info($"Clip: {written} pictures of {width} x {height}, {framesPerSecond} per second, in '{folder}'.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            log?.Error(
                $"Clip: could not write the pictures into '{folder}'; {written} of {clip.Frames.Count} written.", exception);
        }
    }
}
