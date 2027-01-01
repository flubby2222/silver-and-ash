namespace SilverAndAsh.Core;

/// <summary>
/// Turns real elapsed time (which varies from frame to frame) into a whole number of
/// fixed simulation ticks. Leftover time that is shorter than one tick is kept for the next frame,
/// so no time is lost and the simulation runs at exactly <see cref="SimulationClock.TicksPerSecond"/>.
/// </summary>
public sealed class TickAccumulator
{
    /// <summary>
    /// Upper limit of ticks per frame. If the game freezes for a moment (e.g. the window is dragged),
    /// we do not try to catch up on all the missed time at once - that would make the next frame
    /// even slower ("spiral of death"). The game simply runs a little slower for that moment.
    /// </summary>
    public const int MaxTicksPerFrame = 5;

    private readonly double _speed;
    // Kept in whole and part ticks (not seconds) and in double, so that subtracting a tick is exact and a long run does not drift.
    private double _leftoverTicks;
    // The leftover the picture stands at while it stands (the pause menu, issue #1851); null while it moves.
    private double? _standingTicks;

    /// <summary>
    /// <paramref name="speed"/> is how many times faster than real time the game runs (<c>--speed</c>, issue #1032): one real
    /// second collects <paramref name="speed"/> seconds of game time. A tick is as long as ever; there are just more of them.
    /// </summary>
    public TickAccumulator(float speed = 1f)
    {
        if (!float.IsFinite(speed) || speed <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(speed), speed, "Speed must be a finite number above zero.");
        }

        _speed = speed;
    }

    /// <summary>Time that has been collected but is not yet enough for a whole tick.</summary>
    public float LeftoverSeconds => (float)(_leftoverTicks * SimulationClock.SecondsPerTick);

    /// <summary>
    /// How far the current moment is between the last tick and the next one: 0 = exactly at the last tick,
    /// almost 1 = just before the next. Used to blend positions for smooth drawing (interpolation). While the picture stands
    /// (<see cref="Advance"/>) it stays where it was.
    /// </summary>
    public float Alpha => (float)Math.Clamp(_standingTicks ?? _leftoverTicks, 0d, 1d);

    /// <summary>
    /// Adds the real time of one frame and returns how many simulation ticks should run now.
    /// <para>
    /// With <paramref name="pictureStands"/> (the pause menu, issue #1851) ticks are still counted, so the pause reaches the
    /// world as input, but <see cref="Alpha"/> stays where it stood; the first frame without it goes on from that moment.
    /// </para>
    /// </summary>
    public int Advance(float elapsedSeconds, bool pictureStands = false)
    {
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsedSeconds), elapsedSeconds, "Elapsed time must be a finite, non-negative number.");
        }

        if (pictureStands)
        {
            _standingTicks ??= _leftoverTicks;
        }
        else if (_standingTicks is { } stoodAt)
        {
            _leftoverTicks = stoodAt;
            _standingTicks = null;
        }

        _leftoverTicks += elapsedSeconds * _speed * SimulationClock.TicksPerSecond;

        var ticks = 0;
        while (_leftoverTicks >= 1d && ticks < MaxTicksPerFrame)
        {
            _leftoverTicks -= 1d;
            ticks++;
        }

        if (ticks == MaxTicksPerFrame)
        {
            // Drop whatever we could not catch up on.
            _leftoverTicks = Math.Min(_leftoverTicks, 1d);
        }

        return ticks;
    }
}
