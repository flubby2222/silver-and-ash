using System.Numerics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// Puts teleporters at the special places of a generated level (issue #436): one in the start room, one in the room in
/// front of the boss door, one midway, halfway between those two (issues #979 and #1809), and in a level with a large
/// group of rooms far from those three a fourth one there (issue #1825). Worked out from the layout alone - no random
/// number, so the rooms, enemies and chests of every seed stay exactly as they were.
/// <para>
/// The start teleporter stands in the corner right of the exit, as seen by a player in the start room who looks at it:
/// the last floor cell to the right along the wall of the exit, its show side diagonally into the room
/// (issues #979 and #1575). The generator gives the start room exactly one door. If that corner is not free, the free cell right of
/// the exit nearest to it is taken, else the same on the left side.
/// </para>
/// <para>
/// The midway teleporter stands in the middle of the shortest way from the start teleporter to the one at the boss gate
/// (issue #1809, provisional decision of the lead): in the combat room such a way leads through closest to halfway. The
/// way is counted in cells walked (straight, not diagonal), with every locked door and cracked wall shut, so no key or
/// secret is needed. If no room on the way has a place, it takes the combat or treasure room the fewest rooms beside it
/// that branches off closest to halfway (on a tie the lower room number). In the room it takes the free cell nearest to the middle - not beside a prop, if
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
/// <para>
/// The far teleporter (issue #1825, provisional decision of the lead) is added when at least <see cref="FarGroupRooms"/>
/// combat rooms that belong together lie more than <see cref="FarRooms"/> rooms from the nearest of the other three.
/// Ways are counted through every door that opens without a key or a broken wall, and corridors do not count as rooms.
/// Far combat rooms belong together if one is reached from the other through doors and corridors alone; a chain of such
/// pairs is one group. The teleporter stands in the room of the group that shortens the ways of the group to their
/// nearest teleporter the most, but not in a dead end if another of its rooms has a place (on a tie the lower room
/// number). Of several groups the largest gets it, on a tie the one with the lowest room number. At most one per level.
/// In the room it takes a cell as the midway teleporter does, and keeps off everything that stands there already, so
/// nothing of the level moves for it: no enemy starts in its cell, no wall piece, prop or fixed fitting is in it. Nor
/// does it take a cell that alone holds the floor of its room together: in a fight the grates shut every door, and the
/// way round through the next room is gone. It looks towards the entrance as well - unless a wall stands right there, as
/// round the corner of an L-shaped hall: then it turns as a chest does, to the best of the four directions with floor ahead.
/// </para>
/// </summary>
public static class TeleporterPlacement
{
    /// <summary>
    /// A combat room farther than this many rooms from every teleporter counts as far away, corridors not counted
    /// (issue #1825).
    /// </summary>
    public const int FarRooms = 1;

    /// <summary>So many far combat rooms that belong together call for a teleporter of their own (issue #1825).</summary>
    public const int FarGroupRooms = 5;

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
        if (!fromStart.TryGetValue((gate.X, gate.Z), out var shortest))
        {
            return generated;
        }

        bool OnTheWay((int X, int Z) cell) =>
            fromStart.ContainsKey(cell) && fromStart[cell] + fromGate[cell] == shortest;

        // How much longer the way to one end is than to the other: 0 or 1 halfway. Where a room beside the way branches
        // off, both ways grow alike, so its middle tells how far from halfway that is.
        int Uneven((int X, int Z) cell) => Math.Abs(fromStart[cell] - fromGate[cell]);

        var aside = RoomsAside(generated, generated.Rooms.Where(room => room.FloorCells.Any(OnTheWay)).Select(room => room.Index));

        var rooms = generated.Rooms
            .Where(room => room.Kind is RoomKind.Combat or RoomKind.Treasure)
            .Select(room => (Room: room, Middle: PlacementMath.MiddleCell(room.FloorCells)))
            .Where(way => fromStart.ContainsKey(way.Middle) && fromGate.ContainsKey(way.Middle))
            .OrderBy(way => aside.GetValueOrDefault(way.Room.Index, int.MaxValue))
            .ThenBy(way => way.Room.FloorCells.Where(OnTheWay).DefaultIfEmpty(way.Middle).Min(Uneven))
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

