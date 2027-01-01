using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>What a crossbow skeleton is doing right now.</summary>
public enum CrossbowSkeletonState
{
    /// <summary>Standing still until it notices a player (or is hit).</summary>
    Lurking,

    /// <summary>Facing its target, crossbow lowered; walks up if the target is too far away. Waits for its next shot.</summary>
    Ready,

    /// <summary>Spanning and taking aim - always the same number of ticks, then the bolt flies.</summary>
    Announcing,

    /// <summary>Recoil after the shot, until it stands again.</summary>
    Settling,

    /// <summary>Taking the crossbow down: a player came too near while it was spanning.</summary>
    BreakingOff,

    /// <summary>Turned round and running away from players who are too near. It neither spans nor shoots.</summary>
    Evading,

    /// <summary>Cowering: a player is too near and there is no way out. It neither spans nor shoots.</summary>
    Cornered,

    /// <summary>Turning back and collecting itself after backing away.</summary>
    Regrouping,
}

/// <summary>
/// The crossbow skeleton (issue #334): a shooter that keeps its distance. It announces every shot by spanning its crossbow
/// for a fixed time (<see cref="CrossbowSkeletonBalance.WindUpTime"/>) and shoots a slow, visible bolt. When a player it
/// sees comes nearer than <see cref="CrossbowSkeletonBalance.EvadeRange"/>, it drops everything and runs, until everybody
/// is <see cref="CrossbowSkeletonBalance.EvadeEndRange"/> away; meanwhile it does not attack, and spanning starts afresh
/// afterwards. It only begins to span if its bolt would get to the player (<see cref="CrossbowBoltLine"/>); if something is in
/// the way of the bolt, it goes to a place where nothing is (<see cref="ShootingPlace"/>). It also waits until its bolt would
/// not arrive together with the attack of another enemy (<see cref="AttackTurns"/>, issue #1403). If a player is on ground too
/// high for it to get to, it shoots from as far away as it sees and stays on its own podium (<see cref="CutOff"/>,
/// <see cref="EvenGround"/>, issue #1871). A hit does not disturb its
/// spanning (provisional); only a counter in the last moment before the shot (<see cref="CounterWindow"/>, issue #1087) and a stun break it off. It leaves only consumables behind.
/// </summary>
public sealed class CrossbowSkeleton : IEnemy
{
    // Degrees per tick, and per tick more or less: it swings round and slows down again before it looks where it wants to.
    private const float TurnFastest = 17f;
    private const float TurnQuicker = 4.5f;
    private const float WalkTurnFastest = 6f;
    private const float WalkTurnQuicker = 1.2f;
    private const float AimTurnFastest = 2f;
    private const float AimTurnQuicker = 0.4f;

    // It starts to span only when it looks at its target this well, and shoots at most this far beside its crossbow (degrees).
    private const float LooksAt = 6f;
    private const float WidestAim = 12f;

    // So close to its place to shoot from it is there, in metres.
    private const float ArrivesWithin = 0.05f;

    // Slower than this it stands (m/s): the feet rest.
    private const float Standing = 0.15f;

    private readonly CrossbowSkeletonBalance _values;
    private readonly GraveChillBalance _chill;
    private readonly int _corpseTicks;
    private readonly int _windUpTicks;
    private readonly int _counterTicks;
    private readonly int _recoverTicks;
    private readonly int _pauseTicks;
    private readonly EnemySteering _steering;
    private readonly int _experience;
    private readonly EscapeMemory _escape = new();
    private readonly CutOff _cutOff;

    private int _corpseTicksLeft;
    private int _pauseLeft;
    private bool _alerted;
    private bool _walksUp;
    private bool _shootsNow;
    private float _yaw;
    private float _turning;
    private float _speed;
    private Vector3 _aimsAlong;
    private Vector3? _way;
    private ShootingPlace? _place;
    private Level? _placeGround;
    private Level? _placeWays;
    private int _placeTicks;
    private Vector3 _lookedFrom;
    private int _searchLeft;
    private bool _pullsUp;
    private Player? _target;
    private Level? _paths;
    private Level? _level;
    private AttackTurns? _turns;

