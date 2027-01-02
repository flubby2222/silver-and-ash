using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>What a crypt warden is doing right now.</summary>
public enum CryptWardenState
{
    /// <summary>Standing still until it notices a player (or is hit).</summary>
    Lurking,

    /// <summary>Walking after its target - slowly, and nothing else.</summary>
    Advancing,

    /// <summary>Drawing back its pole for the wide blow - always the same number of ticks.</summary>
    WindingUp,

    /// <summary>Resting after the blow - the moment to strike back.</summary>
    Recovering,

    /// <summary>Its staff planted, the light ring (issue #1332) swelling - always the same number of ticks, then it goes out.</summary>
    WindingUpRing,

    /// <summary>Its lantern raised, calling ghouls out of the floor (issue #1567) - always the same number of ticks, then they rise.</summary>
    WindingUpSummon,
}

/// <summary>
/// A target that takes less damage from some directions (the crypt warden's shield of armour and pole): the world asks
/// it, for every hit, how much of the damage gets through from where the attacker stands (see <see cref="GuardBonus"/>).
/// </summary>
internal interface IGuarded
{
    /// <summary>The share of a hit's damage that gets through when <paramref name="attacker"/> hits it: 1 = all of it.</summary>
    float DamageFactorFrom(Vector3 attacker);
}

/// <summary>
/// The crypt warden (issue #335): a heavy figure that advances slowly, takes hardly any damage from the front (an angle
/// around its looking direction, <see cref="CryptWardenBalance.FrontHalfAngle"/>) and normal damage from the side and
/// from behind, and has one wide blow: it draws back for a fixed time (<see cref="CryptWardenBalance.WindUpTime"/>),
/// then sweeps its pole over a wide arc. The start of the wind-up and the blow are one event each
/// (<see cref="CryptWardenWindUp"/>, <see cref="CryptWardenStruck"/>). It is made to be gone round - or struck after its
/// blow. It leaves only consumables behind (the world rolls them).
/// </summary>
public sealed partial class CryptWarden : IEnemy, IGuarded
{
    private readonly CryptWardenBalance _values;
    private readonly GraveChillBalance _chill;
    private readonly RaisedStandBalance _raisedStand;
    private readonly int _corpseTicks;
    private readonly int _windUpTicks;
    private readonly int _counterTicks;
    private readonly int _recoverTicks;
    private readonly float _frontCosine;
    private readonly float _swingCosine;
    private readonly EnemySteering _steering;
    private readonly Approach _approach;
    private readonly int _experience;

    private int _corpseTicksLeft;
    private int _stateTicksLeft;
    private bool _alerted;
    private Player? _target;
    private Level? _paths;
    private AttackTurns? _turns;

    /// <summary>Creates a crypt warden at <paramref name="position"/> (centre of its feet), looking along <paramref name="facing"/>.</summary>
    public CryptWarden(int id, Vector3 position, Vector3? facing = null, Balance? balance = null)
    {
        Id = id;
        Position = position;
        Facing = facing ?? Vector3.UnitZ;

        balance ??= Balance.Default;
        _values = balance.CryptWarden;
        Knockback = new Knockback(_values.KnockbackFactor);
        _chill = balance.StatusEffects.GraveChill;
        _raisedStand = balance.RaisedStand;
        _experience = balance.Experience.CryptWarden;
        _corpseTicks = SimulationClock.SecondsToTicks(_values.CorpseTime);
        _windUpTicks = SimulationClock.SecondsToTicks(_values.WindUpTime);
        _counterTicks = SimulationClock.SecondsToTicks(balance.Counter.Window);
        _recoverTicks = SimulationClock.SecondsToTicks(_values.RecoverTime);
        _frontCosine = MathF.Cos(_values.FrontHalfAngle * MathF.PI / 180f);
        _swingCosine = MathF.Cos(_values.SwingHalfAngle * MathF.PI / 180f);
        _steering = new EnemySteering(
            BodySizes.CryptWarden.Radius, BodySizes.CryptWarden.Height, balance.Player.Gravity,
            SimulationClock.SecondsToTicks(_values.RepathTime));
        _approach = new Approach(_steering, BodySizes.CryptWarden.Radius, BodySizes.CryptWarden.Height);
        MaxHealth = _values.MaxHealth;
        Health = MaxHealth;
    }

