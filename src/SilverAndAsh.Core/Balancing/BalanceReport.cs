using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Balancing;

/// <summary>One number about one level, e.g. ("Enemies", "Ghouls", 31). The group sorts the report into blocks.</summary>
public sealed record Figure(string Group, string Name, double Value);

/// <summary>One figure over many levels: its average, smallest and largest value.</summary>
public sealed record FigureSummary(string Group, string Name, double Average, double Min, double Max);

/// <summary>
/// The balance report: what a level brings with a set of balancing values - without playing. It measures levels built
/// exactly as in the game (<see cref="LevelZero.Build"/>) and sums them up. Counts (rooms, enemies, chests, the pieces of
/// chests and Gorm, which the loot plan settles when the run starts) are exact; everything left to chance while playing
/// (drops, silver, keys from enemies) is its expected value - chance times number. The play time is a rough estimate and
/// labelled as one. What the report leaves out: <see cref="NotCounted"/>.
/// </summary>
public static class BalanceReport
{
    public const string Rooms = "Rooms";
    public const string Enemies = "Enemies";
    public const string Silver = "Silver";
    public const string Keys = "Keys and locks";
    public const string Chests = "Chests";
    public const string Equipment = "Equipment";
    public const string Healing = "Healing";
    public const string Time = "Time (rough estimate)";
    public const string Well = "Sirius' Relief (a player who can pay throws until it is dry)";

    /// <summary>What there is in the game that no row counts, or not as one might think (issue #1886).</summary>
    public static IReadOnlyList<string> NotCounted { get; } =
    [
        "Silver: 'Total' is the enemies alone, as in older reports. 'All sources' adds Gorm and every breakable prop.",
        "Gorm's extra silver when the loot pool has no piece for him (the loot report plays it).",
        "Ghouls a crypt warden calls: they drop nothing. Chests and crossbow skeletons give no silver.",
        "Consecrated ammunition (the loot report counts it).",
        "Silver spent at Sirius' Relief is not taken off the silver rows.",
    ];

    /// <summary>Builds the levels of <paramref name="seeds"/> seeds (0, 1, 2 ...) with <paramref name="balance"/> and sums them up.</summary>
    public static IReadOnlyList<FigureSummary> Run(IReadOnlyList<RoomTemplate> templates, Balance balance, int seeds)
    {
        ArgumentNullException.ThrowIfNull(templates);
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(seeds);

        // Every level is built from its own seed and shares nothing with the others, so they can be built side by side
        // on all processor cores; AsOrdered keeps the seed order, so the report stays the same.
        var levelZero = new LevelZero(templates);
        var levels = Enumerable.Range(0, seeds).AsParallel().AsOrdered()
            .Select(seed => Measure(levelZero.Build(seed, balance), balance))
            .ToList();
        return Summarize(levels);
    }

    /// <summary>All figures of one built level (enemies and chests already placed).</summary>
    public static IReadOnlyList<Figure> Measure(GeneratedLevel level, Balance balance)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(balance);

        var rooms = level.Rooms;
        int Count(RoomKind kind) => rooms.Count(room => room.Kind == kind);
        var ghouls = level.Level.GhoulPositions.Count;
        var bats = level.Level.BatPositions.Count;
        var wardens = level.Level.WardenPositions.Count;
        var skeletons = level.Level.SkeletonPositions.Count;
        var enemies = ghouls + bats + wardens + skeletons;
        var combatRooms = rooms.Where(room => room.Kind == RoomKind.Combat).ToList();
        var enemyCells = level.Level.GhoulPositions.Concat(level.Level.BatPositions).Concat(level.Level.WardenPositions).Concat(level.Level.SkeletonPositions)
            .Select(position => Level.ToGrid(position.X, position.Z))
            .ToList();
        var chests = level.Chests ?? [];
        var arenas = Count(RoomKind.Combat) + Count(RoomKind.Boss);
        var floorCells = rooms.Sum(room => room.FloorCells.Count);

