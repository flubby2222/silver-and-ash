using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Where the hand with the throwing knives is in its two tables (<see cref="KnifeHandMotion"/>, issue #1459). At rest and in a
/// throw that is the wait after it, in a reload from there the reload's own weight. A reload that begins before the hand is
/// up again with the next knife is different: the table of the reload starts up at rest, and taken at once it would pull the
/// hand into the picture just as the next knife is put into it. So the hand goes down first, in time for the reload, stays
/// there out of sight and only then goes over into the reload. If a dodge or dash breaks that reload off, the hand comes up
/// from where it is and catches up with the wait.
/// </summary>
public sealed class KnifeHandClock
{
    // The share of the reload by which the hand is down, and the one from which on it goes over into the reload's table. It is
    // over by KnifeHandMotion.RefilledAt, where the new knives come.
    private const float DownBy = 0.18f;
    private const float OverFrom = 0.12f;

    // Up to this tick of the throw a reload is early: later the hand is up with the next knife and goes over at once.
    private const float EarlyUntil = 34f;

    // Coming up after a broken-off reload the table runs this much faster than the wait of the balance.
    private const float CatchUp = 2f;

    private bool _reloading;
    private bool _early;
    private bool _apart;
    private bool _withTheWait;
    private float _from;

    /// <summary>The tick of the throw's table; <see cref="KnifeHandMotion.WaitTicks"/> when the hand is at rest.</summary>
    public float Tick { get; private set; } = KnifeHandMotion.WaitTicks;

    /// <summary>How strongly the reload's table is shown, 0..1.</summary>
    public float ReloadWeight { get; private set; }

    /// <summary>The reload ran to its end, or another weapon is in the hand: nothing to catch up with.</summary>
    public void Reset()
    {
        (_reloading, _early, _apart) = (false, false, false);
        ReloadWeight = 0f;
    }

    /// <summary>A knife leaves the hand: the table starts anew.</summary>
    public void Throw() => _apart = false;

    /// <summary>Lets the time of one frame pass.</summary>
    /// <param name="waitTick">The table's tick as the wait has it (<see cref="KnifeHandMotion.TickOf"/>).</param>
    /// <param name="magazine">The magazine of the knives in the hand.</param>
    /// <param name="reloadWeight">How strongly the reload is shown (<see cref="ReloadMotion.Weight"/>).</param>
    /// <param name="frameSeconds">The time of the frame.</param>
    public void Step(float waitTick, Magazine magazine, float reloadWeight, float frameSeconds)
    {
        ArgumentNullException.ThrowIfNull(magazine);
        // After an early reload that was broken off the hand is behind the wait and catches up, or ahead of it and stays.
        var tick = _apart
            ? MathF.Max(Tick, MathF.Min(waitTick, Tick + (CatchUp * frameSeconds * SimulationClock.TicksPerSecond)))
            : waitTick;
        if (magazine.IsReloading && !_reloading)
        {
            _early = magazine.Rounds > 0 && tick <= EarlyUntil;
            _from = tick;
            _withTheWait = !_apart;
        }

        _reloading = magazine.IsReloading;
        if (_reloading && _early)
        {
            // On its way down the hand is never slower than the throw; already coming up it turns back.
            var down = _from + ((KnifeHandMotion.HiddenAt - _from) * MathF.Min(1f, magazine.ReloadProgress / DownBy));
            tick = _withTheWait && _from <= KnifeHandMotion.HiddenAt
                ? MathF.Min(KnifeHandMotion.HiddenAt, MathF.Max(waitTick, down))
                : down;
            _apart = true;
        }

        _apart &= tick != waitTick;
        Tick = tick;
        ReloadWeight = _early ? EarlyWeight(magazine, frameSeconds) : reloadWeight;
    }

    // Fades out like every other reload that is broken off.
    private float EarlyWeight(Magazine magazine, float frameSeconds)
    {
        var fading = WeaponPose.ReloadWeightStep(ReloadWeight, false, frameSeconds);
        return magazine.IsReloading
            ? MathF.Max(fading, KnifeHandMotion.Smooth((magazine.ReloadProgress - OverFrom) / (KnifeHandMotion.RefilledAt - OverFrom)))
            : fading;
    }
}
