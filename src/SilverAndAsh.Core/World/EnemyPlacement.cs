using System.Numerics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// Puts enemies into a generated level with a <b>budget</b> (issue #157). Every combat room gets a budget that grows
/// with its distance from the start ("near" in the nearest combat room, "far" in the farthest, evenly in between); the
/// boss room has its own. The room buys enemies with it - each kind has a cost - and the kind is drawn by weights that
/// also go from "near" to "far". Every enemy stands on a random free floor cell of the room, keeping away from its
/// doors and from the other enemies. So the same room looks different every run. Every combat room gets at least one
/// enemy; no room holds more than <see cref="DifficultyBalance.MaxBatsPerRoom"/> bats; start rooms, corridors, treasure and secret rooms stay empty. The boss room holds its boss (Gorm) on his
/// place 'T' and - only if its budget is above 0 - more enemies. Same seed = same enemies.
/// </summary>
public static class EnemyPlacement
{
    private enum Kind
    {
        Ghoul,
        Bat,
        Warden,
        Skeleton,
    }

    /// <summary>A copy of <paramref name="generated"/> whose level has its ghouls and bats placed.</summary>
    public static GeneratedLevel Populate(GeneratedLevel generated, DifficultyBalance difficulty)
    {
        ArgumentNullException.ThrowIfNull(generated);
        return Populate(generated, difficulty, SeedStreams.Start(SeedStream.Enemies, generated.Seed));
    }

    /// <summary>
    /// <see cref="Populate(GeneratedLevel, DifficultyBalance)"/> drawing from <paramref name="random"/> - so a test can
    /// show which stream the enemies come from (issue #484).
    /// </summary>
    internal static GeneratedLevel Populate(GeneratedLevel generated, DifficultyBalance difficulty, Random random)
    {
        ArgumentNullException.ThrowIfNull(generated);
        ArgumentNullException.ThrowIfNull(difficulty);
        ArgumentNullException.ThrowIfNull(random);

        var ghouls = new List<(int X, int Z)>();
        var bats = new List<(int X, int Z)>();
        var wardens = new List<(int X, int Z)>();
        var skeletons = new List<(int X, int Z)>();
        var bosses = new List<(int X, int Z)>();
        var wardenRooms = WardenRooms(generated, difficulty);
        foreach (var room in generated.Rooms.Where(room => room.Kind is RoomKind.Combat or RoomKind.Boss))
        {
            var far = PlacementMath.FarShare(room, generated.Rooms);
            var budget = BudgetOf(room, generated.Rooms, difficulty);
            var ghoulWeight = Lerp(difficulty.GhoulWeightNear, difficulty.GhoulWeightFar, far);
            var batWeight = Lerp(difficulty.BatWeightNear, difficulty.BatWeightFar, far);

            var skeletonWeight = SkeletonMayAppearIn(room, generated.Rooms, difficulty) ? difficulty.CrossbowSkeletonWeight : 0f;

            // The boss stands on his place ('T') - or, without one, on the floor cell nearest to the room's middle.
            if (room.Kind == RoomKind.Boss)
            {
                bosses.Add(room.BossSlots is { Count: > 0 } slots ? slots[0] : PlacementMath.MiddleCell(room.FloorCells));
            }

            var doors = DoorClearance.OfRoom(room, generated.Doors);
            var free = PlacementMath.Shuffled(room.FloorCells, random)
                .Where(cell => DoorClearance.Keeps(cell, doors, difficulty))
                .Where(cell => !bosses.Contains(cell) && !room.HasPropPlace(cell))
                .ToList();
            var placed = new List<((int X, int Z) Cell, Kind Kind)>();

            // The crypt warden (issue #335) first, so it gets its place. A room that could have one but is not drawn
            // (issue #1518) spends its whole budget on the others below.
            if (wardenRooms.Contains(room) && free.Count > 0)
            {
                placed.Add((free[0], Kind.Warden));
                free.RemoveAt(0);
                budget -= difficulty.CryptWardenCost;
            }

            while (true)
            {
                var batsHere = placed.Count(enemy => enemy.Kind == Kind.Bat);
                var skeletonsHere = placed.Count(enemy => enemy.Kind == Kind.Skeleton);
                var kind = Pick(
                    budget, ghoulWeight, batsHere < difficulty.MaxBatsPerRoom ? batWeight : 0f,
                    skeletonsHere < difficulty.MaxCrossbowSkeletonsPerRoom ? skeletonWeight : 0f, difficulty, random);
                if (kind is null)
                {
                    break;
                }

                var spot = free.FindIndex(cell => placed.All(other => Metres(cell, other.Cell) >= difficulty.Spacing));
                if (spot < 0)
                {
                    break;
                }

                placed.Add((free[spot], kind.Value));
                free.RemoveAt(spot);
                budget -= CostOf(kind.Value, difficulty);
            }

            // A combat room is never empty: one enemy even without budget or free place (then on the least bad cell).
            if (room.Kind == RoomKind.Combat && placed.Count == 0)
            {
                var cell = free.Count > 0
                    ? free[0]
                    : DoorClearance.LeastBad(room.FloorCells.Where(floor => !room.HasPropPlace(floor)), doors, difficulty);
                placed.Add((cell, ghoulWeight > 0f || batWeight <= 0f || difficulty.MaxBatsPerRoom <= 0 ? Kind.Ghoul : Kind.Bat));
            }

            ghouls.AddRange(placed.Where(enemy => enemy.Kind == Kind.Ghoul).Select(enemy => enemy.Cell));
            bats.AddRange(placed.Where(enemy => enemy.Kind == Kind.Bat).Select(enemy => enemy.Cell));
            skeletons.AddRange(placed.Where(enemy => enemy.Kind == Kind.Skeleton).Select(enemy => enemy.Cell));
            wardens.AddRange(placed.Where(enemy => enemy.Kind == Kind.Warden).Select(enemy => enemy.Cell));
        }

        return generated with { Level = generated.Level.WithEnemies(ghouls, bats, bosses, wardens, skeletons) };
    }

