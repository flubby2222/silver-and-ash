using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// What the hit reaction (issue #1686) adds to one crypt warden in one frame; the default adds nothing. Posed by
/// <see cref="WardenRecoilPose"/>.
/// </summary>
/// <param name="Frame">How far the pose is and which way the blow goes (<see cref="RecoilFrame"/>).</param>
/// <param name="Shoulder">+1 or -1: the shoulder a blow from the front or behind lands in.</param>
/// <param name="Strength">How far he gives way: 1 to a light blow from the side or behind.</param>
/// <param name="TakesTheJerk">The pose has taken the last hit: the jerk of <see cref="HitReaction"/> is not wanted.</param>
public readonly record struct WardenRecoil(RecoilFrame Frame, float Shoulder, float Strength, bool TakesTheJerk)
{
    /// <summary>While he swings over from one blow's pose to the next one's: the amounts in between. Else null.</summary>
    public WardenStance? Swung { get; init; }

    /// <summary>The ticks that swing still takes; 0: none runs.</summary>
    public float SwingLeft { get; init; }

    /// <summary>The amounts the pose shown is made of.</summary>
    public WardenStance Stance => Swung ?? WardenStance.Of(this);

    /// <summary><paramref name="reaction"/> without the jerk the pose stands in for; the flash stays.</summary>
    public HitReaction Under(HitReaction reaction) => TakesTheJerk ? reaction with { Flinch = 0f } : reaction;
}

/// <summary>
/// The hit reactions of the crypt wardens: braced on his staff he gives way to a blow (issue #1686). Only the picture - hit
/// body, damage and behaviour stay those of <c>Core</c>'s rules. While he draws back for his blow, swells his ring or calls his ghouls he takes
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

    // The most of that way the tick of the hit takes: what a blow much harder than the pose he shows sets in with.
    private const float FirstStepAtMost = 0.5f;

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
        var announces = warden.State is CryptWardenState.WindingUp or CryptWardenState.WindingUpRing or CryptWardenState.WindingUpSummon;
        var frame = _recoils.Show(
            id, warden.ShownPosition, MathF.Atan2(warden.Facing.X, warden.Facing.Z), seconds, free: !announces, canTurn: false, dead: false);
        if (frame.Took && _blows.TryGetValue(id, out var blow))
        {
            _posed.Add(id);
            _strengths[id] = (blow.Heavy ? HeavyStrength : 1f) * (warden.DamageFactorFrom(blow.Attacker) < 1f ? ArmourShare : 1f);
        }

        var now = new WardenRecoil(frame, frame.Side, _strengths.GetValueOrDefault(id, 1f), _posed.Contains(id));
        if (frame.Active && last.Frame.Active)
        {
            now = SwungOver(last, now, seconds * SimulationClock.TicksPerSecond, announces);
        }

        _lastRecoils[id] = now;
        return now;
    }

    // From the pose he shows to the one the blow asks for now, every amount the straight way: one swing.
    private static WardenRecoil SwungOver(in WardenRecoil last, WardenRecoil next, float ticks, bool announces)
    {
        var far = Reach(last) >= NearlyRest;
        if (far && next.Strength < last.Strength)
        {
            next = next with { Strength = MathF.Max(next.Strength, last.Strength - (ticks / SwingOverTicks)) };
        }

        var (left, share) = (last.SwingLeft, 0f);
        if (next.Frame.Took)
        {
            // Near rest there is nothing to swing from: all of the new blow at once.
            if (!far)
            {
                return next;
            }

            // Else it is there in its tick the more, the harder it is than what he shows.
            var asked = next.Strength * Reach(next);
            left = SwingOverTicks;
            share = Math.Clamp(1f - (last.Strength * Reach(last) / asked), 1f / SwingOverTicks, FirstStepAtMost);
        }
        else if (left > 0f)
        {
            // Giving way for what he announces, the swing is over with the pose.
            left = announces ? MathF.Min(left, HitRecoilProfile.Warden.ReleaseTicks) : left;
            share = MathF.Min(1f, ticks / left);
            left -= ticks;
        }
        else
        {
            return next;
        }

        return next with { Swung = last.Stance.Toward(WardenStance.Of(next), share), SwingLeft = MathF.Max(0f, left) };

        static float Reach(in WardenRecoil recoil) => MathF.Max(MathF.Abs(recoil.Frame.Body), MathF.Abs(recoil.Frame.Head));
    }
}
