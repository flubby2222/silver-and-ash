using System.Numerics;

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

    /// <summary>How many ticks the stagger that began last lets it stand, without the slide before it; 0 before the first one. For the picture (issue #1089).</summary>
    public int Ticks { get; private set; }

    /// <summary>How many staggers have begun so far, this one included: tells one from the next.</summary>
    internal int Begun { get; private set; }

    /// <summary>
    /// How many of its <see cref="Ticks"/> are over; below 0 while the push of the blow still moves the enemy, and all of them once
    /// the stagger has ended. For the picture (issue #1089).
    /// </summary>
    public int Elapsed => Ticks - _ticksLeft;

    /// <summary>The level way of the blow that began it, from the attacker to the enemy, length 1; zero when the two stood in one place. For the picture (issue #1089).</summary>
    public Vector3 Way { get; private set; }

    /// <summary>
    /// A blow going <paramref name="way"/> staggers it for <paramref name="values"/>. A push that moves it at the same time
    /// (<paramref name="slideTicks"/>: the ticks it still slides) comes first and does not count: the enemy stands for the
    /// whole stagger after it - otherwise the pull of the whip would swallow it. The time of grace starts when the stagger
    /// ends. Returns false, and changes nothing, while it <see cref="IsImmune"/>.
    /// </summary>
    internal bool TryStart(StaggerStep values, int slideTicks, Vector3 way = default)
    {
        if (IsImmune)
        {
            return false;
        }

        Start(values, slideTicks, way);
        return true;
    }

    /// <summary>A counter (issue #1087) staggers it as <see cref="TryStart"/> does, but always: stagger and grace begin anew.</summary>
    internal void Start(StaggerStep values, int slideTicks, Vector3 way = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentOutOfRangeException.ThrowIfNegative(slideTicks);
        Begun++;
        Ticks = Math.Max(1, SimulationClock.SecondsToTicks(values.Seconds));
        _ticksLeft = slideTicks + Ticks;
        _graceTicksLeft = SimulationClock.SecondsToTicks(values.GraceSeconds);
        var level = way with { Y = 0f };
        Way = level.LengthSquared() > 1e-8f ? Vector3.Normalize(level) : Vector3.Zero;
    }

    /// <summary>
    /// One tick has passed: first the stagger runs out, then the time of grace. While it <paramref name="waits"/>
    /// (<see cref="IEnemy.StaggerWaits"/>) only the push before it does: none of the time in which the enemy stands is lost.
    /// </summary>
    internal void Tick(bool waits = false)
    {
        if (waits && IsActive && _ticksLeft <= Ticks)
        {
            return;
        }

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
