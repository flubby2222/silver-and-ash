using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1305: five tiers, and Legendary has no equipment yet. A tier without equipment never breaks a draw: the bonus
/// "one tier higher" passes over it to the next tier above that has equipment.
/// </summary>
public class EmptyTierTests
{
    private static readonly LootBalance AlwaysHigher = Balance.Default.Loot with { HigherTierChance = 1f };

    [Fact]
    public void The_filled_tiers_are_those_with_equipment_in_their_order()
    {
        var withEquipment = Enum.GetValues<ItemTier>().Where(tier => Equipment.All.Any(piece => piece.Tier == tier));

        Assert.Equal(withEquipment, ItemTiers.Filled);
        Assert.Equal(ItemTiers.Filled.Order(), ItemTiers.Filled);
        Assert.Contains(ItemTier.Vampiric, ItemTiers.Filled);
    }

    [Fact]
    public void Legendary_has_no_equipment_yet_so_it_is_not_filled()
    {
        // The day Legendary gets its first piece this test turns red: then the test below needs another empty tier.
        Assert.DoesNotContain(Equipment.All, piece => piece.Tier == ItemTier.Legendary);
        Assert.DoesNotContain(ItemTier.Legendary, ItemTiers.Filled);
    }

    [Fact]
    public void The_next_filled_tier_passes_over_an_empty_one_and_there_is_none_above_the_highest()
    {
        Assert.Equal(ItemTier.Rare, ItemTiers.NextFilledAbove(ItemTier.Common));
        Assert.Equal(ItemTier.Epic, ItemTiers.NextFilledAbove(ItemTier.Rare));
        Assert.Equal(ItemTier.Vampiric, ItemTiers.NextFilledAbove(ItemTier.Epic));
        Assert.Equal(ItemTier.Vampiric, ItemTiers.NextFilledAbove(ItemTier.Legendary));
        Assert.Null(ItemTiers.NextFilledAbove(ItemTier.Vampiric));
    }

    [Fact]
    public void A_locked_chest_of_Epic_rolling_one_tier_higher_skips_the_empty_legendary_tier_to_vampiric()
    {
        // A locked chest with Epic contents; the tier above, Legendary, is empty. The bonus falls to the next higher tier
        // with equipment - Vampiric - and never stops at Legendary and gives Epic as if there had been no bonus.
        var chest = new ChestPlan(0, 0, 0, ItemTier.Epic, IsLocked: true, RisesWhenCleared: false);
        Assert.Equal(ItemTier.Vampiric, chest.HighestTier);
        for (var seed = 0; seed < 50; seed++)
        {
            var pool = new LootPool(seed, AlwaysHigher);

            Assert.Equal(ItemTier.Vampiric, pool.Draw(chest.Tier, highestTier: chest.HighestTier)?.Tier);
        }
    }

    [Fact]
    public void An_unlocked_chest_of_Epic_rolling_one_tier_higher_stays_Epic_because_Vampiric_is_only_for_locked_chests()
    {
        // Issue #1306: above Epic only Vampiric has equipment, and an unlocked chest never gives it - the bonus is lost.
        var chest = new ChestPlan(0, 0, 0, ItemTier.Epic, IsLocked: false, RisesWhenCleared: false);
        Assert.Equal(ItemTier.Legendary, chest.HighestTier);
        for (var seed = 0; seed < 50; seed++)
        {
            var pool = new LootPool(seed, AlwaysHigher);

            Assert.Equal(ItemTier.Epic, pool.Draw(chest.Tier, highestTier: chest.HighestTier)?.Tier);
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

    [Fact]
    public void Every_kind_from_an_epic_draw_rising_over_legendary_is_vampiric()
    {
        // Both kinds: a Vampiric weapon and a Vampiric item, each when the roll wants it.
        for (var seed = 0; seed < 20; seed++)
        {
            var weapon = new LootPool(seed, AlwaysHigher).Draw(ItemTier.Epic, item: false);
            var item = new LootPool(seed, AlwaysHigher).Draw(ItemTier.Epic, item: true);

            Assert.Equal(ItemTier.Vampiric, weapon?.Tier);
            Assert.True(weapon!.IsWeapon);
            Assert.Equal(ItemTier.Vampiric, item?.Tier);
            Assert.False(item!.IsWeapon);
        }
    }

    [Fact]
    public void Without_the_bonus_an_epic_draw_stays_epic()
    {
        // The other branch: the empty tier changes nothing when no higher tier is rolled.
        var never = Balance.Default.Loot with { HigherTierChance = 0f };
        for (var seed = 0; seed < 20; seed++)
        {
            Assert.Equal(ItemTier.Epic, new LootPool(seed, never).Draw(ItemTier.Epic)?.Tier);
        }
    }

    [Fact]
    public void A_draw_from_the_empty_tier_itself_rises_to_the_next_tier_with_equipment()
    {
        // Nobody draws Legendary today (no chest has it), but the tier must not give nothing while Vampiric is full.
        var pool = new LootPool(seed: 7, Balance.Default.Loot with { HigherTierChance = 0f });

        Assert.Equal(ItemTier.Vampiric, pool.Draw(ItemTier.Legendary)?.Tier);
    }
}
