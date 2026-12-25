using SilverAndAsh.Core.Showroom;

namespace SilverAndAsh.Core.Tests.Showroom;

public class ShowroomDoorCycleTests
{
    private const int Hold = ShowroomDoorCycle.HoldTicks;
    private const int Bolt = ShowroomDoorCycle.BoltTicks;
    private const int Swing = ShowroomDoorCycle.SwingTicks;

    [Fact]
    public void A_loop_is_shut_the_bolt_the_swing_open_and_back()
    {
        Assert.Equal((0f, 0f), ShowroomDoorCycle.At(0));
        Assert.Equal((0f, 0f), ShowroomDoorCycle.At(Hold));
        Assert.Equal((0.5f, 0f), ShowroomDoorCycle.At(Hold + (Bolt / 2)));
        Assert.Equal((1f, 0f), ShowroomDoorCycle.At(Hold + Bolt));
        Assert.Equal((1f, 0.5f), ShowroomDoorCycle.At(Hold + Bolt + (Swing / 2)));
        for (var t = 0; t <= Hold; t++)
        {
            Assert.Equal((1f, 1f), ShowroomDoorCycle.At(Hold + Bolt + Swing + t));
        }

        Assert.Equal((1f, 0.5f), ShowroomDoorCycle.At((2 * Hold) + Bolt + Swing + (Swing / 2)));
        Assert.Equal((0.5f, 0f), ShowroomDoorCycle.At((2 * Hold) + Bolt + (2 * Swing) + (Bolt / 2)));
        Assert.Equal((0f, 0f), ShowroomDoorCycle.At(ShowroomDoorCycle.Length));
    }

    [Fact]
    public void The_loop_repeats_never_jumps_and_never_swings_a_bolted_door()
    {
        for (var t = 0; t < ShowroomDoorCycle.Length; t++)
        {
            var (unlocked, open) = ShowroomDoorCycle.At(t);
            var (nextUnlocked, nextOpen) = ShowroomDoorCycle.At(t + 1);
            Assert.Equal((unlocked, open), ShowroomDoorCycle.At(t + ShowroomDoorCycle.Length));
            Assert.True(MathF.Abs(nextUnlocked - unlocked) <= (1f / Bolt) + 0.0001f && MathF.Abs(nextOpen - open) <= (1f / Swing) + 0.0001f, $"A jump after tick {t}.");
            Assert.True(open == 0f || unlocked == 1f, $"Tick {t}: the leaves are {open} open, the bolt only {unlocked} back.");
        }
    }
}