    /// <summary>
    /// The rooms of <paramref name="generated"/> that get a crypt warden (issue #1518): the rooms it may appear in whose
    /// budget pays for one - but at most <see cref="DifficultyBalance.CryptWardensPerLevelMax"/>. If more could have one,
    /// the seed alone says which, from a stream of its own, so the draw takes no number from the enemies' stream. The rooms
    /// after a warden's still change with it, because that room buys fewer enemies.
    /// </summary>
    public static IReadOnlyList<PlacedRoom> WardenRooms(GeneratedLevel generated, DifficultyBalance difficulty)
    {
        ArgumentNullException.ThrowIfNull(generated);
        ArgumentNullException.ThrowIfNull(difficulty);

        var rooms = generated.Rooms
            .Where(room => WardenMayAppearIn(room, generated.Rooms, difficulty)
                && BudgetOf(room, generated.Rooms, difficulty) >= difficulty.CryptWardenCost)
            .ToList();
        var random = SeedStreams.Start(SeedStream.Wardens, generated.Seed);
        while (rooms.Count > Math.Max(0, difficulty.CryptWardensPerLevelMax))
        {
            rooms.RemoveAt(random.Next(rooms.Count));
        }

        return rooms;
    }

    /// <summary>
    /// True if a crypt warden may stand in <paramref name="room"/> (issue #335): a combat room at most
    /// <see cref="DifficultyBalance.CryptWardenRoomsBeforeBoss"/> rooms of distance from the start short of the boss room
    /// (or as far as it) - the rooms just before Gorm. Never without a boss room, and never in the start room or a room
    /// directly next to it, however wide that reach is set.
    /// </summary>
    public static bool WardenMayAppearIn(PlacedRoom room, IReadOnlyList<PlacedRoom> rooms, DifficultyBalance difficulty)
    {
        ArgumentNullException.ThrowIfNull(room);
        ArgumentNullException.ThrowIfNull(rooms);
        ArgumentNullException.ThrowIfNull(difficulty);

        var boss = rooms.FirstOrDefault(other => other.Kind == RoomKind.Boss);
        return room.Kind == RoomKind.Combat && room.DistanceFromStart > 1
            && boss is not null && difficulty.CryptWardenRoomsBeforeBoss > 0
            && boss.DistanceFromStart - room.DistanceFromStart <= difficulty.CryptWardenRoomsBeforeBoss;
    }

    /// <summary>
    /// True if crossbow skeletons may stand in <paramref name="room"/> (issue #334): a combat room at least
    /// <see cref="DifficultyBalance.CrossbowSkeletonFromShare"/> of the way from the nearest combat room to the farthest.
    /// </summary>
    public static bool SkeletonMayAppearIn(PlacedRoom room, IReadOnlyList<PlacedRoom> rooms, DifficultyBalance difficulty)
    {
        ArgumentNullException.ThrowIfNull(room);
        ArgumentNullException.ThrowIfNull(rooms);
        ArgumentNullException.ThrowIfNull(difficulty);

        return room.Kind == RoomKind.Combat && PlacementMath.FarShare(room, rooms) >= difficulty.CrossbowSkeletonFromShare;
    }

    /// <summary>
    /// The budget of <paramref name="room"/>: "near" in the nearest combat room, "far" in the farthest, evenly in
    /// between (rounded); the boss room's own. Other rooms have none.
    /// </summary>
    public static int BudgetOf(PlacedRoom room, IReadOnlyList<PlacedRoom> rooms, DifficultyBalance difficulty)
    {
        ArgumentNullException.ThrowIfNull(room);
        ArgumentNullException.ThrowIfNull(rooms);
        ArgumentNullException.ThrowIfNull(difficulty);

        return room.Kind switch
        {
            RoomKind.Boss => difficulty.BudgetBoss,
            RoomKind.Combat => (int)MathF.Round(Lerp(difficulty.BudgetNear, difficulty.BudgetFar, PlacementMath.FarShare(room, rooms)), MidpointRounding.AwayFromZero),
            _ => 0,
        };
    }

    // The next enemy the budget can still buy, drawn by the weights - or null if it buys nothing more.
    private static Kind? Pick(int budget, float ghoulWeight, float batWeight, float skeletonWeight, DifficultyBalance difficulty, Random random)
    {
        var ghoul = budget >= difficulty.GhoulCost ? MathF.Max(0f, ghoulWeight) : 0f;
        var bat = budget >= difficulty.BatCost ? MathF.Max(0f, batWeight) : 0f;
        var skeleton = budget >= difficulty.CrossbowSkeletonCost ? MathF.Max(0f, skeletonWeight) : 0f;
        if (ghoul + bat + skeleton <= 0f)
        {
            return null;
        }

        var roll = random.NextDouble() * (ghoul + bat + skeleton);
        return roll < ghoul ? Kind.Ghoul : roll < ghoul + bat ? Kind.Bat : Kind.Skeleton;
    }

    private static int CostOf(Kind kind, DifficultyBalance difficulty) => kind switch
    {
        Kind.Ghoul => difficulty.GhoulCost,
        Kind.Bat => difficulty.BatCost,
        Kind.Warden => difficulty.CryptWardenCost,
        Kind.Skeleton => difficulty.CrossbowSkeletonCost,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No cost for this kind of enemy."),
    };

    private static float Lerp(float near, float far, float share) => near + ((far - near) * share);

    private static float Metres((int X, int Z) a, (int X, int Z) b) =>
        Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z)) * Level.CellSize;
}
