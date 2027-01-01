using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

// Issue #1332: the second attack of the crypt warden - the light ring. It plants its staff, the ring swells for
// RingWindUpTime (long, and always the same), then it goes out of the lantern over RingRadius: every living player in it
// who is not in the air (and in the warden's sight) takes RingDamage; every other living enemy in it gets RingHeal back,
// never above its maximum; the warden itself nothing. It comes at most every RingInterval, and sooner (RingIntervalHurtAllies)
// while another enemy in the ring is hurt. Dying or a stun during the announcement means no ring.
public sealed partial class CryptWarden
{
    private IEnumerable<IEnemy> _others = [];

    // The count starts when it first goes after someone, and runs while it is awake; a ring sets it back to 0.
    private int _ticksSinceRing;

    // Ticks of the world since the last ring went out, -1 before the first. Runs on through a stun and its death: the
    // wave of light is already on its way (issue #1566).
    private int _releaseAge = -1;
    private Vector3 _releasePlace;

    /// <summary>The last ring that went out: ticks since then and where it stood; null before the first. For drawing.</summary>
    public (int Age, Vector3 Place)? LastRelease => _releaseAge < 0 ? null : (_releaseAge, _releasePlace);

    /// <summary>How far the announcement has come: 0 at its start, 1 when the ring goes out. 0 in every other state. For drawing.</summary>
    public float RingProgress => State == CryptWardenState.WindingUpRing ? 1f - ((float)_stateTicksLeft / RingWindUpTicks) : 0f;

    /// <summary>True while it announces the ring and is alive: where a placeholder ring may be drawn.</summary>
    public bool IsAnnouncingRing => !IsDead && State == CryptWardenState.WindingUpRing;

    /// <summary>How far the ring reaches (metres): the circle to draw.</summary>
    public float RingRadius => _values.RingRadius;

    private int RingWindUpTicks => SimulationClock.SecondsToTicks(_values.RingWindUpTime);

    // Ready and worth it: the player it goes after is close, and the pause since the last ring is over (shorter while a hurt ally stands in the ring).
    private bool RingIsDue(Level level, Player target)
    {
        // The cheap checks first: the lines of sight to the allies only count once the shorter pause is over.
        if (_ticksSinceRing < SimulationClock.SecondsToTicks(MathF.Min(_values.RingIntervalHurtAllies, _values.RingInterval))
            || EnemySteering.FlatDistance(Position, target.Position) > _values.RingTriggerRange)
        {
            return false;
        }

        var interval = AlliesInRing(level).Any(ally => ally.Health < ally.MaxHealth) ? _values.RingIntervalHurtAllies : _values.RingInterval;
        return _ticksSinceRing >= SimulationClock.SecondsToTicks(interval);
    }

    // The ring hits everybody in it, so it takes the turn of everybody who may be in it by then (issue #1403).
    private List<Player> PlayersNearTheRing(IReadOnlyList<Player> players) =>
        players.Where(player => !player.IsDead && EnemySteering.FlatDistance(Position, player.Position) <= _values.RingTriggerRange).ToList();

    private void BeginRing(Level level, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        State = CryptWardenState.WindingUpRing;
        _stateTicksLeft = RingWindUpTicks;
        events.Add(new CryptWardenRingWindUp(Id) { Place = Position, TicksToRelease = _stateTicksLeft });
        Stand(level, obstacles);
    }

    // Says so if the announcement of a ring is what breaks off now (issue #1608): whoever heard or saw it start must know.
    private void SayRingBroken(ICollection<GameEvent> events)
    {
        if (State == CryptWardenState.WindingUpRing)
        {
            events.Add(new CryptWardenRingBroken(Id) { Place = Position });
        }
    }

    private void WindUpRing(Level level, IReadOnlyList<Player> players, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        Stand(level, obstacles);
        if (--_stateTicksLeft > 0)
        {
            return;
        }

        var hurt = HurtPlayersInRing(level, players, events);
        var healed = HealAlliesInRing(level, events);
        events.Add(new CryptWardenRingReleased(Id, hurt, healed) { Place = Position });
        (_releaseAge, _releasePlace) = (0, ShownPosition);
        _ticksSinceRing = 0;
        State = CryptWardenState.Recovering;
        _stateTicksLeft = _recoverTicks;
    }

    // Less than RingHeight above its floor - or standing on a prop, or not high enough above it (issue #1780).
    private bool RingStrikes(Player player) =>
        player.Position.Y - Position.Y < _values.RingHeight
        || RaisedStand.IsStruck(player, Position.Y, _values.RingHeight, _raisedStand);

    // Every living player in the ring, not high enough in the air (RingStrikes) and seen by the warden. How many it hurt.
    private int HurtPlayersInRing(Level level, IReadOnlyList<Player> players, ICollection<GameEvent> events)
    {
        var hurt = 0;
        foreach (var player in players.Where(player => !player.IsDead && IsInRing(player.Position) && RingStrikes(player) && CanSee(level, player)))
        {
            player.TakeDamage(_values.RingDamage, events);
            hurt++;
        }

        return hurt;
    }

    // Gives every other living enemy in the ring its health back; one event for each that really got some. How many that were.
    private int HealAlliesInRing(Level level, ICollection<GameEvent> events)
    {
        var healed = 0;
        foreach (var ally in AlliesInRing(level).ToList())
        {
            var amount = ally.Heal(_values.RingHeal);
            if (amount > 0)
            {
                events.Add(new CryptWardenRingHealed(Id, ally.Id, amount) { Place = ally.ShownPosition });
                healed++;
            }
        }

        return healed;
    }

    // The other enemies that are alive, out of the floor, can be healed (Gorm cannot), inside the ring and in the warden's
    // sight (no wall between, as for a player) - never the warden itself.
    private IEnumerable<IEnemy> AlliesInRing(Level level) =>
        _others.Where(ally => !ReferenceEquals(ally, this) && !ally.IsDead && ally.IsOut && ally.CanBeHealed
            && IsInRing(ally.ShownPosition) && CanSee(level, ally));

    // The same line as to a player, to the middle of the ally's body.
    private bool CanSee(Level level, IEnemy ally) =>
        LineOfSight.IsClear(level, Position + new Vector3(0f, BodySizes.CryptWarden.EyeHeight, 0f), ally.ShownPosition + new Vector3(0f, ally.BodyMiddleHeight, 0f));

    private void AgeRelease()
    {
        if (_releaseAge >= 0)
        {
            _releaseAge++;
        }
    }

    private bool IsInRing(Vector3 point) => EnemySteering.FlatDistance(Position, point) <= _values.RingRadius;
}
