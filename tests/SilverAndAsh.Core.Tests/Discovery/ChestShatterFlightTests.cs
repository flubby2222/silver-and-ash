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

    [Theory]
    [InlineData(7, 3, 20f, 0.10854213f, 0.16333482f, -0.016809221f, 0.8065755f)]
    [InlineData(7, 3, 45f, 0.24421978f, 0.26750335f, -0.037820745f, 1.8147948f)]
    [InlineData(123, 8, 20f, 0.16386002f, 0.1560783f, -0.056191143f, -0.3859375f)]
    [InlineData(123, 8, 45f, 0.36868507f, 0.25117618f, -0.12643006f, -0.8683593f)]
    [InlineData(0, 0, 20f, 0.14323293f, 0.11169661f, -0.091175586f, -0.27760416f)]
    [InlineData(0, 0, 45f, 0.3222741f, 0.15131736f, -0.20514506f, -0.62460935f)]
    public void A_chest_always_throws_its_fragments_the_same_way_these_are_the_poses_seen_in_the_first_version(
        int seed, int index, float age, float x, float y, float z, float spin)
    {
        var pose = ChestShatter.Pose(seed, index, age, new Vector3(0.3f, 0.1f, -0.2f));

        Assert.Equal(x, pose.Offset.X, 0.0001f);
        Assert.Equal(y, pose.Offset.Y, 0.0001f);
        Assert.Equal(z, pose.Offset.Z, 0.0001f);
        Assert.Equal(spin, pose.Spin, 0.0001f);
    }

    [Theory]
    [InlineData(7, 3, 0.14410824f, -0.6158376f, -0.7745818f)]
    [InlineData(123, 8, -0.20554698f, 0.8153363f, 0.5412737f)]
    [InlineData(0, 0, 0.43836328f, -0.059776813f, 0.89680785f)]
    public void The_spin_axes_of_the_first_version_stay_the_same(int seed, int index, float x, float y, float z)
    {
        var axis = ChestShatter.SpinAxis(seed, index);

        Assert.Equal(x, axis.X, 0.0001f);
        Assert.Equal(y, axis.Y, 0.0001f);
        Assert.Equal(z, axis.Z, 0.0001f);
    }
}
