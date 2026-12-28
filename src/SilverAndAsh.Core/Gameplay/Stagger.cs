namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The stagger of one enemy (issue #1086): a charged melee blow stops it in its tracks for a moment. While it lasts the
/// enemy does not come on and begins nothing new. An attack under way runs on, unless the blow was a counter (issue
/// #1087), which breaks it off (<see cref="IEnemy.BreakOffAttack"/>). After the stagger comes a time of grace in which only a
/// counter staggers it again, so mere charging never holds it in a loop. The enemy asks <see cref="IsActive"/>; the world decides when it starts and counts it down once a tick.
/// </summary>
public sealed class Stagger
{
    private int _ticksLeft;
    private int _graceTicksLeft;

    /// <summary>True while it staggers.</summary>
    public bool IsActive => _ticksLeft > 0;

    /// <summary>True while no blow but a counter can stagger it: it staggers already, or its time of grace still runs.</summary>
    public bool IsImmune => IsActive || _graceTicksLeft > 0;

    /// <summary>
    /// A blow staggers it for <paramref name="values"/>. A push that moves it at the same time
    /// (<paramref name="slideTicks"/>: the ticks it still slides) comes first and does not count: the enemy stands for the
    /// whole stagger after it - otherwise the pull of the whip would swallow it. The time of grace starts when the stagger
    /// ends. Returns false, and changes nothing, while it <see cref="IsImmune"/>.
    /// </summary>
    internal bool TryStart(StaggerStep values, int slideTicks)
    {
        if (IsImmune)
        {
            return false;
        }

        Start(values, slideTicks);
        return true;
    }

    /// <summary>A counter (issue #1087) staggers it as <see cref="TryStart"/> does, but always: stagger and grace begin anew.</summary>
    internal void Start(StaggerStep values, int slideTicks)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentOutOfRangeException.ThrowIfNegative(slideTicks);
        _ticksLeft = slideTicks + Math.Max(1, SimulationClock.SecondsToTicks(values.Seconds));
        _graceTicksLeft = SimulationClock.SecondsToTicks(values.GraceSeconds);
    }

    /// <summary>One tick has passed: first the stagger runs out, then the time of grace.</summary>
    internal void Tick()
    {
        if (_ticksLeft > 0)
        {
            _ticksLeft--;
        }
        else if (_graceTicksLeft > 0)
        {
            _graceTicksLeft--;
        }
    }
}