    public int Id { get; }

    /// <summary>The world's searches for ways that fit a body, which its enemies share and take turns at (issue #1510).</summary>
    internal FittedWaySearches FittedWays { set => _steering.FittedWays = value; }

    /// <summary>Centre of its feet in world coordinates.</summary>
    public Vector3 Position { get; private set; }

    /// <summary>Its movement in metres per second.</summary>
    public Vector3 Velocity { get; private set; }

    /// <summary>The flat direction it looks in (length 1) - where its front is.</summary>
    public Vector3 Facing { get; private set; }

    /// <summary>The status effects it carries (issue #504).</summary>
    public StatusEffects Status { get; } = new();

    /// <summary>Its stagger from a charged melee blow (issue #1086).</summary>
    public Stagger Stagger { get; } = new();

    /// <summary>What it is doing right now.</summary>
    public CryptWardenState State { get; private set; } = CryptWardenState.Lurking;

    /// <summary>How far the wind-up has come: 0 at its start, 1 at the blow. 0 in every other state. For drawing.</summary>
    public float WindUpProgress => State == CryptWardenState.WindingUp ? 1f - ((float)_stateTicksLeft / _windUpTicks) : 0f;

    /// <summary>How far the recovery after the blow has come: 0 at the blow, 1 when it is over. 0 in every other state. For drawing.</summary>
    public float RecoverProgress => State == CryptWardenState.Recovering ? 1f - ((float)_stateTicksLeft / _recoverTicks) : 0f;

    /// <summary>True while it draws back for the blow and is alive: the pose with the raised pole and the red eye (<see cref="Presentation.CryptWardenStance.Announce"/>).</summary>
    public bool IsAnnouncingBlow => !IsDead && State == CryptWardenState.WindingUp;

    /// <summary>The end of the warning of its blow, its ring or its call, in which a charged blow counters it (issue #1087). Dead, it stands as it did at the death.</summary>
    public CounterWindow CounterWindow => State switch
    {
        CryptWardenState.WindingUp => CounterWindow.Of(_stateTicksLeft, _windUpTicks, _counterTicks),
        CryptWardenState.WindingUpRing => CounterWindow.Of(_stateTicksLeft, RingWindUpTicks, _counterTicks),
        CryptWardenState.WindingUpSummon => CounterWindow.Of(_stateTicksLeft, SummonWindUpTicks, _counterTicks),
        _ => default,
    };

    /// <summary>The health it starts with.</summary>
    public int MaxHealth { get; }

    /// <summary>Current health; 0 when dead.</summary>
    public int Health { get; private set; }

    /// <summary>True once its health reached 0.</summary>
    public bool IsDead => Health == 0;

    bool IEnemy.CanBeHealed => true;

    float IEnemy.BodyMiddleHeight => BodySizes.CryptWarden.Height / 2f;

    int IEnemy.Heal(int amount)
    {
        var given = Healing.Amount(Health, MaxHealth, amount);
        Health += given;
        return given;
    }

    /// <summary>The crypt warden is the stronger elite (issue #1315).</summary>
    public EnemyClass Class => EnemyClass.ElitePlus;

    /// <summary>So many ticks its body lies after death before it is gone.</summary>
    public int CorpseTicks => _corpseTicks;

    /// <summary>True when the dead body has disappeared - it is no longer drawn.</summary>
    public bool IsGone => IsDead && _corpseTicksLeft == 0;

    /// <summary>Coming out of the floor (issue #424): in a combat room it waits hidden until the room seals.</summary>
    public Emergence Emergence { get; } = new();

    /// <summary>Where it is drawn: its position, sunk into the floor while it is hidden or rising.</summary>
    public Vector3 ShownPosition => Position + Emergence.Offset;

    /// <summary>
    /// The push of a counter (issue #1087): it is heavy and only slides a little. Without a counter it stands firm, against
    /// the club as against the pull of the whip (<see cref="IEnemy.OnlyCountersMoveIt"/>).
    /// </summary>
    public Knockback Knockback { get; }

