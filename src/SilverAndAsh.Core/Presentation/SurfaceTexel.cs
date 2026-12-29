using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// One texel of the world's stone, 1/64 m wide: where the layers of <see cref="SurfaceLayerLook"/> are decided (issue
/// #1545). It is found from the place alone, so the same stone keeps its moss whoever looks at it from wherever.
/// </summary>
/// <param name="Centre">Its middle in the world, on the surface.</param>
/// <param name="IsFloor">On top of something: a floor, a sill, a step.</param>
/// <param name="IsWall">On something upright. Neither: under a ceiling, where only soot and water lie.</param>
/// <param name="X">Its column in the plane of the surface.</param>
/// <param name="Y">Its row there: up on a wall, toward +z on a floor.</param>
/// <param name="Plane">Tells planes apart, so that two walls do not show the same speckles.</param>
/// <param name="AboveFloor">Metres above the floor of its cell.</param>
/// <param name="First">Metres to the nearest wall or column.</param>
/// <param name="Second">Metres to the second-nearest wall: small in the corners of a room.</param>
public readonly record struct SurfaceTexel(
    Vector3 Centre, bool IsFloor, bool IsWall, int X, int Y, int Plane, float AboveFloor, float First, float Second)
{
    /// <summary>A normal that points up by more than this belongs to a floor (down: to a ceiling).</summary>
    public const float FloorFrom = 0.7f;

    /// <summary>What lies flat but higher than this (metres) is a ledge: moss likes it better than the floor.</summary>
    public const float LedgeFrom = 0.08f;

    // Added to texel numbers so that they are never negative (whole numbers are cut toward 0 in C# and in the shader).
    private const int Shift = 8192;

    /// <summary>On top of something that stands out of the floor.</summary>
    public bool IsLedge => IsFloor && AboveFloor > LedgeFrom;

    /// <summary>The texel at <paramref name="point"/> of a surface facing <paramref name="normal"/>.</summary>
    public static SurfaceTexel At(SurfaceLayerGrid grid, Vector3 point, Vector3 normal)
    {
        ArgumentNullException.ThrowIfNull(grid);

        // Snapped half a texel inside the surface: a plane on a border between texels cannot flip from one to the other.
        var q = (point - (normal * (0.5f / SurfaceLayerLook.TexelsPerMetre))) * SurfaceLayerLook.TexelsPerMetre;
        var (x, y, z) = ((int)MathF.Floor(q.X), (int)MathF.Floor(q.Y), (int)MathF.Floor(q.Z));
        var centre = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) / SurfaceLayerLook.TexelsPerMetre;
        centre -= normal * Vector3.Dot(centre - point, normal);
        (x, y, z) = (x + Shift, y + Shift, z + Shift);

        var (floor, wall) = (normal.Y > FloorFrom, MathF.Abs(normal.Y) <= FloorFrom);
        var (column, row, plane) = !wall ? (x, z, 100000 + y)
            : MathF.Abs(normal.X) > MathF.Abs(normal.Z) ? (normal.X > 0f ? (2 * Shift) - z : z, y, 200000 + (x / 4))
            : (normal.Z > 0f ? x : (2 * Shift) - x, y, 300000 + (z / 4));

        var before = centre + (normal * 0.1f);
        var (cellX, cellZ) = Level.ToGrid(before.X, before.Z);
        var around = grid.At(cellX, cellZ);
        var (first, second) = around.Near(new Vector2(before.X - (cellX * Level.CellSize), before.Z - (cellZ * Level.CellSize)));
        return new SurfaceTexel(centre, floor, wall, column, row, plane, centre.Y - around.Floor, first, second);
    }

    /// <summary>The dot pattern (0..1) at the texel <paramref name="up"/> rows above: pinned to the stone, not to the picture.</summary>
    public float Dots(int up = 0) => (Dithering.BayerMatrix[((Y + up) & 3) * 4 + (X & 3)] + 0.5f) / 16f;

    /// <summary>The dot pattern as a small push up or down: it frays every edge of a layer.</summary>
    public float Ragged(int up = 0) => (Dots(up) - 0.5f) * 0.13f;
}
