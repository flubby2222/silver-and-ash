using System.Numerics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// Puts teleporters at the special places of a generated level (issue #436): one in the start room, one in the room in
/// front of the boss door and one midway, in the room farthest from those two (issue #979). Worked out from the layout
/// alone - no random number, so the rooms, enemies and chests of every seed stay exactly as they were.
/// <para>
/// The start teleporter stands in the corner right of the exit, as seen by a player in the start room who looks at it:
/// the last floor cell to the right along the wall of the exit, its show side diagonally into the room
/// (issues #979 and #1575). The generator gives the start room exactly one door. If that corner is not free, the free cell right of
/// the exit nearest to it is taken, else the same on the left side.
/// </para>
/// <para>
/// The midway teleporter stands in the combat or treasure room whose shorter walking way to one of the other two
/// teleporters is longest (issue #979; on a tie the longer sum of both ways, then the lower room number). The way is
/// counted in cells walked (straight, not diagonal) to the middle of the room, with every locked door and cracked wall
/// shut, so no key or secret is needed. In the room it takes the free cell nearest to the middle - not beside a prop, if
/// there is another: the way between it and the mirrors would be too narrow (issue #1443) - and looks towards the
/// entrance of the room (issue #1575).
/// </para>
/// <para>
/// The room in front of the boss door is the antechamber (issue #565). There the teleporter stands in the corner across
/// from the boss door - the allowed cell farthest from it - turned towards the middle of the room. This place is a
/// provisional decision of the lead (vorläufige Entscheidung der Leitung). In front of any other room it stands at the
/// allowed cell nearest to the boss door, as before.
/// </para>
/// <para>
/// A teleporter stands on a floor cell of its room, never on a chest place or a place of a prop (issue #1443), never on
/// the player's start and at least two cells from every door of the room (and from the start) - so nobody unlocks it by walking through a doorway. The
/// one exception is a start teleporter whose corner is taken: it may then stand beside its door (two metres off the way
/// through, farther than the teleporter reaches). If a room is too small for the rule, it is dropped and the nearest
/// floor cell is taken.
/// </para>
/// </summary>
public static class TeleporterPlacement
{
    /// <summary>
    /// A copy of <paramref name="generated"/> with the teleporters of the start room and in front of the boss door.
    /// The one midway comes afterwards, see <see cref="PlaceMidway"/>.
    /// </summary>
    public static GeneratedLevel Place(GeneratedLevel generated)
    {
        ArgumentNullException.ThrowIfNull(generated);
        var plans = new List<TeleporterPlan>();
        var start = generated.Rooms.FirstOrDefault(room => room.Kind == RoomKind.Start);
        if (start is not null)
        {
            plans.Add(StartTeleporter(generated, start));
        }

        if (BossGate(generated) is { } gate && gate.Room.Index != start?.Index)
        {
            plans.Add(BossGateTeleporter(generated, gate.Room, gate.Door));
        }

        return generated with { Teleporters = plans };
    }

    /// <summary>
    /// A copy of <paramref name="generated"/> with the midway teleporter added after its other two (issue #979) - or
    /// unchanged if one of those two is missing or no room can take it. Comes after Sirius' Relief and keeps clear of it,
    /// so the well of a seed does not move for it.
    /// </summary>
    public static GeneratedLevel PlaceMidway(GeneratedLevel generated)
    {
        ArgumentNullException.ThrowIfNull(generated);
        var plans = generated.Teleporters ?? [];
        var start = plans.FirstOrDefault(plan => plan.Site == TeleporterSite.Start);
        var gate = plans.FirstOrDefault(plan => plan.Site == TeleporterSite.BossGate);
        if (start is null || gate is null)
        {
            return generated;
        }

        var shut = generated.Doors
            .Where(door => door.Kind is DoorKind.Locked or DoorKind.Cracked)
            .SelectMany(door => door.Cells)
            .Select(cell => (cell.X, cell.Z, Cell.Wall));
        var walkable = generated.Level.WithCells(shut);
        var fromStart = ChestFacing.WalkingSteps(walkable, (start.X, start.Z));
        var fromGate = ChestFacing.WalkingSteps(walkable, (gate.X, gate.Z));

        var rooms = generated.Rooms
            .Where(room => room.Kind is RoomKind.Combat or RoomKind.Treasure)
            .Select(room => (Room: room, Middle: PlacementMath.MiddleCell(room.FloorCells)))
            .Where(way => fromStart.ContainsKey(way.Middle) && fromGate.ContainsKey(way.Middle))
            .OrderByDescending(way => Math.Min(fromStart[way.Middle], fromGate[way.Middle]))
            .ThenByDescending(way => fromStart[way.Middle] + fromGate[way.Middle])
            .ThenBy(way => way.Room.Index);

        var fromPlayer = ChestFacing.WalkingSteps(generated.Level);
        foreach (var (room, middle) in rooms)
        {
            var cells = Allowed(generated, room).Where(cell => !IsAtWellOrChest(generated, cell)).ToList();
            if (cells.Count > 0)
            {
                var clear = cells.Where(cell => !IsBesideProp(room, cell)).ToList();
                var (x, z) = Nearest(clear.Count > 0 ? clear : cells, middle);
                var facing = TowardsEntrance(generated, fromPlayer, room.Index, (x, z));
                return generated with { Teleporters = [.. plans, new TeleporterPlan(x, z, room.Index, TeleporterSite.Midway) { Facing = facing }] };
            }
        }

        return generated;
    }

