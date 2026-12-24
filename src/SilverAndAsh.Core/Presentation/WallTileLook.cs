using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The models of the wall pieces (issue #1543), built by tools/models/wall_tiles.py. One file per module with the texture
/// of wall A, wall_tile_{module}.glb, and one picture per other wall variant, wall_tile_{module}_{b,c,d}.png, that stands
/// in for it - the shape is the same on every wall.
/// <para>
/// File space: origin in the middle of the cell's wall on the floor, the wall's face at z = 0, the piece standing out
/// toward +z and going into the wall toward -z; every module lies at its real height.
/// </para>
/// </summary>
public static class WallTileLook
{
    /// <summary>The one part of every file.</summary>
    public const string Part = "body";

    private static readonly RigPart[] AllParts = [new(Part, null)];

    private static readonly TextureVariant[] Others = [TextureVariant.B, TextureVariant.C, TextureVariant.D];

    /// <summary>The parts in the order of the rig: one, fixed.</summary>
    public static IReadOnlyList<RigPart> Parts => AllParts;

    /// <summary>Every module of every kind, each once.</summary>
    public static IReadOnlyList<string> Modules { get; } = [.. WallTileShape.All.SelectMany(shape => shape.Modules).Distinct()];

    /// <summary>The model of <paramref name="module"/>.</summary>
    public static string FileName(string module) => $"wall_tile_{module}.glb";

    /// <summary>The pictures of <paramref name="module"/> for the walls B, C and D, in the order of <see cref="Alternate"/>.</summary>
    public static IReadOnlyList<string> Pictures(string module) =>
        [.. Others.Select(variant => $"wall_tile_{module}_{variant.ToString().ToLowerInvariant()}.png")];

    /// <summary>
    /// Which of <see cref="Pictures"/> a module wears on a wall of <paramref name="variant"/> - null: the model's own
    /// (wall A, and any variant the modules have no picture of).
    /// </summary>
    public static int? Alternate(TextureVariant variant) => Array.IndexOf(Others, variant) is var index and >= 0 ? index : null;

    /// <summary>Where the piece stands: on the floor in the middle of its wall, looking into the cell.</summary>
    public static (Vector3 Position, Vector3 Facing) Place(Level level, WallTile tile)
    {
        ArgumentNullException.ThrowIfNull(tile);
        return WallPillarLook.Place(level, tile.X, tile.Z, tile.Side);
    }

    /// <summary>
    /// <paramref name="level"/> with the holes of <paramref name="tiles"/> in its walls - for drawing only. The level the
    /// game plays in never has them.
    /// </summary>
    public static Level WithHoles(Level level, IEnumerable<WallTile> tiles)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(tiles);
        return level.WithWallCutouts([.. level.WallCutouts, .. tiles.Select(tile => tile.Cutout)]);
    }
}
