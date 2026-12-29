using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// The solids of a <see cref="Level"/> cell by cell (issue #1007): every step of a ray and of a straight way asks about one
/// point, and in a level full of props only the few solids of that point's cell can answer. A solid that names no
/// <see cref="ILevelSolid.Extent"/> is in every cell's list, so it is asked everywhere, in the same order as in
/// <see cref="Level.Solids"/>.
/// </summary>
internal sealed class SolidIndex
{
    // Added on every side of an extent, so rounding at a cell's edge never hides a solid from a point in it.
    private const float Hair = 0.001f;

    private readonly IReadOnlyList<ILevelSolid> _everywhere;
    private readonly Dictionary<(int X, int Z), List<ILevelSolid>> _byCell = [];

    /// <summary>The index over <paramref name="solids"/>.</summary>
    public SolidIndex(IReadOnlyList<ILevelSolid> solids)
    {
        _everywhere = [.. solids.Where(solid => solid.Extent is null)];
        foreach (var cell in solids.SelectMany(CellsOf))
        {
            _byCell[cell] = [];
        }

        foreach (var solid in solids)
        {
            foreach (var cell in solid.Extent is null ? _byCell.Keys : CellsOf(solid))
            {
                _byCell[cell].Add(solid);
            }
        }
    }

    /// <summary>The solids that may hold a point of cell (<paramref name="x"/>, <paramref name="z"/>).</summary>
    public IReadOnlyList<ILevelSolid> At(int x, int z) =>
        _byCell.Count > 0 && _byCell.TryGetValue((x, z), out var solids) ? solids : _everywhere;

    private static IEnumerable<(int X, int Z)> CellsOf(ILevelSolid solid) =>
        solid.Extent is { } extent ? extent.Cells(Hair) : [];
}
