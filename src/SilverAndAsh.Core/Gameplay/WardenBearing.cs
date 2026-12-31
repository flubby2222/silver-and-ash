using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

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
/// How one crypt warden holds himself beside what his state says: braced on his staff he gives way to a blow (issue #1686), and
/// a call that breaks off sinks into what he does next (issue #1567). While he draws back for his blow, swells his ring or calls
/// his ghouls he takes no new pose and a running one gives way, so what he announces reads as ever; he never turns for it. A stun
/// or a stagger (issues #509, #1086) has no pose of its own: the reaction shows over it. A dead warden takes none either; the pose
/// he died in stays.
/// <para>
/// One class, two clocks (issue #1802): every picture runs one per warden by its frames and its hit-stop
/// (<see cref="Presentation.CryptWardenReactions"/>), the rules run one per warden by the ticks (<see cref="WardenWound"/>). It
/// moves neither his body nor his steps; the rules only ask it where the wound on his back is.
/// </para>
/// </summary>
public sealed class WardenBearing
{
    /// <summary>A heavy blow or a shot of the rifle throws him this much further.</summary>
    public const float HeavyStrength = 1.45f;

    /// <summary>A blow from the front lands on his armour: he gives way only so far, the picture must not claim that it hurt.</summary>
    public const float ArmourShare = 0.5f;

    /// <summary>
    /// Another blow during a reaction may land in the other shoulder, come from elsewhere or be weaker: the pose swings
    /// over to it within so many ticks instead of jumping.
    /// </summary>
    public const float SwingOverTicks = 10f;

    /// <summary>A broken-off call gives way within so many ticks: the arms sink into what he does next.</summary>
    public const float CallBreakTicks = 22f;

    // With less of the pose left than this, a new blow throws him its own way at once, as from rest.
    private const float NearlyRest = 0.25f;

    // The most of that way the tick of the hit takes: what a blow much harder than the pose he shows sets in with.
    private const float FirstStepAtMost = 0.5f;

    // The call that shows: the tick of its film, and how long it has been broken off (below 0: it runs).
    private readonly record struct Calling(float Tick, float Broken);

    private readonly HitRecoils _recoils = new(HitRecoilProfile.Warden);
    private (Vector3 Attacker, bool Heavy)? _blow;
    private float _strength = 1f;
    private WardenRecoil _last;
    private bool _posed;
    private Calling? _call;

    /// <summary>
    /// A hit of <paramref name="weapon"/>, charged by <paramref name="charge"/>, from a player standing at
    /// <paramref name="attacker"/>. <paramref name="leadSeconds"/>: see <see cref="HitRecoils.LeadSeconds"/>.
    /// </summary>
    public void OnHit(int wardenId, Weapon weapon, float charge, Vector3 attacker, float leadSeconds)
    {
        // What only burns pushes nothing.
        if (DamageKinds.Of(weapon) != DamageKind.Strike)
        {
            return;
        }

        _blow = (attacker, Weapons.StrikesHeavily(weapon, charge) || weapon == Weapon.Rifle);
        _recoils.Hit(wardenId, weapon, attacker, leadSeconds);
    }

    /// <summary>A new jerk of <see cref="HitReaction"/> begins: it shows until the pose takes the blow.</summary>
    public void Jerked() => _posed = false;

    /// <summary>A broken call gives way for <paramref name="seconds"/> more. Not for a dead warden: what he showed stays.</summary>
    public void Pass(float seconds)
    {
        if (_call is { Broken: >= 0f } call)
        {
            _call = call with { Broken = call.Broken + (seconds / SimulationClock.SecondsPerTick) };
        }
    }

    /// <summary>
    /// The films <paramref name="warden"/> stands in now. Call once per step of its clock, after <see cref="Pass"/>. A dead
    /// warden keeps what he showed when he died.
    /// </summary>
    public WardenFilm FilmOf(CryptWarden warden)
    {
        ArgumentNullException.ThrowIfNull(warden);
        var swing = CryptWardenSwing.TickOf(warden);
        Calling call;
        if (warden.State == CryptWardenState.WindingUpSummon)
        {
            call = new Calling(CryptWardenSwing.CallTicks * warden.SummonProgress, -1f);
        }
        else if (_call is not { } known)
        {
            return new WardenFilm(swing);
        }
        else if (known.Broken < 0f && warden.State == CryptWardenState.Recovering)
        {
            // He called: the recovery after it is the call's own.
            call = known with { Tick = CryptWardenSwing.CallTicks + (CryptWardenSwing.RecoverTicks * warden.RecoverProgress) };
        }
        else if (known.Broken < 0f)
        {
            // Out of the call's film before its end: it broke off (a stun, a counter, no one left to go after). Done with it,
            // it is over.
            if (known.Tick >= CryptWardenSwing.CallEndTick - 3f)
            {
                _call = null;
                return new WardenFilm(swing);
            }

            call = known with { Broken = 0f };
        }
        else
        {
            call = known;
        }

        if (call.Broken >= CallBreakTicks)
        {
            _call = null;
            return new WardenFilm(swing);
        }

        _call = call;
        var share = call.Broken <= 0f ? 0f : call.Broken / CallBreakTicks;
        return new WardenFilm(swing, call.Tick, 1f - HitRecoilProfile.Smooth(share));
    }

    /// <summary>What the blows add to the pose of <paramref name="warden"/>, <paramref name="seconds"/> after the last call. Call once per step of its clock.</summary>
    public WardenRecoil RecoilOf(CryptWarden warden, float seconds)
    {
        ArgumentNullException.ThrowIfNull(warden);
        if (warden.IsDead)
        {
            return _last with { TakesTheJerk = _posed };
        }

        var announces = warden.State is CryptWardenState.WindingUp or CryptWardenState.WindingUpRing or CryptWardenState.WindingUpSummon;
        var frame = _recoils.Show(
            warden.Id, warden.ShownPosition, MathF.Atan2(warden.Facing.X, warden.Facing.Z), seconds, free: !announces, canTurn: false, dead: false);
        if (frame.Took && _blow is { } blow)
        {
            _posed = true;
            _strength = (blow.Heavy ? HeavyStrength : 1f) * (warden.DamageFactorFrom(blow.Attacker) < 1f ? ArmourShare : 1f);
        }

        var now = new WardenRecoil(frame, frame.Side, _strength, _posed);
        if (frame.Active && _last.Frame.Active)
        {
            now = SwungOver(_last, now, seconds * SimulationClock.TicksPerSecond, announces);
        }

        _last = now;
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
