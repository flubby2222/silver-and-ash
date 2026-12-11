using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// How long the picture holds on a melee hit (issue #1019), per class of hit; 0 = off. Provisional values until the
/// playtest. A heavy hit is a club, an axe or a fully charged swing of any blade. Only the picture uses them: the
/// simulation never stops (online co-op, pillar 5 of <c>docs/design/kampf-pfeiler.md</c>).
/// </summary>
public sealed record HitStopSettings(float LightSeconds = 0.06f, float HeavySeconds = 0.115f, float CatchUpSeconds = 0.08f)
{
    /// <summary>The standard values.</summary>
    public static HitStopSettings Default { get; } = new();

    /// <summary>The hold for a hit with <paramref name="weapon"/> and <paramref name="charge"/> (0 for a ranged weapon or a plain swing; 1 = full).</summary>
    public float HoldFor(Weapon weapon, float charge) => IsHeavy(weapon, charge) ? HeavySeconds : LightSeconds;

    /// <summary>True for the hits that hold longer.</summary>
    public static bool IsHeavy(Weapon weapon, float charge) => weapon is Weapon.Club or Weapon.HuntersAxe || charge >= 1f;

    /// <summary>True for the weapons that strike in melee - only these hold the picture.</summary>
    public static bool IsMelee(Weapon weapon) => weapon is Weapon.Blade or Weapon.Club or Weapon.HuntersAxe or Weapon.Whip;
}

/// <summary>
/// The hit-stop of one player's picture (issue #1019): when this player lands a melee hit, the clock of the weapon in
/// hand and the pose and place of the target stand still for a few frames, then the target eases back to where it
/// really is. Nothing in <c>Core</c>'s rules changes: only what is shown. Effects, camera, HUD and other figures go on.
/// Pure and without a window: time goes in (<see cref="Step"/>), held time comes out.
/// </summary>
public sealed class HitStop(int playerId, HitStopSettings settings)
{
    private sealed class Held
    {
        public float Hold;
        public float CatchUp;
        public float Seconds;
        public Vector3? Position;
    }

    private readonly Dictionary<int, Held> _held = [];
    private readonly Dictionary<int, Vector3> _lastShown = [];
    private float _weaponHold;
    private float _frameSeconds;

    /// <summary>Seconds of the last <see cref="Step"/> that count for the weapon's animation clock (0 while held).</summary>
    public float WeaponSeconds { get; private set; }

    /// <summary>True while the weapon or any target is held.</summary>
    public bool IsHolding => _weaponHold > 0f || _held.Values.Any(held => held.Hold > 0f);

    /// <summary>Reads one event of the tick; a melee hit by this player starts or extends a hold (never beyond its own duration).</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        if (gameEvent is not TargetHitBy hit || hit.PlayerId != playerId || !HitStopSettings.IsMelee(hit.Weapon))
        {
            return;
        }

        var hold = settings.HoldFor(hit.Weapon, hit.Charge);
        if (hold <= 0f)
        {
            return;
        }

        _weaponHold = MathF.Max(_weaponHold, hold);
        if (!_held.TryGetValue(hit.TargetId, out var held))
        {
            held = new Held();
            _held[hit.TargetId] = held;
        }

        held.Hold = MathF.Max(held.Hold, hold);
        held.CatchUp = 0f;
    }

    /// <summary>Lets <paramref name="frameSeconds"/> of real time pass; call once per frame, after the events, before drawing.</summary>
    public void Step(float frameSeconds)
    {
        _frameSeconds = frameSeconds;
        WeaponSeconds = Consume(ref _weaponHold, frameSeconds);
        foreach (var (id, held) in _held.ToList())
        {
            var wasHolding = held.Hold > 0f;
            held.Seconds = Consume(ref held.Hold, frameSeconds);
            if (wasHolding && held.Hold <= 0f)
            {
                held.CatchUp = settings.CatchUpSeconds;
            }

            if (held.Hold <= 0f && held.CatchUp > 0f)
            {
                held.CatchUp = MathF.Max(0f, held.CatchUp - held.Seconds);
            }

            if (held.Hold <= 0f && held.CatchUp <= 0f)
            {
                _held.Remove(id);
            }
        }
    }

    /// <summary>The seconds of this frame that count for the animation clock of target <paramref name="targetId"/>.</summary>
    public float SecondsFor(int targetId) => _held.TryGetValue(targetId, out var held) ? held.Seconds : _frameSeconds;

    /// <summary>
    /// Where to draw target <paramref name="targetId"/>, which really stands at <paramref name="actual"/>: held where it
    /// was drawn last while it is held, then eased back to <paramref name="actual"/> without a jump. Call once per frame and target.
    /// </summary>
    public Vector3 Shown(int targetId, Vector3 actual)
    {
        var shown = actual;
        if (_held.TryGetValue(targetId, out var held))
        {
            // Held where it was drawn before the hit; kept until the target has caught up again.
            held.Position ??= _lastShown.GetValueOrDefault(targetId, actual);
            if (held.Hold > 0f)
            {
                shown = held.Position.Value;
            }
            else if (settings.CatchUpSeconds > 0f)
            {
                shown = Vector3.Lerp(actual, held.Position.Value, held.CatchUp / settings.CatchUpSeconds);
            }
        }

        _lastShown[targetId] = shown;
        return shown;
    }

    private static float Consume(ref float hold, float frameSeconds)
    {
        var used = MathF.Min(hold, frameSeconds);
        hold -= used;
        return frameSeconds - used;
    }
}