    // The midway teleporter shows its front to a player who comes in: it looks towards the door the shortest way leads
    // into its room through (issue #1575).
    private static Vector2 TowardsEntrance(
        GeneratedLevel generated, IReadOnlyDictionary<(int X, int Z), int> steps, int room, (int X, int Z) cell)
    {
        var (x, z) = ChestFacing.EntranceOf(generated, steps, room);
        var towards = new Vector2(x - cell.X, z - cell.Z);
        return towards == Vector2.Zero ? towards : Vector2.Normalize(towards);
    }

    /// <summary>
    /// The allowed floor cell of the start room nearest to its middle: where the start teleporter stands only if no cell
    /// on either side of the exit is free.
    /// </summary>
    private static (int X, int Z) MiddleSpot(GeneratedLevel generated, PlacedRoom room) =>
        Choose(generated, room, PlacementMath.MiddleCell(room.FloorCells));

    /// <summary>
    /// The teleporter of the start room: in the corner right of the exit (see the class comment), its show side diagonally
    /// into the room. Without a door, or with no free cell off the way through, near the middle of the room and
    /// not turned.
    /// </summary>
    private static TeleporterPlan StartTeleporter(GeneratedLevel generated, PlacedRoom room)
    {
        var exit = generated.Doors.FirstOrDefault(door => door.Joins(room.Index));
        if (exit is not null)
        {
            // The step from the room through its exit, and the step to the right of a player who looks that way
            // (X = east, Z = south: looking north, right is east).
            var (outX, outZ) = Outwards(exit, room.Index);
            var right = (X: -outZ, Z: outX);
            var left = (X: outZ, Z: -outX);
            if ((NearCorner(generated, room, exit, right) ?? NearCorner(generated, room, exit, left)) is { } cell)
            {
                var facing = Diagonal(Middle(room) - new Vector2(cell.X, cell.Z));
                return new TeleporterPlan(cell.X, cell.Z, room.Index, TeleporterSite.Start) { Facing = facing };
            }
        }

        var (x, z) = MiddleSpot(generated, room);
        return new TeleporterPlan(x, z, room.Index, TeleporterSite.Start);
    }

    // The diagonal of the floor grid nearest to <paramref name="towards"/>: in its corner the start teleporter stands
    // across the room at 45 degrees, however long the room is (issue #1575).
    private static Vector2 Diagonal(Vector2 towards) => Vector2.Normalize(new Vector2(MathF.Sign(towards.X), MathF.Sign(towards.Y)));

    // The free cell on the <paramref name="side"/> of the exit nearest to the corner of the room on that side - the
    // corner itself if it is free; on a tie the one nearer to the wall of the exit. Null if that side has no free cell.
    private static (int X, int Z)? NearCorner(
        GeneratedLevel generated, PlacedRoom room, LevelDoor exit, (int X, int Z) side)
    {
        var (outX, outZ) = Outwards(exit, room.Index);
        var front = (X: exit.X - outX, Z: exit.Z - outZ);
        var corner = front;
        while (room.FloorCells.Contains((corner.X + side.X, corner.Z + side.Z)))
        {
            corner = (corner.X + side.X, corner.Z + side.Z);
        }

        return room.FloorCells
            .Where(cell => ((cell.X - front.X) * side.X) + ((cell.Z - front.Z) * side.Z) > 0)
            .Where(cell => IsFreeBesideExit(generated, room, exit, cell))
            .OrderBy(cell => ((cell.X - corner.X) * (cell.X - corner.X)) + ((cell.Z - corner.Z) * (cell.Z - corner.Z)))
            .ThenBy(cell => ((front.X - cell.X) * outX) + ((front.Z - cell.Z) * outZ))
            .Select(cell => ((int X, int Z)?)cell)
            .FirstOrDefault();
    }

    private static Vector2 Middle(PlacedRoom room) => new(
        (float)room.FloorCells.Average(cell => cell.X), (float)room.FloorCells.Average(cell => cell.Z));

    // The step from room <paramref name="room"/> through <paramref name="door"/>. The door's side is that of its room A.
    private static (int X, int Z) Outwards(LevelDoor door, int room)
    {
        var (x, z) = door.Side switch
        {
            RoomSide.North => (0, -1),
            RoomSide.East => (1, 0),
            RoomSide.South => (0, 1),
            _ => (-1, 0),
        };
        return door.RoomA == room ? (x, z) : (-x, -z);
    }

