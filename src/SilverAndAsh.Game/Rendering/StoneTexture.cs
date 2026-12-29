using Raylib_cs;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// Turns a loaded texture into one of stone (issue #1545): the same colours, and in the alpha - which the level shader
/// uses for nothing else - the map of its joints (<see cref="StoneJoints"/>). Moss, earth, soot and water lie only on
/// textures that went through here.
/// </summary>
internal static unsafe class StoneTexture
{
    /// <summary>
    /// The stone texture made from <paramref name="texture"/>, which is freed. If the graphics card does not give the
    /// picture back, <paramref name="texture"/> itself: the stone then only stays bare. Filter and wrap are raylib's
    /// defaults again: set them afterwards.
    /// </summary>
    public static Texture2D From(Texture2D texture)
    {
        var image = Raylib.LoadImageFromTexture(texture);
        if (!Raylib.IsImageValid(image))
        {
            return texture;
        }

        Raylib.ImageFormat(ref image, PixelFormat.UncompressedR8G8B8A8);
        var bytes = new Span<byte>(image.Data, image.Width * image.Height * 4);
        var joints = StoneJoints.Of(bytes, image.Width, image.Height);
        for (var i = 0; i < joints.Length; i++)
        {
            bytes[(i * 4) + 3] = joints[i];
        }

        var stone = Raylib.LoadTextureFromImage(image);
        Raylib.UnloadImage(image);
        if (!Raylib.IsTextureValid(stone))
        {
            return texture;
        }

        Raylib.UnloadTexture(texture);
        return stone;
    }
}