    /// <summary>
    /// A copy of <paramref name="generated"/> with a fourth teleporter after the other three in the large group of rooms
    /// far from them (issue #1825, see the class comment) - or unchanged if there is no such group, no room of it has a
    /// free place, or the level has its fourth already. Comes last, after the props and the fittings, so it sees what stands
    /// where and nothing of the level moves for it.
    /// </summary>
    public static GeneratedLevel PlaceFar(GeneratedLevel generated)
    {
        ArgumentNullException.ThrowIfNull(generated);
        var plans = generated.Teleporters ?? [];
        if (plans.Count == 0 || plans.Any(plan => plan.Site == TeleporterSite.Far))
        {
            return generated;
        }

        var near = WaysAside(generated, plans.Select(plan => plan.Room));
        var taken = TakenCells(generated);
        var fromPlayer = ChestFacing.WalkingSteps(generated.Level);
        foreach (var group in FarGroups(generated, near).Where(group => group.Count >= FarGroupRooms))
        {
            // By how many rooms the ways of the group get shorter with a teleporter in this room.
            int Shortening(int room)
            {
                var from = WaysAside(generated, [room]);
                return group.Sum(other => near[other] - Math.Min(near[other], from.GetValueOrDefault(other, int.MaxValue)));
            }

            var rooms = group
                .OrderBy(room => IsDeadEnd(generated, room))
                .ThenByDescending(Shortening)
                .ThenBy(room => room)
                .Select(room => generated.Rooms[room]);
            foreach (var room in rooms)
            {
                var cells = Allowed(generated, room)
                    .Where(cell => !IsAtWellOrChest(generated, cell) && !taken.Contains(cell) && !HasSolid(generated.Level, cell));
                if (BestCell(generated.Level, room, cells, fromPlayer.Count) is var (x, z))
                {
                    var facing = NotIntoAWall(generated, fromPlayer, room.Index, (x, z));
                    return generated with { Teleporters = [.. plans, new TeleporterPlan(x, z, room.Index, TeleporterSite.Far) { Facing = facing }] };
                }
            }
        }

        return generated;
    }

    // The combat rooms far from every teleporter, group by group: rooms reached from one another through doors and
    // corridors alone, or by way of further rooms of the group. The largest group first, on a tie the one with the lowest
    // room number.
    private static IEnumerable<List<int>> FarGroups(GeneratedLevel generated, Dictionary<int, int> near)
    {
        var far = near
            .Where(room => room.Value > FarRooms && generated.Rooms[room.Key].Kind == RoomKind.Combat)
            .Select(room => room.Key)
            .ToHashSet();
        var seen = new HashSet<int>();
        var groups = new List<List<int>>();
        foreach (var first in far.Order())
        {
            if (!seen.Add(first))
            {
                continue;
            }

            var group = new List<int>();
            var open = new Queue<int>([first]);
            while (open.TryDequeue(out var room))
            {
                if (far.Contains(room))
                {
                    group.Add(room);
                }

                foreach (var next in OpenNeighbours(generated, room))
                {
                    if ((far.Contains(next) || generated.Rooms[next].Kind == RoomKind.Corridor) && seen.Add(next))
                    {
                        open.Enqueue(next);
                    }
                }
            }

            groups.Add(group);
        }

        return groups.OrderByDescending(group => group.Count);
    }

    // For every room that can be reached without a key or a broken wall: how many rooms it lies from the nearest of
    // <paramref name="from"/> (those: 0), a corridor on the way not counted (issue #1825).
    private static Dictionary<int, int> WaysAside(GeneratedLevel generated, IEnumerable<int> from)
    {
        var aside = from.Distinct().ToDictionary(room => room, _ => 0);
        var open = new PriorityQueue<int, int>(aside.Keys.Select(room => (room, 0)));
        while (open.TryDequeue(out var room, out var rooms))
        {
            if (rooms > aside[room])
            {
                continue;
            }

            foreach (var next in OpenNeighbours(generated, room))
            {
                var there = rooms + (generated.Rooms[next].Kind == RoomKind.Corridor ? 0 : 1);
                if (!aside.TryGetValue(next, out var known) || there < known)
                {
                    aside[next] = there;
                    open.Enqueue(next, there);
                }
            }
        }

        return aside;
    }

    // Only one way in and out that needs no key and no broken wall.
    private static bool IsDeadEnd(GeneratedLevel generated, int room) =>
        OpenNeighbours(generated, room).Distinct().Count() <= 1;

    // The rooms behind the doors of a room that open without a key or a broken wall.
    private static IEnumerable<int> OpenNeighbours(GeneratedLevel generated, int room) =>
        generated.Doors
            .Where(door => door.Joins(room) && door.Kind is not (DoorKind.Locked or DoorKind.Cracked))
            .Select(door => door.Beyond(room));

    // The cells the far teleporter would disturb: an enemy that starts there would be moved out of its mirrors, a wall
    // piece there would be left out and another one put up, a fitting would stand in it.
    private static HashSet<(int X, int Z)> TakenCells(GeneratedLevel generated)
    {
        var level = generated.Level;
        var enemies = level.DummyPositions.Concat(level.GhoulPositions).Concat(level.BatPositions)
            .Concat(level.WardenPositions).Concat(level.BossPositions).Concat(level.SkeletonPositions)
            .Select(position => Level.ToGrid(position.X, position.Z));
        var pieces = WallTilePlacement.Place(generated).Select(tile => (tile.X, tile.Z));
        var fittings = generated.Fittings.Models.Select(model => Level.ToGrid(model.Position.X, model.Position.Z));
        return [.. enemies, .. pieces, .. fittings];
    }

    // True if a prop or a fixed body reaches into the cell.
    private static bool HasSolid(Level level, (int X, int Z) cell)
    {
        var centre = level.CellCenter(cell.X, cell.Z);
        return level.Solids.Any(solid => solid.Covers(new Vector2(centre.X, centre.Z), Level.CellSize / 2f, 0f));
    }

