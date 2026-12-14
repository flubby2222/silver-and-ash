namespace SilverAndAsh.Core.Tests;

public class TickAccumulatorTests
{
    private const float OneTick = SimulationClock.SecondsPerTick;

    [Fact]
    public void Exactly_one_tick_of_time_gives_one_tick()
    {
        var accumulator = new TickAccumulator();

        Assert.Equal(1, accumulator.Advance(OneTick));
    }

    [Fact]
    public void Less_than_one_tick_is_kept_for_the_next_frame()
    {
        var accumulator = new TickAccumulator();

        Assert.Equal(0, accumulator.Advance(OneTick * 0.6f));
        Assert.Equal(1, accumulator.Advance(OneTick * 0.6f));
        Assert.Equal(OneTick * 0.2f, accumulator.LeftoverSeconds, 0.0001f);
    }

    [Fact]
    public void A_slow_frame_runs_several_ticks()
    {
        var accumulator = new TickAccumulator();

        // A 30 FPS frame lasts two ticks.
        Assert.Equal(2, accumulator.Advance(OneTick * 2.0001f));
    }

    [Fact]
    public void One_second_of_frames_at_144_fps_gives_60_ticks()
    {
        var accumulator = new TickAccumulator();
        var ticks = 0;

        for (var frame = 0; frame < 144; frame++)
        {
            ticks += accumulator.Advance(1f / 144f);
        }

        // Floating point rounding may leave the last tick in the leftover.
        Assert.InRange(ticks, 59, 60);
    }

    [Fact]
    public void A_long_freeze_is_capped_instead_of_catching_up()
    {
        var accumulator = new TickAccumulator();

        Assert.Equal(TickAccumulator.MaxTicksPerFrame, accumulator.Advance(2f));
        Assert.True(accumulator.LeftoverSeconds <= OneTick);
    }

    [Fact]
    public void After_a_freeze_the_backlog_is_dropped()
    {
        var accumulator = new TickAccumulator();
        accumulator.Advance(2f);

        // The next tiny frame must not try to catch up on the 2 seconds of the freeze.
        Assert.InRange(accumulator.Advance(0.001f), 0, 1);
    }

    [Fact]
    public void Alpha_tells_how_far_we_are_towards_the_next_tick()
    {
        var accumulator = new TickAccumulator();

        accumulator.Advance(OneTick * 1.25f);

        Assert.Equal(0.25f, accumulator.Alpha, 0.001f);
    }

    [Fact]
    public void Alpha_stays_between_zero_and_one()
    {
        var accumulator = new TickAccumulator();

        Assert.Equal(0f, accumulator.Alpha);
        accumulator.Advance(10f);
        Assert.InRange(accumulator.Alpha, 0f, 1f);
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Invalid_elapsed_time_is_rejected(float elapsedSeconds)
    {
        var accumulator = new TickAccumulator();

        Assert.Throws<ArgumentOutOfRangeException>(() => accumulator.Advance(elapsedSeconds));
    }

    // Frame lengths in 1/128 s (1, 2, 3, 2 = 1/16 s together): uneven like real frames, yet exact as floating point numbers,
    // so that "no drift" can be asked for to the very tick.
    private static readonly int[] FrameEighths = [1, 2, 3, 2];

    private static int TicksOverTenSeconds(float speed)
    {
        var accumulator = new TickAccumulator(speed);
        var ticks = 0;
        for (var frame = 0; frame < 160 * FrameEighths.Length; frame++)
        {
            ticks += accumulator.Advance(FrameEighths[frame % FrameEighths.Length] / 128f);
        }

        return ticks;
    }

    [Fact]
    public void Speed_one_gives_exactly_600_ticks_in_ten_seconds_of_uneven_frames()
    {
        Assert.Equal(10 * SimulationClock.TicksPerSecond, TicksOverTenSeconds(1f));
    }

    [Fact]
    public void Speed_one_and_a_quarter_gives_exactly_750_ticks_in_ten_seconds_of_uneven_frames()
    {
        Assert.Equal(750, TicksOverTenSeconds(1.25f));
    }

    [Fact]
    public void Half_speed_gives_300_ticks_and_double_speed_1200_in_ten_seconds()
    {
        Assert.Equal(300, TicksOverTenSeconds(0.5f));
        Assert.Equal(1200, TicksOverTenSeconds(2f));
    }

    [Fact]
    public void A_long_run_at_a_sped_up_pace_does_not_drift()
    {
        // 781 real seconds in frames of 1/128 s are 781 * 75 = 58 575 ticks at speed 1.25, to the tick.
        var accumulator = new TickAccumulator(1.25f);
        var ticks = 0;
        for (var frame = 0; frame < 781 * 128; frame++)
        {
            ticks += accumulator.Advance(1f / 128f);
        }

        Assert.Equal(58_575, ticks);
    }

    [Fact]
    public void Speed_does_not_change_how_long_a_tick_is_only_how_many_come_per_second()
    {
        var accumulator = new TickAccumulator(1.25f);

        // One real tick-length at speed 1.25 is 1.25 ticks: one tick now, a quarter in the leftover.
        Assert.Equal(1, accumulator.Advance(OneTick));
        Assert.Equal(0.25f, accumulator.Alpha, 0.001f);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void An_impossible_speed_is_rejected(float speed)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TickAccumulator(speed));
    }
}
