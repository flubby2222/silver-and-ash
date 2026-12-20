using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.World;

/// <summary>
/// Puts chests on the chest places ('C') of a generated level (decision record 0006). Treasure rooms get 1-2 chests that
/// stand from the start, secret rooms one. About every seventh combat room (<see cref="ChestsBalance.CombatRoomChance"/>)
/// gets one, on one of its chest places; it rises from the floor once the room is cleared. There is one kind of chest
/// (issue #1306): each rolls first whether it is locked, then the tier of its contents by the shares of its room's kind
/// and its lock (<see cref="ChestPlaceBalance"/>) - never above <see cref="ChestPlan.HighestTier"/>. Everything is rolled
/// at once, so the same seed always gives the same chests. Each looks with its front towards the middle of its room
/// (issue #209).
/// </summary>
public static class ChestPlacement
{
    /// <summary>A copy of <paramref name="generated"/> with its chests.</summary>
    public static GeneratedLevel Place(GeneratedLevel generated, ChestsBalance chests)
    {
        ArgumentNullException.ThrowIfNull(generated);
        ArgumentNullException.ThrowIfNull(chests);

        // Own random numbers (from the seed): chests never shift the enemies' places, and enemies never the chests.
        var random = SeedStreams.Start(SeedStream.Chests, generated.Seed);
        var combat = generated.Rooms.Where(room => room.Kind == RoomKind.Combat).ToList();

        var plans = new List<ChestPlan>();
        foreach (var room in combat)
        {
            // Every combat room rolls, with or without a chest place - so templates never shift the others' chests.
            var hasChest = random.NextDouble() < chests.CombatRoomChance;
            var places = room.ChestSlots ?? [];
            if (!hasChest || places.Count == 0)
            {
                continue;
            }

            var (x, z) = places[random.Next(places.Count)];
            plans.Add(Roll(chests, x, z, room, risesWhenCleared: true, random));
        }

        // Treasure rooms: 1-2 chests standing from the start. Rolled after the combat rooms' chests, so these stay as
        // they were.
        foreach (var room in generated.Rooms.Where(room => room.Kind == RoomKind.Treasure))
        {
            var places = PlacementMath.Shuffled(room.ChestSlots ?? [], random);
            var count = Math.Min(random.Next(chests.TreasureChestsMin, chests.TreasureChestsMax + 1), places.Count);
            foreach (var (x, z) in places.Take(count))
            {
                plans.Add(Roll(chests, x, z, room, risesWhenCleared: false, random));
            }
        }

        // Secret rooms: one chest each, by standard never with Common contents. Rolled last.
        foreach (var room in generated.Rooms.Where(room => room.Kind == RoomKind.Secret))
        {
            var places = room.ChestSlots ?? [];
            if (places.Count == 0)
            {
                continue;
            }

            var (x, z) = places[random.Next(places.Count)];
            plans.Add(Roll(chests, x, z, room, risesWhenCleared: false, random));
        }

        return generated with { Chests = CapGoodChests(generated, chests, plans) };
    }

    /// <summary>
    /// Issue #975: at most <see cref="ChestsBalance.GoodChestsMax"/> chests above Common stand in a level, because each of
    /// them gives equipment and a level holds only so many pieces. The surplus ones, the lowest tiers first and within a
    /// tier the last placed, hold Common instead, on the same spot and with the same lock (a chest room never loses its
    /// chest; nothing is rolled, so nothing else of the level shifts). The chest of a secret room is never turned; it
    /// counts towards the most.
    /// </summary>
    private static List<ChestPlan> CapGoodChests(GeneratedLevel generated, ChestsBalance chests, List<ChestPlan> plans)
    {
        static bool IsGood(ChestPlan plan) => plan.Tier != ItemTier.Common;
        var surplusCount = plans.Count(IsGood) - chests.GoodChestsMax;
        var surplus = plans.Select((plan, index) => (plan, index))
            .Where(entry => IsGood(entry.plan) && generated.Rooms[entry.plan.Room].Kind != RoomKind.Secret)
            .OrderBy(entry => entry.plan.Tier)
            .ThenByDescending(entry => entry.index)
            .Take(Math.Max(0, surplusCount));

        var capped = plans.ToList();
        foreach (var (plan, index) in surplus)
        {
            capped[index] = plan with { Tier = ItemTier.Common };
        }

        return capped;
    }

    /// <summary>
    /// Lock and tier of the contents of a chest at (<paramref name="x"/>, <paramref name="z"/>) in <paramref name="room"/>:
    /// first the lock by the chance of the room's kind, then the tier by its shares for that lock.
    /// </summary>
    private static ChestPlan Roll(ChestsBalance chests, int x, int z, PlacedRoom room, bool risesWhenCleared, Random random)
    {
        var values = chests.Of(room.Kind);
        var isLocked = random.NextDouble() < values.LockedChance;
        var tier = PickTier(values.Shares(isLocked), ChestPlan.HighestTierFor(isLocked), random);
        return new ChestPlan(x, z, room.Index, tier, isLocked, risesWhenCleared, FrontFor(room, z));
    }

    /// <summary>
    /// The front of a chest in row <paramref name="z"/> of <paramref name="room"/>: towards the middle of the room along
    /// Z (issue #209). On the middle row itself it looks towards +Z. Worked out from the place alone - no random number,
    /// so the other rolls of the level stay as they were.
    /// </summary>
    internal static ChestFront FrontFor(PlacedRoom room, int z)
    {
        // In half cells, so the middle of a room with an even depth lies between two rows: 2 * (middle - centre of the cell).
        var towardsMiddle = (2 * room.Z) + room.Depth - ((2 * z) + 1);
        return towardsMiddle >= 0 ? ChestFront.PlusZ : ChestFront.MinusZ;
    }

    /// <summary>
    /// A tier up to <paramref name="highest"/>, drawn by the <paramref name="shares"/> of the tiers. A tier above it never
    /// counts, whatever its share (an unlocked chest never holds Vampiric, issue #1306). The shares need not add up to 1;
    /// if all are 0 it is Common. Always one number, so the shares never shift the other rolls.
    /// </summary>
    internal static ItemTier PickTier(ItemTierValues shares, ItemTier highest, Random random)
    {
        var tiers = Enum.GetValues<ItemTier>().Where(tier => tier <= highest).ToList();
        var weights = tiers.Select(tier => MathF.Max(0f, shares.Of(tier))).ToList();

        var roll = (float)random.NextDouble() * weights.Sum();
        if (weights.Sum() <= 0f)
        {
            return ItemTier.Common;
        }

        for (var i = 0; i < tiers.Count; i++)
        {
            if (roll < weights[i])
            {
                return tiers[i];
            }

            roll -= weights[i];
        }

        // Only reached through rounding at the very top: the last tier with a share.
        return tiers[weights.FindLastIndex(weight => weight > 0f)];
    }
}
