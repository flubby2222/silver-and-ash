using System.Numerics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// The places of one room for its enemies, in the order they are tried (issue #1012): the points set by hand in the
/// template - for a bat those of the fliers first, for everybody else those on the ground first - and only when none of
/// them is left a random free floor cell (rooms without points: the boss room, rooms under test). A place counts only if
/// it keeps clear of the doors the room really has (<see cref="DoorClearance"/>), of the props and of the boss.
/// </summary>
internal sealed class EnemyPlaces
{
    private readonly float _spacing;
    private readonly List<(int X, int Z)> _onGround;
    private readonly List<(int X, int Z)> _inTheAir;
    private readonly List<(int X, int Z)> _anywhere;
    private readonly List<(int X, int Z)> _taken = [];

    /// <summary>
    /// The places of <paramref name="room"/>. <paramref name="floor"/> puts its floor cells in order, <paramref name="points"/>
    /// its points - two generators, so a template with one point more changes neither number nor kinds of the enemies.
    /// </summary>
    public EnemyPlaces(PlacedRoom room, IReadOnlyList<RoomDoor> doors, IReadOnlyCollection<(int X, int Z)> bosses, DifficultyBalance difficulty, Random floor, Random points)
    {
        _spacing = difficulty.Spacing;
        bool IsFree((int X, int Z) cell) =>
            DoorClearance.Keeps(cell, doors, difficulty) && !bosses.Contains(cell) && !room.HasPropPlace(cell);

        _anywhere = PlacementMath.Shuffled(room.FloorCells, floor).Where(IsFree).ToList();
        _onGround = PlacementMath.Shuffled(room.GhoulSlots, points).Where(IsFree).ToList();
        _inTheAir = PlacementMath.Shuffled(room.BatSlots, points).Where(IsFree).ToList();
    }

    /// <summary>Takes the next place for an enemy that <paramref name="flies"/> or not; null if the room has none left.</summary>
    public (int X, int Z)? Take(bool flies)
    {
        var points = flies ? _inTheAir.Concat(_onGround) : _onGround.Concat(_inTheAir);
        foreach (var cell in points.Concat(_anywhere).Where(KeepsSpacing))
        {
            _taken.Add(cell);
            return cell;
        }

        return null;
    }

    private bool KeepsSpacing((int X, int Z) cell) =>
        _taken.All(other => other != cell && Vector2.Distance(new(cell.X, cell.Z), new(other.X, other.Z)) * Level.CellSize >= _spacing);
}
