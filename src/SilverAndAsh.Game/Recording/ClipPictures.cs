using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Recording;

/// <summary>
/// Writes a recording as single PNG pictures, frame-000.png being the oldest (issue #1038). It stands in until the GIF
/// writer of issue #1039 takes its place. Runs beside the game: only work for the processor, nothing for the graphics card.
/// </summary>
internal static unsafe class ClipPictures
{
    public static void Write(ClipSnapshot clip, string folder)
    {
        Directory.CreateDirectory(folder);
        var (width, height, _) = clip.Format;
        for (var index = 0; index < clip.Frames.Count; index++)
        {
            var frame = clip.Frames[index];

            // The screen's alpha means nothing; a picture with it would be see-through in places.
            for (var alpha = ClipFormat.BytesPerPixel - 1; alpha < frame.Length; alpha += ClipFormat.BytesPerPixel)
            {
                frame[alpha] = byte.MaxValue;
            }

            var path = Path.Combine(folder, $"frame-{index:000}.png");
            fixed (byte* data = frame)
            {
                var image = new Image
                {
                    Data = data, Width = width, Height = height, Mipmaps = 1, Format = PixelFormat.UncompressedR8G8B8A8,
                };
                if (!Raylib.ExportImage(image, path))
                {
                    throw new IOException($"Could not write '{path}'.");
                }
            }
        }
    }
}
