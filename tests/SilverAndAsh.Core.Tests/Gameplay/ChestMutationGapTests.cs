using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1306, review of PR #1327: places of the chest kind that a mutation test (Stryker) found unguarded - the tier
/// roll by shares that need not add up to 1, the loot guarantee of a chest forcing its kind, the order in which Common
/// chests are given equipment, and the walk of the pool's exact draw up to the highest tier.
/// </summary>
public class ChestMutationGapTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly PlayerInput Forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };
    private static readonly PlayerInput PressF = PlayerInput.None with { Interact = true };

    private static ItemTierValues Shares(float common = 0f, float rare = 0f, float epic = 0f, float legendary = 0f, float vampiric = 0f) =>
        new() { Common = common, Rare = rare, Epic = epic, Legendary = legendary, Vampiric = vampiric };

    /// <summary>A generator whose NextDouble is the same number every time.</summary>
    private sealed class FixedRandom(double value) : Random
    {
        public override double NextDouble() => value;
    }

    // ---- ChestPlacement.PickTier -------------------------------------------------------------------------------

    [Fact]
    public void Shares_that_do_not_add_up_to_1_are_drawn_in_proportion_to_each_other()
    {
        // 0.1 : 0.3 add up to 0.4 - Common must come up in a quarter of the draws, Rare in three quarters.
        var random = new Random(7);
        const int Draws = 4000;
        var shares = Shares(common: 0.1f, rare: 0.3f);

        var common = Enumerable.Range(0, Draws).Count(_ => ChestPlacement.PickTier(shares, ItemTier.Vampiric, random) == ItemTier.Common);

        // Dividing by the sum instead of multiplying gives Common in 1 of 40 draws.
        Assert.InRange(common / (double)Draws, 0.25 - 0.035, 0.25 + 0.035);
    }

    [Fact]
    public void Shares_that_add_up_to_more_than_1_are_drawn_in_proportion_to_each_other()
    {
        var random = new Random(11);
        const int Draws = 4000;
        var shares = Shares(common: 1f, rare: 3f);

        var common = Enumerable.Range(0, Draws).Count(_ => ChestPlacement.PickTier(shares, ItemTier.Vampiric, random) == ItemTier.Common);

        Assert.InRange(common / (double)Draws, 0.25 - 0.035, 0.25 + 0.035);
    }

    [Fact]
    public void Shares_all_0_give_Common_and_still_use_exactly_one_number()
    {
        var random = new Random(3);
        var twin = new Random(3);

        Assert.Equal(ItemTier.Common, ChestPlacement.PickTier(Shares(), ItemTier.Vampiric, random));

        twin.NextDouble();
        Assert.Equal(twin.NextDouble(), random.NextDouble());
    }

    [Fact]
    public void A_roll_that_rounds_up_to_the_whole_sum_gives_the_last_tier_with_a_share_not_the_last_tier()
    {
        // 0.9999999999999 as a float is 1: the roll equals the whole sum and no tier "wins" in the loop.
        Assert.Equal(ItemTier.Rare, ChestPlacement.PickTier(Shares(common: 0.5f, rare: 0.5f), ItemTier.Vampiric, new FixedRandom(0.9999999999999)));
        Assert.Equal(ItemTier.Common, ChestPlacement.PickTier(Shares(common: 1f), ItemTier.Vampiric, new FixedRandom(0.9999999999999)));
    }

    // ---- LootPlan.ChestsGivingEquipment -------------------------------------------------------------------------

    [Fact]
    public void When_the_corridor_has_room_for_only_some_Common_chests_the_lowest_numbers_get_it()
    {
        // Four Common chests all roll equipment (the most is 3), two chests above Common roll none: the chests above Common
        // hold a piece anyway, so 1 piece of room is left for the Common ones - the first of those the plan gave.
        var balance = Balance.Default with
        {
            Chests = Balance.Default.Chests with
            {
                EquipmentChance = Shares(common: 1f),
            },
            Loot = Balance.Default.Loot with { PiecesPerLevelMin = 0, PiecesPerLevelMax = 3 },
        };
        var rooms = new[] { new PlacedRoom(0, RoomKind.Combat, "test", 0, 0, 1, 1, 0, [], [], []) };
        IReadOnlyList<ChestPlan> chests = [PlanOf(ItemTier.Common), PlanOf(ItemTier.Common), PlanOf(ItemTier.Rare), PlanOf(ItemTier.Common), PlanOf(ItemTier.Rare), PlanOf(ItemTier.Common)];

        for (var seed = 0; seed < 20; seed++)
        {
            var planned = LootPlan.ChestsWithEquipment(seed, chests, rooms, withBoss: false, balance);
            Assert.Equal(3, planned.Count);
            var given = LootPlan.ChestsGivingEquipment(seed, chests, rooms, withBoss: false, balance);

            Assert.Equal(new[] { 2, 4, planned.Min() }.Order(), given.Order());
        }
    }

    private static ChestPlan PlanOf(ItemTier tier) => new(0, 0, 0, tier, false, false);

    // ---- LootPool.Draw: exact -----------------------------------------------------------------------------------

    [Fact]
    public void An_exact_draw_reaches_the_highest_tier_and_takes_the_kind_there_before_the_other_kind_of_the_least_tier()
    {
        var values = Balance.Default.Loot with { HigherTierChance = 0f };
        var pool = new LootPool(1, values);
        foreach (var weapon in Equipment.All.Where(piece => piece.Tier == ItemTier.Common && piece.IsWeapon))
        {
            pool.Take(weapon);
        }

        Assert.Contains(pool.Left, piece => piece.Tier == ItemTier.Common && !piece.IsWeapon);
        Assert.Contains(pool.Left, piece => piece.Tier == ItemTier.Rare && piece.IsWeapon);

        // The weapons of Common are gone; the guarantee wants a weapon: the one from Rare - the highest tier allowed - not an item of Common.
        var drawn = pool.Draw(ItemTier.Common, item: false, exact: true, highestTier: ItemTier.Rare);

        Assert.NotNull(drawn);
        Assert.True(drawn.IsWeapon);
        Assert.Equal(ItemTier.Rare, drawn.Tier);
    }

    // ---- GameWorld.OpenChest: the guarantee forces the kind, the drop jumps out to the side -----------------------

    private const string ChestMap = "#P#\n#.#\n#.#\n#.#\n#.#";

    private static Balance WeaponGuaranteeBalance() => Balance.Default with
    {
        Drops = Balance.Default.Drops with { GhoulChance = 0f, BatChance = 0f },
        Silver = Balance.Default.Silver with { GhoulChance = 0f, BatChance = 0f },
        Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 0f },
        Chests = Balance.Default.Chests with { EquipmentChance = Shares(common: 1f, rare: 1f, epic: 1f, legendary: 1f, vampiric: 1f) },
        Loot = Balance.Default.Loot with
        {
            HigherTierChance = 0f,
            PiecesPerLevelMin = 0,
            PiecesPerLevelMax = int.MaxValue,
            GuaranteedWeapons = 1,
            GuaranteedItems = 0,
        },
    };

    /// <summary>The chest in row 3 of a corridor, the player walks up to it, looks down and presses F: the events of opening.</summary>
    private static (GameWorld World, List<GameEvent> Events) OpenTheChest(GameWorld world)
    {
        var player = world.Player;
        for (var tick = 0; player.Position.Z < 5f; tick++)
        {
            Assert.True(tick < 3 * Second, "The player never got close to the chest.");
            world.Tick(Forward);
        }

        Run(world, PlayerInput.None, Second / 2);
        player.Look(PlayerInput.None with { Look = new Vector2(0f, 35f * MathF.PI / 180f / ControlSettings.MouseSensitivity) });
        var events = Run(world, PressF, 1);
        Assert.True(world.Chests[0].IsOpen, "The chest never opened - the test would prove nothing.");
        // The contents come out when the lid is open (issue #1338): the world runs on until then.
        events.AddRange(Run(world, PlayerInput.None, Chest.TotalOpeningTicks(world.Chests[0].HadLock)));
        return (world, events);
    }

    [Fact]
    public void A_chest_the_guarantee_wants_a_weapon_from_gives_one_of_a_higher_tier_when_its_own_tier_has_none_left()
    {
        var balance = WeaponGuaranteeBalance();
        var world = new GameWorld(LevelParser.Parse(ChestMap), 5, balance, chests: [new ChestPlan(1, 3, 0, ItemTier.Common, false, false)]);
        foreach (var weapon in Equipment.All.Where(piece => piece.Tier == ItemTier.Common && piece.IsWeapon))
        {
            world.LootPool.Take(weapon);
        }

        var (_, events) = OpenTheChest(world);

        // Not the item of Common (the other kind), which a draw without the guarantee's force would take.
        var dropped = Assert.Single(events.OfType<EquipmentDropped>());
        Assert.True(dropped.Piece.IsWeapon, $"The guarantee wanted a weapon, the chest gave {dropped.Piece}.");
        Assert.True(dropped.Piece.Tier > ItemTier.Common);
    }

    [Fact]
    public void The_piece_of_a_chest_jumps_out_to_its_side_above_the_lid()
    {
        // No guarantee for kinds here: any piece will do, it is the place that is looked at.
        var balance = WeaponGuaranteeBalance() with { Loot = WeaponGuaranteeBalance().Loot with { GuaranteedWeapons = 0 } };
        var world = new GameWorld(LevelParser.Parse(ChestMap), 5, balance, chests: [new ChestPlan(1, 3, 0, ItemTier.Rare, false, false)]);

        var (_, events) = OpenTheChest(world);

        var chest = world.Chests[0].Position;
        var offset = Assert.Single(events.OfType<EquipmentDropped>()).Position - chest;
        var towardsPlayer = GameWorld.FacingTowards(chest, world.Player.Position);

        Assert.Equal(Chest.Height, offset.Y, 3);
        var flat = offset with { Y = 0f };
        Assert.Equal(0.8f, flat.Length(), 2);
        // Turned from the line to the player by a fifth of half a turn, to the same side every time (36 degrees).
        var angle = MathF.Atan2((towardsPlayer.X * flat.Z) - (towardsPlayer.Z * flat.X), Vector3.Dot(towardsPlayer, flat));
        Assert.Equal(36f, angle * 180f / MathF.PI, 1);
    }
}
