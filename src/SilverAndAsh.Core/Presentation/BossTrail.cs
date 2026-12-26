namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The part of the boss's health just lost stays lit for a moment, then drains to the new edge (issue #1711). It takes the
/// bar as the HUD shows it, after the blows still on their way (<see cref="HeldBlows"/>), and counts in ticks of the world,
/// so it stands still with it. Presentation only: it changes nothing in the game.
/// </summary>
public sealed class BossTrail
{
    /// <summary>Seconds the lost part stays lit before it drains.</summary>
    public const float HoldSeconds = 0.35f;

    /// <summary>Seconds the drain takes.</summary>
    public const float DrainSeconds = 0.25f;

    // Less than one point of health of any boss: what adding held damage back leaves of rounding is no loss.
    private const float Rounding = 0.00001f;

    private static readonly int Hold = SimulationClock.SecondsToTicks(HoldSeconds);
    private static readonly int Drain = SimulationClock.SecondsToTicks(DrainSeconds);

    private float? _health;   // as the bar showed it after the last tick; null: no bar
    private float _from;      // where the lit glass ended when health was last lost
    private int _ticks;       // since then

    /// <summary>A tick of the world has passed: <paramref name="shown"/> is the HUD after it. Without a boss the fight is forgotten.</summary>
    public void Tick(HudReadout shown)
    {
        ArgumentNullException.ThrowIfNull(shown);
        if (shown.Boss is not { } boss)
        {
            Reset();
            return;
        }

        if (_health is { } before && boss.Health < before - Rounding)
        {
            _from = LitTo(before);
            _ticks = 0;
        }
        else
        {
            _ticks = Math.Min(_ticks + 1, Hold + Drain);
        }

        _health = boss.Health;
    }

    /// <summary><paramref name="readout"/> with the freshly lost part of the boss's bar (<see cref="HudBoss.Trail"/>).</summary>
    public HudReadout Light(HudReadout readout)
    {
        ArgumentNullException.ThrowIfNull(readout);
        return readout.Boss is { } boss ? readout with { Boss = boss with { Trail = LitTo(boss.Health) } } : readout;
    }

    /// <summary>Forgets the fight.</summary>
    public void Reset() => (_health, _from, _ticks) = (null, 0f, 0);

    // Where the lit glass ends for a bar that shows `health`.
    private float LitTo(float health)
    {
        var drained = Math.Clamp((float)(_ticks - Hold) / Drain, 0f, 1f);
        return MathF.Max(health, _from + ((health - _from) * drained));
    }
}
