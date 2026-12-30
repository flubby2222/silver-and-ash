using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The spiral staircase of the boss room (decision record 0007): in its middle, or where the fittings of the room have a
/// hole in the ceiling for it (issue #1813). It rises out of the floor once the boss
/// is dead; when it stands, "[F] Climb the stairs" wins the run. With F, so nobody wins by accident before picking up
/// the boss's loot.
/// </summary>
public sealed class Stairs : IInteractable
{
    /// <summary>Radius of the staircase (its steps around the pole), in metres.</summary>
    public const float Radius = StairsBody.Radius;

    /// <summary>
    /// Height the staircase is built for, in metres: the ceiling of a boss room of normal height (issue #723), so it
    /// leads up to the next level and does not stand in the middle of the room. The model (tools/models/gorms_halle/loch_bauen.py)
    /// is built for it and goes on 2 m into the shaft above (issue #1813); under a higher ceiling the staircase is stretched to <see cref="ClearHeight"/>.
    /// </summary>
    public const float Height = RoomTemplate.RoomCeilingHeight;

    private readonly int _riseTicks;
    private int _risenTicks;

    internal Stairs(Vector3 position, float riseSeconds, float clearHeight)
    {
        Position = position;
        ClearHeight = clearHeight;
        _riseTicks = Math.Max(1, SimulationClock.SecondsToTicks(riseSeconds));
    }

    /// <summary>Bottom centre, on the floor of the boss room (<see cref="PlaceIn"/>).</summary>
    public Vector3 Position { get; }

    /// <summary>How high this staircase is: from its floor to the ceiling of its room, in metres (issue #1405).</summary>
    public float ClearHeight { get; }

    /// <summary>How far it has risen: 0 = still in the floor, 1 = standing.</summary>
    public float RiseFraction => (float)_risenTicks / _riseTicks;

    /// <summary>Offered once it stands.</summary>
    public bool CanInteract => RiseFraction >= 1f;

    public Vector3 BoxMin => Position - new Vector3(Radius, 0f, Radius);

    public Vector3 BoxMax => Position + new Vector3(Radius, ClearHeight, Radius);

    /// <summary>
    /// The cell the staircase rises in where the room names no place of its own: the middle cell of the room (<see cref="PlacementMath.MiddleCell"/>) - of its
    /// floor cells the one nearest their mean, on a tie the one with the smaller Z, then the smaller X.
    /// </summary>
    public static (int X, int Z) CellIn(IEnumerable<(int X, int Z)> floorCells) => PlacementMath.MiddleCell(floorCells);

    /// <summary>
    /// Where the staircase of the boss room with <paramref name="floorCells"/> rises: the place the fittings of the room name
    /// (issue #1813), else the middle of <see cref="CellIn"/>. The one answer for everything that keeps clear of it.
    /// </summary>
    public static Vector3 PlaceIn(Level level, IEnumerable<(int X, int Z)> floorCells)
    {
        ArgumentNullException.ThrowIfNull(level);
        if (level.StairsPlace is { } place)
        {
            return new Vector3(place.X, level.CellAt(new Vector3(place.X, 0f, place.Y)).FloorHeight, place.Y);
        }

        var (x, z) = CellIn(floorCells);
        return level.CellCenter(x, z);
    }

    /// <summary>
    /// The cells a staircase at <paramref name="place"/> (metres on the ground plane) fills: the one it stands in the middle
    /// of, or all four at a corner. A cell it only touches at the edge is not among them - a figure walks through there.
    /// </summary>
    public static IReadOnlyList<(int X, int Z)> CellsAt(Vector2 place)
    {
        var (x, z) = Level.ToGrid(place.X, place.Y);
        return [.. Enumerable.Range(z - 1, 3).SelectMany(row => Enumerable.Range(x - 1, 3).Select(column => (X: column, Z: row)))
            .Where(cell => Vector2.Distance(new Vector2(cell.X + 0.5f, cell.Z + 0.5f) * Level.CellSize, place) < Radius + (Level.CellSize / 4f))];
    }

    /// <summary>Its solid body in the level (issue #1001): nobody walks, sees or shoots through the staircase.</summary>
    public StairsBody Body => new(Position.X, Position.Z);

    public InteractionOffer OfferFor(Player player) => new("Climb the stairs", true);

    internal void Tick()
    {
        if (_risenTicks < _riseTicks)
        {
            _risenTicks++;
        }
    }
}
