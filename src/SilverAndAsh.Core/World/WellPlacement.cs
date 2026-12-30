using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// Puts Sirius' Relief (issue #438) into a generated level: at most one, with the chance
/// <see cref="WellBalance.LevelChance"/>. It stands in the middle of a floor cell of a quiet room - not a combat or boss
/// room, so enemies never have to come out next to it, not the antechamber, and not the start room (issue #1571) - whose eight neighbours are floor of the same room too (no wall,
/// no door), with no chest and no teleporter in that block, and <see cref="WellBalance.FittingGap"/> of way to every solid fitting of its room
/// (issue #1815). A level where no other room has such a cell has no well. Rolled with its own random numbers
/// from the seed, after the chests and teleporters: it never shifts rooms, enemies, chests or teleporters, and the same
/// seed always gives the same well. The midway teleporter comes after it and keeps clear of it (issue #979).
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

        var cells = Candidates(generated, well);
        if (cells.Count == 0)
        {
            return generated with { Well = null };
        }

        var (x, z, room) = cells[random.Next(cells.Count)];
        return generated with { Well = new WellPlan(x, z, room) };
    }

    /// <summary>All cells a well may stand on, in a fixed order (room, then row, then column).</summary>
    public static IReadOnlyList<(int X, int Z, int Room)> Candidates(GeneratedLevel generated, WellBalance well)
    {
        ArgumentNullException.ThrowIfNull(generated);
        ArgumentNullException.ThrowIfNull(well);
        var level = generated.Level;
        var chests = (generated.Chests ?? []).Select(chest => (chest.X, chest.Z)).ToHashSet();
        var teleporters = (generated.Teleporters ?? []).Select(teleporter => (teleporter.X, teleporter.Z));

        var candidates = new List<(int X, int Z, int Room)>();
        foreach (var room in generated.Rooms.Where(IsQuiet))
        {
            var floor = room.FloorCells.ToHashSet();
            var blocked = chests.Concat(room.ChestSlots ?? []).Concat(teleporters)
                .Concat((room.PropSlots ?? []).Select(slot => (slot.X, slot.Z))).ToHashSet();
            var solids = SolidFittings(room);
            foreach (var (x, z) in room.FloorCells.OrderBy(cell => cell.Z).ThenBy(cell => cell.X))
            {
                if (Block(x, z).All(floor.Contains) && !Block(x, z).Any(blocked.Contains)
                    && LeavesWay(solids, level.CellCenter(x, z), well))
                {
                    candidates.Add((x, z, room.Index));
                }
            }
        }

        return candidates;
    }

    // Combat and boss rooms are where enemies come out and fight; a well stands elsewhere.
    // The antechamber is left out (issue #565): it stays an empty room with only the boss-gate teleporter in it.
    // The start room is left out too (issue #1571): the well is something to come across, not to begin next to.
    private static bool IsQuiet(PlacedRoom room) =>
        room.Kind is not (RoomKind.Start or RoomKind.Combat or RoomKind.Boss or RoomKind.Antechamber);

    // The ground of the solid fittings of a room. They come into the level only after the well (RoomFittingsPlacement is
    // its last step), so they are read from the room. No quiet room has a gate, so none of them moves with a door.
    private static List<GroundBox> SolidFittings(PlacedRoom room) => room.Fittings is not { } fittings
        ? []
        : [.. fittings.Moved(FittingMove.By(room.X, room.Z)).Groups
            .SelectMany(group => group.Pieces).OfType<FittedModel>()
            .Select(FittingSolid.Of).OfType<FittingSolid>()
            .Select(solid => solid.Shape.Ground)];

    // Whether the circle of a well on this spot leaves the asked way to each of them.
    private static bool LeavesWay(List<GroundBox> solids, Vector3 spot, WellBalance well)
    {
        var middle = new Vector2(spot.X, spot.Z);
        return solids.TrueForAll(solid =>
            Vector2.Distance(middle, Vector2.Clamp(middle, solid.Min, solid.Max)) >= well.CollisionRadius + well.FittingGap);
    }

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
