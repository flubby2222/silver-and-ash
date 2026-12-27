using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Which file a model of the fixed fittings is drawn from (issue #1416). The broken edge round a hole in a wall
/// (<see cref="FittedModel.FollowsMasonry"/>) shows the stones of the wall it was broken out of: with those of another variant
/// one would see an upright seam where it meets the wall.
/// </summary>
public static class MasonryLook
{
    // Such a model stands just inside its room and looks out through the wall, which is one cell thick: this far on lies the
    // cell before the wall, in metres.
    private const float ToTheCellOutside = 1.5f * Level.CellSize;

    /// <summary>
    /// The variant of the wall <paramref name="piece"/> looks out of: that of the room outside, as its walls are drawn there
    /// (<see cref="LevelGeometry.CellOf"/>). Bare earth has no masonry: then A.
    /// </summary>
    public static TextureVariant WallOf(FittedModel piece, SurfaceVariants surfaces)
    {
        ArgumentNullException.ThrowIfNull(piece);
        ArgumentNullException.ThrowIfNull(surfaces);
        var outside = piece.Position + (Vector3.TransformNormal(Vector3.UnitZ, piece.Placement) * ToTheCellOutside);
        var (x, z) = Level.ToGrid(outside.X, outside.Z);
        var wall = surfaces.At(x, z, SurfaceKind.Wall);
        return wall == TextureVariant.Earth ? TextureVariant.A : wall;
    }

    /// <summary>
    /// The file of <paramref name="piece"/> without the ending. <paramref name="drawn"/> says which variant is really drawn for
    /// one that is asked for: a wall whose texture is missing falls back to another, and the edge with it.
    /// </summary>
    public static string FileOf(FittedModel piece, SurfaceVariants surfaces, Func<TextureVariant, TextureVariant> drawn)
    {
        ArgumentNullException.ThrowIfNull(piece);
        ArgumentNullException.ThrowIfNull(drawn);
        return piece.FollowsMasonry ? piece.FileFor(drawn(WallOf(piece, surfaces))) : piece.Model;
    }
}
