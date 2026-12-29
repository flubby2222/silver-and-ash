using SilverAndAsh.Core;

namespace SilverAndAsh.BotRun;

/// <summary>What a threat is, apart from who makes it: one enemy can announce two different things (issue #1404).</summary>
internal enum ThreatKind
{
    Blow,
    Ring,
    Dive,
    Bolt,
    Swing,
    Charge,
    Wave,
    CrashWave,
    Hook,
    Stone,
}

/// <summary>
/// The reaction time of the fight bot (issue #1404): a threat counts for the bot only once it has been on the screen for
/// this long without a break. With no delay (the default) every threat counts in the tick it appears, as before. It delays
/// only what the bot gets out of the way of or steps back from - walking, aiming and attacking stay at once. The state of
/// one run.
/// </summary>
internal sealed class FightReaction(float seconds)
{
    // Since when (and until when) each threat has been on the screen without a break.
    private readonly Dictionary<(object Source, ThreatKind Kind), (long Since, long Last)> _shown = [];

    /// <summary>The delay in ticks.</summary>
    public int DelayTicks { get; } = SimulationClock.SecondsToTicks(seconds);

    public bool Delays => DelayTicks > 0;

    /// <summary>
    /// The threat of <paramref name="source"/> is on the screen in tick <paramref name="now"/>; true once the bot may act
    /// on it. To be asked every tick the threat is there - a tick without it starts the delay anew.
    /// </summary>
    public bool Notices(object source, ThreatKind kind, long now)
    {
        if (!Delays)
        {
            return true;
        }

        var key = (source, kind);
        var since = _shown.TryGetValue(key, out var seen) && seen.Last >= now - 1 ? seen.Since : now;
        _shown[key] = (since, now);
        return now - since >= DelayTicks;
    }
}
