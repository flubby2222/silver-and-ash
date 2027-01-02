namespace SilverAndAsh.Core.World;

/// <summary>
/// The quiet entrance zone behind a door slot of a room (issue #1012): the floor a player stands on when the fight
/// begins, 6 m wide and 4 m deep. No point for an enemy lies in it, whichever of its door slots a room uses.
/// </summary>
public static class EntranceZone
{
    /// <summary>Cells side by side along the wall, the one behind the door in the middle.</summary>
    public const int Width = 3;

    /// <summary>Cells from the door into the room.</summary>
    public const int Depth = 2;

    /// <summary>The cells of the zone behind <paramref name="door"/>, walls among them too.</summary>
    public static IReadOnlyList<(int X, int Z)> Behind(DoorSlot door)
    {
        var (inX, inZ) = Inward(door.Side);
        return
        [
            .. from deep in Enumerable.Range(1, Depth)
               from side in Enumerable.Range(-(Width / 2), Width)
               select (door.X + (inX * deep) + (inZ * side), door.Z + (inZ * deep) + (inX * side)),
        ];
    }

    /// <summary>
    /// Metres from the edge of the zone behind <paramref name="door"/> to the middle of <paramref name="cell"/>, where an
    /// enemy comes out; 0 for a cell in the zone. In a straight line: walls in between do not count.
    /// </summary>
    public static float MetresTo((int X, int Z) cell, DoorSlot door)
    {
        var zone = Behind(door);

        // How far the middle of the cell lies outside a row of cells: their edges are half a cell beyond their middles.
        static float Outside(int at, int first, int last) => MathF.Max(0f, MathF.Max(first - at, at - last) - 0.5f);

        var x = Outside(cell.X, zone.Min(other => other.X), zone.Max(other => other.X));
        var z = Outside(cell.Z, zone.Min(other => other.Z), zone.Max(other => other.Z));
        return MathF.Sqrt((x * x) + (z * z)) * Level.CellSize;
    }

    // One cell step from a door in this wall into the room.
    private static (int X, int Z) Inward(RoomSide side) => side switch
    {
        RoomSide.North => (0, 1),
        RoomSide.South => (0, -1),
        RoomSide.West => (1, 0),
        _ => (-1, 0),
    };
}
