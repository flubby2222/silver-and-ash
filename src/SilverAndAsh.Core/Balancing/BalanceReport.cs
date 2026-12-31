using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Balancing;

/// <summary>One number about one level, e.g. ("Enemies", "Ghouls", 31). The group sorts the report into blocks.</summary>
public sealed record Figure(string Group, string Name, double Value);

/// <summary>One figure over many levels: its average, smallest and largest value.</summary>
public sealed record FigureSummary(string Group, string Name, double Average, double Min, double Max);

/// <summary>
/// The balance report: what a level brings with a set of balancing values - without playing. It measures levels built
/// exactly as in the game (<see cref="LevelZero.Build"/>) and sums them up. Counts (rooms, enemies, chests ...) are
/// exact; everything left to chance (drops, keys from enemies) is its expected value - chance times number. The play
/// time is a rough estimate and labelled as one.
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
        var ghoulChances = level.Level.GhoulPositions
            .Select(position => (double)EnemyVariants.ChanceAt(variant, EnemyVariants.DistanceOf(Level.ToGrid(position.X, position.Z), rooms)))
            .ToList();
        var variantGhouls = ghoulChances.Sum();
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
            new(Silver, "In breakable props, all broken (expected)", SilverInProps(level.Level, balance.Props)),

            new(Keys, "Keys (expected)", keys),
            new(Keys, "Locked doors", lockedDoors),
            new(Keys, "Locked chests", lockedChests),
            new(Keys, "Locks", lockedDoors + lockedChests),
            new(Keys, "Keys per lock (chances alone)", lockedDoors + lockedChests == 0 ? 0 : keys / (lockedDoors + lockedChests)),
        ];
        figures.AddRange(CappedKeys(level, balance, variant));

        figures.Add(new(Chests, "Chests", chests.Count));
        figures.Add(new(Chests, "Locked", chests.Count(chest => chest.IsLocked)));
        foreach (var tier in Enum.GetValues<ItemTier>())
        {
            figures.Add(new(Chests, $"{tier} contents", chests.Count(chest => chest.Tier == tier)));
        }

        // A chest with Common contents holds equipment with that tier's chance, every other one always (issue #975); Gorm
        // always leaves one. When the loot pool has nothing of the tier asked for or above, nothing comes - the report
        // leaves that rarer case out and counts the piece.
        var equipmentFromChests = chests.Sum(chest => chest.Tier == ItemTier.Common ? (double)balance.Chests.EquipmentChance.Of(chest.Tier) : 1.0);
        var (throws, equipmentFromWell) = level.Well is null ? (0.0, 0.0) : ThrowsAtWell(balance.Well);
        figures.AddRange(
        [
            new(Equipment, "From chests (expected)", equipmentFromChests),
            new(Equipment, "From Gorm", gorms),
            new(Equipment, "From Sirius' Relief (expected)", equipmentFromWell),
            new(Equipment, "Total (expected)", equipmentFromChests + gorms + equipmentFromWell),

            new(Well, "Wells", level.Well is null ? 0 : 1),
            new(Well, "Throws (expected)", throws),
            new(Well, "Silver spent (expected)", throws * balance.Well.Price),

            new(Healing, "Blood vials from enemies (expected)", vialsFromEnemies),
            new(Healing, "Health healed (expected)", healing),
            new(Healing, "Healed / max health", healing / balance.Player.MaxHealth),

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
    private static double SilverInProps(Level level, PropsBalance props) =>
        level.Props.Where(prop => prop.Kind.Breaks).Sum(prop => (double)props.SilverChances.Of(prop.Kind))
            * ((props.SilverMin + props.SilverMax) / 2.0);

    /// <summary>
    /// The keys of a level with everything beaten and every arena cleared (issue #1811): the sure ones of the loot plan,
    /// the cap (the locks plus <see cref="KeysBalance.MaxAboveLocks"/>) and what is expected to come - the sure ones plus
    /// the chance keys as far as the cap leaves room, over every outcome of the single chances (not the cap on the
    /// expected number). "Keys (expected)" and "Keys per lock" above count the chances alone, without both.
    /// </summary>
    private static IEnumerable<Figure> CappedKeys(GeneratedLevel level, Balance balance, VariantBalance variant)
    {
        var chests = level.Chests ?? [];
        var giving = LootPlan.ChestsGivingEquipment(level.Seed, chests, level.Rooms, level.Level.BossPositions.Count > 0, balance);
        var guarantee = LootPlan.Guarantee(level.Seed, chests, level.Rooms, giving, balance);
        var sureRooms = LootPlan.GuaranteedKeys(level.Seed, chests, level.Rooms, level.Doors, guarantee);
        var sure = sureRooms.Values.Sum();
        var cap = LootPlan.Locks(chests, level.Doors) + balance.Keys.MaxAboveLocks;

        // One chance for every source of a chance key; a room with a sure key has none of its own.
        var chances = level.Rooms
            .Where(room => room.Kind is RoomKind.Combat or RoomKind.Boss && !sureRooms.ContainsKey(room.Index))
            .Select(_ => (double)balance.Keys.RoomChance)
            .Concat(level.Level.GhoulPositions
                .Select(position => (double)EnemyVariants.ChanceAt(variant, EnemyVariants.DistanceOf(Level.ToGrid(position.X, position.Z), level.Rooms)))
                .Select(strong => (strong * variant.KeyChance) + ((1 - strong) * balance.Keys.EnemyChance)))
            .Concat(Enumerable.Repeat((double)balance.Keys.EnemyChance, level.Level.BatPositions.Count))
            .Concat(Enumerable.Repeat((double)balance.Keys.CryptWardenChance, level.Level.WardenPositions.Count))
            .Concat(Enumerable.Repeat((double)balance.Keys.CrossbowSkeletonChance, level.Level.SkeletonPositions.Count));

        yield return new(Keys, "Sure keys", sure);
        yield return new(Keys, "Most keys (cap)", cap);
        yield return new(Keys, "Keys with sure ones and cap (expected)", sure + ExpectedUpTo(chances, Math.Max(0, cap - sure)));
    }

    // The expected number of hits of independent chances, counting at most `most` of them.
    private static double ExpectedUpTo(IEnumerable<double> chances, int most)
    {
        // hits[n]: the chance of n hits so far; the last entry gathers "most or more".
        var hits = new double[most + 1];
        hits[0] = 1;
        foreach (var chance in chances)
        {
            for (var n = most - 1; n >= 0; n--)
            {
                var moved = hits[n] * chance;
                hits[n + 1] += moved;
                hits[n] -= moved;
            }
        }

        return hits.Select((probability, n) => probability * n).Sum();
    }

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
