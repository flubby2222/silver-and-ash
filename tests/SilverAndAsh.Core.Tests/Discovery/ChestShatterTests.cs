using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Discovery;

/// <summary>Issue #1312: the timing and the nine splinters of the first find, numbers of the probe of issue #1309 (round 2, variant A).</summary>
public class ChestShatterTests
{
    public static TheoryData<ItemTier> Tiers => new(Enum.GetValues<ItemTier>());

    [Theory]
    [MemberData(nameof(Tiers))]
    public void The_filter_bursts_before_the_piece_can_be_taken_so_taking_is_never_later(ItemTier tier)
    {
        Assert.Equal(ChestRevealTiming.TotalTicks(tier) - 10, ChestShatter.BurstTick(tier));
        Assert.True(ChestShatter.BurstTick(tier) > ChestReveal.StrikeTick(ChestReveal.StrikeCount(tier)));
    }

    [Fact]
    public void The_cracks_grow_over_the_18_ticks_before_the_burst()
    {
        var burst = ChestShatter.BurstTick(ItemTier.Epic);

        Assert.Equal(0f, ChestShatter.CrackAmount(ItemTier.Epic, burst - 18));
        Assert.Equal(0.5f, ChestShatter.CrackAmount(ItemTier.Epic, burst - 9), 0.001f);
        Assert.Equal(1f, ChestShatter.CrackAmount(ItemTier.Epic, burst));
        Assert.Equal(0f, ChestShatter.CrackAmount(ItemTier.Epic, 10));
    }

    [Fact]
    public void The_flash_lasts_three_ticks_and_the_splinters_sixty()
    {
        Assert.True(ChestShatter.IsFlashing(0));
        Assert.True(ChestShatter.IsFlashing(2));
        Assert.False(ChestShatter.IsFlashing(3));
        Assert.False(ChestShatter.IsFlashing(-1));
        Assert.True(ChestShatter.IsAlive(59));
        Assert.False(ChestShatter.IsAlive(60));
    }

    [Fact]
    public void There_are_nine_large_splinters_that_start_apart_and_fly_outward_and_down()
    {
        var starts = Enumerable.Range(0, ChestShatter.ShardCount).Select(index => ChestShatter.Pose(3, index, 0).Offset).ToList();
        var late = Enumerable.Range(0, ChestShatter.ShardCount).Select(index => ChestShatter.Pose(3, index, 40)).ToList();

        Assert.Equal(9, starts.Count);
        Assert.Equal(9, starts.Distinct().Count());
        for (var index = 0; index < starts.Count; index++)
        {
            var from = new System.Numerics.Vector2(starts[index].X, starts[index].Z).Length();
            var to = new System.Numerics.Vector2(late[index].Offset.X, late[index].Offset.Z).Length();
            Assert.True(to > from, $"splinter {index} did not fly outward");
            Assert.True(late[index].Offset.Y < starts[index].Y, $"splinter {index} did not fall");
            Assert.InRange(late[index].Edge, 0.07f, 0.14f);
        }
    }

    [Fact]
    public void The_splinters_stay_whole_until_the_last_twelve_ticks_and_are_gone_after_sixty()
    {
        Assert.Equal(1f, ChestShatter.Pose(3, 0, 0).Visible);
        Assert.Equal(1f, ChestShatter.Pose(3, 0, 48).Visible);
        Assert.Equal(0.5f, ChestShatter.Pose(3, 0, 54).Visible, 0.001f);
        Assert.Equal(0f, ChestShatter.Pose(3, 0, 60).Visible);
    }

    [Fact]
    public void A_pose_is_a_pure_function_and_chests_differ()
    {
        Assert.Equal(ChestShatter.Pose(5, 4, 20), ChestShatter.Pose(5, 4, 20));
        Assert.NotEqual(ChestShatter.Pose(5, 4, 20), ChestShatter.Pose(6, 4, 20));
    }
}
