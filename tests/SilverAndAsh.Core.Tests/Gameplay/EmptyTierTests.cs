using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issues #1305 and #1799: five tiers, and a tier with nothing to give never breaks a draw. Since issue #1799 every tier
/// has equipment - Legendary exactly two pieces, the whip and (since issue #1830) the Red Thread -, so a tier is empty
/// only once a run has drawn all of it: a draw then passes over it, and the bonus "one tier higher" is lost.
/// </summary>
public class EmptyTierTests
{
    private static readonly LootBalance AlwaysHigher = Balance.Default.Loot with { HigherTierChance = 1f };

    private static readonly Equipment Whip = Equipment.Of(WeaponKind.Whip);

    private static readonly Equipment RedThread = Equipment.Of(ItemKind.RedThread);

    private static LootPool WithoutLegendary(int seed, LootBalance balance)
    {
        var pool = new LootPool(seed, balance);
        Assert.True(pool.Take(Whip));
        Assert.True(pool.Take(RedThread));
        return pool;
    }

    [Fact]
    public void The_filled_tiers_are_those_with_equipment_in_their_order()
    {
        var withEquipment = Enum.GetValues<ItemTier>().Where(tier => Equipment.All.Any(piece => piece.Tier == tier));

        Assert.Equal(withEquipment, ItemTiers.Filled);
        Assert.Equal(ItemTiers.Filled.Order(), ItemTiers.Filled);
        Assert.Contains(ItemTier.Vampiric, ItemTiers.Filled);
    }

    [Fact]
    public void Legendary_holds_exactly_the_whip_and_the_Red_Thread_so_it_is_filled()
    {
        Assert.Equal([Whip, RedThread], Equipment.All.Where(piece => piece.Tier == ItemTier.Legendary));
        Assert.Contains(ItemTier.Legendary, ItemTiers.Filled);
    }

    [Fact]
    public void The_next_filled_tier_is_the_one_above_and_there_is_none_above_the_highest()
    {
        Assert.Equal(ItemTier.Rare, ItemTiers.NextFilledAbove(ItemTier.Common));
        Assert.Equal(ItemTier.Epic, ItemTiers.NextFilledAbove(ItemTier.Rare));
        Assert.Equal(ItemTier.Legendary, ItemTiers.NextFilledAbove(ItemTier.Epic));
        Assert.Equal(ItemTier.Vampiric, ItemTiers.NextFilledAbove(ItemTier.Legendary));
        Assert.Null(ItemTiers.NextFilledAbove(ItemTier.Vampiric));
    }