        var experience = (ghouls * balance.Experience.Ghoul) + (bats * balance.Experience.Bat) + (wardens * balance.Experience.CryptWarden) + (skeletons * balance.Experience.CrossbowSkeleton);
        var gorms = level.Level.BossPositions.Count;
        // Issue #336: a ghoul is a stronger variant by the distance of its room from the start (expected values).
        var variant = balance.Variants.Ghoul;
        // Issue #1812: at most as many as the limit of their room allows, so the expectation of each room is capped.
        var strongRooms = StrongRooms(level, balance);
        var variantGhouls = strongRooms.Sum(room => Mean(room.Strong));
        var ghoulHealth = (ghouls * (double)balance.Ghoul.MaxHealth) + (variantGhouls * (EnemyVariants.Scaled(balance.Ghoul.MaxHealth, variant.HealthFactor) - balance.Ghoul.MaxHealth));
        var enemyHealth = ghoulHealth + (bats * balance.Bat.MaxHealth) + (wardens * balance.CryptWarden.MaxHealth) + (skeletons * balance.CrossbowSkeleton.MaxHealth) + (gorms * balance.Gorm.MaxHealth);

        static double Average(int min, int max) => (min + max) / 2.0;
        var silverFromEnemies = (ghouls * (double)balance.Silver.GhoulChance * Average(balance.Silver.GhoulMin, balance.Silver.GhoulMax))
            + (bats * (double)balance.Silver.BatChance * Average(balance.Silver.BatMin, balance.Silver.BatMax))
            + (wardens * Average(balance.Silver.CryptWardenMin, balance.Silver.CryptWardenMax));

        var keys = (arenas * (double)balance.Keys.RoomChance) + (bats * (double)balance.Keys.EnemyChance)
            + (ghouls * (double)balance.Keys.EnemyChance) + (variantGhouls * (variant.KeyChance - balance.Keys.EnemyChance))
            + (wardens * (double)balance.Keys.CryptWardenChance) + (skeletons * (double)balance.Keys.CrossbowSkeletonChance);
        var lockedDoors = level.Doors.Count(door => door.Kind == DoorKind.Locked);
        var lockedChests = chests.Count(chest => chest.IsLocked);

        // Issue #1886: which chests give a piece and what Gorm has to add is settled by the loot plan when the world is made.
        var giving = LootPlan.ChestsGivingEquipment(level.Seed, chests, level.Rooms, gorms > 0, balance);
        var guarantee = LootPlan.Guarantee(level.Seed, chests, level.Rooms, giving, balance);
        var fromGorm = gorms > 0 && guarantee.GormSecondItem is not null ? gorms + 1 : gorms;

        // Issue #1886: silver by source. The props of Gorm's hall come with the fittings of the room.
        var hall = rooms.Where(room => room.Kind == RoomKind.Boss).SelectMany(room => room.FloorCells).ToHashSet();
        var inHall = level.Level.Props.ToLookup(prop => hall.Contains(Level.ToGrid(prop.Centre.X, prop.Centre.Y)));
        var silverFromGorm = gorms * Average(balance.Gorm.SilverMin, balance.Gorm.SilverMax);
        var silverInRooms = SilverInProps(inHall[false], balance.Props);
        var silverInHall = SilverInProps(inHall[true], balance.Props);

        var drops = (ghouls * (double)balance.Drops.GhoulChance) + (bats * (double)balance.Drops.BatChance) + (skeletons * (double)balance.Drops.CrossbowSkeletonChance);
        // A crypt warden always drops vials, never consecrated ammunition.
        var vialsFromEnemies = (drops * (1 - (double)balance.Drops.ConsecratedAmmoShare))
            + (wardens * Average(balance.Drops.CryptWardenVialsMin, balance.Drops.CryptWardenVialsMax));
        var healing = vialsFromEnemies * balance.BloodVial.Heal;