    // The free cell nearest to the middle of the room that cuts off no way, in the level or within the room - not beside a
    // prop, if there is another: the way between it and the mirrors would be too narrow (issue #1443). Null if the room has
    // no such cell.
    private static (int X, int Z)? BestCell(Level level, PlacedRoom room, IEnumerable<(int X, int Z)> cells, int reachable)
    {
        var middle = PlacementMath.MiddleCell(room.FloorCells);
        return cells
            .OrderBy(cell => IsBesideProp(room, cell))
            .ThenBy(cell => ((cell.X - middle.X) * (cell.X - middle.X)) + ((cell.Z - middle.Z) * (cell.Z - middle.Z)))
            .ThenBy(cell => cell.Z)
            .ThenBy(cell => cell.X)
            .Where(cell => !CutsOff(level, cell, reachable) && !SplitsRoom(level, room, cell))
            .Select(cell => ((int X, int Z)?)cell)
            .FirstOrDefault();
    }

    // Whether some cell is only reached over this one: with it taken as a wall, more than it is lost of the cells that can
    // be walked to from the start.
    private static bool CutsOff(Level level, (int X, int Z) cell, int reachable) =>
        ChestFacing.WalkingSteps(level.WithEnemies([], []).WithCells([(cell.X, cell.Z, Cell.Wall)])).Count < reachable - 1;

    // Whether some floor cell of the room is only reached from another over this one as long as nobody leaves the room: in a
    // fight the grates shut all its doors, so a way round outside does not help then (issue #1825). A way that leads over the
    // cell enters it from a straight neighbour, so it is enough to ask what each of those still reaches without it.
    private static bool SplitsRoom(Level level, PlacedRoom room, (int X, int Z) cell)
    {
        var floor = room.FloorCells.ToHashSet();
        return Beside(cell).Where(floor.Contains).Any(from =>
        {
            var without = ReachedInRoom(level, floor, from, [cell]);
            return ReachedInRoom(level, floor, from, []).Any(other => other != cell && !without.Contains(other));
        });
    }

    // The floor cells of a room walked to from one of them in straight steps (a diagonal step leads nowhere they do not),
    // cells in closed taken as walls, never leaving the room and never up a ledge higher than a step.
    private static HashSet<(int X, int Z)> ReachedInRoom(
        Level level, HashSet<(int X, int Z)> floor, (int X, int Z) start, HashSet<(int X, int Z)> closed)
    {
        var reached = new HashSet<(int X, int Z)> { start };
        var open = new Queue<(int X, int Z)>(reached);
        while (open.TryDequeue(out var cell))
        {
            foreach (var next in Beside(cell))
            {
                if (floor.Contains(next) && Pathfinder.CanGo(level, cell, next, BodySizes.Player.StepHeight, closed) && reached.Add(next))
                {
                    open.Enqueue(next);
                }
            }
        }

        return reached;
    }

    // The four straight neighbours of a cell.
    private static IEnumerable<(int X, int Z)> Beside((int X, int Z) cell) =>
        [(cell.X + 1, cell.Z), (cell.X - 1, cell.Z), (cell.X, cell.Z + 1), (cell.X, cell.Z - 1)];

    // For every room that can be reached without a key or a broken wall: how many rooms it lies beside the rooms of
    // <paramref name="way"/> (those: 0).
    private static Dictionary<int, int> RoomsAside(GeneratedLevel generated, IEnumerable<int> way)
    {
        var aside = way.Distinct().ToDictionary(room => room, _ => 0);
        var open = new Queue<int>(aside.Keys);
        while (open.TryDequeue(out var room))
        {
            foreach (var next in OpenNeighbours(generated, room))
            {
                if (aside.TryAdd(next, aside[room] + 1))
                {
                    open.Enqueue(next);
                }
            }
        }

        return aside;
    }

    // Towards the entrance of its room, or, if the next cell that way is solid, the front a chest would take there: whoever
    // arrives and walks ahead would run into the wall at once (issue #1825).
    private static Vector2 NotIntoAWall(
        GeneratedLevel generated, IReadOnlyDictionary<(int X, int Z), int> steps, int room, (int X, int Z) cell)
    {
        var towards = TowardsEntrance(generated, steps, room, cell);
        var (aheadX, aheadZ) = MathF.Abs(towards.Y) >= MathF.Abs(towards.X) ? (0, MathF.Sign(towards.Y)) : (MathF.Sign(towards.X), 0);
        if (!generated.Level[cell.X + aheadX, cell.Z + aheadZ].IsSolid)
        {
            return towards;
        }

        return ChestFacing.FrontTowards(generated.Level, cell.X, cell.Z, ChestFacing.EntranceOf(generated, steps, room)) switch
        {
            ChestFront.PlusZ => new(0f, 1f),
            ChestFront.MinusZ => new(0f, -1f),
            ChestFront.PlusX => new(1f, 0f),
            _ => new(-1f, 0f),
        };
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
