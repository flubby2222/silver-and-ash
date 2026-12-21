using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Discovery;

/// <summary>
/// Issue #1312, Stryker round: the flight of a fragment, read at the ticks the game really draws it (60 ticks a second, ages 0 to
/// 59). The checks use how the flight is built - straight out at a fixed speed, bending down only after the delay - not a copy of it.
/// </summary>
public class ChestShatterFlightTests
{
    private static readonly Vector3 Away = new(0.3f, 0f, -0.2f);

    public static TheoryData<int, int> Fragments
    {
        get
        {
            var data = new TheoryData<int, int>();
            foreach (var seed in new[] { 0, 1, 7, 123 })
            {
                for (var index = 0; index < ChestShatter.ShardCount; index++)
                {
                    data.Add(seed, index);
                }
            }

            return data;
        }
    }

    [Fact]
    public void A_fragment_lives_from_its_first_tick_to_its_last_and_not_before_or_after()
    {
        Assert.False(ChestShatter.IsAlive(-1));
        Assert.True(ChestShatter.IsAlive(0));
        Assert.True(ChestShatter.IsAlive(ChestShatter.ShardLife - 1));
        Assert.False(ChestShatter.IsAlive(ChestShatter.ShardLife));
        Assert.True(ChestShatter.IsFlashing(ChestShatter.FlashTicks - 1));
    }

    [Theory]
    [MemberData(nameof(Fragments))]
    public void Before_the_fall_delay_a_fragment_flies_in_a_straight_line_at_its_own_speed(int seed, int index)
    {
        var half = ChestShatter.Pose(seed, index, 9f, Away).Offset;
        var full = ChestShatter.Pose(seed, index, 18f, Away).Offset;

        // 18 ticks are 0.3 s: exactly the delay, so nothing has fallen yet and the flight is a straight line.
        Assert.Equal(full.X / 2f, half.X, 0.0001f);
        Assert.Equal(full.Y / 2f, half.Y, 0.0001f);
        Assert.Equal(full.Z / 2f, half.Z, 0.0001f);
        var speed = full.Length() / ChestShatter.FallDelay;
        Assert.InRange(speed, ChestShatter.Speed * 0.7f, ChestShatter.Speed * 1.3f);
        Assert.True(full.Y > 0f, "a fragment starts upwards");
    }

    [Theory]
    [MemberData(nameof(Fragments))]
    public void After_the_delay_it_falls_by_half_g_t_squared_below_the_straight_line(int seed, int index)
    {
        var straightPerSecond = ChestShatter.Pose(seed, index, 18f, Away).Offset / ChestShatter.FallDelay;
        foreach (var age in new[] { 30f, 45f, 59f })
        {
            var seconds = age / 60f;
            var fallen = seconds - ChestShatter.FallDelay;
            var expected = straightPerSecond * seconds - new Vector3(0f, 0.5f * ChestShatter.Gravity * fallen * fallen, 0f);

            var offset = ChestShatter.Pose(seed, index, age, Away).Offset;

            Assert.Equal(expected.X, offset.X, 0.0005f);
            Assert.Equal(expected.Y, offset.Y, 0.0005f);
            Assert.Equal(expected.Z, offset.Z, 0.0005f);
        }
    }

    [Theory]
    [MemberData(nameof(Fragments))]
    public void The_spin_grows_evenly_with_time_and_never_beyond_the_fastest_turn(int seed, int index)
    {
        var half = ChestShatter.Pose(seed, index, 30f, Away).Spin;
        var full = ChestShatter.Pose(seed, index, 60f, Away).Spin;

        Assert.Equal(full / 2f, half, 0.0001f);
        Assert.True(MathF.Abs(full) <= ChestShatter.MaxSpin + 0.0001f);
        Assert.Equal(0f, ChestShatter.Pose(seed, index, 0f, Away).Spin);
    }

    [Fact]
    public void The_fragments_of_one_chest_turn_at_different_speeds_and_different_ways()
    {
        var spins = Enumerable.Range(0, ChestShatter.ShardCount).Select(index => ChestShatter.Pose(5, index, 60f, Away).Spin).ToList();

        Assert.True(spins.Distinct().Count() >= 8);
        Assert.Contains(spins, spin => spin > 0f);
        Assert.Contains(spins, spin => spin < 0f);
    }