        // Rough: every floor cell crossed once at top speed, and every enemy cut down with the blade alone.
        var walkingSeconds = floorCells * (double)Level.CellSize / balance.Player.MaxSpeed;
        var fightingSeconds = enemyHealth / (balance.Blade.Damage / (double)balance.Blade.Cooldown);

        List<Figure> figures =
        [
            new(Rooms, "Combat rooms", Count(RoomKind.Combat)),
            new(Rooms, "Corridors", Count(RoomKind.Corridor)),
            new(Rooms, "Treasure rooms", Count(RoomKind.Treasure)),
            new(Rooms, "Secret rooms", Count(RoomKind.Secret)),
            new(Rooms, "Loops", level.Doors.Count - (rooms.Count - 1)),
            new(Rooms, "Boss distance (rooms)", rooms.Single(room => room.Kind == RoomKind.Boss).DistanceFromStart),
            new(Rooms, "Floor cells", floorCells),

            new(Enemies, "Ghouls", ghouls),
            new(Enemies, "Ghoul variants (expected)", variantGhouls),
            new(Enemies, "Bats", bats),
            new(Enemies, "Crypt wardens", wardens),
            new(Enemies, "Crossbow skeletons", skeletons),
            new(Enemies, "Enemies", enemies),
            new(Enemies, "Budget per combat room", combatRooms.Count == 0 ? 0 : combatRooms.Average(room => EnemyPlacement.BudgetOf(room, rooms, balance.Difficulty))),
            new(Enemies, "Enemies per combat room", combatRooms.Count == 0 ? 0 : combatRooms.Average(room => enemyCells.Count(room.FloorCells.Contains))),
            new(Enemies, "Gorm", gorms),
            new(Enemies, "Enemy health (with Gorm)", enemyHealth),
            new(Enemies, "Experience", experience),
            new(Enemies, "Player level reached", LevelReached(experience, balance.Experience)),

            new(Silver, "From enemies (expected)", silverFromEnemies),
            new(Silver, "Total", silverFromEnemies),
            new(Silver, "In breakable props, all broken (expected)", SilverInProps(level.Level.Props, balance.Props)),
            new(Silver, "In props in rooms (expected)", silverInRooms),
            new(Silver, "In props in Gorm's hall (expected)", silverInHall),
            new(Silver, "From Gorm (expected)", silverFromGorm),
            new(Silver, "All sources, all taken (expected)", silverFromEnemies + silverFromGorm + silverInRooms + silverInHall),

            new(Keys, "Keys (expected)", keys),
            new(Keys, "Locked doors", lockedDoors),
            new(Keys, "Locked chests", lockedChests),
            new(Keys, "Locks", lockedDoors + lockedChests),
            new(Keys, "Keys per lock (chances alone)", lockedDoors + lockedChests == 0 ? 0 : keys / (lockedDoors + lockedChests)),
        ];
        figures.AddRange(CappedKeys(level, balance, variant, guarantee));

        figures.Add(new(Chests, "Chests", chests.Count));
        figures.Add(new(Chests, "Locked", chests.Count(chest => chest.IsLocked)));
        foreach (var tier in Enum.GetValues<ItemTier>())
        {
            figures.Add(new(Chests, $"{tier} contents", chests.Count(chest => chest.Tier == tier)));
        }

