using Raylib_cs;

namespace SilverAndAsh.Game.Recording;

/// <summary>
/// Turns one picture of a recording into the bytes of a PNG file (issue #1038); the files themselves are written by
/// <see cref="Core.Presentation.ClipPictureFiles"/>. Only work for the processor, nothing for the graphics card.
/// </summary>
internal static unsafe class ClipPictures
{
    /// <summary>The PNG file of an RGBA picture, rows from top to bottom; null if Raylib cannot make one.</summary>
    public static byte[]? Png(byte[] pixels, int width, int height)
    {
        // The file type as C wants it, ending in a zero.
        ReadOnlySpan<byte> type = [(byte)'.', (byte)'p', (byte)'n', (byte)'g', 0];
        fixed (byte* data = pixels)
        fixed (byte* fileType = type)
        {
            var image = new Image
            {
                Data = data, Width = width, Height = height, Mipmaps = 1, Format = PixelFormat.UncompressedR8G8B8A8,
            };
            var size = 0;
            var file = Raylib.ExportImageToMemory(image, (sbyte*)fileType, &size);
            if (file is null)
            {
                return null;
            }

            // The memory is Raylib's: copy it, then give it back.
            try
            {
                return new ReadOnlySpan<byte>(file, size).ToArray();
            }
            finally
            {
                Raylib.MemFree(file);
            }
        }
    }
}
