namespace SilverAndAsh.Core.World;

/// <summary>
/// Puts Sirius' Relief (issue #438) into a generated level: at most one, with the chance
/// <see cref="WellBalance.LevelChance"/>. It stands in the middle of a floor cell of a quiet room - not a combat or boss
/// room, so enemies never have to come out next to it, and not the antechamber - whose eight neighbours are floor of the same room too (no wall,
/// no door), with no chest, no teleporter and not the player's start in that block. Rolled with its own random numbers
/// from the seed, after the chests and teleporters: it never shifts rooms, enemies, chests or teleporters, and the same
/// seed always gives the same well. The midway teleporter comes after it and keeps clear of it (issue #979).
/// <para>
/// The roll is made over the cells that leave the middle of the start room open (where its teleporter stood until issue
/// #979). So a seed keeps its well unless the teleporter in the corner by the exit now stands in its way; then the well moves to
/// the nearest free cell of the same room, or - if that room has none left - on to the next free cell of the list.
/// </para>
/// </summary>
public static class WellPlacement
{
    /// <summary>A copy of <paramref name="generated"/> with its well - or without one if the roll says so or no cell fits.</summary>
    public static GeneratedLevel Place(GeneratedLevel generated, WellBalance well)
    {
        ArgumentNullException.ThrowIfNull(generated);
        ArgumentNullException.ThrowIfNull(well);

        var random = SeedStreams.Start(SeedStream.WellPlace, generated.Seed);
        if (random.NextDouble() >= well.LevelChance)
        {
            return generated with { Well = null };
        }

        var rolled = Cells(generated, RolledClearOf(generated));
        if (rolled.Count == 0)
        {
            return generated with { Well = null };
        }

        var first = random.Next(rolled.Count);
        return generated with { Well = Clear(generated, rolled, first) };
    }

    // The rolled cell if it is clear of every teleporter; else the nearest such cell of its room, else the next one of
    // the list. None if no cell of the list is clear.
    private static WellPlan? Clear(GeneratedLevel generated, List<(int X, int Z, int Room)> rolled, int first)
    {
        var (x, z, room) = rolled[first];
        var free = Candidates(generated).ToHashSet();
        var inOrder = Enumerable.Range(0, rolled.Count)
            .Select(step => rolled[(first + step) % rolled.Count])
            .Where(free.Contains)
            .ToList();
        return inOrder
            .Where(cell => cell.Room == room)
            .OrderBy(cell => ((cell.X - x) * (cell.X - x)) + ((cell.Z - z) * (cell.Z - z)))
            .ThenBy(cell => cell.Z)
            .ThenBy(cell => cell.X)
            .Concat(inOrder)
            .Select(cell => new WellPlan(cell.X, cell.Z, cell.Room))
            .FirstOrDefault();
    }

    /// <summary>All cells a well may stand on, in a fixed order (room, then row, then column).</summary>
    public static IReadOnlyList<(int X, int Z, int Room)> Candidates(GeneratedLevel generated)
    {
        ArgumentNullException.ThrowIfNull(generated);
        return Cells(generated, (generated.Teleporters ?? []).Select(teleporter => (teleporter.X, teleporter.Z)));
    }

    // What the roll keeps clear of: the boss-gate teleporter and, in place of the start teleporter, the middle of the
    // start room. The midway teleporter is not there yet when the well is placed.
    private static IEnumerable<(int X, int Z)> RolledClearOf(GeneratedLevel generated) =>
        (generated.Teleporters ?? [])
            .Where(teleporter => teleporter.Site != TeleporterSite.Midway)
            .Select(teleporter => teleporter.Site == TeleporterSite.Start
                ? TeleporterPlacement.MiddleSpot(generated, generated.Rooms[teleporter.Room])
                : (teleporter.X, teleporter.Z));

    private static List<(int X, int Z, int Room)> Cells(GeneratedLevel generated, IEnumerable<(int X, int Z)> teleporters)
    {
        var level = generated.Level;
        var chests = (generated.Chests ?? []).Select(chest => (chest.X, chest.Z)).ToHashSet();
        var start = (level.PlayerStartX, level.PlayerStartZ);

        var candidates = new List<(int X, int Z, int Room)>();
        foreach (var room in generated.Rooms.Where(IsQuiet))
        {
            var floor = room.FloorCells.ToHashSet();
            var blocked = chests.Concat((room.ChestSlots ?? []).Concat([start])).Concat(teleporters).ToHashSet();
            foreach (var (x, z) in room.FloorCells.OrderBy(cell => cell.Z).ThenBy(cell => cell.X))
            {
                if (Block(x, z).All(floor.Contains) && !Block(x, z).Any(blocked.Contains))
                {
                    candidates.Add((x, z, room.Index));
                }
            }
        }

        return candidates;
    }

    // Combat and boss rooms are where enemies come out and fight; a well stands elsewhere.
    // The antechamber is left out (issue #565): it stays an empty room with only the boss-gate teleporter in it.
    private static bool IsQuiet(PlacedRoom room) => room.Kind is not (RoomKind.Combat or RoomKind.Boss or RoomKind.Antechamber);

    // The cell and its eight neighbours.
    private static IEnumerable<(int X, int Z)> Block(int x, int z)
    {
        for (var dz = -1; dz <= 1; dz++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                yield return (x + dx, z + dz);
            }
        }
    }
}
