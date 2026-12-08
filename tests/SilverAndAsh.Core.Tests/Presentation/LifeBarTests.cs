using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The arithmetic of the growing life bar (issue #435): length, fill and tick marks, without the HUD.</summary>
public class LifeBarTests
{
    private const int Cap = 8;
    private const int Longest = 320;

    private static int Step => Balance.Default.Boons.Health;

    [Fact]
    public void The_bar_is_as_long_as_the_highest_health()
    {
        var start = LifeBar.Shape(Balance.Default.Player.MaxHealth, 1f, Step, Cap, Longest);
        var grown = LifeBar.Shape(Balance.Default.Player.MaxHealth + Step, 1f, Step, Cap, Longest);

        Assert.Equal(Balance.Default.Player.MaxHealth, start.Length);
        Assert.Equal(start.Length + Step, grown.Length);
    }

    [Theory]
    [InlineData(1000, Longest)]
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

        Assert.Equal(100 - Cap, shape.Filled);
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

        Assert.Equal(Cap + ((100 - (2 * Cap)) / 2), shape.Filled);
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

    private static int Inner(int maxLife) => maxLife - (2 * Cap);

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
    [InlineData(100, new[] { 8 + 21, 8 + 42, 8 + 63 })]  // inside 84 columns for 100 points: 21 columns per 25 points
    [InlineData(235, new[] { 31, 55, 78, 101, 124, 148, 171, 194, 218 })]  // 8 + round(25 * k * 219 / 235)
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
        // Fixed columns, not compared with the constant: 100 and 200 points of 235 (inside 219 columns) are columns 101 and 194.
        var shape = LifeBar.Shape(235, 1f, Tick, Cap, Longest);

        Assert.Equal(new[] { 101, 194 }, shape.Ticks.Where(tick => tick.IsLong).Select(tick => tick.X));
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
        // 1000 points over the longest bar (inside 304 columns): 999 points round to column 304, which is the cap.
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
}