    /// <summary>Creates a crossbow skeleton at <paramref name="position"/> (centre of its feet), looking along <paramref name="facing"/>.</summary>
    public CrossbowSkeleton(int id, Vector3 position, Vector3? facing = null, Balance? balance = null)
    {
        Id = id;
        Position = position;
        var looks = facing ?? Vector3.UnitZ;
        _yaw = YawOf(looks);

        balance ??= Balance.Default;
        _values = balance.CrossbowSkeleton;
        _chill = balance.StatusEffects.GraveChill;
        _experience = balance.Experience.CrossbowSkeleton;
        _corpseTicks = SimulationClock.SecondsToTicks(_values.CorpseTime);
        _windUpTicks = Math.Max(1, SimulationClock.SecondsToTicks(_values.WindUpTime));
        _counterTicks = SimulationClock.SecondsToTicks(balance.Counter.Window);
        _recoverTicks = Math.Max(1, SimulationClock.SecondsToTicks(_values.RecoverTime));
        _pauseTicks = SimulationClock.SecondsToTicks(_values.PauseTime);
        // Close round a column it would come upon the player it keeps away from, run off again and end with its back to a wall
        // (issue #1731).
        _steering = new EnemySteering(
            BodySizes.CrossbowSkeleton.Radius, BodySizes.CrossbowSkeleton.Height, balance.Player.Gravity,
            SimulationClock.SecondsToTicks(_values.RepathTime), goesRound: false);
        _cutOff = new CutOff(BodySizes.Player.StepHeight);
        Knockback = new Knockback(_values.KnockbackFactor);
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

    /// <summary>The flat direction it looks in (length 1).</summary>
    public Vector3 Facing => DirectionOf(_yaw);

    /// <summary>The status effects it carries (issue #504).</summary>
    public StatusEffects Status { get; } = new();

    /// <summary>The stagger from a charged melee blow (issue #1086).</summary>
    public Stagger Stagger { get; } = new();

    /// <summary>What it is doing right now.</summary>
    public CrossbowSkeletonState State { get; private set; } = CrossbowSkeletonState.Lurking;

    /// <summary>Ticks since its state began.</summary>
    public int StateTicks { get; private set; }

    /// <summary>How far the announcement has come: 0 at its start, 1 at the shot. 0 in every other state. For drawing.</summary>
    public float WindUpProgress => State == CrossbowSkeletonState.Announcing ? (float)StateTicks / _windUpTicks : 0f;

    /// <summary>The end of its announcement, in which a charged blow counters it (issue #1087). Dead, it stands as it did at the death.</summary>
    public CounterWindow CounterWindow =>
        CounterWindow.Of(State == CrossbowSkeletonState.Announcing ? _windUpTicks - StateTicks : 0, _windUpTicks, _counterTicks);

    /// <summary>How far the settling after the shot has come, 0 to 1. 0 in every other state. For drawing.</summary>
    public float RecoverProgress => State == CrossbowSkeletonState.Settling ? (float)StateTicks / _recoverTicks : 0f;

    /// <summary>Ticks it has been walking or running without a stop; 0 while it stands. Its steps follow from it (<see cref="CrossbowSkeletonGait"/>). For drawing.</summary>
    public int GaitTicks { get; private set; }

    /// <summary>True if the steps of <see cref="GaitTicks"/> are those of running away, not of walking.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>What it has its eyes on: the player it is afraid of or goes after; null while it knows of nobody. For drawing.</summary>
    public Vector3? Watches { get; private set; }

    /// <summary>The health it starts with.</summary>
    public int MaxHealth { get; }

    /// <summary>Current health; 0 when dead.</summary>
    public int Health { get; private set; }

    /// <summary>True once its health reached 0.</summary>
    public bool IsDead => Health == 0;

    bool IEnemy.CanBeHealed => true;

    float IEnemy.BodyMiddleHeight => BodySizes.CrossbowSkeleton.Height * 0.6f;

    int IEnemy.Heal(int amount)
    {
        var given = Healing.Amount(Health, MaxHealth, amount);
        Health += given;
        return given;
    }

    /// <summary>An elite (verdict of 2026-12-25 on issue #334): the golden bar with the blue gem, as the variant ghoul.</summary>
    public EnemyClass Class => EnemyClass.Elite;

    /// <summary>True when the bones have disappeared - it is no longer drawn.</summary>
    public bool IsGone => IsDead && _corpseTicksLeft == 0;

    /// <summary>Coming out of the floor (issue #424): in a combat room it waits hidden until the room seals.</summary>
    public Emergence Emergence { get; } = new();

    /// <summary>Where it is drawn: its position, sunk into the floor while it is hidden or rising.</summary>
    public Vector3 ShownPosition => Position + Emergence.Offset;

    /// <summary>
    /// The push of a counter (issue #1087): it is heavy and only slides a little. Without a counter no push moves it, but the
    /// whip always pulls it in (<see cref="IEnemy.CanBePulled"/>): it runs away and shoots from afar.
    /// </summary>
    public Knockback Knockback { get; }

    Knockback? IEnemy.Knockback => Knockback;

    bool IEnemy.OnlyCountersMoveIt => true;

    bool IEnemy.CanBePulled => true;

    public bool IsHittable => !IsDead && Emergence.IsPresent;

    public CylinderBody Body => new(Position, BodySizes.CrossbowSkeleton.Radius, BodySizes.CrossbowSkeleton.Height);

    /// <summary>What a shot can hit: its narrow bones up to the neck, and the skull.</summary>
    public IReadOnlyList<CylinderBody> ShotBodies =>
    [
        new(Position, BodySizes.CrossbowSkeleton.TorsoRadius, BodySizes.CrossbowSkeleton.HeadBottom),
        new(
            Position + new Vector3(0f, BodySizes.CrossbowSkeleton.HeadBottom, 0f), BodySizes.CrossbowSkeleton.HeadRadius,
            BodySizes.CrossbowSkeleton.Height - BodySizes.CrossbowSkeleton.HeadBottom),
    ];

    /// <summary>The skull is the weak spot.</summary>
    public HitZone ZoneAt(Vector3 point)
    {
        var flat = EnemySteering.FlatDistance(point, Position);
        return point.Y >= Position.Y + BodySizes.CrossbowSkeleton.HeadBottom && flat <= BodySizes.CrossbowSkeleton.HeadRadius + 0.01f
            ? HitZone.Head
            : HitZone.Body;
    }

    internal void PlaceAt(Vector3 position) => Position = position;

    void IEnemy.PlaceAt(Vector3 position) => PlaceAt(position);

    bool IEnemy.HasNoticed(Player player) => ReferenceEquals(_target, player) || (_alerted && _target is null);

    void IEnemy.TakeTurns(AttackTurns turns) => _turns = turns;

    // Until its bolt arrives, not until it is shot. A pull of the whip holds the spanning up for as long as it lasts.
    int? IEnemy.TicksToImpact =>
        !IsDead && State == CrossbowSkeletonState.Announcing && _target is { IsDead: false } target && _level is { } level
            ? TicksToImpact(level, target, _windUpTicks - StateTicks) + Knockback.TicksLeft
            : null;

    bool IEnemy.IsHidden => Emergence.IsHidden;

    bool IEnemy.IsOut => Emergence.IsPresent;

    bool IEnemy.ComesOutThisTick => Emergence.EndsWithNextTick;

    // It waits inside the floor: sunk by its own height.
    void IEnemy.HideAt(Level level, Vector3 floor)
    {
        PlaceAt(floor);
        Emergence.Hide(new Vector3(0f, -BodySizes.CrossbowSkeleton.Height, 0f));
    }

    void IEnemy.Emerge(int ticks) => Emergence.Start(ticks);

    float IEnemy.StepHeight => BodySizes.Player.StepHeight;

    bool IEnemy.WalksOnTheFloor => true;

    int IEnemy.Experience => _experience;

    public int TakeDamage(int damage, ICollection<GameEvent> events, bool critical = false, DamageKind kind = DamageKind.Strike)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        ArgumentNullException.ThrowIfNull(events);
        if (IsDead)
        {
            return 0;
        }

        Health = Math.Max(0, Health - damage);
        events.Add(new CrossbowSkeletonHit(Id, damage, critical) { Kind = kind, Place = Position });

        // Being hit wakes it up, even if it never saw the attacker.
        _alerted = true;
        if (IsDead)
        {
            _corpseTicksLeft = _corpseTicks;
            events.Add(new CrossbowSkeletonDied(Id) { Place = Position });
        }

        return damage;
    }

