using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The level ghouls and Gorm find their way in: <see cref="GameWorld.EnemyLevel"/> with the cells of standing chests (and the
/// well, the risen staircase - issue #1001 - and the teleporters - issue #1611) as walls, so they plan a way round a chest
/// instead of pushing against it. Not the cell a player stands in (on a chest) - the way to them must stay findable. It is
/// only a map for planning: it has no enemy starts (a chest may stand where an enemy started), and the player's start and the
/// dummies' cells stay open.
/// <para>
/// Every walker asks for it in every tick, so looking whether those cells have changed makes no object (issue #1733): the
/// lists below are written anew each time, belong to this world and never leave this class. Only the map itself does, and
/// that is a level of its own, which never changes.
/// </para>
/// </summary>
internal sealed class EnemyWays(
    IReadOnlyList<Player> players, IReadOnlyList<Chest> chests, WellOfSirius? well, IReadOnlyList<Teleporter> teleporters)
{
    private readonly HashSet<(int X, int Z)> _open = [];
    private Level? _map;
    private IReadOnlyList<(int X, int Z)> _propCells = [];

    // The cells as they are now, and as they were when the map was made.
    private List<(int X, int Z)> _walls = [];
    private List<(int X, int Z)> _wallsOfTheMap = [];
    private List<(int X, int Z)> _openPropCells = [];
    private List<(int X, int Z)> _openPropCellsOfTheMap = [];

    private Stairs? _stairs;
    private IReadOnlyList<(int X, int Z)> _stairsCells = [];

    /// <summary>The level of the enemies has changed: the next one who asks gets a new map.</summary>
    public void Forget() => _map = null;

    /// <summary>The map over <paramref name="level"/>, the same one as long as none of its cells changes.</summary>
    public Level Map(Level level, Stairs? stairs)
    {
        if (_map is null)
        {
            _propCells = PropWays.CellsWithProps(level);
        }

        FindOpenCells(level);
        FindWalls(stairs);
        FindOpenPropCells();
        if (_map is null || !_walls.SequenceEqual(_wallsOfTheMap) || !_openPropCells.SequenceEqual(_openPropCellsOfTheMap))
        {
            (_walls, _wallsOfTheMap) = (_wallsOfTheMap, _walls);
            (_openPropCells, _openPropCellsOfTheMap) = (_openPropCellsOfTheMap, _openPropCells);
            _map = Draw(level);
        }

        return _map;
    }

    private void FindOpenCells(Level level)
    {
        _open.Clear();
        for (var i = 0; i < players.Count; i++)
        {
            _open.Add(Level.ToGrid(players[i].Position.X, players[i].Position.Z));
        }

        _open.Add((level.PlayerStartX, level.PlayerStartZ));
        for (var i = 0; i < level.DummyCells.Count; i++)
        {
            _open.Add(level.DummyCells[i]);
        }
    }

    private void FindWalls(Stairs? stairs)
    {
        _walls.Clear();
        for (var i = 0; i < chests.Count; i++)
        {
            if (EnemyObstacles.Blocks(chests[i]))
            {
                AddWall(Level.ToGrid(chests[i].Position.X, chests[i].Position.Z));
            }
        }

        if (well is not null)
        {
            AddWall((well.Plan.X, well.Plan.Z));
        }

        for (var i = 0; i < teleporters.Count; i++)
        {
            AddWall((teleporters[i].Plan.X, teleporters[i].Plan.Z));
        }

        // Once risen it never moves.
        if (!ReferenceEquals(stairs, _stairs))
        {
            _stairs = stairs;
            _stairsCells = stairs is null ? [] : Stairs.CellsAt(new Vector2(stairs.Position.X, stairs.Position.Z));
        }

        for (var i = 0; i < _stairsCells.Count; i++)
        {
            AddWall(_stairsCells[i]);
        }
    }

    private void AddWall((int X, int Z) cell)
    {
        if (!_open.Contains(cell))
        {
            _walls.Add(cell);
        }
    }

    private void FindOpenPropCells()
    {
        _openPropCells.Clear();
        for (var i = 0; i < _propCells.Count; i++)
        {
            if (_open.Contains(_propCells[i]))
            {
                _openPropCells.Add(_propCells[i]);
            }
        }
    }

    private Level Draw(Level level)
    {
        var map = _wallsOfTheMap.Count == 0 ? level : WithWalls(level, _wallsOfTheMap);

        // Issue #1007: the cells of props too, as far as that cuts off no way (PropWays) - again not the one of a player.
        var closed = PropWays.CellsToClose(map, _propCells.Where(cell => !_open.Contains(cell)));
        return closed.Count == 0 ? map : WithWalls(map, closed);
    }

    private static Level WithWalls(Level level, IEnumerable<(int X, int Z)> cells) =>
        level.WithEnemies([], []).WithCells(cells.Select(cell => (cell.X, cell.Z, Cell.Wall)));
}
