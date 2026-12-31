using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The loot rules of a level that hold for the whole run, not for one chest (issue #974, decided by the human on
/// 2026-12-09): planned once when the world is made, so a run can neither miss them nor go over them.
/// <list type="bullet">
/// <item>Which chests hold equipment. Every chest still rolls the chance of the tier of its contents, then the number is pushed into
/// the corridor <see cref="LootBalance.PiecesPerLevelMin"/> .. <see cref="LootBalance.PiecesPerLevelMax"/> - Gorm's
/// piece counts in it.</item>
/// <item>Which cleared combat rooms leave a key for sure: as many as there are locks in the treasure rooms (their
/// locked doors and their locked chests), plus one for each locked chest outside them that holds guaranteed loot
/// (issue #1490). Secret rooms and keys from enemies stay chance, capped by the level's locks (issue #1811).</item>
/// </list>
/// Each plan rolls with a generator of its own, started from the world's seed (online co-op rule 3), so it shifts no
/// other roll of the world.
/// </summary>
public static class LootPlan
{
    /// <summary>
    /// The chests (by their number in <paramref name="chests"/>) that hold equipment. Every chest rolls the equipment
    /// chance of the tier of its contents (<see cref="ChestsBalance.EquipmentChance"/>); then, with <paramref name="withBoss"/> one piece less on each side (Gorm always leaves one):
    /// above the most, the chests of the lowest tiers are left out first; below the fewest, chests outside secret
    /// rooms are filled first, the highest tiers first. Within a tier the order is chance, too.
    /// </summary>
    public static IReadOnlySet<int> ChestsWithEquipment(
        int seed, IReadOnlyList<ChestPlan> chests, IReadOnlyList<PlacedRoom> rooms, bool withBoss, Balance balance)
    {
        ArgumentNullException.ThrowIfNull(chests);
        ArgumentNullException.ThrowIfNull(rooms);
        ArgumentNullException.ThrowIfNull(balance);

        var random = SeedStreams.Start(SeedStream.ChestEquipment, seed);
        var rolled = chests.Select(chest => random.NextDouble() < balance.Chests.EquipmentChance.Of(chest.Tier)).ToList();
        var order = chests.Select(_ => random.NextDouble()).ToList();

        var fromBoss = withBoss ? 1 : 0;
        var fewest = Math.Max(0, balance.Loot.PiecesPerLevelMin - fromBoss);
        var most = Math.Max(0, balance.Loot.PiecesPerLevelMax - fromBoss);

        var with = Enumerable.Range(0, chests.Count).Where(index => rolled[index]).ToHashSet();
        var leftOut = with
            .OrderBy(index => chests[index].Tier)
            .ThenBy(index => order[index])
            .Take(Math.Max(0, with.Count - most))
            .ToList();
        with.ExceptWith(leftOut);

        var filled = Enumerable.Range(0, chests.Count)
            .Where(index => !with.Contains(index))
            .OrderBy(index => IsIn(rooms, chests[index].Room, RoomKind.Secret))
            .ThenByDescending(index => chests[index].Tier)
            .ThenBy(index => order[index])
            .Take(Math.Max(0, fewest - with.Count))
            .ToList();
        with.UnionWith(filled);
        return with;
    }

    /// <summary>
    /// Issue #975: every chest whose contents lie above Common holds equipment, as far as the loot pool reaches (an empty
    /// pool gives nothing, see <c>GameWorld.DropEquipment</c>; silver and vials come from the dead since issue #1304). The
    /// Common chests keep what <see cref="ChestsWithEquipment"/> planned for them, but the corridor stays the master: they
    /// are left out, the last chest first, as far as the chests above Common would push the level over the most pieces. The placement of the chests
    /// (<see cref="ChestsBalance.GoodChestsMax"/>) makes sure those alone never do. Rolls nothing of its own.
    /// </summary>
    public static IReadOnlySet<int> ChestsGivingEquipment(
        int seed, IReadOnlyList<ChestPlan> chests, IReadOnlyList<PlacedRoom> rooms, bool withBoss, Balance balance)
    {
        var planned = ChestsWithEquipment(seed, chests, rooms, withBoss, balance);
        var good = Enumerable.Range(0, chests.Count).Where(index => chests[index].Tier != ItemTier.Common).ToHashSet();
        var most = Math.Max(0, balance.Loot.PiecesPerLevelMax - (withBoss ? 1 : 0));

        var common = planned.Where(index => !good.Contains(index)).Order().ToList();
        var room = Math.Max(0, most - good.Count);
        good.UnionWith(common.Take(room));
        return good;
    }

    /// <summary>
    /// Issue #1042: the loot guarantee of a level, planned once. Of the chests in <paramref name="giving"/> that lie
    /// outside secret rooms, as many as <see cref="LootBalance.GuaranteedWeapons"/> must give a weapon and as many as
    /// <see cref="LootBalance.GuaranteedItems"/> an item (which chest gets which is chance, from a stream of its own);
    /// the other chests draw as before. The guarantee moves what lies in the chests and adds no piece, so the corridor
    /// of <see cref="ChestsGivingEquipment"/> holds. If there are fewer such chests than kinds to guarantee, Gorm gives the
    /// kind still missing (<see cref="LootGuarantee.GormItem"/>); if both kinds are missing (no chest outside secret rooms
    /// gives equipment) he gives both, a second piece (<see cref="LootGuarantee.GormSecondItem"/>) - the level then has
    /// one piece more from him than the corridor counts for, which stays within it as the chests give none outside
    /// the secret rooms. A level without chests (a generated one always has some; this is for hand-made test maps with Gorm and no chests) keeps Gorm's single piece. A level without Gorm cannot keep it, and the loot pool decides at the draw if a kind is left at all.
    /// </summary>
    public static LootGuarantee Guarantee(
        int seed, IReadOnlyList<ChestPlan> chests, IReadOnlyList<PlacedRoom> rooms, IReadOnlySet<int> giving, Balance balance)
    {
        ArgumentNullException.ThrowIfNull(chests);
        ArgumentNullException.ThrowIfNull(rooms);
        ArgumentNullException.ThrowIfNull(giving);
        ArgumentNullException.ThrowIfNull(balance);

        var random = SeedStreams.Start(SeedStream.ChestKinds, seed);
        var weapons = Math.Max(0, balance.Loot.GuaranteedWeapons);
        var items = Math.Max(0, balance.Loot.GuaranteedItems);

        // Both orders are rolled up front, so the numbers used never depend on how many chests there are.
        var kinds = Enumerable.Repeat(false, weapons).Concat(Enumerable.Repeat(true, items))
            .Select(isItem => (isItem, order: random.NextDouble())).OrderBy(kind => kind.order).Select(kind => kind.isItem).ToList();
        var reachable = chests.Select((chest, index) => (chest, index))
            .Where(pair => giving.Contains(pair.index) && !IsIn(rooms, pair.chest.Room, RoomKind.Secret))
            .Select(pair => (pair.index, order: random.NextDouble())).OrderBy(pair => pair.order).Select(pair => pair.index).ToList();

        var forced = reachable.Zip(kinds, (index, isItem) => (index, isItem)).ToDictionary(pair => pair.index, pair => pair.isItem);
        var missing = kinds.Skip(forced.Count).ToList();
        bool? gormItem = missing.Count == 0 ? null : missing[0];
        // A level without any chest: a generated one always has a treasure chest, so this exception is for hand-made test maps (and the debug start --room) with Gorm and no chests; Gorm keeps his one piece there.
        bool? gormSecondItem = missing.Count < 2 || chests.Count == 0 ? null : missing[1];
        return new LootGuarantee(forced, gormItem, gormSecondItem);
    }

    /// <summary>
    /// Every lock of a level: its locked doors and its locked chests, wherever they are. The keys a level gives are
    /// capped by this number (issue #1811, see <c>GameWorld.MayGiveChanceKey</c>).
    /// </summary>
    public static int Locks(IReadOnlyList<ChestPlan> chests, IReadOnlyList<LevelDoor> doors)
    {
        ArgumentNullException.ThrowIfNull(chests);
        ArgumentNullException.ThrowIfNull(doors);
        return doors.Count(door => door.Kind == DoorKind.Locked) + chests.Count(chest => chest.IsLocked);
    }

    /// <summary>
    /// The locks in treasure rooms: locked doors into one and locked chests in one. A key fits every lock, so this is
    /// how many keys a player needs for all of them.
    /// </summary>
    public static int TreasureLocks(IReadOnlyList<ChestPlan> chests, IReadOnlyList<PlacedRoom> rooms, IReadOnlyList<LevelDoor> doors)
    {
        ArgumentNullException.ThrowIfNull(chests);
        ArgumentNullException.ThrowIfNull(rooms);
        ArgumentNullException.ThrowIfNull(doors);
        var lockedDoors = doors.Count(door => door.Kind == DoorKind.Locked
            && (IsIn(rooms, door.RoomA, RoomKind.Treasure) || IsIn(rooms, door.RoomB, RoomKind.Treasure)));
        return lockedDoors + chests.Count(chest => chest.IsLocked && IsIn(rooms, chest.Room, RoomKind.Treasure));
    }

    /// <summary>
    /// Issue #1490: the locked chests outside treasure rooms that <paramref name="guarantee"/> names, so that the loot
    /// promised to the level never lies behind a lock without a sure key. The treasure rooms' own locked chests are
    /// already counted by <see cref="TreasureLocks"/>.
    /// </summary>
    public static int GuaranteedLootLocks(IReadOnlyList<ChestPlan> chests, IReadOnlyList<PlacedRoom> rooms, LootGuarantee guarantee)
    {
        ArgumentNullException.ThrowIfNull(chests);
        ArgumentNullException.ThrowIfNull(rooms);
        ArgumentNullException.ThrowIfNull(guarantee);
        return guarantee.ChestKinds.Keys.Count(index => chests[index].IsLocked && !IsIn(rooms, chests[index].Room, RoomKind.Treasure));
    }

    /// <summary>
    /// How many keys each combat room (by its number) leaves for sure once it is cleared: together
    /// <see cref="TreasureLocks"/> and, with a <paramref name="guarantee"/>, its <see cref="GuaranteedLootLocks"/>, one per
    /// room in an order of chance - two or more only if there are fewer combat rooms than locks. Combat rooms never lie
    /// behind a lock, so these keys can always be reached. None without combat rooms.
    /// </summary>
    public static IReadOnlyDictionary<int, int> GuaranteedKeys(
        int seed, IReadOnlyList<ChestPlan> chests, IReadOnlyList<PlacedRoom> rooms, IReadOnlyList<LevelDoor> doors,
        LootGuarantee? guarantee = null)
    {
        var locks = TreasureLocks(chests, rooms, doors) + (guarantee is null ? 0 : GuaranteedLootLocks(chests, rooms, guarantee));
        var combat = rooms.Where(room => room.Kind == RoomKind.Combat).Select(room => room.Index).ToArray();
        var keys = new Dictionary<int, int>();
        if (locks == 0 || combat.Length == 0)
        {
            return keys;
        }

        SeedStreams.Start(SeedStream.Keys, seed).Shuffle(combat);
        for (var i = 0; i < locks; i++)
        {
            var room = combat[i % combat.Length];
            keys[room] = keys.GetValueOrDefault(room) + 1;
        }

        return keys;
    }

    private static bool IsIn(IReadOnlyList<PlacedRoom> rooms, int room, RoomKind kind) =>
        room >= 0 && room < rooms.Count && rooms[room].Kind == kind;
}

/// <summary>The loot guarantee of a level (<see cref="LootPlan.Guarantee"/>, issue #1042).</summary>
/// <param name="ChestKinds">Chests (by their number) that must give a given kind: true = an item, false = a weapon.</param>
/// <param name="GormItem">The kind Gorm must give so that the guarantee holds (true = an item, false = a weapon); null = Gorm draws by his usual rule.</param>
/// <param name="GormSecondItem">Only if both kinds are missing in the chests: the kind of Gorm's second piece (always the other kind than <paramref name="GormItem"/>); otherwise null.</param>
public sealed record LootGuarantee(IReadOnlyDictionary<int, bool> ChestKinds, bool? GormItem, bool? GormSecondItem = null);
