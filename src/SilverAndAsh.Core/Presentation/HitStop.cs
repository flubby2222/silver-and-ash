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

    /// <summary>
    /// True for the weapons whose hit shows and sounds only when the weapon is seen to arrive (<see cref="HeldBlows"/>): the axe (issue #1541)
    /// and the silver blade (issue #1583). The hits of the others show in the tick of the swing.
    /// </summary>
    public static bool ShowsWithTheImpact(Weapon weapon) => weapon is Weapon.HuntersAxe or Weapon.Blade;
}

/// <summary>
/// The hit-stop of one player's picture (issue #1019): when this player lands a melee hit, the clock of the weapon in
/// hand and the pose and place of the target stand still for a few frames, then the target eases back to where it
/// really is. The hold begins only when the swing of the weapon has reached its impact (<see cref="SecondsToImpact"/>):
/// until then the weapon runs as ever, so the blade is seen to stick in the target. Nothing in <c>Core</c>'s rules changes: only what is shown. Effects, camera, HUD and other figures go on.
/// Pure and without a window: time goes in (<see cref="Step"/>), held time comes out.
/// </summary>
public sealed class HitStop(int playerId, HitStopSettings settings)
{
    private sealed class Held
    {
        public float Lead;      // seconds until the swing reaches the target
        public float Hold;
        public bool Holding;    // the hold has begun (the lead is over)
        public bool Begins;     // ... in this frame
        public bool LateFlash;  // the flash comes with the impact and fades through the hold (issue #1541)
        public float CatchUp;
        public float Seconds;
        public Vector3? Position;
    }

    private readonly Dictionary<int, Held> _held = [];
    private readonly Dictionary<int, (Vector3 Position, long Frame)> _lastShown = [];
    private readonly Dictionary<int, (float Left, float Used)> _standing = [];
    private long _frame;
    private float _weaponLead;
    private float _weaponHold;
    private float _frameSeconds;

    /// <summary>
    /// The setting "hit-stop" (issue #1030), 0 to 1 (outside is clamped): scales the hold of the hits that come after it is
    /// set. 1 = the values of the settings, 0 = the picture never holds.
    /// </summary>
    public float Strength { get; set; } = 1f;

    /// <summary>Seconds of the last <see cref="Step"/> that count for the weapon's animation clock (0 while held).</summary>
    public float WeaponSeconds { get; private set; }

    /// <summary>True while the weapon or any target is held (not during the run-up to the impact).</summary>
    public bool IsHolding => (_weaponHold > 0f && _weaponLead <= 0f) || _held.Values.Any(held => held.Hold > 0f && held.Lead <= 0f);

    /// <summary>
    /// How long after the start of a swing of <paramref name="melee"/> the weapon reaches its target: the weapon's
    /// <see cref="ImpactShare"/> of the swing's own time (<see cref="WeaponPose.SwingSeconds"/>).
    /// </summary>
    public static float SecondsToImpact(WeaponKind melee, float cooldownSeconds) =>
        SwingTiming.SecondsToImpact(melee, cooldownSeconds);

    /// <summary>
    /// Which share of the swing is gone when the weapon meets its target: the end of the strike
    /// (<see cref="WeaponPose.StrikeEnd"/>) for club and axe, whose picture follows the swing curve; the blade's thrust
    /// (<see cref="BladeThrust.ImpactProgress"/>, where the thrust is forward) and the whip's
    /// own share (its lash lies straight only at <see cref="WeaponPose.HoldEnd"/>).
    /// </summary>
    public static float ImpactShare(WeaponKind melee) => SwingTiming.ImpactShare(melee);

    /// <summary>
    /// Reads one event of the tick; a melee hit by this player starts or extends a hold (never beyond its own duration).
    /// The hold begins <paramref name="secondsToImpact"/> later (<see cref="SecondsToImpact"/>; 0 = at once).
    /// </summary>
    public void OnEvent(GameEvent gameEvent, float secondsToImpact = 0f)
    {
        if (gameEvent is EnemyCountered countered && countered.PlayerId == playerId)
        {
            // Its hit came right before it: with every weapon it shows when the weapon arrives (HeldBlows, issue #1087).
            if (_held.TryGetValue(countered.TargetId, out var struck))
            {
                struck.LateFlash = true;
            }

            return;
        }

        if (gameEvent is not TargetHitBy hit || hit.PlayerId != playerId || !HitStopSettings.IsMelee(hit.Weapon))
        {
            return;
        }

        var hold = settings.HoldFor(hit.Weapon, hit.Charge) * Math.Clamp(Strength, 0f, 1f);
        if (hold <= 0f)
        {
            return;
        }

        var lead = MathF.Max(0f, secondsToImpact);
        if (_weaponHold <= 0f)
        {
            _weaponLead = lead;
        }

        _weaponHold = MathF.Max(_weaponHold, hold);
        if (!_held.TryGetValue(hit.TargetId, out var held))
        {
            held = new Held();
            _held[hit.TargetId] = held;
        }

        if (held.Hold <= 0f)
        {
            held.Lead = lead;
            held.Holding = false;
        }

        held.Hold = MathF.Max(held.Hold, hold);
        held.LateFlash = HitStopSettings.ShowsWithTheImpact(hit.Weapon);
    }

