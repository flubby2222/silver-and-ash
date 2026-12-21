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
    public void Each_fragment_starts_where_it_lay_flies_away_from_the_middle_and_only_later_falls()
    {
        var away = new System.Numerics.Vector3(1f, 0f, 0f);
        var start = ChestShatter.Pose(3, 0, 0, away);
        var early = ChestShatter.Pose(3, 0, 10, away);
        var late = ChestShatter.Pose(3, 0, 50, away);

        Assert.Equal(System.Numerics.Vector3.Zero, start.Offset);
        Assert.Equal(0f, start.Spin);
        Assert.True(early.Offset.X > 0f, "the fragment must fly away from the middle");
        Assert.True(early.Offset.Y > 0f, "before it falls it only flies away, and up");
        Assert.True(late.Offset.X > early.Offset.X);
    }

    [Theory]
    [InlineData(1f, 0f, 0f)]
    [InlineData(-1f, 0f, 0f)]
    [InlineData(0f, 1f, 0f)]
    [InlineData(0f, 0f, 0f)]
    public void Every_fragment_leaves_its_side_even_the_one_in_the_middle(float x, float y, float z)
    {
        var away = new System.Numerics.Vector3(x, y, z);
        var seeds = Enumerable.Range(0, 20).Select(seed => ChestShatter.Pose(seed, 4, 20, away).Offset).ToList();

        Assert.All(seeds, offset => Assert.True(offset.Length() > 0.05f));
        if (away != System.Numerics.Vector3.Zero)
        {
            Assert.All(seeds, offset => Assert.True(System.Numerics.Vector3.Dot(offset, away) > 0f, "away from the middle"));
        }
    }

    [Fact]
    public void The_fall_starts_after_the_delay_so_a_flight_straight_up_bends_over_only_later()
    {
        var up = new System.Numerics.Vector3(0f, 1f, 0f);
        float Y(float age) => ChestShatter.Pose(3, 2, age, up).Offset.Y;

        // Before 15 ticks (0.25 s) the height grows evenly with the age; after it the growth slows down.
        Assert.Equal(Y(10) - Y(5), Y(5) - Y(0), 0.0001f);
        Assert.True((Y(50) - Y(40)) < (Y(10) - Y(0)));
        Assert.True(Y(60) < Y(40) + 0.5f);
    }

    [Fact]
    public void The_splinters_stay_whole_until_the_last_twelve_ticks_and_are_gone_after_sixty()
    {
        Assert.Equal(1f, ChestShatter.Pose(3, 0, 0, default).Visible);
        Assert.Equal(1f, ChestShatter.Pose(3, 0, 48, default).Visible);
        Assert.Equal(0.5f, ChestShatter.Pose(3, 0, 54, default).Visible, 0.001f);
        Assert.Equal(0f, ChestShatter.Pose(3, 0, 60, default).Visible);
    }

    [Fact]
    public void A_pose_is_a_pure_function_and_chests_differ()
    {
        Assert.Equal(ChestShatter.Pose(5, 4, 20, default), ChestShatter.Pose(5, 4, 20, default));
        Assert.NotEqual(ChestShatter.Pose(5, 4, 20, default), ChestShatter.Pose(6, 4, 20, default));
    }
}
