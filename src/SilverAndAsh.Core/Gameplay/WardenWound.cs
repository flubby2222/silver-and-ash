using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The open wound on the back of one crypt warden (issue #1802): the box a hit has to meet to count as critical
/// (<see cref="HitZone.Wound"/>). It hangs on the drawn torso, so it goes along when he draws back, strikes, lifts his arms for the
/// call and gives way to a hit: the pose is the one the picture draws (<see cref="CryptWardenSwing"/>, <see cref="WardenRecoilPose"/>,
/// <see cref="HitReaction"/>), run here by the ticks. Only from behind: a shot has to fly the way his chest looks, so it never gets
/// there through his body. The stake that sticks in the wound does not belong to it.
/// <para>
/// Two things of the picture are not in here, because the rules must be the same for every player: the short hold of the hit-stop
/// (each player's own setting), and that a blow is seen a little later by the one who struck it than by the others - the wound goes
/// with the picture of the one who struck.
/// </para>
/// </summary>
internal sealed class WardenWound
{
    /// <summary>The middle of the box, from the pivot of the torso (metres; X to his left, Y up, Z in front).</summary>
    public static readonly Vector3 Middle = new(0f, 0.42f, -0.28f);

    /// <summary>Width, height and depth of the box (metres): the glow and the hollow round it (tools/models/warden_r7.py).</summary>
    public static readonly Vector3 Size = new(0.34f, 0.42f, 0.24f);

    /// <summary>
    /// A hit counts only if it goes the way his chest looks at least so far (the cosine of the angle between them, 75 degrees):
    /// farther to the side the rim of the wound hides the glow.
    /// </summary>
    public const float FromBehind = 0.26f;

    // The wound may be thrown out of his round body for a moment (HitReaction.Jerk): a shot is looked at from so far before it met
    // the body.
    private const float BeforeTheBody = 0.5f;

    private const int Torso = 0;

    // Where the joints of the model are at rest, in the order of its parts (the pivots in assets/models/warden_r7.glb; a test holds
    // both together): the rules load no model.
    private static readonly IReadOnlyList<Vector3> Rest =
    [
        new(0f, 1f, 0f), new(0f, 1.98f, 0.18f), new(0f, 1.98f, 0.18f), new(0f, 1.08f, 0.2f),
        new(-0.25f, 0.98f, -0.02f), new(-0.26f, 0.52f, 0.07f), new(-0.26f, 0.1f, -0.03f),
        new(0.25f, 0.98f, -0.02f), new(0.26f, 0.52f, 0.07f), new(0.26f, 0.1f, -0.03f),
        new(-0.58f, 1.72f, 0.1f), new(-0.68f, 1.32f, 0.16f), new(-0.7f, 1.06f, 0.4f),
        new(0.58f, 1.72f, 0.1f), new(0.68f, 1.34f, 0.16f), new(0.7f, 1.16f, 0.5f),
        new(0.7f, 1.14f, 0.66f), new(0.7f, 1.92f, 0.66f),
    ];

    private readonly WardenBearing _bearing = new();
    private readonly List<Blow> _onTheWay = [];
    private HitReaction _jerk;
    private WardenFilm _film;
    private WardenRecoil _recoil;

    /// <summary>The joints at rest, for the test that compares them with the model.</summary>
    internal static IReadOnlyList<Vector3> RestJoints => Rest;

    /// <summary>
    /// A hit of <paramref name="weapon"/> by <paramref name="attacker"/>: he shows it when the weapon arrives
    /// (<see cref="Weapons.ShowsWithTheImpact"/>, and every blow that <paramref name="counters"/>), else in this tick.
    /// </summary>
    public void Struck(Weapon weapon, float charge, Player attacker, bool counters)
    {
        // What only burns pushes nothing.
        if (DamageKinds.Of(weapon) != DamageKind.Strike)
        {
            return;
        }

        var seconds = SwingTiming.SecondsToImpact(attacker.Melee, attacker.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick);
        var waits = Weapons.ShowsWithTheImpact(weapon) || counters;
        _onTheWay.Add(new Blow(
            waits ? SwingTiming.TicksToImpact(seconds) : 0, weapon, charge, attacker, HitRecoils.LeadSeconds(weapon, waits, seconds)));
    }

    /// <summary>An enemy has flown into him (issue #1035): he only jerks.</summary>
    public void Jolted()
    {
        _jerk = HitReaction.Struck(critical: false);
        _bearing.Jerked();
    }

    /// <summary>One tick later: what has arrived throws <paramref name="warden"/> into its pose. Call at the end of a tick of the world.</summary>
    public void Tick(CryptWarden warden)
    {
        for (var i = 0; i < _onTheWay.Count; i++)
        {
            var blow = _onTheWay[i];
            _onTheWay[i] = blow with { TicksLeft = blow.TicksLeft - 1 };
            if (blow.TicksLeft <= 0)
            {
                Jolted();
                _bearing.OnHit(warden.Id, blow.Weapon, blow.Charge, blow.Attacker.Position, blow.LeadSeconds);
            }
        }

        _onTheWay.RemoveAll(blow => blow.TicksLeft < 0);
        _jerk = _jerk.After(SimulationClock.SecondsPerTick);
        _bearing.Pass(SimulationClock.SecondsPerTick);
        _recoil = _bearing.RecoilOf(warden, SimulationClock.SecondsPerTick);
        _film = _bearing.FilmOf(warden);
    }

    /// <summary>
    /// True if a shot or knife that meets the body of <paramref name="warden"/> at <paramref name="point"/> and would fly on in
    /// <paramref name="direction"/> (length 1), <paramref name="clear"/> metres before stone, goes into the wound.
    /// </summary>
    public bool TakesShot(CryptWarden warden, Vector3 point, Vector3 direction, float clear) =>
        IsMet(warden, point - (direction * BeforeTheBody), direction, BeforeTheBody + clear, margin: 0f);

    /// <summary>
    /// True if a blow of a player who looks from <paramref name="eye"/> along <paramref name="direction"/> goes into the wound: the
    /// look meets it, or passes it by no more than <paramref name="margin"/> metres. That the blow reaches him is known already.
    /// </summary>
    public bool TakesBlow(CryptWarden warden, Vector3 eye, Vector3 direction, float margin) =>
        IsMet(warden, eye, Vector3.Normalize(direction), float.MaxValue, margin);

    /// <summary>The torso as drawn in the last tick, standing where <paramref name="warden"/> stands: corner relative to its pivot -> world.</summary>
    public Matrix4x4 TorsoOf(CryptWarden warden)
    {
        Span<Matrix4x4> frames = stackalloc Matrix4x4[CryptWardenSwing.PartCount];
        CryptWardenSwing.Pose(_film, Rest, frames);
        WardenRecoilPose.Apply(_recoil, Rest, frames);
        return frames[Torso] * _recoil.Under(_jerk).Jerk
            * Matrix4x4.CreateRotationY(MathF.Atan2(warden.Facing.X, warden.Facing.Z)) * Matrix4x4.CreateTranslation(warden.ShownPosition);
    }

    private bool IsMet(CryptWarden warden, Vector3 origin, Vector3 direction, float reach, float margin)
    {
        var torso = TorsoOf(warden);
        if (Vector3.Dot(direction, Vector3.TransformNormal(Vector3.UnitZ, torso)) < FromBehind || !Matrix4x4.Invert(torso, out var into))
        {
            return false;
        }

        // Into the space of the torso, where the box lies along the axes; nothing is stretched, so lengths stay.
        var half = (Size / 2f) + new Vector3(margin);
        return Raycast.AgainstBox(Vector3.Transform(origin, into), Vector3.TransformNormal(direction, into), Middle - half, Middle + half) <= reach;
    }

    private readonly record struct Blow(int TicksLeft, Weapon Weapon, float Charge, Player Attacker, float LeadSeconds);
}
