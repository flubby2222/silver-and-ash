using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.Gameplay.WellOfSiriusTests;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The rules of a throw into Sirius' Relief (issue #438): the price, the throws of a well, what a hit gives, and that the
/// level's other loot stays what it was. The numbers come from <see cref="Balance.Default"/>.
/// </summary>
public class WellOfSiriusGiftTests
{
    private static readonly WellBalance Values = Balance.Default.Well;

    // F as in the game, one tick down and one up; after a miss on until the well takes the next throw.
    private static List<GameEvent> Throw(GameWorld world)
    {
        var events = Run(world, PressF, 1);
        Run(world, PlayerInput.None, 1);
        for (var tick = 0; world.Well!.IsBusy && tick < WellThrowTiming.MissDone; tick++)
        {
            Run(world, PlayerInput.None, 1);
        }

        return events;
    }

    private static GameWorld AtTheWell(Balance? balance = null, int seed = 1)
    {
        var world = Corridor(balance, seed);
        StandBeforeWell(world);
        return world;
    }

    // The same without walking there: put before the well and looking down at it (for tests over many seeds).
    private static GameWorld PutBeforeTheWell(int seed, Balance? balance = null)
    {
        var world = Corridor(balance, seed);
        PutBefore(world, world.Player);
        return world;
    }

    private static void PutBefore(GameWorld world, Player player)
    {
        var well = world.Well!;
        player.PlaceAt(well.Position - new Vector3(0f, 0f, well.Radius + BodySizes.Player.Radius));
        player.Look(PlayerInput.None with { Look = new Vector2(0f, 20f * MathF.PI / 180f / ControlSettings.MouseSensitivity) });
    }

    [Fact]
    public void Every_throw_costs_the_price_and_a_miss_leaves_the_rest_of_the_throws()
    {
        var world = AtTheWell(Never);
        var silver = world.Player.Silver;

        for (var thrown = 1; thrown <= Values.MaxThrows; thrown++)
        {
            var used = Throw(world).OfType<WellOfSiriusUsed>().Single();

            Assert.Equal(silver - (thrown * Values.Price), world.Player.Silver);
            Assert.Equal(Values.MaxThrows - thrown, used.ThrowsLeft);
            Assert.False(used.Hit);
            Assert.Equal(thrown == Values.MaxThrows, world.Well!.IsSpent);
        }

        // Dry after the last throw: no more silver, no more events.
        world.Player.AddSilver(Values.Price);
        Assert.DoesNotContain(Throw(world), e => e is WellOfSiriusUsed);
        Assert.Equal(silver - (Values.MaxThrows * Values.Price) + Values.Price, world.Player.Silver);
        Assert.Empty(world.EquipmentDrops);
    }

    [Fact]
    public void Without_enough_silver_it_says_so_and_nothing_happens()
    {
        var world = AtTheWell(Always);
        world.Player.SpendSilver(world.Player.Silver - (Values.Price - 1));

        var offer = world.Well!.OfferFor(world.Player);
        var events = Throw(world);

        Assert.Equal(new InteractionOffer("Not enough silver", false), offer);
        Assert.Same(world.Well, world.InteractionTarget(world.Player)); // the hint is shown
        Assert.Equal(Values.Price - 1, world.Player.Silver);
        Assert.Equal(Values.MaxThrows, world.Well.ThrowsLeft);
        Assert.False(world.Well.IsSpent);
        Assert.DoesNotContain(events, e => e is WellOfSiriusUsed or WellOfSiriusGave or EquipmentDropped);

        // With exactly the price it takes the throw.
        world.Player.AddSilver(1);
        Assert.Single(Throw(world), e => e is WellOfSiriusUsed);
        Assert.Equal(0, world.Player.Silver);
    }

    [Fact]
    public void A_refused_throw_rolls_nothing()
    {
        // The throw after a refusal is the one a world without that press would have had.
        foreach (var seed in Enumerable.Range(1, 30))
        {
            var refused = PutBeforeTheWell(seed);
            refused.Player.SpendSilver(refused.Player.Silver);
            Throw(refused);
            refused.Player.AddSilver(Values.Price);
            var untouched = PutBeforeTheWell(seed);

            Assert.Equal(Outcome(Throw(untouched)), Outcome(Throw(refused)));
        }
    }

