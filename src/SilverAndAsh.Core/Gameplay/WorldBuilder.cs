using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The parts of a fresh <see cref="GameWorld"/> that come from its plans alone: the stone portals of the boss doors, the
/// figures at their start cells, the safe cells, the rooms and which enemy sleeps where (issue #486). Only functions -
/// nothing here keeps state; the world holds what they return.
/// <para>
/// The order of the steps belongs to the world's random numbers: <see cref="Figures"/> draws from the generator it is
/// given in a fixed order (bats, then Gorm), so the same seed always builds the same world.
/// </para>
/// </summary>
internal static class WorldBuilder
{
    /// <summary>The figures of a fresh world, numbered one after the other: dummies, ghouls, bats, Gorm.</summary>
    internal sealed record Cast(List<TrainingDummy> Dummies, List<Ghoul> Ghouls, List<Bat> Bats, List<CryptWarden> Wardens, Gorm? Gorm, List<CrossbowSkeleton> Skeletons);

    // Issue #598: the stone portal of every boss door it fits (BossPortalShape.StandsIn - the rule the picture reads to
    // decide whether the portal is drawn, so stone that blocks is always stone that is seen). Its middle is the middle of the
    // door's cells, as for the drawing. A boss door of one cell (the showroom, a hand-made level) gets the placeholder
    // and no stone. A level that has these portals already (a restart passes the level on) stays the same level.
    internal static Level WithBossPortals(Level level, IReadOnlyList<LevelDoor> doors)
    {
        var portals = doors
            .Where(door => BossPortalShape.StandsIn(door.Kind, door.Cells.Count))
            .Select(door =>
            {
                var middle = door.Cells.Aggregate(Vector3.Zero, (sum, cell) => sum + level.CellCenter(cell.X, cell.Z)) / door.Cells.Count;
                return new BossPortal(middle.X, middle.Z, middle.Y, door.Side is RoomSide.North or RoomSide.South);
            })
            .ToList();
        return portals.SequenceEqual(level.Portals) ? level : level.WithPortals(portals);
    }

    // Issue #1611: the mirrors of every teleporter are solid. Built from the plan, in place of those the level may
    // already have (a restart passes the level on). A level without teleporters stays the same level.
    internal static Level WithTeleporterBodies(Level level, IReadOnlyList<TeleporterPlan> teleporters)
    {
        var bodies = teleporters.Select(plan =>
        {
            var middle = level.CellCenter(plan.X, plan.Z);
            return new TeleporterBody(middle.X, middle.Z, middle.Y, plan.Facing);
        });
        return teleporters.Count == 0 && !level.Solids.Any(solid => solid is TeleporterBody)
            ? level
            : level.WithSolids([.. level.Solids.Where(solid => solid is not TeleporterBody), .. bodies]);
    }

    // Issue #1611: an enemy too wide for the open sides of a teleporter would be shut in if it started on its plate (the
    // levels may put one there). It starts in front of it instead, the front side first. Nothing is rolled for it.
    private static Vector3 ClearOfMirrors(Level level, Vector3 position, float radius)
    {
        foreach (var mirrors in level.Solids.OfType<TeleporterBody>())
        {
            if (2f * radius < mirrors.OpenWidth || !new GroundCircle(mirrors.Centre, TeleporterBody.OuterRadius).Contains(position))
            {
                continue;
            }

            foreach (var opening in mirrors.Openings)
            {
                var at = mirrors.Centre + (opening * (TeleporterBody.OuterRadius + radius + ColumnDetour.Margin));
                var place = new Vector3(at.X, position.Y, at.Y);
                if (!CharacterCollision.Overlaps(level, place, radius))
                {
                    return place;
                }
            }
        }

        return position;
    }

