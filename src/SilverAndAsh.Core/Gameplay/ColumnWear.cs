using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// How much the free-standing columns of a level have taken (issue #590): every blow of Gorm (chain swing or shock wave)
/// that strikes a column counts once per attack; after <see cref="HitsToBreak"/> blows it breaks. Part of the game
/// state of one world - the level itself stays unchanged; the world leaves the broken columns out of the level it
/// plays in.
/// </summary>
public sealed class ColumnWear
{
    private readonly Dictionary<Column, int> _hits = [];
    private readonly HashSet<Column> _broken = [];

    /// <summary>Creates the wear of a level whose columns break after <paramref name="hitsToBreak"/> blows (at least 1).</summary>
    public ColumnWear(int hitsToBreak)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(hitsToBreak, 1);
        HitsToBreak = hitsToBreak;
    }

    /// <summary>Blows a column takes before it breaks (<see cref="ColumnsBalance.HitsToBreak"/>).</summary>
    public int HitsToBreak { get; }

    /// <summary>The columns that have broken.</summary>
    public IReadOnlyCollection<Column> Broken => _broken;

    /// <summary>Blows <paramref name="column"/> has taken so far.</summary>
    public int HitsOn(Column column) => _hits.GetValueOrDefault(column);

    /// <summary>True once <paramref name="column"/> has broken.</summary>
    public bool IsBroken(Column column) => _broken.Contains(column);

    /// <summary>
    /// One blow on <paramref name="column"/>: it counts, reports <see cref="ColumnHit"/> and - with its last blow -
    /// breaks and reports <see cref="ColumnBroke"/>. A broken column takes no more blows. <paramref name="height"/>
    /// is the world height the blow struck at (where it is heard).
    /// </summary>
    public void Strike(Column column, float height, ICollection<GameEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (IsBroken(column))
        {
            return;
        }

        Count(column, HitsOn(column) + 1, height, events);
    }

    /// <summary>
    /// Issue #1232: <paramref name="column"/> breaks at once, whatever it has taken - Gorm's charge runs into it. The
    /// same events as its last blow: <see cref="ColumnHit"/> with all <see cref="HitsToBreak"/> blows, then
    /// <see cref="ColumnBroke"/>. A broken column gives nothing.
    /// </summary>
    public void Shatter(Column column, float height, ICollection<GameEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (IsBroken(column))
        {
            return;
        }

        Count(column, HitsToBreak, height, events);
    }

    // The column has now taken `hits` blows; with the last it breaks.
    private void Count(Column column, int hits, float height, ICollection<GameEvent> events)
    {
        _hits[column] = hits;
        var place = new Vector3(column.X, height, column.Z);
        events.Add(new ColumnHit(column, hits, HitsToBreak) { Place = place });
        if (hits >= HitsToBreak)
        {
            _broken.Add(column);
            events.Add(new ColumnBroke(column) { Place = place });
        }
    }
}