    [Fact]
    public void A_hit_ends_it_at_once_and_its_piece_is_taken_with_F()
    {
        var world = AtTheWell(Always);
        var silver = world.Player.Silver;

        var gave = Throw(world).OfType<WellOfSiriusGave>().Single();

        Assert.True(world.Well!.IsSpent);
        Assert.Equal(silver - Values.Price, world.Player.Silver);
        var drop = Assert.Single(world.EquipmentDrops);
        Assert.Equal((gave.DropId, gave.Piece), (drop.Id, drop.Piece));
        Assert.False(world.LootPool.Contains(drop.Piece));
        Assert.DoesNotContain(drop.Piece, world.LootPool.Left);
        Assert.False(world.LootPool.Take(drop.Piece));

        // It comes to rest at the rim, on the side of the player who threw, and is offered there once it has.
        Assert.True(drop.Hovers);
        var from = world.Well.Position;
        Assert.Equal(WellThrowTiming.RestHeight, drop.Position.Y - from.Y, 0.001f);
        Assert.Equal(WellThrowTiming.RestReach, FlatDistance(from, drop.Position), 0.001f);
        Assert.True(FlatDistance(world.Player.Position, drop.Position) < FlatDistance(world.Player.Position, from));
        LookAt(world.Player, drop.Position + new Vector3(0f, EquipmentDrop.BoxHeight / 2f, 0f));
        Assert.NotSame(drop, world.InteractionTarget(world.Player));
        Run(world, PlayerInput.None, WellThrowTiming.SettleTick(drop.Piece.Tier));
        Assert.Same(drop, world.InteractionTarget(world.Player));
        var held = world.Player.Melee;
        Assert.Single(Throw(world), e => e is EquipmentTaken { DropId: var taken } && taken == gave.DropId);
        // Exactly what lies there afterwards: a melee weapon swaps with the one in hand (issue #1576), which then lies
        // where the piece hovered; a ranged weapon or an item finds a free place and leaves nothing behind.
        var givenUp = gave.Piece.Weapon is { } kind && Weapons.Info(kind).Hand == WeaponHand.Melee ? new[] { held } : [];
        Assert.Equal(givenUp, world.EquipmentDrops.Select(lying => Assert.IsType<WeaponDrop>(lying).Kind));
        Assert.Equal(givenUp.Length == 0 ? held : gave.Piece.Weapon, world.Player.Melee);
        Assert.Equal(silver - Values.Price, world.Player.Silver);
    }

    private static void LookAt(Player player, Vector3 spot)
    {
        var direction = Vector3.Normalize(spot - player.EyePosition);
        player.Look(PlayerInput.None with
        {
            Look = new Vector2(
                -MathF.IEEERemainder(MathF.Atan2(direction.X, direction.Z) - player.View.YawRadians, MathF.Tau) / ControlSettings.MouseSensitivity,
                -(MathF.Asin(direction.Y) - player.View.PitchRadians) / ControlSettings.MouseSensitivity),
        });
    }

    [Fact]
    public void Three_misses_happen_and_the_third_throw_is_no_surer_than_the_first()
    {
        var thrown = new int[Values.MaxThrows];
        var hit = new int[Values.MaxThrows];
        var allMissed = 0;
        const int Seeds = 4000;
        for (var seed = 0; seed < Seeds; seed++)
        {
            var world = PutBeforeTheWell(seed);
            for (var i = 0; i < Values.MaxThrows && !world.Well!.IsSpent; i++)
            {
                var used = Throw(world).OfType<WellOfSiriusUsed>().Single();
                thrown[i]++;
                hit[i] += used.Hit ? 1 : 0;
            }

            allMissed += world.EquipmentDrops.Count == 0 ? 1 : 0;
        }

        Assert.Equal(Seeds, thrown[0]);
        Assert.All(Enumerable.Range(0, Values.MaxThrows), i => Assert.InRange(hit[i] / (double)thrown[i], Values.HitChance - 0.03, Values.HitChance + 0.03));
        var miss = 1 - (double)Values.HitChance;
        Assert.InRange(allMissed / (double)Seeds, Math.Pow(miss, Values.MaxThrows) - 0.03, Math.Pow(miss, Values.MaxThrows) + 0.03);
    }

