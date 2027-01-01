using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>Chests and Gorm give equipment from the loot pool (decision records 0006 and 0008, issue #318).</summary>
public class ChestAndBossLootTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly PlayerInput Forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };
    private static readonly PlayerInput PressF = PlayerInput.None with { Interact = true };

    /// <summary>
    /// Worlds per statistical test. With the tolerance of 5 standard deviations of a binomial share
    /// (5 * sqrt(p(1-p)/n)) this gives at most +-0.11 at p = 0.5 - narrower than the gap between neighbouring chest
    /// tiers (at least 0.2), so a tier with the wrong chance fails. The seeds are fixed (0 .. n-1), so the test never
    /// flickers; the wide tolerance only keeps it from depending on how many numbers a tick happens to use.
    /// </summary>
    private const int Worlds = 500;

    /// <summary>Nothing else drops: all loot comes from the chest or Gorm.</summary>
    private static readonly Balance NoOtherLoot = Balance.Default with
    {
        Drops = Balance.Default.Drops with { GhoulChance = 0f, BatChance = 0f },
        Silver = Balance.Default.Silver with { GhoulChance = 0f, BatChance = 0f },
        Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 0f },
    };

    /// <summary>Issue #1042: <see cref="NoOtherLoot"/> without the loot guarantee - for tests of Gorm's own kind rule, which the guarantee would take over in a level with no chests.</summary>
    private static readonly Balance NoGuarantee = NoOtherLoot with { Loot = NoOtherLoot.Loot with { GuaranteedWeapons = 0, GuaranteedItems = 0 } };

    /// <summary>The equipment chance of chests with contents of <paramref name="tier"/> set to <paramref name="chance"/>, the other tiers as they were.</summary>
    private static ChestsBalance EquipmentChance(ChestsBalance chests, ItemTier tier, float chance) => chests with
    {
        EquipmentChance = tier switch
        {
            ItemTier.Common => chests.EquipmentChance with { Common = chance },
            ItemTier.Rare => chests.EquipmentChance with { Rare = chance },
            ItemTier.Epic => chests.EquipmentChance with { Epic = chance },
            ItemTier.Legendary => chests.EquipmentChance with { Legendary = chance },
            _ => chests.EquipmentChance with { Vampiric = chance },
        },
    };

    /// <summary>The chest with contents of <paramref name="tier"/> with its equipment chance set to 1 - it always holds a piece (or extra silver).</summary>
    private static Balance AlwaysEquipment(ItemTier tier) => NoOtherLoot with { Chests = EquipmentChance(NoOtherLoot.Chests, tier, 1f) };

    /// <summary>
    /// Issue #974: <paramref name="balance"/> without the corridor of pieces per level - a lone chest then holds
    /// equipment by its own chance only, never filled up to the fewest pieces.
    /// </summary>
    private static Balance WithoutCorridor(Balance balance) =>
        balance with { Loot = balance.Loot with { PiecesPerLevelMin = 0, PiecesPerLevelMax = int.MaxValue } };

    // A corridor along +Z: the player in row 0, the chest in row 3.
    private const string ChestMap = "#P#\n#.#\n#.#\n#.#\n#.#";

    /// <summary>
    /// A chest with contents of <paramref name="tier"/> in row 3. Issue #1306: Vampiric only from a locked chest - a chest
    /// of Vampiric is locked, and the player carries a key for it; every other one is unlocked unless <paramref name="locked"/>.
    /// </summary>
    private static GameWorld ChestWorld(int seed, ItemTier tier, Balance? balance = null, bool? locked = null)
    {
        var isLocked = locked ?? tier == ItemTier.Vampiric;
        var world = new GameWorld(LevelParser.Parse(ChestMap), seed, balance ?? NoOtherLoot, chests: [new ChestPlan(1, 3, 0, tier, isLocked, false)]);
        if (isLocked)
        {
            world.Player.AddKeys(1);
        }

        return world;
    }

    /// <summary>Walks up to the chest, looks down at it and opens it with F; returns the events of opening.</summary>
    private static List<GameEvent> OpenChest(GameWorld world)
    {
        var events = WalkUpAndPressF(world);
        Assert.True(world.Chests[0].IsOpen, "The chest never opened - the test would prove nothing.");
        return events;
    }

    /// <summary>Walks up to the chest, looks down at it and presses F - or, without <paramref name="press"/>, does not.</summary>
    private static List<GameEvent> WalkUpAndPressF(GameWorld world, bool press = true)
    {
        var player = world.Player;
        for (var tick = 0; player.Position.Z < 5f; tick++)
        {
            Assert.True(tick < 3 * Second, "The player never got close to the chest.");
            world.Tick(Forward);
        }

        Run(world, PlayerInput.None, Second / 2);
        player.Look(PlayerInput.None with { Look = new Vector2(0f, 35f * MathF.PI / 180f / ControlSettings.MouseSensitivity) });
        var events = Run(world, press ? PressF : PlayerInput.None, 1);
        if (press)
        {
            // The contents come out when the lid is open (issue #1338): the world runs on until then.
            events.AddRange(Run(world, PlayerInput.None, Chest.TotalOpeningTicks(world.Chests[0].HadLock)));
        }

        return events;
    }

    /// <summary>
    /// Room 0 (start) in row 0, door in row 1, room 1 (the boss room) in rows 2-11 with Gorm ('T') in
    /// <paramref name="gormRow"/>, column 3. The staircase rises in cell (3, 6). <paramref name="below"/> adds rows
    /// after the hall, outside every room.
    /// </summary>
    private static string BossMap(int gormRow = 10, string below = "", int gormColumn = 3) =>
        Row(2, 4, 3, 'P') + "\n###.###\n"
        + string.Join("\n", Enumerable.Range(2, 10).Select(z => z == gormRow ? Row(1, 5, gormColumn, 'T') : Row(1, 5, -1, ' '))) + below;

    // A map row of 7 cells, open from first to last, with mark in cell at.
    private static string Row(int first, int last, int at, char mark) =>
        new([.. Enumerable.Range(0, 7).Select(x => x == at ? mark : x >= first && x <= last ? '.' : '#')]);

    // The world of BossMap. inHall picks the cells of the hall's rectangle that belong to the boss room (all of them by
    // default); reshape changes cells of the parsed level (issue #713).
    private static GameWorld BossWorld(
        int seed, Balance? balance = null, int gormRow = 10, string below = "", Column[]? columns = null, int gormColumn = 3,
        Func<(int X, int Z), bool>? inHall = null, Func<Level, Level>? reshape = null)
    {
        var level = LevelParser.Parse(BossMap(gormRow, below, gormColumn)).WithColumns(columns ?? []);
        level = reshape?.Invoke(level) ?? level;
        return GormHallWorld(level, seed, balance ?? NoOtherLoot, inHall);
    }

    /// <summary>Turns the player's view (through the mouse, as in the game) to look at <paramref name="point"/>.</summary>
    private static void LookAt(Player player, Vector3 point)
    {
        var to = point - player.EyePosition;
        var yaw = MathF.Atan2(to.X, to.Z);
        var pitch = MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length());
        var turn = MathF.IEEERemainder(player.View.YawRadians - yaw, MathF.Tau);
        player.Look(PlayerInput.None with
        {
            Look = new Vector2(turn, player.View.PitchRadians - pitch) / ControlSettings.MouseSensitivity,
        });
    }

    /// <summary>Walks the player (turning towards it each tick) until they stand on <paramref name="spot"/>, then lets them stop.</summary>
    private static void WalkTo(GameWorld world, Vector3 spot)
    {
        var player = world.Player;
        for (var tick = 0; new Vector2(spot.X - player.Position.X, spot.Z - player.Position.Z).Length() > 0.15f; tick++)
        {
            Assert.True(tick < 10 * Second, $"The player never got to {spot} (stuck at {player.Position}).");
            LookAt(player, spot with { Y = player.EyePosition.Y });
            world.Tick(Forward);
        }

        Run(world, PlayerInput.None, Second / 2);
    }

    /// <summary>Kills Gorm where he stands and lets his loot fall; returns the events.</summary>
    private static List<GameEvent> KillGorm(GameWorld world)
    {
        world.Gorm!.TakeDamage(world.Gorm.Health, []);
        return Run(world, PlayerInput.None, 2);
    }

    private static void EmptyThePool(GameWorld world)
    {
        foreach (var piece in world.LootPool.Left.ToList())
        {
            world.LootPool.Take(piece);
        }

        Assert.Empty(world.LootPool.Left);
    }

    private static double Tolerance(double chance) => 5 * Math.Sqrt(chance * (1 - chance) / Worlds);

    [Theory]
    [InlineData(ItemTier.Common)]
    [InlineData(ItemTier.Rare)]
    [InlineData(ItemTier.Epic)]
    [InlineData(ItemTier.Vampiric)]
    public void A_chest_holds_equipment_with_the_chance_of_its_tier(ItemTier tier)
    {
        // Issue #975: only a chest with Common contents still rolls its chance; every higher chest always holds a piece (the pool is full here).
        var chance = tier == ItemTier.Common ? (double)Balance.Default.Chests.EquipmentChance.Of(tier) : 1.0;

        var withEquipment = 0;
        for (var seed = 0; seed < Worlds; seed++)
        {
            var world = ChestWorld(seed, tier, WithoutCorridor(NoOtherLoot));
            var dropped = OpenChest(world).OfType<EquipmentDropped>().ToList();
            Assert.True(dropped.Count <= 1, "A chest gave more than one piece.");
            withEquipment += dropped.Count;
        }

        Assert.InRange(withEquipment / (double)Worlds, chance - Tolerance(chance), chance + Tolerance(chance));
    }

    [Theory]
    [InlineData(ItemTier.Common)]
    [InlineData(ItemTier.Rare)]
    [InlineData(ItemTier.Epic)]
    [InlineData(ItemTier.Vampiric)]
    public void A_chest_s_equipment_is_at_least_of_its_tier_and_lies_glowing_in_its_cell(ItemTier least)
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var world = ChestWorld(seed, least, AlwaysEquipment(least));

            var events = OpenChest(world);

            var drop = Assert.Single(world.EquipmentDrops);
            Assert.True(drop.Piece.Tier >= least, $"Seed {seed}: {drop.Piece} ({drop.Piece.Tier}) from a chest with {least} contents.");
            Assert.False(world.LootPool.Contains(drop.Piece));
            var dropped = Assert.Single(events.OfType<EquipmentDropped>());
            Assert.Equal((drop.Id, drop.Piece), (dropped.DropId, dropped.Piece));
            Assert.Equal((1, 3), Level.ToGrid(dropped.Position.X, dropped.Position.Z));

            // It jumped out of the chest, but stays in the chest's cell - never in a wall.
            Assert.Equal((1, 3), Level.ToGrid(drop.Position.X, drop.Position.Z));
            Run(world, PlayerInput.None, Second);
            Assert.Equal((1, 3), Level.ToGrid(drop.Position.X, drop.Position.Z));
        }
    }

    [Fact]
    public void An_empty_pool_gives_nothing_not_even_silver_instead()
    {
        var world = ChestWorld(1, ItemTier.Rare, AlwaysEquipment(ItemTier.Rare));
        EmptyThePool(world);

        var events = OpenChest(world);

        Assert.Empty(world.EquipmentDrops);
        Assert.DoesNotContain(events, e => e is EquipmentDropped);
        Assert.Empty(world.Loot);
        Assert.DoesNotContain(events, e => e is SilverDropped);
    }

    [Fact]
    public void A_chest_without_equipment_gives_no_extra_silver()
    {
        var balance = NoOtherLoot with { Chests = EquipmentChance(NoOtherLoot.Chests, ItemTier.Common, 0f) };
        // Issue #975: a chest with Rare contents can no longer be one without equipment (while the pool reaches); one with Common contents is.
        var world = ChestWorld(1, ItemTier.Common, WithoutCorridor(balance));
        EmptyThePool(world);

        OpenChest(world);

        Assert.Empty(world.EquipmentDrops);
        Assert.Empty(world.Loot);
    }

    /// <summary>Issue #975: the chest of <paramref name="tier"/> rolls no equipment, and the corridor asks for none.</summary>
    private static Balance NoEquipmentRolled(ItemTier tier) =>
        WithoutCorridor(NoOtherLoot with { Chests = EquipmentChance(NoOtherLoot.Chests, tier, 0f) });

    [Theory]
    [InlineData(ItemTier.Rare)]
    [InlineData(ItemTier.Epic)]
    [InlineData(ItemTier.Vampiric)]
    public void A_chest_above_Common_always_holds_a_piece_while_the_pool_reaches(ItemTier tier)
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var world = ChestWorld(seed, tier, NoEquipmentRolled(tier));

            var events = OpenChest(world);

            var drop = Assert.Single(events.OfType<EquipmentDropped>());
            Assert.True(drop.Piece.Tier >= tier);
            Assert.DoesNotContain(world.Loot, loot => loot.Kind == LootKind.Silver);
        }
    }

    [Theory]
    [InlineData(ItemTier.Rare, ItemTier.Common)]
    [InlineData(ItemTier.Epic, ItemTier.Rare)]
    [InlineData(ItemTier.Vampiric, ItemTier.Epic)]
    [InlineData(ItemTier.Vampiric, ItemTier.Legendary)]
    [InlineData(ItemTier.Legendary, ItemTier.Epic)]
    public void A_chest_whose_tier_is_used_up_holds_a_piece_from_the_highest_tier_below(ItemTier tier, ItemTier below)
    {
        // Issue #1568: no chest is empty while the pool gives something - here everything above `below` is gone: the chest's
        // tier and, between them, a tier that is empty by now (issue #1799: Legendary once the whip is drawn).
        for (var seed = 0; seed < 20; seed++)
        {
            var world = ChestWorld(seed, tier, AlwaysEquipment(tier));
            foreach (var piece in world.LootPool.Left.Where(piece => piece.Tier > below).ToList())
            {
                world.LootPool.Take(piece);
            }

            var events = OpenChest(world);

            Assert.Equal(below, Assert.Single(events.OfType<EquipmentDropped>()).Piece.Tier);
        }
    }

    [Theory]
    [InlineData(ItemTier.Rare)]
    [InlineData(ItemTier.Epic)]
    [InlineData(ItemTier.Vampiric)]
    public void A_chest_above_Common_with_an_empty_pool_gives_nothing_instead(ItemTier tier)
    {
        var world = ChestWorld(1, tier, NoEquipmentRolled(tier));
        EmptyThePool(world);

        var events = OpenChest(world);

        Assert.Empty(world.EquipmentDrops);
        Assert.DoesNotContain(events, e => e is EquipmentDropped);
        Assert.Empty(world.Loot);
    }

    /// <summary>
    /// Issue #1306: Vampiric comes only from a locked chest. With only Vampiric left in the pool an unlocked chest gives
    /// nothing, however good its contents - a locked one with the same contents gives the Vampiric piece.
    /// </summary>
    [Theory]
    [InlineData(ItemTier.Common)]
    [InlineData(ItemTier.Rare)]
    [InlineData(ItemTier.Epic)]
    public void Only_a_locked_chest_gives_the_vampiric_piece_that_is_left_in_the_pool(ItemTier tier)
    {
        foreach (var locked in new[] { false, true })
        {
            var world = ChestWorld(1, tier, AlwaysEquipment(tier), locked);
            foreach (var piece in world.LootPool.Left.Where(piece => piece.Tier != ItemTier.Vampiric).ToList())
            {
                world.LootPool.Take(piece);
            }

            Assert.NotEmpty(world.LootPool.Left);

            var events = OpenChest(world);

            var dropped = events.OfType<EquipmentDropped>().ToList();
            if (locked)
            {
                Assert.Equal(ItemTier.Vampiric, Assert.Single(dropped).Piece.Tier);
            }
            else
            {
                Assert.Empty(world.EquipmentDrops);
                Assert.Empty(dropped);
            }
        }
    }

    [Fact]
    public void A_chest_with_Common_contents_that_rolled_no_equipment_gives_none_even_with_a_full_pool()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var world = ChestWorld(seed, ItemTier.Common, NoEquipmentRolled(ItemTier.Common));

            var events = OpenChest(world);

            Assert.DoesNotContain(events, e => e is EquipmentDropped);
            Assert.Empty(world.Loot);
        }
    }

    [Fact]
    public void Gorm_always_leaves_equipment_royal_or_vampiric_by_their_shares()
    {
        var vampiricChance = (double)Balance.Default.Gorm.EquipmentVampiricChance;

        var vampiric = 0;
        for (var seed = 0; seed < Worlds; seed++)
        {
            var world = BossWorld(seed);
            var events = KillGorm(world);

            var dropped = Assert.Single(events.OfType<EquipmentDropped>());
            Assert.Contains(dropped.Piece.Tier, new[] { ItemTier.Epic, ItemTier.Vampiric });
            Assert.Single(world.EquipmentDrops);
            vampiric += dropped.Piece.Tier == ItemTier.Vampiric ? 1 : 0;
        }

        Assert.InRange(vampiric / (double)Worlds, vampiricChance - Tolerance(vampiricChance), vampiricChance + Tolerance(vampiricChance));
    }

    /// <summary>
    /// Issues #974 and #1799: the hunting axe is the only Epic weapon. If it is gone (Sirius' Relief may have given it)
    /// while no weapon has dropped, a Gorm who rolls Epic still answers with a weapon - the whip, one tier up. With no
    /// weapon left anywhere he gives an item rather than silver.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Gorm_owing_a_weapon_takes_it_from_the_next_tier_once_the_axe_is_gone(bool everyWeaponGone)
    {
        var alwaysEpic = NoGuarantee with { Gorm = NoGuarantee.Gorm with { EquipmentVampiricChance = 0f } };
        for (var seed = 0; seed < 20; seed++)
        {
            var world = BossWorld(seed, alwaysEpic);
            foreach (var piece in world.LootPool.Left.Where(piece => everyWeaponGone ? piece.IsWeapon : piece == Equipment.Of(WeaponKind.HuntersAxe)).ToList())
            {
                world.LootPool.Take(piece);
            }

            var dropped = Assert.Single(KillGorm(world).OfType<EquipmentDropped>()).Piece;

            if (everyWeaponGone)
            {
                Assert.Equal((ItemTier.Epic, false), (dropped.Tier, dropped.IsWeapon));
            }
            else
            {
                Assert.Equal(Equipment.Of(WeaponKind.Whip), dropped);
            }
        }
    }

    /// <summary>
    /// Issue #1799: only an owed weapon is searched for in the tiers above. With a weapon already dropped (from a chest)
    /// and every Epic item gone, a Gorm who rolls Epic gives the other kind of Epic - not a Vampiric item.
    /// </summary>
    [Fact]
    public void Gorm_owing_no_weapon_stays_in_his_rolled_tier_once_its_items_are_gone()
    {
        var alwaysEpic = NoGuarantee with { Gorm = NoGuarantee.Gorm with { EquipmentVampiricChance = 0f } };
        var chest = new ChestPlan(4, 3, 0, ItemTier.Common, false, RisesWhenCleared: false, ChestFront.MinusZ);
        for (var seed = 0; seed < 20; seed++)
        {
            var world = new GameWorld(
                LevelParser.Parse("#########\n#...P...#\n#.......#\n#.......#\n#.......#\n#.......#\n#.......#\n#...T...#\n#########"),
                seed, alwaysEpic, chests: [chest]);
            world.FillChest(world.Chests[0], Equipment.Of(WeaponKind.Rifle));
            world.Chests[0].Open(world.Player.Position);
            Run(world, PlayerInput.None, Chest.TotalOpeningTicks(false) + 1);
            Assert.True(Assert.Single(world.EquipmentDrops).Piece.IsWeapon);
            foreach (var piece in world.LootPool.Left.Where(piece => piece.Tier == ItemTier.Epic && !piece.IsWeapon).ToList())
            {
                world.LootPool.Take(piece);
            }

            var dropped = Assert.Single(KillGorm(world).OfType<EquipmentDropped>()).Piece;

            Assert.Equal(Equipment.Of(WeaponKind.HuntersAxe), dropped);
        }
    }

    /// <summary>
    /// Issue #1530 (decision of the lead, replaces the rule of #833): he falls onto his face, so his piece lies beside
    /// where his feet stood, beyond his standing body and to his right - the silver to his left, the vial behind.
    /// </summary>
    [Fact]
    public void Gorm_s_equipment_lies_beside_his_feet_to_his_right_on_his_floor()
    {
        var world = BossWorld(3);
        var gorm = world.Gorm!;

        KillGorm(world);

        var drop = Assert.Single(world.EquipmentDrops);
        var flat = new Vector2(drop.Position.X - gorm.Position.X, drop.Position.Z - gorm.Position.Z);
        var forward = new Vector2(gorm.Facing.X, gorm.Facing.Z);
        var right = new Vector2(-gorm.Facing.Z, gorm.Facing.X);
        Assert.Equal(0f, Vector2.Dot(flat, forward), 0.01f);
        // In the open hall there is floor a step farther out, past his arm and hook (issue #1530).
        Assert.Equal(BossLootPlacement.ToHisSide + BossLootPlacement.ClearOfHisArm, Vector2.Dot(flat, right), 0.01f);
        Assert.True(
            BossLootPlacement.ToHisSide - EquipmentDrop.BoxRadius > BodySizes.Gorm.Radius,
            "The piece's box reaches into his standing body: he would drop through it.");
        var silver = Assert.Single(world.Loot);
        Assert.Equal(BossLootPlacement.BesideHisFeet(gorm.Position, gorm.Facing, -1f).X, silver.Position.X, 0.01f);
        Assert.Equal(BossLootPlacement.BesideHisFeet(gorm.Position, gorm.Facing, -1f).Z, silver.Position.Z, 0.01f);
        var (x, z) = Level.ToGrid(drop.Position.X, drop.Position.Z);
        Assert.Contains((x, z), world.Rooms[1].Cells);
    }

    /// <summary>
    /// Issue #338: F takes the nearest box a player looks at, and inside the staircase's box that is the stairs. If Gorm
    /// dies right where the staircase will rise, his piece still lies outside its box, on his floor - and once the
    /// stairs stand, a player who walks up to the piece and looks at it gets "Take ...", not "Climb the stairs".
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Gorm_s_equipment_never_lies_under_the_stairs_and_can_be_taken_when_they_stand(int seed)
    {
        var world = BossWorld(seed, gormRow: 6);
        Assert.Equal((3, 6), Stairs.CellIn(world.Rooms[1].Cells));
        Assert.Equal(world.Level.CellCenter(3, 6), world.Gorm!.Position);

        KillGorm(world);

        var drop = Assert.Single(world.EquipmentDrops);
        var stairsMiddle = world.Level.CellCenter(3, 6);
        var apart = MathF.Max(MathF.Abs(drop.Position.X - stairsMiddle.X), MathF.Abs(drop.Position.Z - stairsMiddle.Z));
        Assert.True(apart >= Stairs.Radius + EquipmentDrop.BoxRadius, $"The piece's box at {drop.Position} reaches into the staircase's box.");
        foreach (var (dx, dz) in new[] { (-1f, -1f), (-1f, 1f), (1f, -1f), (1f, 1f) })
        {
            var corner = Level.ToGrid(drop.Position.X + (dx * EquipmentDrop.BoxRadius), drop.Position.Z + (dz * EquipmentDrop.BoxRadius));
            Assert.Contains(corner, world.Rooms[1].Cells);
        }

        Assert.Equal(world.Gorm.Position.Y, drop.Position.Y, 0.01f);

        // In through the door: the dead boss's room is cleared at once, and the stairs rise.
        Run(world, PressF, 1);
        for (var tick = 0; world.Stairs is null; tick++)
        {
            Assert.True(tick < 3 * Second, "The stairs never rose - the test would prove nothing.");
            world.Tick(Forward);
        }

        Run(world, PlayerInput.None, SimulationClock.SecondsToTicks(Balance.Default.Gorm.StairsRiseTime) + 1);
        var stairs = world.Stairs!;
        Assert.True(stairs.CanInteract, "The stairs do not stand - the test would prove nothing.");

        // Walk up to the piece from the side away from the stairs and look at it.
        var outwards = Vector3.Normalize((drop.Position - stairs.Position) with { Y = 0f });
        WalkTo(world, drop.Position + (outwards * 1.2f));
        LookAt(world.Player, drop.Position + new Vector3(0f, EquipmentDrop.BoxHeight / 2f, 0f));

        Assert.Same(drop, world.InteractionTarget(world.Player));
        var taken = Assert.Single(Run(world, PressF, 1).OfType<EquipmentTaken>());
        Assert.Equal((drop.Id, drop.Piece), (taken.DropId, taken.Piece));
        Assert.Empty(world.EquipmentDrops);
        Assert.False(world.IsWon);
    }

    /// <summary>
    /// Issue #713: the four cells next to the stairs' cell (3, 6) - behind Gorm standing on it first (he looks towards
    /// the player's start), where his piece would move out to first, then to his sides and in front of him.
    /// </summary>
    private static readonly (int X, int Z)[] NextToTheStairs = [(3, 7), (4, 6), (2, 6), (3, 5)];

    /// <summary>
    /// Less than this (metres) between the piece's box and the staircase's box counts as touching: far more than any
    /// rounding error, far less than the gap the piece keeps (<see cref="BossLootPlacement.StairsClearance"/>).
    /// </summary>
    private const float Touching = 0.01f;

    /// <summary>
    /// Issue #713: Gorm dies right where the staircase will rise, and where his piece moves out to first there is no
    /// floor for it: a wall, an open cell outside the boss room, or a raised floor - on all four sides of him, so turning
    /// round him would not help either. The piece moves out in a later direction, the nearest free one: onto the room's
    /// own floor at his height, with a gap between its box and the staircase's box. Since issue #1530 the piece is
    /// wanted beside his feet to his right and he falls forward, so that direction is the staircase's corner behind
    /// him to his right (45° off "behind him"; it was 135° while he fell onto his back).
    /// </summary>
    [Theory]
    [InlineData("wall")]
    [InlineData("outside the room")]
    [InlineData("raised floor")]
    public void With_no_floor_straight_behind_gorm_his_piece_moves_out_from_under_the_stairs_in_a_later_direction(string blocked)
    {
        var world = blocked switch
        {
            "wall" => BossWorld(4, gormRow: 6, reshape: level => level.WithCells(NextToTheStairs.Select(c => (c.X, c.Z, Cell.Wall)))),
            "outside the room" => BossWorld(4, gormRow: 6, inHall: cell => !NextToTheStairs.Contains(cell)),
            _ => BossWorld(4, gormRow: 6, reshape: level => level.WithCells(
                NextToTheStairs.Select(c => (c.X, c.Z, new Cell(false, LevelParser.PlatformStep, Cell.DefaultCeilingHeight))))),
        };
        var gorm = world.Gorm!;
        var stairs = world.Level.CellCenter(3, 6);
        Assert.Equal((3, 6), Stairs.CellIn(world.Rooms[1].Cells));
        Assert.Equal(stairs, gorm.Position);
        Assert.Equal(-Vector3.UnitZ, gorm.Facing);

        KillGorm(world);
        Run(world, PlayerInput.None, Second);

        var drop = Assert.Single(world.EquipmentDrops);
        var apart = MathF.Max(MathF.Abs(drop.Position.X - stairs.X), MathF.Abs(drop.Position.Z - stairs.Z));
        var gap = apart - (Stairs.Radius + EquipmentDrop.BoxRadius);
        Assert.True(gap > Touching, $"The piece's box at {drop.Position} touches or reaches into the staircase's box (gap {gap} m).");
        foreach (var (dx, dz) in new[] { (-1f, -1f), (-1f, 1f), (1f, -1f), (1f, 1f) })
        {
            var corner = Level.ToGrid(drop.Position.X + (dx * EquipmentDrop.BoxRadius), drop.Position.Z + (dz * EquipmentDrop.BoxRadius));
            Assert.Contains(corner, world.Rooms[1].Cells);
            Assert.False(world.Level[corner.X, corner.Z].IsSolid, $"A corner of the piece at {drop.Position} lies in a wall.");
            Assert.Equal(gorm.Position.Y, world.Level[corner.X, corner.Z].FloorHeight, 0.01f);
        }

        Assert.Equal(gorm.Position.Y, drop.Position.Y, 0.01f);
        var offBehind = MathF.Atan2(MathF.Abs(drop.Position.X - stairs.X), drop.Position.Z - stairs.Z) * 180f / MathF.PI;
        Assert.Equal(45f, offBehind, 0.5f);
        Assert.True(drop.Position.X > stairs.X, "The piece moved out to his left, though it lies to his right.");
    }

    /// <summary>
    /// Issue #713: a boss room of a single cell, Gorm's, where the staircase rises. No direction has floor for his piece,
    /// so it takes the last resort (issue #833): behind him, <see cref="BossLootPlacement.UnderGormDistance"/> away -
    /// inside his radius, where his body kept the walls away.
    /// </summary>
    [Fact]
    public void In_a_boss_room_too_small_to_move_out_gorm_s_piece_stays_behind_him()
    {
        var world = BossWorld(5, gormRow: 6, inHall: cell => cell == (3, 6));
        var gorm = world.Gorm!;
        Assert.Equal((3, 6), Stairs.CellIn(world.Rooms[1].Cells));
        Assert.Equal(world.Level.CellCenter(3, 6), gorm.Position);
        var behindHim = gorm.Position - (gorm.Facing * BossLootPlacement.UnderGormDistance);

        KillGorm(world);
        Run(world, PlayerInput.None, Second);

        var drop = Assert.Single(world.EquipmentDrops);
        Assert.Equal(behindHim.X, drop.Position.X, 0.001f);
        Assert.Equal(behindHim.Z, drop.Position.Z, 0.001f);
    }

    /// <summary>
    /// Issue #608: Gorm dies edge to edge with a standing column - in front of him (where the vial falls), behind him
    /// (where the piece falls) or to a side. None of his loot lies in the column, another column, a wall or the
    /// staircase, and a player who walks into the hall takes every piece: the piece with F, the vial and the silver by
    /// walking over them. Only a weapon given up in the swap stays on the floor (issue #1665).
    /// </summary>
    [Theory]
    [MemberData(nameof(ColumnsAtGorm))]
    public void Gorm_s_loot_never_lies_in_a_column_he_died_against_and_every_piece_can_be_taken(int seed, int degrees, int gormRow, float farther, int gormColumn) =>
        DieAmongColumnsAndTakeEverything(seed, gormRow, gormColumn, (degrees, farther));

    /// <summary>
    /// Issue #608, review of PR #613: two columns edge to edge with Gorm - one in front of him, one 45° to a side. The
    /// first one blocks where the vial would fall and both turns by 22.5°; the next turn, to the second column's side,
    /// would put the vial into the second column. It turns on to the other side, and every piece can be taken. Each
    /// standing column is checked, not just the one in front.
    /// </summary>
    [Theory]
    [InlineData(1, 45)]
    [InlineData(2, 315)]
    public void Turning_away_from_one_column_gorm_s_loot_never_lands_in_the_next(int seed, int secondDegrees) =>
        DieAmongColumnsAndTakeEverything(seed, 10, 3, (0, 0f), (secondDegrees, 0f));

    // Gorm stands in the hall at gormColumn/gormRow; each column stands in the direction Degrees from his facing,
    // edge to edge with him plus Farther metres. He dies, and a hurt player walks in and takes every piece.
    private static void DieAmongColumnsAndTakeEverything(int seed, int gormRow, int gormColumn, params (int Degrees, float Farther)[] columnsAt)
    {
        // Balance.Default without other drops (NoOtherLoot): a key for the cleared hall would be one more pile.
        var plain = BossWorld(seed, NoOtherLoot, gormRow, gormColumn: gormColumn);
        var (at, facing) = (plain.Gorm!.Position, plain.Gorm.Facing);
        Column[] columns = [.. columnsAt.Select(c => ColumnAt(at, facing, c.Degrees, c.Farther))];
        var column = columns[0];
        var world = BossWorld(seed, NoOtherLoot, gormRow, columns: columns, gormColumn: gormColumn);
        Assert.Equal((at, facing), (world.Gorm!.Position, world.Gorm.Facing));
        world.Player.TakeDamage(Balance.Default.BloodVial.Heal, []);

        KillGorm(world);
        Run(world, PlayerInput.None, Second);

        var drop = Assert.Single(world.EquipmentDrops);
        var vial = Assert.Single(world.Pickups);
        var silver = Assert.Single(world.Loot);
        var stairs = world.Level.CellCenter(3, 6);
        foreach (var (name, position, halfWidth) in new[]
        {
            ("piece", drop.Position, EquipmentDrop.BoxRadius),
            ("vial", vial.Position, BodySizes.Pickup.Radius),
            ("silver", silver.Position, BodySizes.Pickup.Radius),
        })
        {
            var flat = new Vector2(position.X, position.Z);
            Assert.Equal(columns.Length, world.Level.Columns.Count);
            foreach (var standing in world.Level.Columns)
            {
                var nearest = Vector2.Clamp(standing.Centre, flat - new Vector2(halfWidth), flat + new Vector2(halfWidth));
                Assert.True(
                    Vector2.Distance(nearest, standing.Centre) >= Column.Radius + GameWorld.ColumnClearance - 0.001f,
                    $"The {name} at {position} lies in the column at {standing.Centre}, or closer to it than {GameWorld.ColumnClearance} m.");
            }
            var apart = MathF.Max(MathF.Abs(position.X - stairs.X), MathF.Abs(position.Z - stairs.Z));
            Assert.True(apart >= Stairs.Radius + halfWidth, $"The {name} at {position} reaches into the staircase's box.");
            foreach (var (dx, dz) in new[] { (-1f, -1f), (-1f, 1f), (1f, -1f), (1f, 1f) })
            {
                var corner = Level.ToGrid(position.X + (dx * halfWidth), position.Z + (dz * halfWidth));
                Assert.Contains(corner, world.Rooms[1].Cells);
            }

            Assert.Equal(at.Y, position.Y, 0.01f);
        }

        // In through the door, then round the column to each piece - from the side away from Gorm.
        Run(world, PressF, 1);
        WalkTo(world, world.Level.CellCenter(3, 2));
        var taken = new List<GameEvent>();
        taken.AddRange(VisitFrom(world, drop.Position, at, column));
        LookAt(world.Player, drop.Position + new Vector3(0f, EquipmentDrop.BoxHeight / 2f, 0f));
        Assert.Same(drop, world.InteractionTarget(world.Player));
        var held = CarriedWeapons(world.Player);
        var meleeBefore = world.Player.Melee;
        taken.AddRange(Run(world, PressF, 1));
        taken.AddRange(VisitFrom(world, vial.Position, at, column, onto: true));
        taken.AddRange(VisitFrom(world, silver.Position, at, column, onto: true));

        Assert.Contains(taken, e => e is EquipmentTaken { DropId: var id } && id == drop.Id);
        Assert.Contains(taken, e => e is PickupTaken { PickupId: var id } && id == vial.Id);
        Assert.Contains(taken, e => e is SilverTaken { PileId: var id } && id == silver.Id);

        // Issue #1665: a melee weapon is swapped for the one in the hand, which then lies where the new one lay.
        // Anything else goes to the player for good (the ranged places are free), and nothing else stays behind.
        var left = world.EquipmentDrops.Select(d => Assert.IsType<WeaponDrop>(d)).ToList();
        if (drop.Piece.Weapon is { } melee && Weapons.Info(melee).Hand == WeaponHand.Melee)
        {
            var given = Assert.Single(left);
            Assert.Equal(meleeBefore, given.Kind);
            Assert.Equal(drop.Position, given.Position);
            Assert.Equal(melee, world.Player.Melee);
        }
        else
        {
            Assert.Empty(left);
        }

        // No weapon is lost or doubled.
        var before = drop.Piece.Weapon is { } found ? [.. held, found] : held;
        Assert.Equal(before.Order(), CarriedWeapons(world.Player).Concat(left.Select(d => d.Kind)).Order());
        Assert.Empty(world.Pickups);
        Assert.Empty(world.Loot);
    }

    private static List<WeaponKind> CarriedWeapons(Player player) =>
        [player.Melee, .. player.RangedSlots.OfType<RangedWeapon>().Select(weapon => weapon.Kind)];

    // A column in the direction degrees from facing, edge to edge with Gorm at at plus farther metres.
    private static Column ColumnAt(Vector3 at, Vector3 facing, int degrees, float farther)
    {
        var turn = degrees * MathF.PI / 180f;
        var towards = new Vector2(
            (facing.X * MathF.Cos(turn)) - (facing.Z * MathF.Sin(turn)), (facing.X * MathF.Sin(turn)) + (facing.Z * MathF.Cos(turn)));
        var apartFromHim = BodySizes.Gorm.Radius + Column.Radius + 0.02f + farther;
        return new Column(at.X + (towards.X * apartFromHim), at.Z + (towards.Y * apartFromHim));
    }

    /// <summary>
    /// Seeds, the column's direction from Gorm's facing (degrees), his row and how much farther than edge to edge the
    /// column stands (metres): every side of him, nearer the stairs, and a column the vial would not quite touch.
    /// </summary>
    public static TheoryData<int, int, int, float, int> ColumnsAtGorm()
    {
        var data = new TheoryData<int, int, int, float, int>();
        foreach (var degrees in new[] { 0, 45, 90, 135, 180, 225, 270, 315 })
        {
            data.Add(degrees / 45 % 3, degrees, 10, 0f, 3);
        }

        data.Add(7, 0, 8, 0f, 3);
        data.Add(8, 180, 8, 0f, 3);
        data.Add(9, 90, 8, 0f, 3);

        // Row 7: in front of him, the vial would fall into the staircase's box (the stairs rise in row 6).
        data.Add(10, 90, 7, 0f, 3);
        data.Add(11, 270, 7, 0f, 3);

        // In front of him, 5 cm beyond where the vial's box would end: less than ColumnClearance.
        data.Add(12, 0, 10, BodySizes.Pickup.Radius + Balance.Default.Gorm.VialDistance - BodySizes.Gorm.Radius - 0.02f + 0.05f, 3);

        // Gorm right at the west or east wall, the column in front: turning towards the wall, the vial would reach into it.
        data.Add(13, 0, 10, 0f, 1);
        data.Add(14, 0, 10, 0f, 5);

        // Gorm in a corner by the door wall, the column to his side away from the walls: in front of him, the vial would
        // fall into the wall.
        data.Add(15, 90, 2, 0f, 1);
        data.Add(16, 270, 2, 0f, 5);
        return data;
    }

    /// <summary>
    /// Walks into the hall along its west or east cell row (whichever is nearer, unless the column stands in it), then
    /// to a spot 1.2 m out from <paramref name="spot"/>, seen from <paramref name="gorm"/> - and, with
    /// <paramref name="onto"/>, onto the spot.
    /// </summary>
    private static List<GameEvent> VisitFrom(GameWorld world, Vector3 spot, Vector3 gorm, Column column, bool onto = false)
    {
        // Right where he fell (the silver), "out" is towards where the player stands.
        var outwards = (spot - gorm) with { Y = 0f };
        outwards = Vector3.Normalize(outwards.LengthSquared() < 1e-4f ? (world.Player.Position - gorm) with { Y = 0f } : outwards);
        var near = spot + (outwards * 1.2f);

        // Not into a wall of the hall (cells 1 to 5, rows 2 to 11).
        var (northWest, southEast) = (world.Level.CellCenter(1, 2), world.Level.CellCenter(5, 11));
        near.X = Math.Clamp(near.X, northWest.X - 0.5f, southEast.X + 0.5f);
        near.Z = Math.Clamp(near.Z, northWest.Z - 0.5f, southEast.Z + 0.5f);

        // Not into the staircase either (issue #1001: it is solid): a spot between it and Gorm is visited from its edge.
        var stairs = world.Stairs!.Position;
        var fromStairs = (near - stairs) with { Y = 0f };
        var edge = Stairs.Radius + BodySizes.Player.Radius + 0.05f;
        if (fromStairs.Length() < edge)
        {
            var away = fromStairs.LengthSquared() > 1e-6f ? Vector3.Normalize(fromStairs) : Vector3.Normalize((spot - stairs) with { Y = 0f });
            near = stairs with { Y = near.Y } + (away * edge);
        }

        var side = near.X < gorm.X ? 1 : 5;
        if (MathF.Abs(world.Level.CellCenter(side, 2).X - column.X) < 1.5f)
        {
            side = 6 - side;
        }

        var lane = world.Level.CellCenter(side, 2);
        var events = new List<GameEvent>();
        foreach (var waypoint in new[] { lane with { Z = world.Player.Position.Z }, lane with { Z = near.Z }, near })
        {
            events.AddRange(WalkCounting(world, waypoint));
        }

        if (onto)
        {
            events.AddRange(WalkCounting(world, spot));
        }

        return events;
    }

    /// <summary>As <see cref="WalkTo"/>, but returns the events on the way.</summary>
    private static List<GameEvent> WalkCounting(GameWorld world, Vector3 spot)
    {
        var player = world.Player;
        var events = new List<GameEvent>();
        for (var tick = 0; new Vector2(spot.X - player.Position.X, spot.Z - player.Position.Z).Length() > 0.15f; tick++)
        {
            Assert.True(tick < 10 * Second, $"The player never got to {spot} (stuck at {player.Position}).");
            LookAt(player, spot with { Y = player.EyePosition.Y });
            world.Tick(Forward);
            events.AddRange(world.Events);
        }

        return events;
    }

    /// <summary>
    /// Issue #608, review of PR #613: a column Gorm has broken no longer stands - his body and his loot do not turn away
    /// from it. The column stands where his vial is going to lie (beside and behind him, issue #1530); a player before
    /// him waits until his blows break it, he dies, and the vial lies there as if there had never been a column. Where
    /// that is, a rehearsal in the same hall without the column tells.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_broken_column_does_not_push_gorm_s_loot_aside(int seed)
    {
        var tough = NoOtherLoot with { Player = NoOtherLoot.Player with { MaxHealth = 100_000 } };
        static void Fight(GameWorld world)
        {
            Run(world, PressF, 1);
            WalkTo(world, world.Level.CellCenter(3, 2));
            Run(world, PlayerInput.None, 40 * Second);
        }

        var rehearsal = BossWorld(seed, tough);
        Fight(rehearsal);
        var there = BossLootPlacement.BehindTheSilver(rehearsal.Gorm!.Position, rehearsal.Gorm.Facing, Balance.Default.Gorm.VialDistance);
        var column = new Column(there.X, there.Z);

        var world = BossWorld(seed, tough, columns: [column]);
        var gorm = world.Gorm!;
        Fight(world);
        Assert.Empty(world.Level.Columns);

        var (at, facing) = (gorm.Position, gorm.Facing);
        var falls = BossLootPlacement.BehindTheSilver(at, facing, Balance.Default.Gorm.VialDistance);
        var flat = new Vector2(falls.X, falls.Z);
        var nearest = Vector2.Clamp(column.Centre, flat - new Vector2(BodySizes.Pickup.Radius), flat + new Vector2(BodySizes.Pickup.Radius));
        Assert.True(
            Vector2.Distance(nearest, column.Centre) < Column.Radius + GameWorld.ColumnClearance,
            $"The vial would not have touched the column at {column.Centre} anyway (it falls at {falls}).");

        KillGorm(world);
        Run(world, PlayerInput.None, Second);

        var vial = Assert.Single(world.Pickups);
        Assert.Equal(falls.X, vial.Position.X, 0.001f);
        Assert.Equal(falls.Z, vial.Position.Z, 0.001f);
    }

    /// <summary>
    /// Issue #635: how far Gorm's vial lies from its mark is a balancing value (gorm.vialDistance), not a number in the
    /// code. Since issue #1530 (he falls forward) the mark is the silver beside his feet and the vial lies that far
    /// behind it. In the open hall nothing is in the way: it lies exactly there - with the standard value and with
    /// another one.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gorm_s_vial_lies_as_far_behind_the_silver_as_the_balance_says(bool standard)
    {
        var vialDistance = standard ? Balance.Default.Gorm.VialDistance : 2f;
        var balance = NoOtherLoot with { Gorm = NoOtherLoot.Gorm with { VialDistance = vialDistance } };
        var world = BossWorld(1, balance);
        var (at, facing) = (world.Gorm!.Position, world.Gorm.Facing);

        KillGorm(world);
        Run(world, PlayerInput.None, Second);

        var vial = Assert.Single(world.Pickups);
        var falls = BossLootPlacement.BesideHisFeet(at, facing, -1f) - (facing * vialDistance);
        Assert.Equal(falls.X, vial.Position.X, 0.001f);
        Assert.Equal(falls.Z, vial.Position.Z, 0.001f);
    }

    /// <summary>
    /// Issue #608, review of PR #613: in a level without a boss room (a hand-made one with 'T'), the cell in front of
    /// Gorm is a wall or a raised platform - where his vial would fall. It turns round him onto open floor at his own
    /// height, the piece behind him lies there too, and a hurt player who walks up takes the vial.
    /// </summary>
    [Theory]
    [InlineData('#', 1)]
    [InlineData('2', 2)]
    public void Without_a_boss_room_gorm_s_loot_lies_on_open_floor_at_his_height(char inFront, int seed)
    {
        string[] rows = ["...P...", ".......", ".......", "..." + inFront + "...", "...T...", ".......", "......."];
        var world = new GameWorld(LevelParser.Parse(string.Join('\n', rows)), seed, NoOtherLoot);
        var at = world.Gorm!.Position;
        Assert.Empty(world.Rooms);
        var blocked = Level.ToGrid(at.X + (world.Gorm.Facing.X * Balance.Default.Gorm.VialDistance), at.Z + (world.Gorm.Facing.Z * Balance.Default.Gorm.VialDistance));
        Assert.Equal((3, 3), blocked);
        world.Player.TakeDamage(Balance.Default.BloodVial.Heal, []);

        KillGorm(world);
        Run(world, PlayerInput.None, Second);

        var drop = Assert.Single(world.EquipmentDrops);
        var vial = Assert.Single(world.Pickups);
        foreach (var (name, position, halfWidth) in new[]
        {
            ("piece", drop.Position, EquipmentDrop.BoxRadius),
            ("vial", vial.Position, BodySizes.Pickup.Radius),
        })
        {
            foreach (var (dx, dz) in new[] { (-1f, -1f), (-1f, 1f), (1f, -1f), (1f, 1f) })
            {
                var (x, z) = Level.ToGrid(position.X + (dx * halfWidth), position.Z + (dz * halfWidth));
                Assert.True(world.Level.IsInside(x, z), $"The {name} at {position} reaches out of the level.");
                Assert.False(world.Level[x, z].IsSolid, $"The {name} at {position} reaches into the wall at ({x}, {z}).");
                Assert.Equal(at.Y, world.Level[x, z].FloorHeight, 0.01f);
            }

            Assert.Equal(at.Y, position.Y, 0.01f);
        }

        // Round the cell in front of him along the west side, then across to the vial.
        var taken = new List<GameEvent>();
        var west = world.Level.CellCenter(1, 1);
        foreach (var waypoint in new[] { west, west with { Z = vial.Position.Z }, vial.Position })
        {
            taken.AddRange(WalkCounting(world, waypoint));
        }

        Assert.Contains(taken, e => e is PickupTaken { PickupId: var id } && id == vial.Id);
    }

    /// <summary>
    /// Gorm's tier roll and his draw come from the loot pool's own generator - exactly what a fresh pool of the same
    /// seed rolls and draws. And whichever tier he rolls, or whether the pool is empty: the ghouls that die after him
    /// leave the same silver, keys (the world's loot generator) and drops (its combat generator). Since issue #974 the
    /// kind is not rolled: nothing has dropped before him here, so he gives a weapon.
    /// </summary>
    [Fact]
    public void Gorm_s_tier_roll_comes_from_the_loot_pool_and_never_shifts_what_silver_keys_and_drops_roll()
    {
        var vampiricChance = Balance.Default.Gorm.EquipmentVampiricChance;
        var tiers = new HashSet<ItemTier>();
        for (var seed = 0; seed < 20; seed++)
        {
            var twin = BossWorld(seed, NoGuarantee);
            var expectedTier = twin.LootPool.Roll(vampiricChance) ? ItemTier.Vampiric : ItemTier.Epic;
            var expected = twin.LootPool.Draw(expectedTier, mayRise: false, item: false);

            var world = BossWorld(seed, NoGuarantee);
            KillGorm(world);

            Assert.Equal(expected, Assert.Single(world.EquipmentDrops).Piece);
            tiers.Add(expectedTier);
        }

        Assert.Equal([ItemTier.Epic, ItemTier.Vampiric], tiers.Order());

        // Five ghouls in a closed pocket below the hall: asleep, outside every room.
        const string Pocket = "\n#######\n#GGGGG#\n#######";
        var royal = Balance.Default with
        {
            Drops = Balance.Default.Drops with { GhoulChance = 0.5f },
            // The pocket has no lock: without the cap of issue #1811 out of the way, only one key would be compared.
            Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 0.5f, MaxAboveLocks = 100 },
            Gorm = Balance.Default.Gorm with { EquipmentVampiricChance = 0f },
        };
        var vampiric = royal with { Gorm = royal.Gorm with { EquipmentVampiricChance = 1f } };

        static List<string> GhoulDropsAfterGorm(Balance balance, int seed, bool emptyPool)
        {
            var world = BossWorld(seed, balance, below: Pocket);
            if (emptyPool)
            {
                EmptyThePool(world);
            }

            KillGorm(world);
            Assert.Equal(!emptyPool, world.EquipmentDrops.Count == 1);
            foreach (var ghoul in world.Ghouls)
            {
                ghoul.TakeDamage(10_000, []);
            }

            return Run(world, PlayerInput.None, 2).Select(e => e switch
            {
                SilverDropped silver => $"{silver.Amount} silver at {silver.Position}",
                KeyDropped key => $"key at {key.Position}",
                PickupDropped pickup => $"{pickup.Kind} at {pickup.Position}",
                _ => null,
            }).OfType<string>().ToList();
        }

        for (var seed = 0; seed < 10; seed++)
        {
            var asEpic = GhoulDropsAfterGorm(royal, seed, emptyPool: false);
            Assert.True(asEpic.Count > 1, "The ghouls left almost nothing - the test would prove nothing.");
            Assert.Equal(asEpic, GhoulDropsAfterGorm(vampiric, seed, emptyPool: false));
            Assert.Equal(asEpic, GhoulDropsAfterGorm(royal, seed, emptyPool: true));
        }
    }

    [Fact]
    public void An_empty_pool_gives_gorm_s_extra_silver_instead()
    {
        var world = BossWorld(1);
        EmptyThePool(world);

        var events = KillGorm(world);

        Assert.Empty(world.EquipmentDrops);
        Assert.DoesNotContain(events, e => e is EquipmentDropped);
        Assert.Contains(world.Loot, loot => loot.Kind == LootKind.Silver && loot.Amount == Balance.Default.Gorm.ExtraSilver);
        Assert.Equal(2, world.Loot.Count(loot => loot.Kind == LootKind.Silver));
    }

    [Fact]
    public void Gorm_never_rises_above_the_tier_he_rolled()
    {
        // Every draw would rise if it could: Gorm's tier is already rolled, so he still gives Epic ...
        var balance = NoOtherLoot with
        {
            Loot = NoOtherLoot.Loot with { HigherTierChance = 1f },
            Gorm = NoOtherLoot.Gorm with { EquipmentVampiricChance = 0f },
        };

        for (var seed = 0; seed < 20; seed++)
        {
            var world = BossWorld(seed, balance);
            KillGorm(world);
            Assert.Equal(ItemTier.Epic, Assert.Single(world.EquipmentDrops).Piece.Tier);
        }
    }

    [Fact]
    public void Gorm_s_vampiric_chance_comes_from_the_balancing()
    {
        var balance = NoOtherLoot with { Gorm = NoOtherLoot.Gorm with { EquipmentVampiricChance = 1f, ExtraSilver = 9 } };

        var world = BossWorld(1, balance);
        KillGorm(world);
        Assert.Equal(ItemTier.Vampiric, Assert.Single(world.EquipmentDrops).Piece.Tier);

        var empty = BossWorld(1, balance);
        EmptyThePool(empty);
        KillGorm(empty);
        Assert.Contains(empty.Loot, loot => loot.Amount == 9);
    }

    [Fact]
    public void The_same_seed_gives_the_same_loot()
    {
        static List<Equipment> Loot(int seed)
        {
            var found = new List<Equipment>();
            var chest = ChestWorld(seed, ItemTier.Epic, AlwaysEquipment(ItemTier.Epic));
            OpenChest(chest);
            found.AddRange(chest.EquipmentDrops.Select(drop => drop.Piece));
            var boss = BossWorld(seed);
            KillGorm(boss);
            found.AddRange(boss.EquipmentDrops.Select(drop => drop.Piece));
            return found;
        }

        for (var seed = 0; seed < 10; seed++)
        {
            var first = Loot(seed);
            Assert.Equal(2, first.Count);
            Assert.Equal(first, Loot(seed));
        }

        // ... and the seed matters: not every seed gives the same pieces.
        Assert.True(Enumerable.Range(0, 10).Select(seed => string.Join(",", Loot(seed))).Distinct().Count() > 1);
    }

    /// <summary>
    /// The player's corridor next to a closed pocket of ghouls that cannot reach the player. The player walks up to the
    /// chest and opens it - or leaves it shut -, then the ghouls are killed. Silver and keys come from the world's loot
    /// generator, drops from its combat generator: they must roll exactly as if the chest had stayed shut, whether it
    /// holds equipment or not. Before equipment, opening a chest rolled nothing at all.
    /// </summary>
    [Fact]
    public void A_chest_s_equipment_never_shifts_what_silver_keys_and_drops_roll()
    {
        const string Map = "#P####\n#.##G#\n#.##G#\n#.##G#\n#.##G#\n####G#\n####G#\n######";
        var withoutEquipment = Balance.Default with
        {
            Drops = Balance.Default.Drops with { GhoulChance = 0.5f },
            // No lock on this map either: the cap of issue #1811 is put out of the way, so every key is compared.
            Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 0.5f, MaxAboveLocks = 100 },
            Chests = EquipmentChance(Balance.Default.Chests, ItemTier.Epic, 0f),
        };
        var withEquipment = withoutEquipment with
        {
            Chests = EquipmentChance(withoutEquipment.Chests, ItemTier.Epic, 1f),
        };

        // Only what the ghouls leave, without ids: the chest's own silver pile (no roll) takes the first loot id.
        static List<string> GhoulDrops(Balance balance, int seed, bool open)
        {
            var world = new GameWorld(LevelParser.Parse(Map), seed, balance, chests: [new ChestPlan(1, 3, 0, ItemTier.Epic, false, false)]);
            WalkUpAndPressF(world, open);
            Assert.Equal(open, world.Chests[0].IsOpen);
            foreach (var ghoul in world.Ghouls)
            {
                ghoul.TakeDamage(10_000, []);
            }

            return Run(world, PlayerInput.None, 2).Select(e => e switch
            {
                SilverDropped silver => $"{silver.Amount} silver at {silver.Position}",
                KeyDropped key => $"key at {key.Position}",
                PickupDropped pickup => $"{pickup.Kind} at {pickup.Position}",
                _ => null,
            }).OfType<string>().ToList();
        }

        for (var seed = 0; seed < 10; seed++)
        {
            var shut = GhoulDrops(withoutEquipment, seed, open: false);
            Assert.True(shut.Count > 1, "The ghouls left almost nothing - the test would prove nothing.");
            Assert.Equal(shut, GhoulDrops(withoutEquipment, seed, open: true));
            Assert.Equal(shut, GhoulDrops(withEquipment, seed, open: true));
        }
    }
}
