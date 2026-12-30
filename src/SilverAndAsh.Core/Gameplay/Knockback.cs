using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Being knocked back by a heavy blow (the club, decision record 0008): for a short time the body slides a set
/// distance away and does nothing else. Enemies move with it through their own collision, so walls stop the push.
/// </summary>
public sealed class Knockback
{
    private Vector3 _velocity;
    private int _ticksLeft;

    /// <summary>
    /// A body that takes a blow's push times <paramref name="factor"/> (issue #1023: a small enemy flies further, a big
    /// one is only put off its stride): 1 = the push of the attack as it is, 0 = it stands firm.
    /// </summary>
    public Knockback(float factor = 1f)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(factor);
        Factor = factor;
    }

    /// <summary>How much of a blow's push this body takes (see the constructor).</summary>
    public float Factor { get; }

    /// <summary>
    /// Set while the push under way hurls the body (issue #1035): then it takes damage where it hits. Every other push - a pull,
    /// a shove, a hold - ends it.
    /// </summary>
    internal Hurl? Hurl { get; set; }

    /// <summary>
    /// A blow pushes the body: <paramref name="push"/> metres of the attack (<see cref="MeleeBalance.KnockbackAt"/>)
    /// times <see cref="Factor"/>, along the flat <paramref name="direction"/>, over <paramref name="seconds"/>. The body
    /// takes at most the share <paramref name="atMost"/> of the push (its weight class, <see cref="WeightBalance"/>). A pull
    /// (the whip) goes to a set place and so uses <see cref="Start"/> as it is. Returns whether a push began.
    /// </summary>
    public bool Blow(Vector3 direction, float push, float seconds, float atMost = float.PositiveInfinity) =>
        Start(direction, push * MathF.Min(Factor, atMost), seconds);

    /// <summary>True while the push lasts.</summary>
    public bool IsActive => _ticksLeft > 0;

    /// <summary>How many ticks it still slides (0 when there is no push).</summary>
    public int TicksLeft => _ticksLeft;

    /// <summary>The flat speed of the push right now (zero when there is none).</summary>
    public Vector3 Velocity => IsActive ? _velocity : Vector3.Zero;

    /// <summary>
    /// Starts a push of <paramref name="distance"/> metres along the flat <paramref name="direction"/>, lasting <paramref name="seconds"/>.
    /// Returns false, and changes nothing, if there is nothing to push.
    /// </summary>
    public bool Start(Vector3 direction, float distance, float seconds)
    {
        var flat = direction with { Y = 0f };
        if (distance <= 0f || flat.LengthSquared() < 0.0001f)
        {
            return false;
        }

        Hurl = null;
        _ticksLeft = Math.Max(1, SimulationClock.SecondsToTicks(seconds));
        _velocity = Vector3.Normalize(flat) * (distance / (_ticksLeft * SimulationClock.SecondsPerTick));
        return true;
    }

    /// <summary>
    /// The body stands for <paramref name="ticks"/> ticks and does nothing else, as in a push without speed; what still pushed it ends.
    /// A countered enemy stands like this until the weapon arrives in the picture (issue #1087).
    /// </summary>
    public void Hold(int ticks)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        Hurl = null;
        _ticksLeft = ticks;
        _velocity = Vector3.Zero;
    }

    /// <summary>One tick has passed.</summary>
    public void Tick()
    {
        if (_ticksLeft > 0)
        {
            _ticksLeft--;
        }
    }
}
