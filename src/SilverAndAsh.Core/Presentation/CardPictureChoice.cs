using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Which picture the window of the card of a piece of equipment shows (issue #1345): the card picture of the piece
/// (<c>assets/hud/karten/&lt;name&gt;.png</c>, the name being the one of its <see cref="WeaponKind"/> or
/// <see cref="ItemKind"/>) when that file is there, otherwise null - the card then keeps the sign of the HUD. A picture
/// that comes later for another piece needs no change in the code. Pure - the caller says which files exist.
/// </summary>
public static class CardPictureChoice
{
    /// <summary>The folder of the card pictures, below the HUD's.</summary>
    public const string Folder = "karten";

    /// <summary>The file name (without the folder) of the card picture of <paramref name="piece"/>, there or not.</summary>
    public static string FileName(Equipment piece)
    {
        ArgumentNullException.ThrowIfNull(piece);
        return (piece.Weapon is { } weapon ? weapon.ToString() : piece.Item!.Value.ToString()) + ".png";
    }

    /// <summary>
    /// The path of the card picture of <paramref name="piece"/> in <paramref name="hudDirectory"/>, or null if
    /// <paramref name="exists"/> says it is not there (the card then draws the HUD's sign).
    /// </summary>
    public static string? Pick(string hudDirectory, Equipment piece, Func<string, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(exists);
        var path = Path.Combine(hudDirectory, Folder, FileName(piece));
        return exists(path) ? path : null;
    }

    /// <summary>
    /// How much the picture is drawn enlarged to lie wholly in the window: the largest whole number that fits (crisp
    /// pixels), 1 at least while it fits at all; a picture larger than the window shrinks by the fraction that fits.
    /// </summary>
    public static float Scale(float pictureWidth, float pictureHeight, float windowWidth, float windowHeight)
    {
        if (pictureWidth <= 0f || pictureHeight <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(pictureWidth), "A picture has a size.");
        }

        var fit = MathF.Min(windowWidth / pictureWidth, windowHeight / pictureHeight);
        return fit >= 1f ? MathF.Floor(fit) : MathF.Max(fit, 0f);
    }
}