    [Fact]
    public void Over_many_seeds_the_tiers_come_in_their_shares()
    {
        const int Seeds = 6000;
        var tiers = new Dictionary<ItemTier, int>();
        var items = 0;
        for (var seed = 0; seed < Seeds; seed++)
        {
            var world = PutBeforeTheWell(seed, Always);
            var piece = Throw(world).OfType<WellOfSiriusGave>().Single().Piece;
            tiers[piece.Tier] = tiers.GetValueOrDefault(piece.Tier) + 1;
            items += piece.IsWeapon ? 0 : 1;
        }

        // A tier without a piece (Legendary today) gives the next lower one.
        var filled = Equipment.All.Select(piece => piece.Tier).ToHashSet();
        var total = Enum.GetValues<ItemTier>().Sum(tier => (double)Values.Shares.Of(tier));
        var expected = new Dictionary<ItemTier, double>();
        foreach (var tier in Enum.GetValues<ItemTier>())
        {
            var given = Enumerable.Range(0, (int)tier + 1).Select(i => (ItemTier)((int)tier - i)).First(filled.Contains);
            expected[given] = expected.GetValueOrDefault(given) + (Values.Shares.Of(tier) / total);
        }

        foreach (var tier in Enum.GetValues<ItemTier>())
        {
            var share = expected.GetValueOrDefault(tier);
            var slack = 4 * Math.Sqrt(share * (1 - share) / Seeds);
            Assert.InRange(tiers.GetValueOrDefault(tier) / (double)Seeds, share - slack, share + slack);
        }

        Assert.InRange(tiers[ItemTier.Vampiric], 1, Seeds);
        Assert.InRange(items / (double)Seeds, 0.5, 0.9); // items and weapons both come, by the shares of the loot
    }

    [Theory]
    [InlineData(ItemTier.Common)]
    [InlineData(ItemTier.Rare)]
    [InlineData(ItemTier.Epic)]
    [InlineData(ItemTier.Vampiric)]
    public void An_empty_tier_gives_the_next_lower_one_and_the_lowest_above_only_without_one(ItemTier empty)
    {
        var pool = new LootPool(1, Balance.Default.Loot);
        foreach (var piece in pool.Left.Where(piece => piece.Tier == empty).ToList())
        {
            pool.Take(piece);
        }

        var expected = pool.Left.Where(piece => piece.Tier < empty).Select(piece => (ItemTier?)piece.Tier).Max()
            ?? pool.Left.Select(piece => piece.Tier).Min();

        Assert.Equal(expected, pool.DrawGift(empty, item: true, new Random(1))!.Tier);
    }

    [Fact]
    public void A_tier_without_the_wanted_kind_gives_the_other_kind_of_that_tier()
    {
        var pool = new LootPool(1, Balance.Default.Loot);
        foreach (var piece in pool.Left.Where(piece => piece.Tier == ItemTier.Rare && !piece.IsWeapon).ToList())
        {
            pool.Take(piece);
        }

        var gift = pool.DrawGift(ItemTier.Rare, item: true, new Random(1))!;

        Assert.Equal((ItemTier.Rare, true), (gift.Tier, gift.IsWeapon));
    }