    /// <summary>
    /// One tick of behaviour: notice players, keep the distance, span, shoot. <paramref name="obstacles"/> are the bodies it
    /// cannot walk through; <paramref name="paths"/> is the level it finds its way in, if that differs (chests are wall there).
    /// The shot itself is an event (<see cref="CrossbowSkeletonShot"/>) - the world lets the bolt fly.
    /// </summary>
    public void Act(
        Level level, IReadOnlyList<Player> players, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events,
        Level? paths = null)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(obstacles);
        ArgumentNullException.ThrowIfNull(events);
        _paths = paths;
        _level = level;
        if (IsDead)
        {
            Velocity = Vector3.Zero;
            return;
        }

        // Hurled back by a counter or pulled in by the whip: it slides and does nothing else meanwhile (its wind-up waits, as
        // with the ghoul). Only the crossbow it has let go of comes down on the way.
        if (Knockback.IsActive)
        {
            StateTicks += State == CrossbowSkeletonState.BreakingOff ? 1 : 0;
            Halt();
            Move(level, Knockback.Velocity, obstacles);
            Knockback.Tick();
            return;
        }

        if (Stun.Holds(Status))
        {
            BreakOffAnnouncement(events);
            Halt();
            Move(level, Vector3.Zero, obstacles);
            return;
        }

