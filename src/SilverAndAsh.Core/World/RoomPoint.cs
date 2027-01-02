namespace SilverAndAsh.Core.World;

/// <summary>
/// A place set by hand in a room template for an enemy or for loot (issue #1012). Which of them a level uses is drawn from
/// its seed: the enemies' by <see cref="EnemyPlacement"/>, the chests' by <see cref="ChestPlacement"/>.
/// </summary>
/// <param name="Name">
/// The symbol in the file and a number, counted in reading order: "G3" is the third 'G' of the template. The name stays
/// with the place when the generator turns or mirrors the room.
/// </param>
/// <param name="X">Column of its cell.</param>
/// <param name="Z">Row of its cell.</param>
public readonly record struct RoomPoint(string Name, int X, int Z)
{
    /// <summary>The points for enemies: first those on the ground ('G'), then those for fliers ('B').</summary>
    public static IReadOnlyList<RoomPoint> ForEnemies(RoomTemplate room)
    {
        ArgumentNullException.ThrowIfNull(room);
        return [.. Named('G', room.GhoulSlots), .. Named('B', room.BatSlots)];
    }

    /// <summary>The points for loot: the places of the chests ('C').</summary>
    public static IReadOnlyList<RoomPoint> ForLoot(RoomTemplate room)
    {
        ArgumentNullException.ThrowIfNull(room);
        return [.. Named('C', room.ChestSlots)];
    }

    private static IEnumerable<RoomPoint> Named(char symbol, IReadOnlyList<(int X, int Z)> cells) =>
        cells.Select((cell, index) => new RoomPoint($"{symbol}{index + 1}", cell.X, cell.Z));
}