    // A gift leaves its place in the pool empty, so that the pool's own rolls still land where they did. It shows only in
    // a tier with three pieces of one kind - here the Common weapons of a pool that no start weapon was taken from.
    [Fact]
    public void A_gift_does_not_shift_which_piece_a_later_draw_takes()
    {
        var compared = 0;
        var clashes = 0;
        for (var seed = 0; seed < 200; seed++)
        {
            var without = new LootPool(seed, Balance.Default.Loot);
            var with = new LootPool(seed, Balance.Default.Loot);
            var gift = with.DrawGift(ItemTier.Common, item: false, new Random(seed))!;

            var expected = without.Draw(ItemTier.Common, mayRise: false, item: false)!;
            var found = with.Draw(ItemTier.Common, mayRise: false, item: false)!;

            Assert.NotEqual(gift, found);
            if (expected == gift)
            {
                clashes++;
            }
            else
            {
                Assert.Equal(expected, found);
                compared++;
            }
        }

        Assert.True(compared > 0 && clashes > 0, $"compared {compared}, clashes {clashes}");
    }

    [Fact]
    public void A_gift_put_back_can_be_drawn_again()
    {
        var pool = new LootPool(1, Balance.Default.Loot);
        var gift = pool.DrawGift(ItemTier.Vampiric, item: true, new Random(1))!;
        Assert.False(pool.Contains(gift));

        Assert.True(pool.PutBack(gift));

        Assert.True(pool.Contains(gift));
        Assert.False(pool.PutBack(gift));
    }

    [Fact]
    public void With_an_empty_pool_it_takes_no_silver()
    {
        var world = AtTheWell(Always);
        foreach (var piece in world.LootPool.Left.ToList())
        {
            world.LootPool.Take(piece);
        }

        var silver = world.Player.Silver;
        var offer = world.Well!.OfferFor(world.Player);
        var events = Throw(world);

        Assert.False(offer.IsPossible);
        Assert.Equal("Sirius' Relief has nothing left to give", offer.Text);
        Assert.Equal(silver, world.Player.Silver);
        Assert.Equal(Values.MaxThrows, world.Well.ThrowsLeft);
        Assert.DoesNotContain(events, e => e is WellOfSiriusUsed);
    }

    // What the throws of a well came to: hit or not, the throws left and the piece.
    private static string Outcome(List<GameEvent> events) => string.Join(
        ' ', events.OfType<WellOfSiriusUsed>().Select(used => $"{used.Hit} {used.ThrowsLeft}")
            .Concat(events.OfType<WellOfSiriusGave>().Select(gave => gave.Piece.Name)));

    private static List<string> AllThrows(int seed)
    {
        var world = PutBeforeTheWell(seed);
        var outcomes = new List<string>();
        while (!world.Well!.IsSpent && outcomes.Count <= Values.MaxThrows)
        {
            outcomes.Add(Outcome(Throw(world)));
        }

        return outcomes;
    }

    [Fact]
    public void The_same_seed_gives_the_same_throws_and_pieces()
    {
        var first = Enumerable.Range(1, 60).Select(AllThrows).ToList();
        var second = Enumerable.Range(1, 60).Select(AllThrows).ToList();

        Assert.Equal(first, second);
        Assert.True(first.Select(throws => string.Join(';', throws)).Distinct().Count() > 10, "Every seed came to the same.");
    }

    [Fact]
    public void Two_players_share_the_throws_and_each_pays_their_own()
    {
        var world = AtTheWell(Never);
        var other = new Player(world.Level, new Random(2), balance: world.Balance) { Id = 7 };
        PutBefore(world, other);
        other.AddSilver(Values.Price);
        var silver = world.Player.Silver;

        var first = Throw(world).OfType<WellOfSiriusUsed>().Single();
        world.Interact(other);
        var second = world.Events.OfType<WellOfSiriusUsed>().Single();
        Run(world, PlayerInput.None, WellThrowTiming.MissDone); // the second miss has played out

        Assert.Equal((world.Player.Id, Values.MaxThrows - 1), (first.PlayerId, first.ThrowsLeft));
        Assert.Equal((7, Values.MaxThrows - 2), (second.PlayerId, second.ThrowsLeft));
        Assert.Equal(silver - Values.Price, world.Player.Silver);
        Assert.Equal(0, other.Silver);
        Assert.Equal(new InteractionOffer("Not enough silver", false), world.Well!.OfferFor(other));
        Assert.True(world.Well.OfferFor(world.Player).IsPossible);
    }

