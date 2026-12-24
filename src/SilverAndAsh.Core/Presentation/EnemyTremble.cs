using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// PROBE (issue #1027, not for main): how the big enemies (Gorm, the stronger ghoul) tremble when a weapon hit lands.
/// Picture only - the rules never see it. Variant A shakes the whole figure hard to and fro, variant B lets the body
/// ripple while the feet stay put. Time is real time (ticks of 1/60 s), so the tremble runs through the hit-stop.
/// </summary>
public enum TrembleVariant
{
    None,

    /// <summary>"Beben": the whole figure jumps sideways in steps of two ticks, dying down.</summary>
    Shake,

    /// <summary>"Nachschwingen": feet planted; trunk, head and arms ripple one after the other.</summary>
    Ripple,
}

/// <summary>Where one enemy's tremble stands: how old it is in ticks and whether it is a heavy one.</summary>
public readonly record struct Tremble(float Ticks, bool Heavy)
{
    public const int LightShakeTicks = 14;
    public const int HeavyShakeTicks = 22;
    public const int LightRippleTicks = 18;
    public const int HeavyRippleTicks = 28;

    // Variant A: share of the amplitude per step of two ticks - to and fro, dying down.
    private static readonly float[] LightSteps = [1f, -1f, 0.85f, -0.65f, 0.45f, -0.3f, 0.15f];
    private static readonly float[] HeavySteps = [1f, -1f, 1f, -0.85f, 0.75f, -0.65f, 0.5f, -0.4f, 0.3f, -0.2f, 0.1f];

    /// <summary>Variant A: sideways offset as share of the amplitude at this moment, 0 once over.</summary>
    public float ShakeShare
    {
        get
        {
            var steps = Heavy ? HeavySteps : LightSteps;
            var step = (int)(MathF.Max(0f, Ticks - 0.5f) / 2f);
            return step < steps.Length ? steps[step] : 0f;
        }
    }

    /// <summary>Variant A: the small shove backwards, only in the first two steps (share of the amplitude).</summary>
    public float ShoveShare => Ticks < 2.5f ? 0.6f : Ticks < 4.5f ? 0.3f : 0f;

    /// <summary>
    /// Variant B: the swing of a part that starts <paramref name="delayTicks"/> after the hit, -1..1: full at once, then
    /// to and fro every 8 ticks, all parts dying down together at the end of the tremble.
    /// </summary>
    public float Ripple(float delayTicks)
    {
        var length = Heavy ? HeavyRippleTicks : LightRippleTicks;
        var t = Ticks - 1f - delayTicks;
        if (t < 0f || Ticks >= length)
        {
            return 0f;
        }

        var left = 1f - (Ticks / length);
        return MathF.Cos(t * MathF.PI / 4f) * MathF.Pow(left, 1.3f);
    }
}

/// <summary>
/// PROBE: the trembles of one run, one per enemy hit. Rule against flicker: a new hit restarts only after
/// <see cref="Refractory"/> ticks, or at once when it is heavier than the one running. All weapons fire at most every
/// 24 ticks, so one player never has a hit swallowed; only hits of two players at almost the same time merge.
/// </summary>
public sealed class EnemyTremble(TrembleVariant variant)
{
    public const float Refractory = 12f;

    private sealed class State
    {
        public float Lead;
        public float Ticks;
        public bool Heavy;
    }

    private readonly Dictionary<int, State> _states = [];

    public TrembleVariant Variant { get; } = variant;

    /// <summary>Reads one event; a weapon hit starts a tremble once the weapon has arrived (<paramref name="secondsToImpact"/>).</summary>
    public void OnEvent(GameEvent gameEvent, float secondsToImpact = 0f)
    {
        // The pulses of a Cleansing Flame report a hit too - they are no weapon and would keep a burning enemy shaking.
        if (gameEvent is not TargetHitBy { Weapon: not Weapon.CleansingFlame } hit)
        {
            return;
        }

        // The probe also counts the rifle as heavy (one big slug) - a choice for the integration to take or leave.
        var heavy = HitStopSettings.IsHeavy(hit.Weapon, hit.Charge) || hit.Weapon == Weapon.Rifle;
        var lead = HitStopSettings.IsMelee(hit.Weapon) ? secondsToImpact * SimulationClock.TicksPerSecond : 0f;
        if (_states.TryGetValue(hit.TargetId, out var running))
        {
            var over = running.Ticks >= Length(running.Heavy);
            if (!over && !(heavy && !running.Heavy) && running.Ticks < (running.Heavy ? Length(true) + 4f : Refractory))
            {
                return;
            }
        }

        _states[hit.TargetId] = new State { Lead = lead, Heavy = heavy };
    }

    /// <summary>Lets <paramref name="seconds"/> of real time pass; call once per frame, after the events.</summary>
    public void Step(float seconds)
    {
        var ticks = seconds * SimulationClock.TicksPerSecond;
        foreach (var state in _states.Values)
        {
            var wait = MathF.Min(state.Lead, ticks);
            state.Lead -= wait;
            state.Ticks += ticks - wait;
        }
    }

    /// <summary>The tremble of enemy <paramref name="targetId"/> now, or null when it stands still.</summary>
    public Tremble? Of(int targetId) =>
        Variant != TrembleVariant.None && _states.TryGetValue(targetId, out var state) && state.Lead <= 0f && state.Ticks > 0f && state.Ticks < Length(state.Heavy)
            ? new Tremble(state.Ticks, state.Heavy)
            : null;

    private float Length(bool heavy) => Variant == TrembleVariant.Ripple
        ? (heavy ? Tremble.HeavyRippleTicks : Tremble.LightRippleTicks)
        : (heavy ? Tremble.HeavyShakeTicks : Tremble.LightShakeTicks);
}