    [Fact]
    public void The_next_filled_tier_passes_over_an_empty_one()
    {
        IReadOnlyList<ItemTier> gap = [ItemTier.Common, ItemTier.Rare, ItemTier.Epic, ItemTier.Vampiric];

        Assert.Equal(ItemTier.Vampiric, ItemTiers.NextFilledAbove(ItemTier.Epic, gap));
        Assert.Equal(ItemTier.Vampiric, ItemTiers.NextFilledAbove(ItemTier.Legendary, gap));
        Assert.Null(ItemTiers.NextFilledAbove(ItemTier.Vampiric, gap));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_chest_of_Epic_locked_or_not_rolling_one_tier_higher_gets_a_Legendary(bool locked)
    {
        // Issue #1799: Legendary is the next tier above Epic, for a locked and for an unlocked chest (#1306: only Vampiric
        // needs the lock). Both of its pieces come up: the roll of the kind decides between the whip and the Red Thread.
        var chest = new ChestPlan(0, 0, 0, ItemTier.Epic, IsLocked: locked, RisesWhenCleared: false);
        Assert.Equal(locked ? ItemTier.Vampiric : ItemTier.Legendary, chest.HighestTier);
        var drawn = new HashSet<Equipment>();
        for (var seed = 0; seed < 50; seed++)
        {
            var pool = new LootPool(seed, AlwaysHigher);

            drawn.Add(pool.Draw(chest.Tier, highestTier: chest.HighestTier)!);
        }

        Assert.True(drawn.SetEquals([Whip, RedThread]), string.Join(", ", drawn));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void With_Legendary_gone_an_Epic_chest_rolling_one_tier_higher_stays_Epic(bool locked)
    {
        // A used-up higher tier costs the bonus: it goes back to the chest's own tier, never on to Vampiric.
        var chest = new ChestPlan(0, 0, 0, ItemTier.Epic, IsLocked: locked, RisesWhenCleared: false);
        for (var seed = 0; seed < 50; seed++)
        {
            var pool = WithoutLegendary(seed, AlwaysHigher);

            Assert.Equal(ItemTier.Epic, pool.Draw(chest.Tier, highestTier: chest.HighestTier)?.Tier);
        }
    }

    [Fact]
    public void An_unlocked_chest_s_roll_one_tier_higher_never_climbs_to_Vampiric()
    {
        // Issue #1306: the bonus stops at the chest's highest tier too. From Legendary the next tier up is Vampiric, which
        // an unlocked chest never gives - the draw stays in Legendary.
        for (var seed = 0; seed < 50; seed++)
        {
            var pool = new LootPool(seed, AlwaysHigher);

            Assert.Equal(ItemTier.Legendary, pool.Draw(ItemTier.Legendary, highestTier: ChestPlan.HighestTierFor(locked: false))?.Tier);
        }
    }

    [Fact]
    public void An_unlocked_chest_gives_nothing_rather_than_Vampiric_when_only_Vampiric_is_left()
    {
        // Issue #1306: the fallback to any tier at or above the chest's also stops below Vampiric for an unlocked chest.
        var pool = new LootPool(1, Balance.Default.Loot);
        foreach (var piece in pool.Left.Where(piece => piece.Tier != ItemTier.Vampiric).ToList())
        {
            pool.Take(piece);
        }

        Assert.NotEmpty(pool.Left);
        Assert.Null(pool.Draw(ItemTier.Common, highestTier: ChestPlan.HighestTierFor(locked: false)));
        Assert.Null(pool.Draw(ItemTier.Rare, item: true, exact: true, highestTier: ChestPlan.HighestTierFor(locked: false)));
        Assert.Equal(ItemTier.Vampiric, pool.Draw(ItemTier.Common, highestTier: ChestPlan.HighestTierFor(locked: true))?.Tier);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_draw_that_may_go_lower_takes_the_wanted_kind_from_the_highest_tier_below(bool item)
    {
        // Issue #1568: everything from Epic up is gone - Rare, not Common, and the kind that was asked for.
        for (var seed = 0; seed < 20; seed++)
        {
            var pool = new LootPool(seed, AlwaysHigher);
            foreach (var piece in pool.Left.Where(piece => piece.Tier >= ItemTier.Epic).ToList())
            {
                pool.Take(piece);
            }

            Assert.Null(pool.Draw(ItemTier.Epic, item: item));
            var drawn = pool.Draw(ItemTier.Epic, item: item, orLower: true);

            Assert.Equal(ItemTier.Rare, drawn?.Tier);
            Assert.Equal(!item, drawn!.IsWeapon);
            Assert.DoesNotContain(drawn, pool.Left);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_used_up_tier_above_Epic_is_passed_over_and_both_kinds_of_Vampiric_come_up(bool item)
    {
        // Epic and Legendary are gone: a draw from Epic goes on over the empty Legendary to Vampiric, a weapon or an item as
        // the roll wants it.
        for (var seed = 0; seed < 20; seed++)
        {
            var pool = new LootPool(seed, AlwaysHigher);
            foreach (var piece in pool.Left.Where(piece => piece.Tier is ItemTier.Epic or ItemTier.Legendary).ToList())
            {
                pool.Take(piece);
            }

            var drawn = pool.Draw(ItemTier.Epic, item: item);

            Assert.Equal(ItemTier.Vampiric, drawn?.Tier);
            Assert.Equal(!item, drawn!.IsWeapon);
        }
    }

    [Fact]
    public void Without_the_bonus_an_epic_draw_stays_epic()
    {
        // The other branch: no higher tier is rolled, the whip stays in the pool.
        var never = Balance.Default.Loot with { HigherTierChance = 0f };
        for (var seed = 0; seed < 20; seed++)
        {
            var pool = new LootPool(seed, never);

            Assert.Equal(ItemTier.Epic, pool.Draw(ItemTier.Epic)?.Tier);
            Assert.Contains(Whip, pool.Left);
        }
    }

    [Fact]
    public void A_draw_from_Legendary_gives_the_wanted_kind_and_with_both_gone_rises_to_Vampiric()
    {
        var never = Balance.Default.Loot with { HigherTierChance = 0f };

        Assert.Equal(Whip, new LootPool(seed: 7, never).Draw(ItemTier.Legendary, item: false));
        Assert.Equal(RedThread, new LootPool(seed: 7, never).Draw(ItemTier.Legendary, item: true));
        Assert.Equal(ItemTier.Vampiric, WithoutLegendary(seed: 7, never).Draw(ItemTier.Legendary)?.Tier);
    }
}