    /// <summary>
    /// The dummies, ghouls, bats and Gorm of <paramref name="level"/> at their start cells. Bats and Gorm draw from
    /// <paramref name="random"/> (the world's generator); which ghouls are the stronger variant rolls with a generator of
    /// its own from <paramref name="seed"/> (issue #336), at most as many as a room's limit allows
    /// (<see cref="EnemyVariants.RollGhouls"/>), so no other roll moves; the same for when those leap (issue #1581).
    /// </summary>
    internal static Cast Figures(Level level, int seed, Balance balance, IReadOnlyList<PlacedRoom> rooms, Random random)
    {
        var strong = EnemyVariants.RollGhouls(level, rooms, balance, SeedStreams.Start(SeedStream.Variants, seed));
        var leapRandom = SeedStreams.Start(SeedStream.Leaps, seed);
        var dummies = level.DummyPositions.Select((position, index) => new TrainingDummy(index, position, balance)).ToList();

        // Ghoul numbers continue after the dummies': every target has its own number.
        // They start looking towards the player's start (their head is at the front).
        var ghouls = level.GhoulPositions
            .Select((position, index) =>
            {
                var variant = strong[index];
                var place = ClearOfMirrors(level, position, BodySizes.Ghoul.Radius * (variant ? balance.Variants.Ghoul.BodyFactor : 1f));
                return new Ghoul(dummies.Count + index, place, GameWorld.FacingTowards(place, level.PlayerStartPosition), balance, variant, leapRandom.Next());
            })
            .ToList();

        // Bat numbers continue after the ghouls'. They start hovering above their cells.
        var bats = level.BatPositions
            .Select((position, index) => new Bat(
                dummies.Count + ghouls.Count + index, Bat.HoverPosition(level, position), random, balance))
            .ToList();

        // Crypt wardens come after the bats (no random numbers of their own: they only stand where the level put them).
        var wardens = level.WardenPositions
            .Select(position => ClearOfMirrors(level, position, BodySizes.CryptWarden.Radius))
            .Select((place, index) => new CryptWarden(
                dummies.Count + ghouls.Count + bats.Count + index, place, GameWorld.FacingTowards(place, level.PlayerStartPosition), balance))
            .ToList();

        // Gorm (at most one, 'T') comes after the wardens; he starts looking towards the player's start. In the world his
        // phase change falls on the drop of the boss music (issue #1226, see WorldMusic).
        var gorm = level.BossPositions
            .Select(position => new Gorm(
                dummies.Count + ghouls.Count + bats.Count + wardens.Count, position, random, GameWorld.FacingTowards(position, level.PlayerStartPosition), balance,
                rooms.FirstOrDefault(room => room.Kind == RoomKind.Boss)?.FloorCells.ToHashSet()))
            .FirstOrDefault();

        // Crossbow skeletons (issue #334) come last, so no other figure's number moves (no random numbers of their own).
        var skeletonsFrom = dummies.Count + ghouls.Count + bats.Count + wardens.Count + (gorm is null ? 0 : 1);
        var skeletons = level.SkeletonPositions
            .Select(position => ClearOfMirrors(level, position, BodySizes.CrossbowSkeleton.Radius))
            .Select((place, index) => new CrossbowSkeleton(
                skeletonsFrom + index, place, GameWorld.FacingTowards(place, level.PlayerStartPosition), balance))
            .ToList();

        return new Cast(dummies, ghouls, bats, wardens, gorm, skeletons);
    }

    /// <summary>Treasure and secret rooms are safe: their floor and doorways are wall for enemies (see <see cref="GameWorld.EnemyLevel"/>).</summary>
    internal static List<(int X, int Z)> SafeCells(IReadOnlyList<PlacedRoom> rooms, IReadOnlyList<LevelDoor> doors)
    {
        var safeRooms = rooms.Where(room => room.Kind.IsHoard()).Select(room => room.Index).ToHashSet();
        List<(int X, int Z)> cells = [];
        cells.AddRange(rooms.Where(room => safeRooms.Contains(room.Index)).SelectMany(room => room.FloorCells));
        cells.AddRange(doors.Where(door => safeRooms.Contains(door.RoomA) || safeRooms.Contains(door.RoomB)).SelectMany(door => door.Cells));
        return cells;
    }

    /// <summary>One <see cref="RoomState"/> per planned room, each with the numbers of its doors.</summary>
    internal static List<RoomState> Rooms(IReadOnlyList<PlacedRoom> rooms, IReadOnlyList<LevelDoor> doors) =>
        rooms.Select(room => new RoomState(room, doors
                .Select((door, index) => (door, index))
                .Where(pair => pair.door.Joins(room.Index))
                .Select(pair => pair.index)))
            .ToList();

    /// <summary>Which room each floor cell belongs to.</summary>
    internal static Dictionary<(int X, int Z), RoomState> RoomOfCell(IEnumerable<RoomState> rooms)
    {
        var roomOfCell = new Dictionary<(int X, int Z), RoomState>();
        foreach (var room in rooms)
        {
            foreach (var cell in room.Cells)
            {
                roomOfCell[cell] = room;
            }
        }

        return roomOfCell;
    }

    /// <summary>
    /// Every enemy belongs to the room it starts in; in an arena it sleeps until the room is entered. Returns the
    /// numbers of the sleeping enemies. <paramref name="level"/> is the level the enemies hide in (doors closed).
    /// </summary>
    internal static HashSet<int> Settle(
        IEnumerable<IEnemy> enemies, IReadOnlyDictionary<(int X, int Z), RoomState> roomOfCell, IEnumerable<RoomState> rooms, Level level)
    {
        var asleep = new HashSet<int>();
        foreach (var enemy in enemies)
        {
            var position = enemy.Body.Position;
            if (roomOfCell.TryGetValue(Level.ToGrid(position.X, position.Z), out var room))
            {
                room.Enemies.Add(enemy);
                if (room.IsArena)
                {
                    asleep.Add(enemy.Id);
                }

                // Issue #424: in a combat room it is not even there yet - it waits inside the floor (a ghoul) or the
                // ceiling (a bat) on its start cell, which the level generator keeps clear of the doors
                // (DoorClearance), and comes out when the room seals. Nobody can lure it out through an
                // open door. The boss room stays as it was: Gorm stands there from the start.
                if (room.Kind == RoomKind.Combat)
                {
                    var (x, z) = Level.ToGrid(position.X, position.Z);
                    enemy.HideAt(level, level.CellCenter(x, z));
                }
            }
        }

        // Today one wave per combat room: all its enemies. More waves would come out one after the other.
        foreach (var room in rooms.Where(room => room.Kind == RoomKind.Combat && room.Enemies.Count > 0))
        {
            room.Waves.Add([.. room.Enemies]);
        }

        return asleep;
    }
}
