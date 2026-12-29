using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The spiral staircase in the middle of the boss room (decision record 0007). It rises out of the floor once the boss
/// is dead; when it stands, "[F] Climb the stairs" wins the run. With F, so nobody wins by accident before picking up
/// the boss's loot.
/// </summary>
public sealed class Stairs : IInteractable
{
    /// <summary>Radius of the staircase (its steps around the pole), in metres.</summary>
    public const float Radius = StairsBody.Radius;

    /// <summary>
    /// Height the staircase is built for, in metres: the ceiling of a boss room of normal height (issue #723), so it
    /// leads up to the next level and does not stand in the middle of the room. The model (tools/models/stairs.py) is
    /// built to it; under a higher ceiling the staircase is stretched to <see cref="ClearHeight"/>.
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

    /// <summary>Bottom centre, on the floor in the middle of the boss room.</summary>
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
    /// The cell the staircase rises in: the middle cell of the room (<see cref="PlacementMath.MiddleCell"/>) - of its
    /// floor cells the one nearest their mean, on a tie the one with the smaller Z, then the smaller X.
    /// </summary>
    public static (int X, int Z) CellIn(IEnumerable<(int X, int Z)> floorCells) => PlacementMath.MiddleCell(floorCells);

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