    [Fact]
    public void Visibility_stays_one_until_the_dissolving_and_falls_evenly_to_zero()
    {
        var start = ChestShatter.ShardLife - ChestShatter.DissolveTicks;

        Assert.Equal(1f, ChestShatter.Pose(1, 0, 0f, Away).Visible);
        Assert.Equal(1f, ChestShatter.Pose(1, 0, start, Away).Visible, 0.0001f);
        Assert.Equal(0.5f, ChestShatter.Pose(1, 0, start + (ChestShatter.DissolveTicks / 2f), Away).Visible, 0.0001f);
        Assert.Equal(0f, ChestShatter.Pose(1, 0, ChestShatter.ShardLife, Away).Visible, 0.0001f);
    }

    [Fact]
    public void A_fragment_that_is_not_born_yet_stays_on_the_piece()
    {
        var before = ChestShatter.Pose(3, 2, -5f, Away);

        Assert.Equal(Vector3.Zero, before.Offset);
        Assert.Equal(0f, before.Spin);
    }

    [Theory]
    [MemberData(nameof(Fragments))]
    public void The_spin_axis_is_a_unit_vector_and_depends_on_the_fragment(int seed, int index)
    {
        var axis = ChestShatter.SpinAxis(seed, index);

        Assert.Equal(1f, axis.Length(), 0.0001f);
        Assert.NotEqual(axis, ChestShatter.SpinAxis(seed, (index + 1) % ChestShatter.ShardCount));
    }

    [Fact]
    public void A_fragment_pushed_to_one_side_flies_that_way_and_the_other_side_the_other_way()
    {
        var right = ChestShatter.Pose(4, 0, 18f, new Vector3(1f, 0f, 0f)).Offset;
        var left = ChestShatter.Pose(4, 0, 18f, new Vector3(-1f, 0f, 0f)).Offset;

        Assert.True(right.X > left.X);
    }

    // The flight is pinned by its formula, fed with the very same hash numbers the code draws: the hash (a sine times 43758) differs in the
    // last digits from one platform to the other, so fixed result numbers would not hold everywhere, but the way the numbers are used does.
    [Theory]
    [InlineData(7, 3, 20f)]
    [InlineData(7, 3, 45f)]
    [InlineData(123, 8, 20f)]
    [InlineData(123, 8, 45f)]
    [InlineData(0, 0, 20f)]
    [InlineData(0, 0, 45f)]
    public void A_fragment_flies_by_the_formula_of_its_hash_numbers(int seed, int index, float age)
    {
        var away = new Vector3(0.3f, 0.1f, -0.2f);
        float H(int offset) => ChestReveal.Hash(index + offset, seed);
        var jitter = new Vector3((H(0) * 2f) - 1f, H(20), (H(80) * 2f) - 1f);
        var direction = Vector3.Normalize((Vector3.Normalize(away) * 0.8f) + (jitter * 0.4f) + new Vector3(0f, 0.3f, 0f));
        var speed = 0.8f * (0.7f + (0.6f * H(40)));
        var seconds = age / 60f;
        var falling = seconds - 0.3f;
        var expected = (direction * speed * seconds) - new Vector3(0f, 0.5f * falling * falling, 0f);

        var pose = ChestShatter.Pose(seed, index, age, away);

        Assert.Equal(expected.X, pose.Offset.X, 0.00001f);
        Assert.Equal(expected.Y, pose.Offset.Y, 0.00001f);
        Assert.Equal(expected.Z, pose.Offset.Z, 0.00001f);
        Assert.Equal(2.6f * ((H(60) * 2f) - 1f) * seconds, pose.Spin, 0.00001f);
    }

    [Theory]
    [InlineData(7, 3)]
    [InlineData(123, 8)]
    [InlineData(0, 0)]
    public void The_spin_axis_is_the_normalised_vector_of_three_hash_numbers(int seed, int index)
    {
        var expected = Vector3.Normalize(new Vector3(
            ChestReveal.Hash(index + 100, seed) - 0.5f, ChestReveal.Hash(index + 120, seed) - 0.5f, ChestReveal.Hash(index + 140, seed) - 0.5f));

        var axis = ChestShatter.SpinAxis(seed, index);

        Assert.Equal(expected.X, axis.X, 0.00001f);
        Assert.Equal(expected.Y, axis.Y, 0.00001f);
        Assert.Equal(expected.Z, axis.Z, 0.00001f);
    }
}
