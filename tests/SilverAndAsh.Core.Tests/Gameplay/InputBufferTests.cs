using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>The remembered press on its own (issue #1024): window, running out, forgetting.</summary>
public class InputBufferTests
{
    private static readonly float WindowSeconds = Balance.Default.Player.AttackBufferWindow;
    private static readonly int Window = SimulationClock.SecondsToTicks(WindowSeconds);

    [Fact]
    public void The_window_is_counted_in_whole_ticks()
    {
        Assert.Equal(Window, new InputBuffer(WindowSeconds).WindowTicks);
        Assert.Equal(0, new InputBuffer(0f).WindowTicks);
    }

    [Fact]
    public void A_negative_window_is_refused()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => new InputBuffer(-0.1f));
        Assert.Equal("seconds", error.ParamName);
    }

    [Fact]
    public void Nothing_is_remembered_before_a_press()
    {
        var buffer = new InputBuffer(WindowSeconds);

        Assert.False(buffer.IsPending);
        buffer.Tick();
        Assert.False(buffer.IsPending);
    }

    [Fact]
    public void A_press_counts_for_the_window_and_not_one_tick_longer()
    {
        var buffer = new InputBuffer(WindowSeconds);
        buffer.Press();

        for (var tick = 1; tick <= Window; tick++)
        {
            buffer.Tick();
            Assert.True(buffer.IsPending, $"tick {tick}");
        }

        buffer.Tick();
        Assert.False(buffer.IsPending);

        // And it stays gone.
        for (var tick = 0; tick < 3 * Window; tick++)
        {
            buffer.Tick();
        }

        Assert.False(buffer.IsPending);
    }

    [Fact]
    public void A_window_of_zero_keeps_a_press_only_in_its_own_tick()
    {
        var buffer = new InputBuffer(0f);
        buffer.Press();
        Assert.True(buffer.IsPending);

        buffer.Tick();

        Assert.False(buffer.IsPending);
    }

    [Fact]
    public void Pressing_again_starts_the_window_anew()
    {
        var buffer = new InputBuffer(WindowSeconds);
        buffer.Press();
        for (var tick = 0; tick < Window; tick++)
        {
            buffer.Tick();
        }

        buffer.Press();
        for (var tick = 0; tick < Window; tick++)
        {
            buffer.Tick();
        }

        Assert.True(buffer.IsPending);
    }

    [Fact]
    public void Clearing_forgets_the_press()
    {
        var buffer = new InputBuffer(WindowSeconds);
        buffer.Press();

        buffer.Clear();

        Assert.False(buffer.IsPending);
    }
}