    // A room with chests of every tier beside the well; opened in turn after the throws.
    private static GameWorld WellAndChests(int seed, Balance balance)
    {
        var chests = new[] { ItemTier.Rare, ItemTier.Epic, ItemTier.Vampiric, ItemTier.Rare, ItemTier.Epic }
            .Select((tier, i) => new ChestPlan(1 + i, 5, 0, tier, IsLocked: false, RisesWhenCleared: false))
            .ToList();
        var world = new GameWorld(
            LevelParser.Parse("#######\n#..P..#\n#.....#\n#.....#\n#.....#\n#.....#\n#######"),
            seed, balance, chests: chests, well: new WellPlan(3, 3, 0));
        GiveSilverForEveryThrow(world, world.Player);
        PutBefore(world, world.Player);
        return world;
    }

    // Every chest opened and what came out of it with its effect - the gift of the well left out.
    private static List<(Equipment Piece, StatusKind? Effect)> OpenAllChests(GameWorld world)
    {
        var gifts = world.EquipmentDrops.Count;
        foreach (var chest in world.Chests)
        {
            chest.Open(world.Player.Position);
        }

        Run(world, PlayerInput.None, Chest.TotalOpeningTicks(false) + 2);
        return world.EquipmentDrops.Skip(gifts)
            .Select(drop => (drop.Piece, drop.Piece.Weapon is { } weapon ? world.WeaponEffects.Of(weapon) : null))
            .ToList();
    }

    [Fact]
    public void A_throw_leaves_the_chests_what_they_held_unless_it_was_that_very_piece()
    {
        const int Seeds = 300;
        var same = 0;
        var clashes = 0;
        var effects = 0;
        for (var seed = 0; seed < Seeds; seed++)
        {
            var without = WellAndChests(seed, Always);
            var with = WellAndChests(seed, Always);
            var gift = Throw(with).OfType<WellOfSiriusGave>().Single().Piece;

            var expected = OpenAllChests(without);
            var found = OpenAllChests(with);

            Assert.Equal(expected.Count, found.Count);
            Assert.DoesNotContain(found, entry => entry.Piece == gift);
            if (expected.All(entry => entry.Piece != gift))
            {
                Assert.Equal(expected, found);
                same++;
                effects += expected.Count(entry => entry.Effect is not null);
            }
            else
            {
                // Up to the chest that would have held the gift, all is as it was.
                var at = expected.FindIndex(entry => entry.Piece == gift);
                Assert.Equal(expected.Take(at), found.Take(at));
                clashes++;
            }
        }

        // Both cases were met, and weapons with an effect among the compared ones.
        Assert.True(same > Seeds / 2, $"only {same} seeds compared in full");
        Assert.True(clashes > 0, "No chest would ever have held the gift.");
        Assert.True(effects > 0, "No weapon with an effect among the chests.");
    }

    [Fact]
    public void A_weapon_from_the_well_does_not_count_as_the_weapon_Gorm_answers_with_an_item()
    {
        // Gorm gives a weapon while none has dropped in the run (issue #974); the well's piece is on top of the loot.
        var weaponsOnly = Always with
        {
            Loot = Balance.Default.Loot with { ItemShare = 0f, GuaranteedWeapons = 0, GuaranteedItems = 0 },
        };
        foreach (var seed in Enumerable.Range(1, 20))
        {
            var world = new GameWorld(
                LevelParser.Parse("#########\n#...P...#\n#.......#\n#.......#\n#.......#\n#.......#\n#.......#\n#...T...#\n#########"),
                seed, weaponsOnly, well: new WellPlan(4, 3, 0));
            GiveSilverForEveryThrow(world, world.Player);
            PutBefore(world, world.Player);
            var gift = Throw(world).OfType<WellOfSiriusGave>().Single().Piece;

            world.Gorm!.TakeDamage(world.Gorm.Health, []);
            var fromGorm = Run(world, PlayerInput.None, 2).OfType<EquipmentDropped>().ToList();

            Assert.True(gift.IsWeapon);
            Assert.True(Assert.Single(fromGorm).Piece.IsWeapon);
        }
    }
}
