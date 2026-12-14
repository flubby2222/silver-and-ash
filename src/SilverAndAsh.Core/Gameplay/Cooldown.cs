namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The waiting time after an attack before the same weapon can be used again ("cooldown").
/// Counted in whole ticks, like the stamina - whole numbers never end at 0.00001 instead of 0.
/// </summary>
public sealed class Cooldown
{
    /// <summary>Creates a cooldown that lasts <paramref name="seconds"/> after each use.</summary>
    public Cooldown(float seconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(seconds);
        DurationTicks = SimulationClock.SecondsToTicks(seconds);
    }

    /// <summary>How long the cooldown lasts, in ticks.</summary>
    public int DurationTicks { get; }

    private int _ticksLeft;

    // The length of the wait that is running now - shorter than DurationTicks after a faster use.
    private int _startedTicks = 1;

    /// <summary>True when the weapon can be used.</summary>
    public bool IsReady => _ticksLeft == 0;

    /// <summary>How much of the waiting time is left: 1 = just used, 0 = ready. For the HUD.</summary>
    public float RemainingFraction => (float)_ticksLeft / _startedTicks;

    /// <summary>Seconds left until the weapon is ready again (0 = ready).</summary>
    public float RemainingSeconds => _ticksLeft * SimulationClock.SecondsPerTick;

    /// <summary>
    /// Starts the cooldown if the weapon is ready - <paramref name="speed"/> times as fast as normal (2 = half the wait,
    /// e.g. with consecrated ammunition). Returns false (and changes nothing) if it is not ready.
    /// </summary>
    public bool TryUse(float speed = 1f)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(speed);
        if (!IsReady)
        {
            return false;
        }

        _startedTicks = Math.Max(1, (int)MathF.Round(DurationTicks / speed));
        _ticksLeft = _startedTicks;
        return true;
    }

    /// <summary>
    /// Lets the wait end after <paramref name="ticks"/> more ticks at the latest (issue #1025: a dodge or dash breaks off
    /// the recovery of a swing). A wait that ends sooner anyway stays as it is; 0 makes the weapon ready at once.
    /// </summary>
    public void EndWithin(int ticks)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        _ticksLeft = Math.Min(_ticksLeft, ticks);
    }

    /// <summary>
    /// The weapon is put away (issue #1146): the wait only runs in the hand, so what is left now is settled for the
    /// next draw. If no more than <paramref name="bufferShare"/> of the wait is left, it counts as over (ready);
    /// otherwise it starts again from the full length when the weapon is drawn. A ready weapon stays ready.
    /// </summary>
    public void PutAway(float bufferShare)
    {
        if (IsReady)
        {
            return;
        }

        _ticksLeft = RemainingFraction <= bufferShare ? 0 : _startedTicks;
    }

    /// <summary>Advances by one simulation tick.</summary>
    public void Tick()
    {
        if (_ticksLeft > 0)
        {
            _ticksLeft--;
        }
    }
}
