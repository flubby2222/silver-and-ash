using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The arithmetic of the growing life bar (issue #435): length, fill and tick marks, without the HUD.</summary>
public class LifeBarTests
{
    private const int Cap = 8;
    private const int Longest = 320;

    private static int Step => Balance.Default.Boons.Health;

    /// <summary>A longest length far above the curve, so a test of the curve itself never meets the clamp.</summary>
    private const int Unclamped = 10_000;

    private static int LengthAt(int maxLife) => LifeBar.Length(maxLife, Cap, LifeBar.LongestLength);

    [Fact]
    public void The_bar_has_the_reference_length_at_the_reference_health_and_grows_with_every_upgrade()
    {
        Assert.Equal(LifeBar.ReferenceLength, LengthAt(LifeBar.ReferenceLife));
        Assert.Equal(LifeBar.ReferenceLength, LifeBar.Shape(LifeBar.ReferenceLife, 1f, Step, Cap, Longest).Length);

        var max = Balance.Default.Player.MaxHealth;
        for (; max + Step <= Balance.Default.Boons.HealthCap; max += Step)
        {
            Assert.True(LengthAt(max + Step) > LengthAt(max), $"The bar must grow from {max} to {max + Step}.");
        }
    }

    [Fact]
    public void Every_upgrade_lengthens_the_bar_less_than_the_one_before_issue_973()
    {
        var steps = new List<int>();
        for (var max = Balance.Default.Player.MaxHealth; max + Step <= Balance.Default.Boons.HealthCap; max += Step)
        {
            steps.Add(LifeBar.Length(max + Step, Cap, Unclamped) - LifeBar.Length(max, Cap, Unclamped));
        }

        // The rounding to whole columns blurs single steps by a column (6, 5, 6, 5 ...), so blocks of three upgrades are compared.
        var blocks = new List<int>();
        for (var i = 0; i + 3 <= steps.Count; i += 3)
        {
            blocks.Add(steps.Skip(i).Take(3).Sum());
        }

        for (var i = 1; i < blocks.Count; i++)
        {
            Assert.True(blocks[i] <= blocks[i - 1], $"Block {i + 1} grew by {blocks[i]}, block {i} by {blocks[i - 1]}.");
        }

        Assert.True(blocks[0] > blocks[^1], "The first upgrades must lengthen the bar more than the last ones.");
        Assert.True(steps[0] > steps[^1], "The first upgrade must lengthen the bar more than the last one.");
    }

    [Fact]
    public void The_bar_never_exceeds_the_longest_length_not_even_at_the_highest_reachable_maximum_issue_973()
    {
        Assert.True(LengthAt(Balance.Default.Boons.HealthCap) <= LifeBar.LongestLength);
        Assert.True(LengthAt(Balance.Default.Boons.HealthCap) > LengthAt(Balance.Default.Boons.HealthCap - Step), "The last upgrade must still show.");
        Assert.Equal(LifeBar.LongestLength, LengthAt(100_000));
        Assert.Equal(204, LengthAt(100_000)); // the rule of issue #1630: at most 204 columns
        for (var max = 1; max <= 2000; max++)
        {
            Assert.InRange(LengthAt(max), (2 * Cap) + 1, LifeBar.LongestLength);
        }
    }

    [Theory]
    [InlineData(2000, Longest)] // the curve of issue #1630 reaches 320 columns only above 1000 points
    [InlineData(0, (2 * Cap) + 1)]
    [InlineData(-5, (2 * Cap) + 1)]
    public void The_length_stays_between_the_two_caps_and_the_longest_part(int maxLife, int length)
    {
        Assert.Equal(length, LifeBar.Shape(maxLife, 1f, Step, Cap, Longest).Length);
    }

    [Fact]
    public void Full_life_fills_the_bar_up_to_the_cap_and_the_cap_too()
    {
        var shape = LifeBar.Shape(100, 1f, Step, Cap, Longest);

        Assert.Equal(144 - Cap, shape.Filled); // 144 columns long at 100 points (issue #1630)
        Assert.True(shape.IsFull);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    public void No_life_fills_nothing(float life)
    {
        var shape = LifeBar.Shape(100, life, Step, Cap, Longest);

        Assert.Equal(0, shape.Filled);
        Assert.False(shape.IsFull);
        Assert.DoesNotContain(shape.Ticks, tick => tick.IsOverFill);
    }

    [Fact]
    public void Half_life_fills_from_the_left_cap_half_the_inside_and_leaves_the_right_cap_empty()
    {
        var shape = LifeBar.Shape(100, 0.5f, Step, Cap, Longest);

        Assert.Equal(Cap + ((144 - (2 * Cap)) / 2), shape.Filled);
        Assert.False(shape.IsFull);
    }

    [Fact]
    public void More_than_full_counts_as_full()
    {
        var full = LifeBar.Shape(100, 1f, Step, Cap, Longest);
        var over = LifeBar.Shape(100, 3f, Step, Cap, Longest);

        Assert.Equal((full.Length, full.Filled, full.IsFull), (over.Length, over.Filled, over.IsFull));
        Assert.Equal(full.Ticks, over.Ticks);
    }

    private const int Tick = LifeBar.HealthPerTick;

    private static int Inner(int maxLife) => LengthAt(maxLife) - (2 * Cap);

    private static List<int> TickHealths(int maxLife)
    {
        var shape = LifeBar.Shape(maxLife, 0.5f, Tick, Cap, Longest);
        // The health each tick stands for: its column back through the fill's scale (inside columns stand for maxLife).
        return shape.Ticks.Select(tick => (int)MathF.Round((tick.X - Cap) * (float)maxLife / Inner(maxLife) / Tick) * Tick).ToList();
    }

    [Fact]
    public void One_tick_stands_for_twenty_five_points_of_health()
    {
        // The value is stated in the issue (#972); this pins it so a changed constant turns the test red.
        Assert.Equal(25, LifeBar.HealthPerTick);
    }

    [Theory]
    [InlineData(100, new[] { 25, 50, 75 })]
    [InlineData(105, new[] { 25, 50, 75, 100 })]
    [InlineData(235, new[] { 25, 50, 75, 100, 125, 150, 175, 200, 225 })]
    [InlineData(25, new int[0])]
    public void A_tick_at_every_twenty_five_points_below_the_highest_health(int maxLife, int[] healths)
    {
        Assert.Equal(healths, TickHealths(maxLife));
    }

    [Theory]
    [InlineData(100, new[] { 8 + 32, 8 + 64, 8 + 96 })]  // inside 128 columns for 100 points: 32 columns per 25 points (issue #1630)
    [InlineData(235, new[] { 28, 48, 68, 88, 108, 128, 148, 168, 188 })]  // bar 204 long (issues #973, #1630), inside 188 columns: 8 + round(25 * k * 188 / 235)
    public void The_ticks_stand_where_the_fill_reaches_that_health(int maxLife, int[] columns)
    {
        Assert.Equal(columns, LifeBar.Shape(maxLife, 1f, Tick, Cap, Longest).Ticks.Select(tick => tick.X));
    }

    [Fact]
    public void A_higher_maximum_adds_ticks_and_keeps_the_value_of_each()
    {
        var before = TickHealths(Balance.Default.Player.MaxHealth);
        var after = TickHealths(Balance.Default.Player.MaxHealth + (3 * Balance.Default.Boons.Health));

        Assert.True(after.Count > before.Count, "The bigger maximum must bring a tick more.");
        Assert.Equal(before, after.Take(before.Count));
        Assert.Equal(Tick, after[1] - after[0]);
    }

    [Fact]
    public void Every_fourth_tick_is_long_and_ticks_over_the_fill_are_dark()
    {
        var shape = LifeBar.Shape(Balance.Default.Boons.HealthCap, 0.5f, Tick, Cap, Longest);

        Assert.NotEmpty(shape.Ticks);
        for (var i = 0; i < shape.Ticks.Count; i++)
        {
            var tick = shape.Ticks[i];
            Assert.Equal((i + 1) % LifeBar.LongTickEvery == 0, tick.IsLong);
            Assert.Equal(tick.X < shape.Filled, tick.IsOverFill);
        }

        Assert.Contains(shape.Ticks, tick => tick.IsLong);
        Assert.True(shape.Ticks[^1].X < shape.Length - Cap);
        Assert.Contains(shape.Ticks, tick => tick.IsOverFill);
        Assert.Contains(shape.Ticks, tick => !tick.IsOverFill);
    }

    [Fact]
    public void The_long_ticks_stand_at_every_hundred_points()
    {
        // Fixed columns, not compared with the constant: 100 and 200 points of 235 (bar 204 long, inside 188 columns) are columns 88 and 168.
        var shape = LifeBar.Shape(235, 1f, Tick, Cap, Longest);

        Assert.Equal(new[] { 88, 168 }, shape.Ticks.Where(tick => tick.IsLong).Select(tick => tick.X));
    }

    [Fact]
    public void For_every_reachable_maximum_the_fill_edge_at_k_times_25_points_lies_on_tick_k()
    {
        for (var maxLife = Balance.Default.Player.MaxHealth; maxLife <= Balance.Default.Boons.HealthCap; maxLife += 5)
        {
            var ticks = LifeBar.Shape(maxLife, 1f, Tick, Cap, Longest).Ticks;
            Assert.Equal((maxLife - 1) / Tick, ticks.Count);
            for (var k = 1; k <= ticks.Count; k++)
            {
                // The real fill with exactly k * 25 points left: its edge is the tick's column.
                var filled = LifeBar.Shape(maxLife, k * Tick / (float)maxLife, Tick, Cap, Longest).Filled;
                Assert.True(filled == ticks[k - 1].X, $"max {maxLife}, tick {k}: fill edge {filled}, tick {ticks[k - 1].X}");
            }
        }
    }

    [Fact]
    public void A_tick_that_rounds_onto_the_right_cap_is_left_out()
    {
        // 1000 points over a bar 306 long (inside 290 columns): 999 points round to column 290, which is the cap.
        Assert.Empty(LifeBar.Shape(1000, 1f, 999, Cap, Longest).Ticks);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Without_a_step_there_are_no_ticks(int lifePerTick)
    {
        Assert.Empty(LifeBar.Shape(100, 1f, lifePerTick, Cap, Longest).Ticks);
    }

    [Theory]
    [InlineData(0, Longest)]
    [InlineData(-1, Longest)]
    [InlineData(Cap, 2 * Cap)]
    public void Caps_without_width_or_a_bar_without_room_between_its_caps_are_refused(int capWidth, int longest)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LifeBar.Shape(100, 1f, Step, capWidth, longest));
    }
    [Fact]
    public void A_rivet_stands_under_the_tick_half_way_between_two_long_ones_issue_1058()
    {
        // 235 points: long ticks at 100 and 200 (columns 88 and 168); the rivets at 50 and 150 stand on the ticks of those points.
        var shape = LifeBar.Shape(235, 1f, Tick, Cap, Longest);

        Assert.Equal(new[] { 48, 128 }, shape.Rivets);
        foreach (var column in shape.Rivets)
        {
            Assert.Contains(shape.Ticks, tick => tick.X == column && !tick.IsLong);
        }
    }

    [Theory]
    [InlineData(50, 0)]      // 50 points: the rivet's point is the end of the bar, so none stands there
    [InlineData(60, 1)]
    [InlineData(100, 1)]
    [InlineData(150, 1)]
    [InlineData(151, 2)]
    [InlineData(250, 2)]
    public void The_rivets_follow_the_highest_health_at_50_150_points_and_so_on_issue_1058(int maxLife, int count)
    {
        Assert.Equal(count, LifeBar.Shape(maxLife, 1f, Tick, Cap, Longest).Rivets.Count);
    }

    [Fact]
    public void Every_rivet_for_every_reachable_maximum_stands_inside_the_bar_between_the_caps_issue_1058()
    {
        for (var max = Balance.Default.Player.MaxHealth; max <= Balance.Default.Boons.HealthCap; max += Step)
        {
            var shape = LifeBar.Shape(max, 1f, Tick, Cap, LifeBar.LongestLength);
            Assert.All(shape.Rivets, column => Assert.InRange(column, Cap + 1, shape.Length - Cap - 1));
            Assert.Equal(shape.Rivets.Count, shape.Rivets.Distinct().Count());
        }
    }

    [Fact]
    public void Every_rivet_stands_under_a_tick_at_every_maximum_the_health_boon_reaches_issue_489()
    {
        // The step is the one of the balance file: a balancing round that changes it must not move rivets off their ticks.
        var rivets = 0;
        for (var max = Balance.Default.Player.MaxHealth; max <= Balance.Default.Boons.HealthCap; max += Step)
        {
            var shape = LifeBar.Shape(max, 1f, Tick, Cap, LifeBar.LongestLength);
            Assert.All(shape.Rivets, column => Assert.Contains(shape.Ticks, tick => tick.X == column && !tick.IsLong));
            rivets += shape.Rivets.Count;
        }

        Assert.True(rivets > 0, "No rivet at any reachable maximum - the case would prove nothing.");
    }
}
