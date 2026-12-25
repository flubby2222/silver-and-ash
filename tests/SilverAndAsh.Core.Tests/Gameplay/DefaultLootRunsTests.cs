using SilverAndAsh.Core.Balancing;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>The loot runs that several test classes share (<see cref="DefaultLootRuns"/>, issues #1620 and #1161).</summary>
public class DefaultLootRunsTests
{
    [Fact]
    public void No_test_can_change_what_the_others_read()
    {
        var (world, run) = DefaultLootRuns.Of(1);

        Assert.Throws<NotSupportedException>(() => ((IDictionary<string, LootTotals>)run.BySource).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<LootPiece>)run.Pieces).Clear());
        Assert.Throws<NotSupportedException>(() => ((IDictionary<ItemTier, int>)run.ChestsByTier!).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<DefaultLootRuns.PlayedChest>)world.Chests).Clear());
    }
}