        // The chests of the loot plan (issues #974, #975); Gorm always leaves a piece, and a second one where the plan has
        // him give both kinds (issue #1042). A loot pool with nothing left would give nothing - a level cannot empty it.
        var equipmentFromChests = (double)giving.Count;
        var (throws, equipmentFromWell) = level.Well is null ? (0.0, 0.0) : ThrowsAtWell(balance.Well);
        figures.AddRange(
        [
            new(Equipment, "From chests (expected)", equipmentFromChests),
            new(Equipment, "From Gorm", fromGorm),
            new(Equipment, "From Sirius' Relief (expected)", equipmentFromWell),
            new(Equipment, "Total (expected)", equipmentFromChests + fromGorm + equipmentFromWell),

            new(Well, "Wells", level.Well is null ? 0 : 1),
            new(Well, "Throws (expected)", throws),
            new(Well, "Silver spent (expected)", throws * balance.Well.Price),

            new(Healing, "Blood vials from enemies (expected)", vialsFromEnemies),
            new(Healing, "Health healed (expected)", healing),
            new(Healing, "Healed / max health", healing / balance.Player.MaxHealth),
            new(Healing, "Blood vials from Gorm", gorms),

            new(Time, "Walking (min)", walkingSeconds / 60),
            new(Time, "Fighting with the blade (min)", fightingSeconds / 60),
            new(Time, "Total (min)", (walkingSeconds + fightingSeconds) / 60),
        ]);
        return figures;
    }

    // Issue #438: throws until the first hit or the last throw, and the chance of a piece - for a player with the silver.
    private static (double Throws, double Pieces) ThrowsAtWell(WellBalance well)
    {
        var throws = 0.0;
        var stillEmpty = 1.0;
        for (var i = 0; i < well.MaxThrows; i++)
        {
            throws += stillEmpty;
            stillEmpty *= 1 - (double)well.HitChance;
        }

        return (throws, 1 - stillEmpty);
    }

    // Issue #1443: every breakable prop holds silver with the chance of its kind (issue #1814).
    private static double SilverInProps(IEnumerable<Prop> standing, PropsBalance props) =>
        standing.Where(prop => prop.Kind.Breaks).Sum(prop => (double)props.SilverChances.Of(prop.Kind))
            * ((props.SilverMin + props.SilverMax) / 2.0);

    /// <summary>
    /// The keys of a level with everything beaten and every arena cleared (issue #1811): the sure ones of the loot plan,
    /// the cap (the locks plus <see cref="KeysBalance.MaxAboveLocks"/>) and what is expected to come - the sure ones plus
    /// the chance keys as far as the cap leaves room, over every outcome of the single chances (not the cap on the
    /// expected number). "Keys (expected)" and "Keys per lock" above count the chances alone, without both.
    /// </summary>
    private static IEnumerable<Figure> CappedKeys(GeneratedLevel level, Balance balance, VariantBalance variant, LootGuarantee guarantee)
    {
        var chests = level.Chests ?? [];
        var sureRooms = LootPlan.GuaranteedKeys(level.Seed, chests, level.Rooms, level.Doors, guarantee);
        var sure = sureRooms.Values.Sum();
        var cap = LootPlan.Locks(chests, level.Doors) + balance.Keys.MaxAboveLocks;
        var most = Math.Max(0, cap - sure);

        // One source for every chance of a key - a room with a sure key has none of its own -, the ghouls of a room
        // together, because the limit of the room (issue #1812) ties them to each other.
        var sources = level.Rooms
            .Where(room => room.Kind is RoomKind.Combat or RoomKind.Boss && !sureRooms.ContainsKey(room.Index))
            .Select(_ => Once(balance.Keys.RoomChance))
            .Concat(StrongRooms(level, balance).Select(room => GhoulKeys(room, variant.KeyChance, balance.Keys.EnemyChance, most)))
            .Concat(Enumerable.Repeat(Once(balance.Keys.EnemyChance), level.Level.BatPositions.Count))
            .Concat(Enumerable.Repeat(Once(balance.Keys.CryptWardenChance), level.Level.WardenPositions.Count))
            .Concat(Enumerable.Repeat(Once(balance.Keys.CrossbowSkeletonChance), level.Level.SkeletonPositions.Count));

        yield return new(Keys, "Sure keys", sure);
        yield return new(Keys, "Most keys (cap)", cap);
        yield return new(Keys, "Keys with sure ones and cap (expected)", sure + Mean(Counts(sources, most)));
    }

    // The ghouls of each room: how many there are, and the chances of 0, 1, 2 ... of them being the stronger variant. The
    // limit of the room is the world's (EnemyVariants.GhoulsByRoom): what is above it is ordinary. Every ghoul of a level
    // the generator built stands in a room.
    private static IReadOnlyList<(int Ghouls, double[] Strong)> StrongRooms(GeneratedLevel level, Balance balance)
    {
        var positions = level.Level.GhoulPositions;
        var chances = positions
            .Select(position => (double)EnemyVariants.ChanceAt(balance.Variants.Ghoul, EnemyVariants.DistanceOf(Level.ToGrid(position.X, position.Z), level.Rooms)))
            .ToList();
        return EnemyVariants.GhoulsByRoom(level.Level, level.Rooms, balance.Difficulty.MaxElitesPerRoom)
            .Select(room => (room.Ghouls.Count, Counts(room.Ghouls.Select(ghoul => Once(chances[ghoul])), room.MayBeStrong)))
            .ToList();
    }

    // The keys the ghouls of one room give: a strong one with its chance, every other one with the chance of any enemy.
    private static double[] GhoulKeys((int Ghouls, double[] Strong) room, double strongChance, double plainChance, int most)
    {
        var keys = new double[most + 1];
        for (var strong = 0; strong < room.Strong.Length; strong++)
        {
            var given = Counts(
                Enumerable.Repeat(Once(strongChance), strong).Concat(Enumerable.Repeat(Once(plainChance), room.Ghouls - strong)), most);
            for (var n = 0; n <= most; n++)
            {
                keys[n] += room.Strong[strong] * given[n];
            }
        }

        return keys;
    }

    // One chance: 0 hits or 1.
    private static double[] Once(double chance) => [1 - chance, chance];

    // The chances of 0, 1, 2 ... hits of independent sources, each given by the chances of its own hits; the last entry
    // gathers "most or more".
    private static double[] Counts(IEnumerable<double[]> sources, int most)
    {
        var total = new double[most + 1];
        total[0] = 1;
        foreach (var source in sources)
        {
            var next = new double[most + 1];
            for (var n = 0; n <= most; n++)
            {
                for (var more = 0; more < source.Length; more++)
                {
                    next[Math.Min(most, n + more)] += total[n] * source[more];
                }
            }

            total = next;
        }

        return total;
    }

    // The expected number of hits, from the chances of 0, 1, 2 ...
    private static double Mean(double[] counts) => counts.Select((probability, n) => probability * n).Sum();

    /// <summary>Average, smallest and largest value of every figure over all <paramref name="levels"/>, in the order they were measured.</summary>
    public static IReadOnlyList<FigureSummary> Summarize(IEnumerable<IReadOnlyList<Figure>> levels)
    {
        ArgumentNullException.ThrowIfNull(levels);
        return levels
            .SelectMany(figures => figures)
            .GroupBy(figure => (figure.Group, figure.Name))
            .Select(group => new FigureSummary(
                group.Key.Group,
                group.Key.Name,
                group.Average(figure => figure.Value),
                group.Min(figure => figure.Value),
                group.Max(figure => figure.Value)))
            .ToList();
    }

    /// <summary>
    /// The player level <paramref name="experience"/> leads to, without boons - level by level with
    /// <see cref="ExperienceBalance.CostFrom"/>, the same rule as <see cref="Player.ExperienceToNextLevel"/>.
    /// </summary>
    public static int LevelReached(int experience, ExperienceBalance balance)
    {
        ArgumentNullException.ThrowIfNull(balance);
        var level = 0;
        var left = experience;
        while (true)
        {
            var needed = balance.CostFrom(level);
            if (needed <= 0 || left < needed)
            {
                return level;
            }

            left -= needed;
            level++;
        }
    }
}
