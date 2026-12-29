namespace SilverAndAsh.Core.Showroom;

/// <summary>
/// The loop of the showroom's exhibit doors (issue #1574): shut, the bolt goes back, the leaves swing open, open - and
/// the same way back, counted from the world's first tick. Only the showroom loops; none of these doors is in the game.
/// </summary>
public static class ShowroomDoorCycle
{
    /// <summary>Ticks a door rests shut and rests open, 1.5 s each.</summary>
    public const int HoldTicks = 90;

    /// <summary>Ticks the bolt takes, there and back.</summary>
    public const int BoltTicks = 30;

    /// <summary>Ticks the leaves take, there and back.</summary>
    public const int SwingTicks = 60;

    /// <summary>Ticks of one whole loop.</summary>
    public const int Length = 2 * (HoldTicks + BoltTicks + SwingTicks);

    /// <summary>How far the bolt is back and the leaves are open (both 0..1) after <paramref name="worldTicks"/> ticks of the world.</summary>
    public static (float Unlocked, float Open) At(long worldTicks)
    {
        var tick = (int)(((worldTicks % Length) + Length) % Length);

        // The way back is the way there, mirrored around the middle of the open rest.
        const int turn = HoldTicks + BoltTicks + SwingTicks + (HoldTicks / 2);
        var there = tick <= turn ? tick : (2 * turn) - tick;
        return (Math.Clamp((there - HoldTicks) / (float)BoltTicks, 0f, 1f), Math.Clamp((there - HoldTicks - BoltTicks) / (float)SwingTicks, 0f, 1f));
    }
}
