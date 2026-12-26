using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How the big enemies (Gorm and the stronger ghoul) shake when a weapon hit lands (issue #1529, variant A "Beben" of the probe
/// #1027, judged on 2026-12-24): the whole figure jumps sideways in steps of two ticks, dying down, with a small shove back at
/// first. Picture only - the rules never see it, position and hit bodies stay as they are. How long and how far is
/// <see cref="TrembleBalance"/>. Time is real time, so it runs on through the hit-stop.
/// <para>
/// <b>With the hit reaction of the ghoul (#1022):</b> the reaction poses the parts and turns the figure, this only moves the
/// whole figure, so both show. The shove back is left out when the reaction takes the hit - it has a push of its own, and two
/// would add up. The old jerk of the figure is off for a figure that trembles (<see cref="Still"/>).
/// </para>
/// </summary>
public sealed class EnemyTremble(TrembleBalance balance)
{
    /// <summary>A new hit starts a light tremble anew only after so many ticks, so quick hits do not flicker.</summary>
    public const float RestartAfterTicks = 12f;

    // The share of the way out per step of two ticks, dying down; the side changes with every step.
    private static readonly float[] LightSteps = [1f, 1f, 0.85f, 0.65f, 0.45f, 0.3f, 0.15f];
    private static readonly float[] HeavySteps = [1f, 1f, 1f, 0.85f, 0.75f, 0.65f, 0.5f, 0.4f, 0.3f, 0.2f, 0.1f];

    private readonly Dictionary<int, State> _states = [];
    private readonly Dictionary<int, Vector3> _shown = [];

    /// <summary>
    /// Reads one event: a weapon hit of any player starts a tremble, a melee hit once the swing has arrived
    /// (<paramref name="secondsToImpact"/>). What only burns (Cleansing Flame) starts none - its pulses would keep a burning
    /// enemy shaking.
    /// </summary>
    public void OnEvent(GameEvent gameEvent, float secondsToImpact = 0f)
    {
        if (gameEvent is not TargetHitBy hit || DamageKinds.Of(hit.Weapon) != DamageKind.Strike)
        {
            return;
        }

        // Heavy as for the hit-stop - and the rifle (provisional, issue #1529): without it no shot from afar is ever heavy.
        var heavy = HitStopSettings.IsHeavy(hit.Weapon, hit.Charge) || hit.Weapon == Weapon.Rifle;
        if (_states.TryGetValue(hit.TargetId, out var running) && Keeps(running, heavy))
        {
            return;
        }

        var lead = HitStopSettings.IsMelee(hit.Weapon) ? MathF.Max(0f, secondsToImpact) * SimulationClock.TicksPerSecond : 0f;
        _states[hit.TargetId] = new State { Heavy = heavy, Lead = lead };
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

    /// <summary>True if <paramref name="ghoul"/> trembles when hit instead of jerking back: the stronger ghoul while it lives.</summary>
    public bool Trembles(Ghoul ghoul)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        return ghoul.IsVariant && !ghoul.IsDead && (Moves(balance.Light) || Moves(balance.Heavy));

        // With nothing to show (both set to 0) the ghoul keeps its old jerk.
        static bool Moves(TrembleStep step) => step is { Ticks: > 0, Ghoul: > 0f };
    }

    /// <summary>
    /// The flash and jerk of a hit as <paramref name="ghoul"/> shows them: a ghoul that trembles flashes but does not jerk back,
    /// also while it winds up. Every view of a ghoul asks this.
    /// </summary>
    public HitReaction Still(Ghoul ghoul, HitReaction reaction) => Trembles(ghoul) ? reaction with { Flinch = 0f } : reaction;

    /// <summary>
    /// How far to move the figure of <paramref name="ghoul"/> in this frame, drawn facing <paramref name="shownYaw"/> (radians
    /// about the up axis); zero for the ordinary ghoul and a dead one. Call once per frame and ghoul, when drawing it.
    /// <paramref name="reactionTook"/>: the hit reaction took a hit in this frame (<see cref="RecoilFrame.Took"/>) - also over a
    /// wind-up, when the blow was struck before it.
    /// </summary>
    public Vector3 Show(Ghoul ghoul, float shownYaw, bool reactionTook = false)
    {
        ArgumentNullException.ThrowIfNull(ghoul);
        var offset = Trembles(ghoul)
            ? Offset(ghoul.Id, new Vector3(MathF.Sin(shownYaw), 0f, MathF.Cos(shownYaw)), Amplitude(ghoul.Id, step => step.Ghoul), reactionTook || GhoulRecoilPose.Reacts(ghoul))
            : Vector3.Zero;
        _shown[ghoul.Id] = offset;
        return offset;
    }

    /// <summary>The same for Gorm, who has no hit reaction of his own.</summary>
    public Vector3 Show(Gorm gorm)
    {
        ArgumentNullException.ThrowIfNull(gorm);
        var offset = gorm.IsDead ? Vector3.Zero : Offset(gorm.Id, gorm.Facing, Amplitude(gorm.Id, step => step.Gorm), reacts: false);
        _shown[gorm.Id] = offset;
        return offset;
    }

    /// <summary>
    /// How far the figure of the enemy <paramref name="enemyId"/> was moved when it was last drawn - what sits on it
    /// (<see cref="TrembleOverlays"/>) moves with it.
    /// </summary>
    public Vector3 OffsetOf(int enemyId) => _shown.GetValueOrDefault(enemyId);

    private TrembleStep StepOf(bool heavy) => heavy ? balance.Heavy : balance.Light;

    private float Amplitude(int id, Func<TrembleStep, float> of) => _states.TryGetValue(id, out var state) ? of(StepOf(state.Heavy)) : 0f;

    // A running tremble goes on unless a heavier hit comes, or a light one has run long enough; a heavy one always runs out.
    private bool Keeps(State running, bool heavy) =>
        running.Ticks < StepOf(running.Heavy).Ticks
        && !(heavy && !running.Heavy)
        && (running.Heavy || running.Ticks < RestartAfterTicks);

    private Vector3 Offset(int id, Vector3 facing, float amplitude, bool reacts)
    {
        if (!_states.TryGetValue(id, out var state))
        {
            return Vector3.Zero;
        }

        // Decided in the first frame after the hit, as the hit reaction decides whether it takes it - also while a swing is
        // still on its way.
        state.Shoves ??= !reacts;
        var length = StepOf(state.Heavy).Ticks;
        if (state.Lead > 0f || state.Ticks <= 0f || state.Ticks >= length)
        {
            return Vector3.Zero;
        }

        var forward = Vector3.Normalize(facing with { Y = 0f });
        var side = new Vector3(-forward.Z, 0f, forward.X);
        var shove = state.Shoves.Value ? ShoveShare(state.Ticks) : 0f;
        return (side * (SideShare(state.Heavy, state.Ticks, length) * amplitude)) - (forward * (shove * amplitude));
    }

    // The sideways share at this moment, -1..1: the table stretched over the length of the tremble.
    private static float SideShare(bool heavy, float ticks, int length)
    {
        var table = heavy ? HeavySteps : LightSteps;
        var step = (int)(MathF.Max(0f, ticks - 0.5f) / 2f);
        var share = table[Math.Min(table.Length - 1, step * table.Length / ((length + 1) / 2))];
        return (step & 1) == 0 ? share : -share;
    }

    private static float ShoveShare(float ticks) => ticks < 2.5f ? 0.6f : ticks < 4.5f ? 0.3f : 0f;

    private sealed class State
    {
        public bool Heavy { get; init; }

        // Ticks until the swing of a melee weapon reaches the target.
        public float Lead { get; set; }

        public float Ticks { get; set; }

        public bool? Shoves { get; set; }
    }
}
