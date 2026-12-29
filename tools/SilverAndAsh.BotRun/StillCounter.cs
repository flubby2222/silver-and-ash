using System.Numerics;

namespace SilverAndAsh.BotRun;

/// <summary>
/// Counts for how many ticks at a stretch a flier hangs still (issue #1694): on the ground plane it stays within a hand's
/// breadth of one spot. Rising and sinking there does not count as moving, nor does trembling on the spot. A bite ends the
/// stretch: a bat in a niche right beside the player dives from one spot again and again, with a teleporter or without.
/// </summary>
internal sealed class StillCounter(Vector3 start)
{
    private const float HandsBreadth = 0.1f;

    private Vector3 _spot = start;
    private int _ticks;

    /// <summary>The longest stretch so far, in ticks.</summary>
    public int Longest { get; private set; }

    /// <summary>Takes in where the flier is now, and whether it bit just now.</summary>
    public void Step(Vector3 position, bool bit = false)
    {
        if (bit || Play.Distance(position, _spot) > HandsBreadth)
        {
            _spot = position;
            _ticks = 0;
            return;
        }

        _ticks++;
        Longest = Math.Max(Longest, _ticks);
    }
}