        _pauseLeft = Math.Max(0, _pauseLeft - 1);

        // It staggers (issue #1086): it neither walks nor runs and does not begin to span. What it has begun runs on.
        if (Stagger.IsActive && !IsShooting)
        {
            Halt();
            Move(level, Vector3.Zero, obstacles);
            return;
        }

        StateTicks++;
        _escape.Watch(players);
        KeepDistance(level, players, events);
        var goal = State switch
        {
            CrossbowSkeletonState.Lurking => Lurk(level, players),
            CrossbowSkeletonState.Ready => BeReady(level, players, obstacles, events),
            CrossbowSkeletonState.Announcing => Announce(events),
            CrossbowSkeletonState.Settling => Wait(_recoverTicks, CrossbowSkeletonState.Ready),
            CrossbowSkeletonState.BreakingOff => Wait(CrossbowSkeletonGait.BreakOff, CrossbowSkeletonState.Ready),
            CrossbowSkeletonState.Evading => Evade(level, players, obstacles),
            CrossbowSkeletonState.Cornered => Cower(level, players, obstacles, events),
            _ => Regroup(level, players),
        };
        Watches = Threats(level, players, _values.EvadeEndRange) is [var nearest, ..] ? nearest : _target?.Position;
        Go(level, goal, obstacles, events);
    }

    /// <summary>Advances the timers by one tick: it rises further out of the floor; the bones disappear after a while.</summary>
    public void Tick(ICollection<GameEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        Emergence.Tick();
        if (_corpseTicksLeft > 0)
        {
            _corpseTicksLeft--;
        }
    }

    // From the first tick of spanning until it stands again after the shot, or has taken the crossbow down.
    private bool IsShooting =>
        State is CrossbowSkeletonState.Announcing or CrossbowSkeletonState.Settling or CrossbowSkeletonState.BreakingOff;

    // What a tick of its behaviour asks its legs for: where to look, how quickly to turn, how fast to go that way.
    private readonly record struct Goal(Vector3? LookAlong, float Speed = 0f, bool Runs = false, bool Aims = false);

    private void Enter(CrossbowSkeletonState state)
    {
        State = state;
        StateTicks = 0;
    }

    // Before everything else: is a player too near? Whatever it was doing, it lets go of it.
    private void KeepDistance(Level level, IReadOnlyList<Player> players, ICollection<GameEvent> events)
    {
        if (State is CrossbowSkeletonState.Evading or CrossbowSkeletonState.Cornered
            || (State == CrossbowSkeletonState.BreakingOff && StateTicks < CrossbowSkeletonGait.BreakOff)
            || Threats(level, players, _values.EvadeRange).Count == 0)
        {
            return;
        }

        // While it staggers it takes the crossbow down as ever, but it does not run yet.
        if (!BreakOffAnnouncement(events) && !Stagger.IsActive)
        {
            BeginToEvade(events);
        }
    }

    bool IEnemy.BreakOffAttack(ICollection<GameEvent> events) => BreakOffAnnouncement(events);

    private bool BreakOffAnnouncement(ICollection<GameEvent> events)
    {
        if (State != CrossbowSkeletonState.Announcing)
        {
            return false;
        }

        events.Add(new CrossbowSkeletonBrokeOff(Id) { Place = Position });
        Enter(CrossbowSkeletonState.BreakingOff);
        return true;
    }

    private void BeginToEvade(ICollection<GameEvent> events)
    {
        events.Add(new CrossbowSkeletonTurnedToFlee(Id) { Place = Position });
        _alerted = true;
        _walksUp = false;
        _way = null;
        _place = null;
        Enter(CrossbowSkeletonState.Evading);
    }

    private Goal Lurk(Level level, IReadOnlyList<Player> players)
    {
        ChooseTarget(level, players);
        if (_target is not null)
        {
            Enter(CrossbowSkeletonState.Ready);
        }

        return new Goal(null);
    }

    private Goal BeReady(
        Level level, IReadOnlyList<Player> players, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        ChooseTarget(level, players);
        if (_target is not { } target)
        {
            _alerted = false;
            _place = null;
            Enter(CrossbowSkeletonState.Lurking);
            return new Goal(null);
        }

        _searchLeft--;
        if (GoToThePlace(level, target) is { } aside)
        {
            return aside;
        }

        var distance = EnemySteering.FlatDistance(Position, target.Position);
        var sees = CanSee(level, target, _values.SightRange);
        _walksUp = !sees || distance > (_walksUp ? _values.StandRange : _values.ApproachRange);
        if (_walksUp && WalkUp(level, target) is { } closer)
        {
            return closer;
        }

        if (_walksUp && IsOutOfReach(level, target))
        {
            // No way leads up to him (issue #1871): it shoots from where it is, or from where it sees him.
            _walksUp = false;
            if (!sees)
            {
                LookForAPlace(level, players, target, obstacles);
            }
        }

        var look = target.Position - Position;
        var spans = _pauseLeft == 0 && _speed < Standing && MathF.Abs(Turn(_yaw, YawOf(look))) < LooksAt;
        if (!sees || _walksUp || (!spans && StateTicks % CrossbowSkeletonGait.LooksEvery != 0))
        {
            return new Goal(look);
        }

        if (!CrossbowBoltLine.IsFree(level, Position, target, _values.BoltRadius))
        {
            LookForAPlace(level, players, target, obstacles);
        }
        else if (spans && MayBegin(level, target))
        {
            _escape.Forget();
            _aimsAlong = look;
            Enter(CrossbowSkeletonState.Announcing);
            events.Add(new CrossbowSkeletonWindUp(Id) { Place = Position });
        }

        return new Goal(look);
    }

    // Nearer to the target, or null if no way leads there.
    private Goal? WalkUp(Level level, Player target)
    {
        if (IsOutOfReach(level, target)
            || _steering.NextPoint(WaysIn(level), level, FootholdIn(level), FootholdOf(level, target, target.Position)) is not { } next)
        {
            return null;
        }

        return EnemySteering.FlatDistance(Position, next) > 0.001f
            ? new Goal(_steering.PastSolids(level, Position, next) - Position, _values.WalkSpeed)
            : null;
    }

    // Whether only the height of the floor keeps it from the target (issue #1871). In the air he counts as where he stood last: in
    // a jump from one podium to the next there is a way to the floor below him, but he need not come down there. Until he has,
    // it does not go there. Asked in the level itself: behind a chest it waits as ever, also if that stands on the only steps up.
    private bool IsOutOfReach(Level level, Player target) =>
        _cutOff.IsSo(level, FootholdIn(level), FootholdOf(level, target, target.IsGrounded ? target.Position : target.LastFooting));

    // Whether nothing else lands on the target at the same time as its bolt would (issue #1403). If not, it stands there with
    // the crossbow lowered, keeps its eyes on the target and asks again.
    private bool MayBegin(Level level, Player target) =>
        _turns?.TryTake(this, [target], TicksToImpact(level, target, _windUpTicks)) != false;

    // The bolt flies on in the tick it is shot, so that one is no tick of its own.
    private int TicksToImpact(Level level, Player target, int ticksToShot)
    {
        var look = (target.Position - Position) with { Y = 0f };
        var origin = CrossbowBoltLine.Origin(level, Position, look.LengthSquared() < 0.0001f ? Facing : Vector3.Normalize(look));
        return ticksToShot + BoltFlight.Ticks(origin, CrossbowBoltLine.Goal(target), _values.BoltRadius, _values.BoltSpeed) - 1;
    }

    // It sees the player, but its bolt would not get to him, or it cannot get to where it sees him. It searches only every so
    // often: he may be walking about. It stays on its own podium; only if it could walk up to him it may also go down from it.
    private void LookForAPlace(Level level, IReadOnlyList<Player> players, Player target, IReadOnlyList<CylinderBody> obstacles)
    {
        if (_searchLeft > 0)
        {
            return;
        }

        // The search keeps away from the living players itself. A dead player's body is in the way as any other (online co-op).
        var others = obstacles.Where(body => players.All(player => player.IsDead || player.Position != body.Position)).ToList();
        var (from, ways) = (FootholdIn(level), WaysIn(level));
        var ground = EvenGround.Around(ways, from, BodySizes.Player.StepHeight);
        (_placeWays, _placeGround) = (ways, ReferenceEquals(ground, ways) ? null : ground);
        var outOfReach = IsOutOfReach(level, target);
        var search = new ShootingPlace.Search(level, ground, players, target, others, _values);
        _place = ShootingPlace.Find(outOfReach ? search with { Range = _values.SightRange - ShootingPlace.Spare } : search, from);
        if (_place is null && _placeGround is not null && !outOfReach)
        {
            _placeGround = null;
            _place = ShootingPlace.Find(search with { Ways = ways }, from);
        }

        _searchLeft = SimulationClock.SecondsToTicks(_values.RepathTime);
        _placeTicks = 0;
        _lookedFrom = Position;
        _pullsUp = false;
    }

    // On its way to the place it goes on until it stands there, also if the bolt would get through before: a step farther it
    // might not. Null without a place, or if the place is of no use any more because the player went on or somebody is in the way.
    private Goal? GoToThePlace(Level level, Player target)
    {
        if (_place is not { } place)
        {
            return null;
        }

        var looks = ++_placeTicks % CrossbowSkeletonGait.LooksEvery == 0;
        if (_pullsUp ? _speed < Standing
            : _placeTicks > CrossbowSkeletonGait.LongestStepAside
                || (looks && (IsHeldUp() || !ShootingPlace.IsGood(level, place.Point, target, _values.BoltRadius))))
        {
            _place = null;
            return null;
        }

        _lookedFrom = looks ? Position : _lookedFrom;

        // From its speed it comes to a stand within this many metres.
        var braking = _speed * _speed * CrossbowSkeletonGait.WalkUp / (2f * _values.WalkSpeed * SimulationClock.TicksPerSecond);
        _pullsUp |= EnemySteering.FlatDistance(Position, place.Point) <= braking + ArrivesWithin;
        if (_pullsUp)
        {
            return new Goal(null);
        }

        if (place.IsStraight)
        {
            return new Goal(place.Point - Position, _values.WalkSpeed);
        }

        var next = _steering.NextPoint(WaysToThePlace(level), level, FootholdIn(level), place.Point);
        if (next is null && _placeGround is not null)
        {
            // Closed off meanwhile: straight on it might go over the edge.
            _place = null;
            return null;
        }

        return new Goal(_steering.PastSolids(level, Position, next ?? place.Point) - Position, _values.WalkSpeed);
    }

    // The map it goes to its place by. If a door closes meanwhile, its own podium is found anew on the new map.
    private Level WaysToThePlace(Level level)
    {
        var ways = WaysIn(level);
        if (_placeGround is not null && !ReferenceEquals(ways, _placeWays))
        {
            (_placeWays, _placeGround) = (ways, EvenGround.Around(ways, FootholdIn(level), BodySizes.Player.StepHeight));
        }

        return _placeGround ?? ways;
    }

    // It walks, but has hardly moved since the last look: other enemies stand in its way.
    private bool IsHeldUp() =>
        _speed > _values.WalkSpeed / 2f
        && EnemySteering.FlatDistance(Position, _lookedFrom)
            < _speed * GraveChill.Pace(Status, _chill) * CrossbowSkeletonGait.LooksEvery * SimulationClock.SecondsPerTick / 4f;

    private Goal Announce(ICollection<GameEvent> events)
    {
        // Nobody left to shoot at: the crossbow comes down.
        if (_target is null or { IsDead: true })
        {
            BreakOffAnnouncement(events);
            return new Goal(null);
        }

        if (StateTicks >= _windUpTicks)
        {
            _shootsNow = true;
            Enter(CrossbowSkeletonState.Settling);
            _pauseLeft = _recoverTicks + _pauseTicks;
            return new Goal(null);
        }

        // Until it follows the target it looks where that stood: a quick turn from before must not carry the crossbow past it.
        var follows = _windUpTicks - StateTicks <= CrossbowSkeletonGait.AimFollow;
        return new Goal(follows ? _target.Position - Position : _aimsAlong, Aims: follows);
    }

    private void Shoot(Level level, Player target, ICollection<GameEvent> events)
    {
        var origin = CrossbowBoltLine.Origin(level, Position, Facing);
        var aim = CrossbowBoltLine.Goal(target) - origin;
        var beside = Math.Clamp(Turn(_yaw, YawOf(aim)), -WidestAim, WidestAim);
        var flat = MathF.Max(0.1f, new Vector2(aim.X, aim.Z).Length());
        var direction = Vector3.Normalize((DirectionOf(_yaw + beside) * flat) + new Vector3(0f, aim.Y, 0f));
        events.Add(new CrossbowSkeletonShot(Id, origin, direction) { Place = Position });
        _turns?.LetGo(this, TicksToImpact(level, target, 0));
    }

    private Goal Wait(int ticks, CrossbowSkeletonState next)
    {
        if (StateTicks >= ticks)
        {
            Enter(next);
        }

        return new Goal(null);
    }

    private Goal Evade(Level level, IReadOnlyList<Player> players, IReadOnlyList<CylinderBody> obstacles)
    {
        // Online co-op: whom it runs from is whom it is after - only they are kept from travelling by the map (IEnemy.HasNoticed).
        ChooseTarget(level, players);
        var threats = Threats(level, players, _values.EvadeEndRange);
        if (threats.Count == 0)
        {
            if (StateTicks >= CrossbowSkeletonGait.ShortestEvade)
            {
                _escape.Stop(Position, _values.EvadeEndRange);
                Enter(CrossbowSkeletonState.Regrouping);
            }

            return new Goal(_way, _way is null ? 0f : _values.EvadeSpeed, Runs: true);
        }

        _escape.Run(Position, threats);
        _way = _escape.IsHopeless ? null : FindWayOut(level, threats, obstacles);
        if (_way is null)
        {
            Enter(CrossbowSkeletonState.Cornered);
            return new Goal(threats[0] - Position);
        }

        _escape.Head(_way.Value);
        return new Goal(_way, StateTicks <= CrossbowSkeletonGait.TurnBeforeRun ? 0f : _values.EvadeSpeed, Runs: true);
    }

    private Goal Cower(
        Level level, IReadOnlyList<Player> players, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        ChooseTarget(level, players);
        var threats = Threats(level, players, _values.EvadeEndRange);
        if (StateTicks >= CrossbowSkeletonGait.ShortestCorner)
        {
            if (threats.Count == 0)
            {
                _way = null;
                Enter(CrossbowSkeletonState.Regrouping);
                return new Goal(null);
            }

            if (!_escape.IsHopeless && FindWayOut(level, threats, obstacles) is not null)
            {
                BeginToEvade(events);
                return new Goal(null);
            }
        }

        return new Goal(threats.Count > 0 ? threats[0] - Position : null);
    }

    private Goal Regroup(Level level, IReadOnlyList<Player> players)
    {
        ChooseTarget(level, players);
        if (StateTicks >= CrossbowSkeletonGait.Regroup)
        {
            Enter(CrossbowSkeletonState.Ready);
        }

        // First it runs out, then it turns back.
        return new Goal(StateTicks <= CrossbowSkeletonGait.PullUp ? _way : _target is { } target ? target.Position - Position : null);
    }

    private Vector3? FindWayOut(Level level, IReadOnlyList<Vector3> threats, IReadOnlyList<CylinderBody> obstacles)
    {
        // Whoever it runs from is no obstacle: the way keeps away from them anyway. A dead player's body is one (online co-op).
        var others = obstacles.Where(body => !threats.Contains(body.Position)).ToList();
        return EscapeRoute.Find(
            WaysIn(level), FootholdIn(level), BodySizes.CrossbowSkeleton.Radius, BodySizes.Player.StepHeight, threats, others, _way);
    }

    // Online co-op: every living player it sees counts, the nearest first.
    private List<Vector3> Threats(Level level, IReadOnlyList<Player> players, float range) =>
        players.Where(player => !player.IsDead && EnemySteering.FlatDistance(Position, player.Position) < range && CanSee(level, player, range))
            .Select(player => player.Position)
            .OrderBy(position => EnemySteering.FlatDistance(Position, position))
            .ToList();

    // One of THE players, a living one: the nearest it sees; one it only knows of (it was hit, or saw them before) if it sees none.
    private void ChooseTarget(Level level, IReadOnlyList<Player> players)
    {
        _target = EnemySteering.ChooseTarget(players, Position, player => CanSee(level, player, _values.SightRange), _alerted);
        _alerted |= _target is not null;
    }

    private bool CanSee(Level level, Player player, float range) =>
        EnemySteering.CanSee(
            level, Position, Position + new Vector3(0f, BodySizes.CrossbowSkeleton.EyeHeight, 0f), player, range, SightMeasure.AlongTheFloor);

    private Level WaysIn(Level level) => _paths is { } paths && !paths.CellAt(Position).IsSolid ? paths : level;

    // Where its ways begin: at a high edge its middle may hang over the floor below (issue #1772). Never
    // in a cell closed on that map, such as a chest's: no way begins there.
    private Vector3 FootholdIn(Level level) => Foothold.Of(
        level, WaysIn(level), Position, BodySizes.CrossbowSkeleton.Radius, BodySizes.CrossbowSkeleton.Height,
        BodySizes.Player.StepHeight);

    // The same for a player at the edge of another podium: a way to the floor below him does not lead to him.
    private Vector3 FootholdOf(Level level, Player target, Vector3 feet) => Foothold.Of(
        level, WaysIn(level), feet, target.Body.Radius, target.Body.Height, BodySizes.Player.StepHeight);

    private void Halt()
    {
        _speed = 0f;
        _turning = 0f;
        GaitTicks = 0;
    }

    private void Go(Level level, Goal goal, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        TurnTo(goal);
        var pace = GraveChill.Pace(Status, _chill);
        var change = goal.Runs ? _values.EvadeSpeed / CrossbowSkeletonGait.RunUp
            : IsRunning ? _values.EvadeSpeed / CrossbowSkeletonGait.PullUp
            : _values.WalkSpeed / CrossbowSkeletonGait.WalkUp;

        // It walks where it looks: while it still has to turn round it does not get faster.
        var along = goal.LookAlong is { } look ? MathF.Max(0f, MathF.Cos(Turn(_yaw, YawOf(look)) * MathF.PI / 180f)) : 1f;
        _speed += Math.Clamp((goal.Speed * along) - _speed, -change, change);
        Step(goal, events);
        if (_shootsNow)
        {
            _shootsNow = false;
            Shoot(level, _target!, events);
        }

        Move(level, Facing * (_speed * pace), obstacles);
    }

    private void Step(Goal goal, ICollection<GameEvent> events)
    {
        if (_speed < Standing)
        {
            GaitTicks = 0;
            IsRunning = goal.Runs;
            return;
        }

        if (goal.Runs != IsRunning && goal.Speed > 0f)
        {
            IsRunning = goal.Runs;
            GaitTicks = 0;
        }

        GaitTicks++;
        if (CrossbowSkeletonGait.FootComesDown(GaitTicks, IsRunning))
        {
            events.Add(new CrossbowSkeletonStepped(Id, IsRunning) { Place = Position });
        }
    }

    private void TurnTo(Goal goal)
    {
        var (fastest, quicker) = goal.Aims ? (AimTurnFastest, AimTurnQuicker)
            : goal.Speed > 0f && !goal.Runs ? (WalkTurnFastest, WalkTurnQuicker)
            : (TurnFastest, TurnQuicker);
        if (goal.LookAlong is not { } look || (look with { Y = 0f }).LengthSquared() < 0.0001f)
        {
            _turning -= Math.Clamp(_turning, -quicker, quicker);
            _yaw += _turning;
            return;
        }

        var rest = Turn(_yaw, YawOf(look));

        // Nearly behind it both ways round are as short: it keeps turning the way it already turns.
        if (MathF.Abs(rest) > 170f && _turning * rest < 0f)
        {
            rest -= 360f * MathF.Sign(rest);
        }

        // As fast as it can still stop: it arrives without a jerk.
        var braking = MathF.Sqrt(2f * quicker * MathF.Abs(rest));
        var wanted = MathF.Sign(rest) * MathF.Min(MathF.Min(fastest, braking), MathF.Abs(rest));
        _turning += Math.Clamp(wanted - _turning, -quicker, quicker);
        _yaw += _turning;
    }

    private void Move(Level level, Vector3 flatVelocity, IReadOnlyList<CylinderBody> obstacles) =>
        (Position, Velocity) = _steering.Walk(level, Position, Velocity, flatVelocity, obstacles);

    // Degrees round the vertical axis; 0 looks along +Z, 90 along +X.
    private static float YawOf(Vector3 direction) => MathF.Atan2(direction.X, direction.Z) * 180f / MathF.PI;

    private static Vector3 DirectionOf(float yaw) => new(MathF.Sin(yaw * MathF.PI / 180f), 0f, MathF.Cos(yaw * MathF.PI / 180f));

    // The short way from one angle to the other, -180 to 180.
    private static float Turn(float from, float to)
    {
        var turn = (to - from) % 360f;
        return turn > 180f ? turn - 360f : turn < -180f ? turn + 360f : turn;
    }
}
