using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The way of a walker up to a player on ground of different heights (issue #535): from where it has its footing to where he has
/// his (<see cref="Foothold"/>) - at the side of some steps its middle hangs over the floor below, and from there the way
/// would begin at the foot of the steps again. Where the height of the floor keeps it from him (<see cref="CutOff"/>) it goes to
/// the place nearest to him and waits there. On level ground it is the way of <see cref="EnemySteering.NextPoint"/>.
/// </summary>
internal sealed class Approach(EnemySteering steering, float radius, float height)
{
    private const float StepHeight = BodySizes.Player.StepHeight;

    // It stops this near to its place (metres), and goes on only once the player has drawn the place this far away: with one
    // measure for both it would set out and stop with every step he takes.
    private const float Arrives = 0.1f;
    private const float SetsOut = 0.5f;

    // So far its body keeps from the edge (metres): touching it, no straight way would end there (Pathfinder.CanWalkStraight).
    private const float Clear = 0.01f;

    private readonly CutOff _cutOff = new(StepHeight);
    private (Level Ways, (int X, int Z) Goal)? _searchedFor;
    private (int X, int Z) _nearest;
    private bool _isCutOff;

    /// <summary>True while it waits at the place nearest to a player it cannot get to.</summary>
    public bool Waits { get; private set; }

    /// <summary>The cell it waits in, or goes to for that; null while a way leads to the player.</summary>
    public (int X, int Z)? WaitingCell => _isCutOff && _searchedFor is not null ? _nearest : null;

    /// <summary>
    /// The point to head for from <paramref name="position"/>, as <see cref="EnemySteering.NextPoint"/>. Null if there is no way, or
    /// if it stands as near to the <paramref name="target"/> as it gets (<see cref="Waits"/>). It keeps out of the cells the
    /// <paramref name="others"/> wait in (itself may be among them): two in one place would push each other about.
    /// </summary>
    public Vector3? Next(Level ways, Level level, Vector3 position, Player target, IEnumerable<IEnemy>? others = null)
    {
        var from = Foothold.Of(level, ways, position, radius, height, StepHeight);
        var to = Foothold.Of(level, ways, target.Position, target.Body.Radius, target.Body.Height, StepHeight);

        // Asked first only while it is cut off: a search in vain looks at every cell, and would do so in every tick.
        if (!_isCutOff || !_cutOff.IsSo(level, from, to))
        {
            (_isCutOff, Waits) = (false, false);
            var next = steering.NextPoint(ways, level, from, to);
            if (next is not null || !_cutOff.IsSo(level, from, to))
            {
                return next;
            }

            (_isCutOff, _searchedFor) = (true, null);
        }

        return ToTheNearestPlace(ways, level, from, target.Position, others ?? []);
    }

    // The cell is searched only when the player changes his: of two equally near ones it keeps the one it set out for. And if
    // no way leads there any more: it was pushed down somewhere.
    private Vector3? ToTheNearestPlace(Level ways, Level level, Vector3 from, Vector3 target, IEnumerable<IEnemy> others)
    {
        var goal = Level.ToGrid(target.X, target.Z);
        if (_searchedFor != (ways, goal))
        {
            _searchedFor = null;   // its own cell is free again, too
            var taken = others.Where(other => other.IsHittable).Select(other => other.WaitingCell).OfType<(int X, int Z)>().ToHashSet();
            _nearest = Pathfinder.NearestReachable(ways, Level.ToGrid(from.X, from.Z), target, StepHeight, taken);
            _searchedFor = (ways, goal);
        }

        var place = PlaceIn(ways, _nearest, target);
        Waits = EnemySteering.FlatDistance(from, place) < (Waits ? SetsOut : Arrives);
        if (Waits)
        {
            return null;
        }

        var next = steering.NextPoint(ways, level, from, place);
        _searchedFor = next is null ? null : _searchedFor;
        return next;
    }

    // As near to the player as the body has room in the cell, whatever is beside it.
    private Vector3 PlaceIn(Level ways, (int X, int Z) cell, Vector3 target)
    {
        var middle = ways.CellCenter(cell.X, cell.Z);
        var room = (Level.CellSize / 2f) - radius - Clear;
        return middle with
        {
            X = Math.Clamp(target.X, middle.X - room, middle.X + room),
            Z = Math.Clamp(target.Z, middle.Z - room, middle.Z + room),
        };
    }
}
