namespace SilverAndAsh.Core.World;

/// <summary>
/// The small rules every placement in a level shares (issue #484): the middle cell of a room, the random order of its
/// cells and how far a room lies from the start. Each rule lives only here, so the key, the staircase, the boss and the
/// teleporter of the start room never land in different cells for the same meaning.
/// </summary>
public static class PlacementMath
{
    /// <summary>
    /// The middle cell of a room: of <paramref name="floorCells"/> the one nearest their mean, on a tie the one with the
    /// smaller Z, then the smaller X - the same for every order of the cells. Measured in whole numbers (the distance
    /// to the mean times the number of cells), so a tie is a real tie and never decided by rounding.
    /// </summary>
    /// <exception cref="InvalidOperationException">If there are no cells.</exception>
    public static (int X, int Z) MiddleCell(IEnumerable<(int X, int Z)> floorCells)
    {
        ArgumentNullException.ThrowIfNull(floorCells);
        var cells = floorCells.ToList();
        if (cells.Count == 0)
        {
            throw new InvalidOperationException("A room needs floor cells.");
        }

        long count = cells.Count;
        var sumX = cells.Sum(cell => (long)cell.X);
        var sumZ = cells.Sum(cell => (long)cell.Z);
        return cells
            .OrderBy(cell => Square((count * cell.X) - sumX) + Square((count * cell.Z) - sumZ))
            .ThenBy(cell => cell.Z)
            .ThenBy(cell => cell.X)
            .First();

        static long Square(long value) => value * value;
    }

    /// <summary>
    /// A copy of <paramref name="items"/> in random order (Fisher-Yates, from the back). The same random numbers give the
    /// same order; every item takes exactly one number, the first not at all.
    /// </summary>
    public static List<T> Shuffled<T>(IEnumerable<T> items, Random random)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(random);
        var shuffled = items.ToList();
        for (var i = shuffled.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
        }

        return shuffled;
    }

    /// <summary>
    /// How far <paramref name="room"/> lies from the start among the combat rooms of <paramref name="rooms"/>: 0 as near
    /// as the nearest, 1 as far as the farthest, evenly in between. The boss room is always 1; with all combat rooms
    /// equally far (or none) it is 0.
    /// </summary>
    public static float FarShare(PlacedRoom room, IReadOnlyList<PlacedRoom> rooms)
    {
        ArgumentNullException.ThrowIfNull(room);
        ArgumentNullException.ThrowIfNull(rooms);
        if (room.Kind == RoomKind.Boss)
        {
            return 1f;
        }

        var combat = rooms.Where(other => other.Kind == RoomKind.Combat).Select(other => other.DistanceFromStart).ToList();
        if (combat.Count == 0)
        {
            return 0f;
        }

        var nearest = combat.Min();
        var farthest = combat.Max();
        return farthest == nearest ? 0f : (room.DistanceFromStart - nearest) / (float)(farthest - nearest);
    }
}
