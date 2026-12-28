namespace SilverAndAsh.Core.World;

/// <summary>Cells of a level that belong together, such as those of one room. Two sets with the same cells are equal.</summary>
public sealed class CellSet : IEquatable<CellSet>
{
    private readonly HashSet<(int X, int Z)> _cells;

    /// <summary>The set of <paramref name="cells"/>.</summary>
    public CellSet(IEnumerable<(int X, int Z)> cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        _cells = [.. cells];
    }

    /// <summary>True if the cell (<paramref name="x"/>, <paramref name="z"/>) is one of them.</summary>
    public bool Contains(int x, int z) => _cells.Contains((x, z));

    /// <inheritdoc/>
    public bool Equals(CellSet? other) => other is not null && (ReferenceEquals(this, other) || _cells.SetEquals(other._cells));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as CellSet);

    /// <inheritdoc/>
    public override int GetHashCode() => _cells.Aggregate(_cells.Count, (hash, cell) => hash ^ cell.GetHashCode());
}