    // Free for the start teleporter: floor of the room, no chest, no place of a prop, clear of the start and of every door
    // but the exit.
    private static bool IsFreeBesideExit(GeneratedLevel generated, PlacedRoom room, LevelDoor exit, (int X, int Z) cell) =>
        room.FloorCells.Contains(cell)
        && !(room.ChestSlots ?? []).Contains(cell)
        && !room.HasPropPlace(cell)
        && Steps(cell, (generated.Level.PlayerStartX, generated.Level.PlayerStartZ)) >= 2
        && generated.Doors
            .Where(door => door.Joins(room.Index) && door != exit)
            .SelectMany(door => door.Cells)
            .All(other => Steps(cell, other) >= 2);

    // On the well or one of its eight neighbours, or on a chest or one of its four: there no teleporter is added.
    private static bool IsAtWellOrChest(GeneratedLevel generated, (int X, int Z) cell) =>
        (generated.Well is { } well && Steps(cell, (well.X, well.Z)) <= 1)
        || (generated.Chests ?? []).Any(chest => Math.Abs(cell.X - chest.X) + Math.Abs(cell.Z - chest.Z) <= 1);

    // On one of the four neighbours of a place of a prop.
    private static bool IsBesideProp(PlacedRoom room, (int X, int Z) cell) =>
        (room.PropSlots ?? []).Any(slot => Math.Abs(cell.X - slot.X) + Math.Abs(cell.Z - slot.Z) == 1);

    /// <summary>The room on the near side of the boss door and the door's cell - or null without a boss room.</summary>
    private static (PlacedRoom Room, (int X, int Z) Door)? BossGate(GeneratedLevel generated)
    {
        foreach (var door in generated.Doors)
        {
            var a = generated.Rooms[door.RoomA];
            var b = generated.Rooms[door.RoomB];
            if (a.Kind == RoomKind.Boss)
            {
                return (b, (door.X, door.Z));
            }

            if (b.Kind == RoomKind.Boss)
            {
                return (a, (door.X, door.Z));
            }
        }

        return null;
    }

    /// <summary>
    /// The teleporter at the boss door: in the antechamber in the corner across from the door, looking at the room's middle
    /// (provisional decision of the lead, issue #565); in any other room near the door, not turned.
    /// </summary>
    private static TeleporterPlan BossGateTeleporter(GeneratedLevel generated, PlacedRoom room, (int X, int Z) door)
    {
        if (room.Kind != RoomKind.Antechamber)
        {
            var (nearX, nearZ) = Choose(generated, room, door);
            return new TeleporterPlan(nearX, nearZ, room.Index, TeleporterSite.BossGate);
        }

        var (x, z) = Choose(generated, room, door, farthest: true);
        var facing = Vector2.Normalize(Middle(room) - new Vector2(x, z));
        return new TeleporterPlan(x, z, room.Index, TeleporterSite.BossGate) { Facing = facing };
    }

    /// <summary>
    /// The allowed floor cell of <paramref name="room"/> nearest to <paramref name="near"/> - or, with
    /// <paramref name="farthest"/>, farthest from it (ties: smaller Z, then X).
    /// </summary>
    private static (int X, int Z) Choose(GeneratedLevel generated, PlacedRoom room, (int X, int Z) near, bool farthest = false)
    {
        var allowed = Allowed(generated, room);
        return Nearest(allowed.Count > 0 ? allowed : room.FloorCells, near, farthest);
    }

    // The floor cells of the room that keep the rule of the class comment: no chest place, two cells from doors and start.
    private static List<(int X, int Z)> Allowed(GeneratedLevel generated, PlacedRoom room)
    {
        var keepAway = generated.Doors
            .Where(door => door.Joins(room.Index))
            .SelectMany(door => door.Cells)
            .Append((generated.Level.PlayerStartX, generated.Level.PlayerStartZ))
            .ToList();
        var chestPlaces = (room.ChestSlots ?? []).ToHashSet();
        return room.FloorCells
            .Where(cell => !chestPlaces.Contains(cell) && !room.HasPropPlace(cell) && keepAway.All(other => Steps(cell, other) >= 2))
            .ToList();
    }

    private static (int X, int Z) Nearest(IEnumerable<(int X, int Z)> cells, (int X, int Z) near, bool farthest = false) =>
        cells
            .OrderBy(cell => (farthest ? -1 : 1) * (((cell.X - near.X) * (cell.X - near.X)) + ((cell.Z - near.Z) * (cell.Z - near.Z))))
            .ThenBy(cell => cell.Z)
            .ThenBy(cell => cell.X)
            .First();

    /// <summary>Steps between two cells when diagonal steps count as one (Chebyshev distance).</summary>
    private static int Steps((int X, int Z) a, (int X, int Z) b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Z - b.Z));
}
