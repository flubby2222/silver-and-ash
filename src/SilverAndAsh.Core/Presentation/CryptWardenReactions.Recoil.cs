using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What the hit reaction (issue #1686) adds to one crypt warden in one frame; the default adds nothing. Posed by
/// <see cref="WardenRecoilPose"/>.
/// </summary>
/// <param name="Frame">How far the pose is and which way the blow goes (<see cref="RecoilFrame"/>).</param>
/// <param name="Shoulder">+1 or -1: the shoulder a blow from the front or behind lands in; between the two while it swings over.</param>
/// <param name="Strength">How far he gives way: 1 to a light blow from the side or behind.</param>
/// <param name="TakesTheJerk">The pose has taken the last hit: the jerk of <see cref="HitReaction"/> is not wanted.</param>
public readonly record struct WardenRecoil(RecoilFrame Frame, float Shoulder, float Strength, bool TakesTheJerk)
{
    /// <summary><paramref name="reaction"/> without the jerk the pose stands in for; the flash stays.</summary>
    public HitReaction Under(HitReaction reaction) => TakesTheJerk ? reaction with { Flinch = 0f } : reaction;
}

/// <summary>
/// The hit reactions of the crypt wardens: braced on his staff he gives way to a blow (issue #1686). Only the picture - hit
/// body, damage and behaviour stay those of <c>Core</c>'s rules. While he draws back for his blow or swells his ring he takes
/// no new pose and a running one gives way, so what he announces reads as ever; he never turns for it. A stun or a stagger
/// (issues #509, #1086) has no pose of its own: the reaction shows over it. A dead warden takes none either; the pose he
/// died in stays and his fall blends out of it.
/// </summary>
public sealed partial class CryptWardenReactions
{
    /// <summary>A heavy blow or a shot of the rifle throws him this much further.</summary>
    public const float HeavyStrength = 1.45f;

    /// <summary>A blow from the front lands on his armour: he gives way only so far, the picture must not claim that it hurt.</summary>
    public const float ArmourShare = 0.5f;

    // With less of the pose left than this, a new blow throws him its own way at once, as from rest.
    private const float NearlyRest = 0.25f;

    /// <summary>
    /// Another blow during a reaction may land in the other shoulder, come from elsewhere or be weaker: the pose swings
    /// over to it within so many ticks instead of jumping.
    /// </summary>
    public const float SwingOverTicks = 10f;

    private readonly HitRecoils _recoils = new(HitRecoilProfile.Warden);
    private readonly Dictionary<int, (Vector3 Attacker, bool Heavy)> _blows = [];
    private readonly Dictionary<int, float> _strengths = [];
    private readonly Dictionary<int, WardenRecoil> _lastRecoils = [];
    private readonly HashSet<int> _posed = [];

    /// <summary>
    /// A player standing at <paramref name="attacker"/> has hit an enemy (any enemy: ids that are no warden's are never asked
    /// for). <paramref name="leadSeconds"/>: see <see cref="HitRecoils.LeadSeconds"/>.
    /// </summary>
    public void OnHit(TargetHitBy hit, Vector3 attacker, float leadSeconds)
    {
        ArgumentNullException.ThrowIfNull(hit);

        // What only burns pushes nothing.
        if (DamageKinds.Of(hit.Weapon) != DamageKind.Strike)
        {
            return;
        }

        _blows[hit.TargetId] = (attacker, HitStopSettings.IsHeavy(hit.Weapon, hit.Charge) || hit.Weapon == Weapon.Rifle);
        _recoils.Hit(hit.TargetId, hit.Weapon, attacker, leadSeconds);
    }

    /// <summary>
    /// The pose of <paramref name="warden"/> in this frame. Call once per frame for every warden that is out, drawn or not,
    /// after <see cref="Update"/>.
    /// </summary>
    public WardenRecoil RecoilOf(CryptWarden warden)
    {
        ArgumentNullException.ThrowIfNull(warden);
        var id = warden.Id;
        var last = _lastRecoils.GetValueOrDefault(id);
        if (warden.IsDead)
        {
            return last with { TakesTheJerk = _posed.Contains(id) };
        }

        var seconds = _hold?.SecondsFor(id) ?? 0f;
        var announces = warden.State is CryptWardenState.WindingUp or CryptWardenState.WindingUpRing;
        var frame = _recoils.Show(
            id, warden.ShownPosition, MathF.Atan2(warden.Facing.X, warden.Facing.Z), seconds, free: !announces, canTurn: false, dead: false);
        if (frame.Took && _blows.TryGetValue(id, out var blow))
        {
            _posed.Add(id);
            _strengths[id] = (blow.Heavy ? HeavyStrength : 1f) * (warden.DamageFactorFrom(blow.Attacker) < 1f ? ArmourShare : 1f);
        }

        var now = new WardenRecoil(frame, frame.Side, _strengths.GetValueOrDefault(id, 1f), _posed.Contains(id));
        if (frame.Active && last.Frame.Active && MathF.Max(MathF.Abs(last.Frame.Body), MathF.Abs(last.Frame.Head)) >= NearlyRest)
        {
            now = SwungOver(last, now, seconds * SimulationClock.TicksPerSecond / SwingOverTicks);
        }

        _lastRecoils[id] = now;
        return now;
    }

    // From the pose shown last towards the one the latest blow asks for, by `share` of the whole way there can be.
    private static WardenRecoil SwungOver(WardenRecoil last, WardenRecoil next, float share)
    {
        var shoulder = last.Shoulder + Math.Clamp(next.Shoulder - last.Shoulder, -2f * share, 2f * share);

        // Further at once: the new blow is there in its tick. Only weaker comes slowly.
        var strength = next.Strength >= last.Strength ? next.Strength : MathF.Max(next.Strength, last.Strength - share);

        var from = MathF.Atan2(last.Frame.Push.X, last.Frame.Push.Z);
        var round = RecoilTurn.Wrap(MathF.Atan2(next.Frame.Push.X, next.Frame.Push.Z) - from);
        var angle = from + Math.Clamp(round, -MathF.PI * share, MathF.PI * share);
        var push = new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle));
        return next with { Frame = next.Frame with { Push = push }, Shoulder = shoulder, Strength = strength };
    }
}
