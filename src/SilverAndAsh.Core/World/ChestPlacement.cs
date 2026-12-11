namespace SilverAndAsh.Core.World;

/// <summary>
/// Puts chests on the chest places ('C') of a generated level (decision record 0006). Treasure rooms get 1-2 chests
/// (better ones behind a locked door) that stand from the start, secret rooms one. About every fourth combat room
/// (<see cref="ChestsBalance.CombatRoomChance"/>) gets one, on one of its chest places; it rises from the floor once the
/// room is cleared. Its tier follows the combat shares of <see cref="ChestTierBalance"/> - "near" in the combat room
/// nearest to the start, "far" in the farthest, rising evenly in between. Lock and contents are rolled at once, so the
/// same seed always gives the same chests. Each looks with its front towards the middle of its room (issue #209).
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
            var far = PlacementMath.FarShare(room, generated.Rooms);
            var tier = PickTier(chests, values => values.CombatShareNear + ((values.CombatShareFar - values.CombatShareNear) * far), random);
            plans.Add(Roll(chests, tier, x, z, room, risesWhenCleared: true, random));
        }

        // Treasure rooms: 1-2 chests standing from the start, better behind a locked door. Rolled after the combat
        // rooms' chests, so these stay as they were.
        foreach (var room in generated.Rooms.Where(room => room.Kind == RoomKind.Treasure))
        {
            var locked = generated.Doors.Any(door => door.Joins(room.Index) && door.Kind == DoorKind.Locked);
            var places = PlacementMath.Shuffled(room.ChestSlots ?? [], random);
            var count = Math.Min(random.Next(chests.TreasureChestsMin, chests.TreasureChestsMax + 1), places.Count);
            foreach (var (x, z) in places.Take(count))
            {
                var tier = PickTier(chests, values => locked ? values.LockedTreasureShare : values.TreasureShare, random);
                plans.Add(Roll(chests, tier, x, z, room, risesWhenCleared: false, random));
            }
        }

        // Secret rooms: one chest each, never a Beggar's by standard. Rolled last.
        foreach (var room in generated.Rooms.Where(room => room.Kind == RoomKind.Secret))
        {
            var places = room.ChestSlots ?? [];
            if (places.Count == 0)
            {
                continue;
            }

            var (x, z) = places[random.Next(places.Count)];
            var tier = PickTier(chests, values => values.SecretShare, random);
            plans.Add(Roll(chests, tier, x, z, room, risesWhenCleared: false, random));
        }

        return generated with { Chests = CapGoodChests(generated, chests, plans, random) };
    }

    /// <summary>
    /// Issue #975: at most <see cref="ChestsBalance.GoodChestsMax"/> chests above the Beggar's stand in a level, because each
    /// of them gives equipment and a level holds only so many pieces. The surplus ones, the lowest tiers first and within a
    /// tier the last placed, become Beggar's Chests on the same spot (a chest room never loses its chest). Their lock and
    /// contents are rolled anew after all others, so nothing else of the level shifts. The chest of a secret room is never
    /// turned (a secret room never holds a Beggar's Chest); it counts towards the most.
    /// </summary>
    private static List<ChestPlan> CapGoodChests(GeneratedLevel generated, ChestsBalance chests, List<ChestPlan> plans, Random random)
    {
        static bool IsGood(ChestPlan plan) => plan.Tier != ChestTier.Beggar;
        var surplusCount = plans.Count(IsGood) - chests.GoodChestsMax;
        var surplus = plans.Select((plan, index) => (plan, index))
            .Where(entry => IsGood(entry.plan) && generated.Rooms[entry.plan.Room].Kind != RoomKind.Secret)
            .OrderBy(entry => entry.plan.Tier)
            .ThenByDescending(entry => entry.index)
            .Take(Math.Max(0, surplusCount))
            .OrderBy(entry => entry.index);

        var capped = plans.ToList();
        foreach (var (plan, index) in surplus)
        {
            capped[index] = Roll(chests, ChestTier.Beggar, plan.X, plan.Z, generated.Rooms[plan.Room], plan.RisesWhenCleared, random);
        }

        return capped;
    }

    /// <summary>Lock and contents of a chest of <paramref name="tier"/> at (<paramref name="x"/>, <paramref name="z"/>).</summary>
    private static ChestPlan Roll(ChestsBalance chests, ChestTier tier, int x, int z, PlacedRoom room, bool risesWhenCleared, Random random)
    {
        var values = chests.Of(tier);
        var isLocked = random.NextDouble() < values.LockedChance;
        var silver = random.Next(values.SilverMin, values.SilverMax + 1);
        var hasVial = random.NextDouble() < values.BloodVialChance;
        return new ChestPlan(x, z, room.Index, tier, isLocked, silver, hasVial, risesWhenCleared, FrontFor(room, z));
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
    /// A tier drawn by the <paramref name="share"/> each tier has here. The shares need not add up to 1; if all are 0
    /// it is a Beggar's Chest.
    /// </summary>
    private static ChestTier PickTier(ChestsBalance chests, Func<ChestTierBalance, float> share, Random random)
    {
        var tiers = Enum.GetValues<ChestTier>();
        var shares = tiers.Select(tier => MathF.Max(0f, share(chests.Of(tier)))).ToList();

        var total = shares.Sum();
        if (total <= 0f)
        {
            return ChestTier.Beggar;
        }

        var roll = (float)random.NextDouble() * total;
        for (var i = 0; i < tiers.Length; i++)
        {
            if (roll < shares[i])
            {
                return tiers[i];
            }

            roll -= shares[i];
        }

        // Only reached through rounding at the very top: the last tier with a share.
        return tiers[shares.FindLastIndex(share => share > 0f)];
    }
}