    Knockback? IEnemy.Knockback => Knockback;

    bool IEnemy.OnlyCountersMoveIt => true;

    public bool IsHittable => !IsDead && Emergence.IsPresent;

    public CylinderBody Body => new(Position, BodySizes.CryptWarden.Radius, BodySizes.CryptWarden.Height);

    /// <summary>A point alone says nothing: its helmet and armour leave no weak spot but the wound on its back (<see cref="ZoneAlong"/>).</summary>
    public HitZone ZoneAt(Vector3 point) => HitZone.Body;

    internal void PlaceAt(Vector3 position) => Position = position;

    void IEnemy.PlaceAt(Vector3 position) => PlaceAt(position);

    (int X, int Z)? IEnemy.WaitingCell => _approach.WaitingCell;

    bool IEnemy.HasNoticed(Player player) => ReferenceEquals(_target, player) || (_alerted && _target is null);

    void IEnemy.TakeTurns(AttackTurns turns) => _turns = turns;

    // A counter breaks the attack off; the shove of an enemy that flies into it (issue #1035) only moves it. Neither holds it up.
    int? IEnemy.TicksToImpact => IsAnnouncingBlow || IsAnnouncingRing ? _stateTicksLeft : null;

    bool IEnemy.IsHidden => Emergence.IsHidden;

    bool IEnemy.IsOut => Emergence.IsPresent;

    bool IEnemy.ComesOutThisTick => Emergence.EndsWithNextTick;

    // It waits inside the floor: sunk by its own height.
    void IEnemy.HideAt(Level level, Vector3 floor)
    {
        PlaceAt(floor);
        Emergence.Hide(new Vector3(0f, -BodySizes.CryptWarden.Height, 0f));
    }

    void IEnemy.Emerge(int ticks) => Emergence.Start(ticks);

    float IEnemy.StepHeight => BodySizes.Player.StepHeight;

    bool IEnemy.WalksOnTheFloor => true;

    int IEnemy.Experience => _experience;

    /// <summary>
    /// The share of a hit's damage that gets through when it comes from <paramref name="attacker"/>: only
    /// <see cref="CryptWardenBalance.FrontDamageFactor"/> if the attacker is in front of it (within
    /// <see cref="CryptWardenBalance.FrontHalfAngle"/> of where it looks), otherwise all of it.
    /// </summary>
    public float DamageFactorFrom(Vector3 attacker) => IsInFront(attacker, _frontCosine) ? _values.FrontDamageFactor : 1f;

    public int TakeDamage(int damage, ICollection<GameEvent> events, bool critical = false, DamageKind kind = DamageKind.Strike)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        ArgumentNullException.ThrowIfNull(events);
        if (IsDead)
        {
            return 0;
        }

        Health = Math.Max(0, Health - damage);
        events.Add(new CryptWardenHit(Id, damage, critical) { Kind = kind, Place = Position });

        // Being hit wakes it up, even if it never saw the attacker.
        _alerted = true;
        if (IsDead)
        {
            _corpseTicksLeft = _corpseTicks;
            events.Add(new CryptWardenDied(Id) { Place = Position });
        }

