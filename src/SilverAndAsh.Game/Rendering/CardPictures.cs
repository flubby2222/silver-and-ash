using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The card pictures of the pieces of equipment (issue #1345), loaded when a card first asks for one and kept until the
/// HUD goes. Which file belongs to a piece, and whether there is one, <see cref="CardPictureChoice"/> decides; a piece
/// without a picture - or with one that cannot be read - gets null, and the card draws the sign of the HUD.
/// </summary>
internal sealed class CardPictures : IDisposable
{
    private readonly string _hudDirectory;
    private readonly Dictionary<string, Texture2D?> _textures = [];

    public CardPictures(string hudDirectory)
    {
        _hudDirectory = hudDirectory;
    }

    /// <summary>The card picture of <paramref name="piece"/>, or null (HUD sign instead).</summary>
    public Texture2D? For(Equipment piece)
    {
        var path = CardPictureChoice.Pick(_hudDirectory, piece, File.Exists);
        if (path is null)
        {
            return null;
        }

        if (_textures.TryGetValue(path, out var known))
        {
            return known;
        }

        var texture = Raylib.LoadTexture(path);
        Texture2D? loaded = texture.Width > 0 ? texture : null;
        if (loaded is not null)
        {
            Raylib.SetTextureFilter(texture, TextureFilter.Point);
        }

        _textures[path] = loaded;
        return loaded;
    }

    public void Dispose()
    {
        foreach (var texture in _textures.Values)
        {
            if (texture is { } loaded)
            {
                Raylib.UnloadTexture(loaded);
            }
        }

        _textures.Clear();
    }
}
