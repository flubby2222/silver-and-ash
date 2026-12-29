using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The place the midway teleporter of a level had until issue #1809: in the combat or treasure room farthest, by walking,
/// from the other two. The walker tests of issues #1611, #1655 and #1681 were found there - a wall, a chest or a corner
/// close to the mirrors - and keep it: the game places the teleporter halfway now, but a walker has to get round its
/// mirrors wherever they stand. The cell in the room and the facing are still the game's own.
/// </summary>
internal static class FarthestMidway
{
    public static TeleporterPlan Of(GeneratedLevel level)
    {
        var two = level.Teleporters!.Where(plan => plan.Site != TeleporterSite.Midway).ToList();
        var fromStart = Walk(level, two.Single(plan => plan.Site == TeleporterSite.Start));
        var fromGate = Walk(level, two.Single(plan => plan.Site == TeleporterSite.BossGate));
        var farthest = level.Rooms
            .Where(room => room.Kind is RoomKind.Combat or RoomKind.Treasure)
            .Select(room => (room.Index, Middle: PlacementMath.MiddleCell(room.FloorCells)))
            .Where(room => fromStart.ContainsKey(room.Middle) && fromGate.ContainsKey(room.Middle))
            .OrderByDescending(room => Math.Min(fromStart[room.Middle], fromGate[room.Middle]))
            .ThenByDescending(room => fromStart[room.Middle] + fromGate[room.Middle])
            .ThenBy(room => room.Index)
            .First()
            .Index;

        // Every other room is full, so the game has only this one to put it into.
        var only = level with
        {
            Rooms = level.Rooms.Select(room => room.Index == farthest ? room : room with { ChestSlots = room.FloorCells }).ToList(),
            Teleporters = two,
        };
        return TeleporterPlacement.PlaceMidway(only).Teleporters!.Single(plan => plan.Site == TeleporterSite.Midway);
    }

    // The cells walked from a teleporter to every cell (straight, not diagonal), locked doors and cracked walls shut.
    private static Dictionary<(int X, int Z), int> Walk(GeneratedLevel level, TeleporterPlan from)
    {
        var shut = level.Doors
            .Where(door => door.Kind is DoorKind.Locked or DoorKind.Cracked)
            .SelectMany(door => door.Cells)
            .ToHashSet();
        var way = new Dictionary<(int X, int Z), int> { [(from.X, from.Z)] = 0 };
        var queue = new Queue<(int X, int Z)>([(from.X, from.Z)]);
        while (queue.TryDequeue(out var cell))
        {
            foreach (var (x, z) in new[] { (cell.X + 1, cell.Z), (cell.X - 1, cell.Z), (cell.X, cell.Z + 1), (cell.X, cell.Z - 1) })
            {
                if (!level.Level[x, z].IsSolid && !shut.Contains((x, z)) && way.TryAdd((x, z), way[cell] + 1))
                {
                    queue.Enqueue((x, z));
                }
            }
        }

        return way;
    }
}