    /// <summary>
    /// Lets target <paramref name="targetId"/> stand for <paramref name="seconds"/>, whatever the settings: a blow has killed it whose
    /// edge is still on its way (<see cref="HeldBlows"/>, issue #1541).
    /// </summary>
    public void Stand(int targetId, float seconds) => _standing[targetId] = (seconds, 0f);

    /// <summary>True while target <paramref name="targetId"/> stands like that.</summary>
    public bool Stands(int targetId) => _standing.TryGetValue(targetId, out var standing) && standing.Left > 0f;

    /// <summary>Lets <paramref name="frameSeconds"/> of real time pass; call once per frame, after the events, before drawing.</summary>
    public void Step(float frameSeconds)
    {
        _frameSeconds = frameSeconds;
        _frame++;
        foreach (var (id, standing) in _standing.ToList())
        {
            var used = MathF.Min(standing.Left, frameSeconds);
            _standing[id] = (standing.Left - used, used);
            if (used <= 0f && frameSeconds > 0f)
            {
                _standing.Remove(id);
            }
        }

        WeaponSeconds = Consume(ref _weaponLead, ref _weaponHold, frameSeconds);
        foreach (var (id, held) in _held.ToList())
        {
            held.Begins = !held.Holding && held.Hold > 0f && held.Lead < frameSeconds;
            if (held.Begins)
            {
                // The hold begins in this frame: the target stays where it was drawn last (also when it was still easing back).
                held.Holding = true;
                held.Position = null;
            }

            held.Seconds = Consume(ref held.Lead, ref held.Hold, frameSeconds);
            if (held.Holding && held.Hold <= 0f)
            {
                held.Holding = false;
                held.CatchUp = settings.CatchUpSeconds;
            }

            if (!held.Holding && held.Hold <= 0f && held.CatchUp > 0f)
            {
                held.CatchUp = MathF.Max(0f, held.CatchUp - held.Seconds);
            }

            if (held.Hold <= 0f && held.CatchUp <= 0f)
            {
                _held.Remove(id);
            }
        }

        // A figure that was not drawn in the frame before is gone (dead, left the room): forget its place, so the
        // memory does not grow and a reused id does not start from an old place.
        foreach (var id in _lastShown.Where(entry => entry.Value.Frame < _frame - 1).Select(entry => entry.Key).ToList())
        {
            _lastShown.Remove(id);
        }
    }

    /// <summary>The seconds of this frame that count for the animation clock of target <paramref name="targetId"/>.</summary>
    public float SecondsFor(int targetId) => MathF.Min(
        _held.TryGetValue(targetId, out var held) ? held.Seconds : _frameSeconds,
        _frameSeconds - _standing.GetValueOrDefault(targetId).Used);

    /// <summary>The real seconds of the last <see cref="Step"/>, held or not.</summary>
    public float FrameSeconds => _frameSeconds;

    /// <summary>
    /// The same for its flash. A hit that shows with its impact (<see cref="HitStopSettings.ShowsWithTheImpact"/>) flashes when the hold begins,
    /// so its flash fades through the hold in real time; the flash of every other weapon, seen since the swing, stands still with the pose.
    /// </summary>
    public float FlashSecondsFor(int targetId) =>
        _held.TryGetValue(targetId, out var held) && held is { LateFlash: true, Holding: true, Begins: false } ? _frameSeconds : SecondsFor(targetId);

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
            if (held.Holding)
            {
                held.Position ??= _lastShown.TryGetValue(targetId, out var last) ? last.Position : actual;
                shown = held.Position.Value;
            }
            else if (held.Position is { } from && settings.CatchUpSeconds > 0f)
            {
                shown = Vector3.Lerp(actual, from, held.CatchUp / settings.CatchUpSeconds);
            }
        }

        _lastShown[targetId] = (shown, _frame);
        return shown;
    }

    /// <summary>
    /// Where target <paramref name="targetId"/> was drawn last, as long as the hit-stop holds it or eases it back to where
    /// it really stands; null else, and for a figure that is not drawn through <see cref="Shown"/>.
    /// </summary>
    public Vector3? HeldAt(int targetId) =>
        _held.ContainsKey(targetId) && _lastShown.TryGetValue(targetId, out var last) ? last.Position : null;

    // The run-up first (the clock runs as ever), then the hold takes what is left of the frame; returns the time that counts.
    private static float Consume(ref float lead, ref float hold, float frameSeconds)
    {
        var run = MathF.Min(lead, frameSeconds);
        lead -= run;
        var used = lead > 0f ? 0f : MathF.Min(hold, frameSeconds - run);
        hold -= used;
        return frameSeconds - used;
    }
}