        return damage;
    }

    /// <summary>
    /// One tick of behaviour: notice players, advance, draw back, strike. <paramref name="obstacles"/> are the bodies it
    /// cannot walk through; <paramref name="paths"/> is the level it finds its way in, if that differs (chests are wall there).
    /// </summary>
    public void Act(
        Level level, IReadOnlyList<Player> players, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events,
        Level? paths = null) =>
        Act(level, players, obstacles, events, paths, []);

    /// <summary>As the public one; <paramref name="others"/> are the enemies of the world (itself among them): the ones its ring heals; <paramref name="caller"/> brings the ghouls it calls (none: it never calls).</summary>
    internal void Act(
        Level level, IReadOnlyList<Player> players, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events,
        Level? paths, IEnumerable<IEnemy> others, IGhoulCaller? caller = null)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(obstacles);
        ArgumentNullException.ThrowIfNull(events);
        _paths = paths;
        _others = others;
        _caller = caller;
        if (IsDead)
        {
            Velocity = Vector3.Zero;
            return;
        }

        if (Stun.Holds(Status))
        {
            BeStunned(level, obstacles, events);
            return;
        }

        // A recovery that has begun runs to its end first (issue #1331: the film of the blow must not jump to rest on the fatal hit).
        if (_target is { IsDead: true } && State != CryptWardenState.Recovering)
        {
            SayRingBroken(events);
            SaySummonBroken(events);
            State = CryptWardenState.Lurking;
            _target = null;
            _alerted = false;
        }

        if (State == CryptWardenState.Lurking && !Notice(level, players, obstacles))
        {
            return;
        }

        _ticksSinceRing++;
        _ticksSinceSummon++;

        switch (State)
        {
            case CryptWardenState.Advancing:
                Advance(level, players, obstacles, events);
                break;
            case CryptWardenState.WindingUp:
                WindUp(level, obstacles, events);
                break;
            case CryptWardenState.Recovering:
                Recover(level, obstacles, events);
                break;
            case CryptWardenState.WindingUpRing:
                WindUpRing(level, players, obstacles, events);
                break;
            case CryptWardenState.WindingUpSummon:
                WindUpSummon(level, obstacles, events);
                break;
        }
    }

    // Looks for a player to go after (online co-op: one of THE players, a living one). False if there is none yet.
    private bool Notice(Level level, IReadOnlyList<Player> players, IReadOnlyList<CylinderBody> obstacles)
    {
        _target = EnemySteering.ChooseTarget(players, Position, player => CanSee(level, player), _alerted);
        if (_target is null)
        {
            Stand(level, obstacles);
            return false;
        }

        State = CryptWardenState.Advancing;
        return true;
    }

    private void Advance(Level level, IReadOnlyList<Player> players, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        // It staggers (issue #1086) or slides (issue #1087): it does not come on and begins neither a blow nor its ring nor a call.
        if (Stagger.IsActive || Knockback.IsActive)
        {
            Stand(level, obstacles);
            return;
        }

        // The rarest attack first: after the others it would hardly get its turn next to a player.
        if (SummonIsDue())
        {
            BeginSummon(level, obstacles, events);
            return;
        }

        var target = _target!;
        if (RingIsDue(level, target) && MayBegin(PlayersNearTheRing(players), RingWindUpTicks))
        {
            BeginRing(level, obstacles, events);
            return;
        }

        if (!InReach(target, _values.AttackReach) || _steering.MustGoRoundTo(level, Position, Eye, target))
        {
            Walk(level, target, obstacles);
            return;
        }

        if (!MayBegin([target], _windUpTicks))
        {
            AwaitTurn(level, target, obstacles);
            return;
        }

        // Commit to a direction: the blow sweeps round where it faces now. Going round it helps.
        FaceTowards(target.Position);
        State = CryptWardenState.WindingUp;
        _stateTicksLeft = _windUpTicks;
        events.Add(new CryptWardenWindUp(Id) { Place = Position });
        Stand(level, obstacles);
    }

    private bool MayBegin(IReadOnlyList<Player> targets, int ticksToImpact) => _turns?.TryTake(this, targets, ticksToImpact) != false;

    // Another attack is on its way to the target (issue #1403): it stays in reach, looks at the target and goes round it.
    private void AwaitTurn(Level level, Player target, IReadOnlyList<CylinderBody> obstacles)
    {
        FaceTowards(target.Position);
        var speed = _values.Speed * _turns!.WaitPace * GraveChill.Pace(Status, _chill);
        var round = new ProwlRound(target.Position, _values.AttackReach, speed, _turns.WaitSideTicks);
        Move(level, _steering.Prowl(WaysIn(level), level, Position, Eye, Velocity, target, round, obstacles, Id), obstacles);
    }

    private void WindUp(Level level, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        Stand(level, obstacles);
        if (--_stateTicksLeft > 0)
        {
            return;
        }

        var hit = Strikes(level, _target!);
        if (hit)
        {
            _target!.TakeDamage(_values.SwingDamage, events);
        }

        events.Add(new CryptWardenStruck(Id, hit) { Place = Position });
        State = CryptWardenState.Recovering;
        _stateTicksLeft = _recoverTicks;
    }

    private void Recover(Level level, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        Stand(level, obstacles);
        if (--_stateTicksLeft > 0)
        {
            return;
        }

        // Rested: carry on in the same tick's next one - walk again, or draw back at once if the player is still close.
        State = CryptWardenState.Advancing;
    }

    // Stunned (issue #509): it stands still; a blow it draws back for breaks off and no blow comes.
    private void BeStunned(Level level, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        BreakOffAttack(events);
        Stand(level, obstacles);
    }

    bool IEnemy.BreakOffAttack(ICollection<GameEvent> events) => BreakOffAttack(events);

    // Drops the blow it draws back for, the ring or the call it announces; it advances again. False if it announces none.
    private bool BreakOffAttack(ICollection<GameEvent> events)
    {
        if (State is not (CryptWardenState.WindingUp or CryptWardenState.WindingUpRing or CryptWardenState.WindingUpSummon))
        {
            return false;
        }

        SayRingBroken(events);
        SaySummonBroken(events);
        State = CryptWardenState.Advancing;
        _stateTicksLeft = 0;
        return true;
    }

    private bool CanSee(Level level, Player player) =>
        EnemySteering.CanSee(level, Position, Eye, player, _values.SightRange, SightMeasure.AlongTheFloor);

    private Vector3 Eye => Position + new Vector3(0f, BodySizes.CryptWarden.EyeHeight, 0f);

    private bool InReach(Player player, float reach) =>
        EnemySteering.FlatDistance(Position, player.Position) <= reach
        && MathF.Abs(player.Position.Y - Position.Y) < BodySizes.CryptWarden.Height;

    /// <summary>The blow lands on <paramref name="player"/>: within its hit reach, inside the wide arc - and nothing in between.</summary>
    private bool Strikes(Level level, Player player) =>
        InReach(player, _values.HitReach) && IsInFront(player.Position, _swingCosine)
        && EnemySteering.BlowReaches(level, Eye, player);

    private bool IsInFront(Vector3 point, float cosine)
    {
        var toPoint = (point - Position) with { Y = 0f };
        return toPoint.LengthSquared() < 0.0001f || Vector3.Dot(Vector3.Normalize(toPoint), Facing) >= cosine;
    }

    private Level WaysIn(Level level) => _paths is { } paths && !paths.CellAt(Position).IsSolid ? paths : level;

    private void Walk(Level level, Player target, IReadOnlyList<CylinderBody> obstacles)
    {
        var next = _approach.Next(WaysIn(level), level, Position, target, _others);
        if (next is not { } point || EnemySteering.FlatDistance(Position, point) < 0.001f)
        {
            if (_approach.Waits)
            {
                FaceTowards(target.Position);
            }

            Stand(level, obstacles);
            return;
        }

        FaceTowards(_steering.PastSolids(level, Position, point));
        Move(level, Facing * (_values.Speed * GraveChill.Pace(Status, _chill)), obstacles);
    }

    // It does not walk; a push still moves it (the only place where it does, once a tick).
    private void Stand(Level level, IReadOnlyList<CylinderBody> obstacles)
    {
        Move(level, Knockback.Velocity, obstacles);
        Knockback.Tick();
    }

    private void Move(Level level, Vector3 flatVelocity, IReadOnlyList<CylinderBody> obstacles) =>
        (Position, Velocity) = _steering.Walk(level, Position, Velocity, flatVelocity, obstacles);

    private void FaceTowards(Vector3 point) => Facing = EnemySteering.FacingTowards(Position, point, Facing);

    /// <summary>Advances the timers by one tick: it rises further out of the floor; a dead body disappears after a while.</summary>
    public void Tick(ICollection<GameEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        Emergence.Tick();
        AgeRelease();
        if (_corpseTicksLeft > 0)
        {
            _corpseTicksLeft--;
        }
    }
}
