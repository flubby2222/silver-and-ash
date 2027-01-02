using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>What a ghoul is doing right now.</summary>
public enum GhoulState
{
    /// <summary>Crouching still until it notices a player.</summary>
    Lurking,

    /// <summary>Crawling after its target.</summary>
    Chasing,

    /// <summary>Drawing back for a blow - the moment to step away or dodge.</summary>
    WindingUp,

    /// <summary>Catching its breath after a blow.</summary>
    Recovering,

    /// <summary>Leaping at its target, from the announcement until it faces its way again (issue #1581, only the stronger one).</summary>
    Leaping,
}

/// <summary>
/// The ghoul: a crawling enemy, lower than the player, with its head at the front. It lurks until it sees a player
/// (or is hit), then crawls after them along the shortest way (<see cref="Pathfinder"/>), draws back and strikes.
/// At 0 health it dies - its body lies on the ground for a moment, then it is gone.
/// </summary>
public sealed partial class Ghoul : IEnemy
{
    private readonly GhoulBalance _ghoul;
    private readonly GraveChillBalance _chill;
    private readonly RaisedStandBalance _raisedStand;
    private readonly int _corpseTicks;
    private readonly int _windUpTicks;
    private readonly int _counterTicks;
    private readonly int _recoverTicks;
    private readonly float _attackCosine;
    private readonly EnemySteering _steering;
    private readonly Approach _approach;
    private readonly Surrounding _surrounding;
    private readonly int _experience;
    private readonly VariantBalance? _variant;
    private readonly int _attackDamage;
    private readonly float _body;          // how much bigger its bodies are than the ordinary ghoul's: 1, or the variant's BodyFactor
    private readonly float _attackReach;   // metres: GhoulBalance.AttackReach, times the variant's ReachFactor
    private readonly float _hitReach;      // metres: GhoulBalance.HitReach, times the variant's ReachFactor

    private int _corpseTicksLeft;
    private int _stateTicksLeft;
    private bool _awaitsTurn;     // in reach, until it walks after its target again
    private int _ticksOut;        // since it is out of the floor
    private int _firstBlowTicks;  // no blow of it lands sooner after that (0: whenever it likes)
    private bool _alerted;
    private Player? _target;
    private Level? _paths;
    private AttackTurns? _turns;
    private bool _setsDownItsHand;   // its last step was one it can leap from (GhoulLeap.Moves)
    private bool _fellDead;

    /// <summary>
    /// Creates a ghoul at <paramref name="position"/> (centre of its feet), looking along <paramref name="facing"/>,
    /// as strong and fast as <paramref name="balance"/> says (the standard values if none is given). With
    /// <paramref name="isVariant"/> it is the stronger variant (issue #336): more health, a harder blow, a bigger chance
    /// for a key, drawn bigger, and it leaps (issue #1581) - everything else as the ordinary ghoul. When it leaps is rolled
    /// from <paramref name="leapSeed"/>.
    /// </summary>
    public Ghoul(int id, Vector3 position, Vector3? facing = null, Balance? balance = null, bool isVariant = false, int leapSeed = 0)
    {
        Id = id;
        Position = position;
        Facing = facing ?? Vector3.UnitZ;

        balance ??= Balance.Default;
        _ghoul = balance.Ghoul;
        _chill = balance.StatusEffects.GraveChill;
        _raisedStand = balance.RaisedStand;
        _experience = balance.Experience.Ghoul;
        _corpseTicks = SimulationClock.SecondsToTicks(_ghoul.CorpseTime);
        _windUpTicks = SimulationClock.SecondsToTicks(_ghoul.WindUpTime);
        _counterTicks = SimulationClock.SecondsToTicks(balance.Counter.Window);
        _recoverTicks = SimulationClock.SecondsToTicks(_ghoul.RecoverTime);
        _attackCosine = MathF.Cos(_ghoul.AttackHalfAngle * MathF.PI / 180f);
        _variant = isVariant ? balance.Variants.Ghoul : null;
        _body = _variant?.BodyFactor ?? 1f;
        Leap = isVariant ? new GhoulLeap(balance.GhoulLeap, leapSeed) : null;
        Knockback = new Knockback(_ghoul.KnockbackFactor * (_variant?.KnockbackFactor ?? 1f));
        _attackReach = _ghoul.AttackReach * (_variant?.ReachFactor ?? 1f);
        _hitReach = _ghoul.HitReach * (_variant?.ReachFactor ?? 1f);
        _steering = new EnemySteering(
            BodySizes.Ghoul.Radius * _body, BodySizes.Ghoul.Height * _body, balance.Player.Gravity,
            SimulationClock.SecondsToTicks(_ghoul.RepathTime));
        _approach = new Approach(_steering, BodySizes.Ghoul.Radius * _body, BodySizes.Ghoul.Height * _body);
        _surrounding = new Surrounding(balance.Surround, _attackReach, SimulationClock.SecondsToTicks(Surrounding.StraightTime));
        MaxHealth = _variant is null ? _ghoul.MaxHealth : EnemyVariants.Scaled(_ghoul.MaxHealth, _variant.HealthFactor);
        _attackDamage = _variant is null ? _ghoul.AttackDamage : EnemyVariants.Scaled(_ghoul.AttackDamage, _variant.DamageFactor);
        KeyChance = _variant?.KeyChance ?? balance.Keys.EnemyChance;
        Health = MaxHealth;
    }

    /// <summary>
    /// A ghoul crypt warden <paramref name="wardenId"/> calls (issue #1567): an ordinary one that knows from the start that
    /// somebody is there - it comes on, also from behind a corner. It may rise right beside a player, so its first blow lands
    /// no sooner than <see cref="CryptWardenBalance.SummonFirstHitDelay"/> after it is out.
    /// </summary>
    internal static Ghoul Called(int id, Vector3 position, Vector3 facing, Balance balance, int wardenId) =>
        new(id, position, facing, balance)
        {
            SummonedBy = wardenId,
            _alerted = true,
            _firstBlowTicks = SimulationClock.SecondsToTicks(balance.CryptWarden.SummonFirstHitDelay),
        };

    public int Id { get; }

    /// <summary>The crypt warden that called it during the fight (issue #1567), or null for a ghoul of the level.</summary>
    public int? SummonedBy { get; private init; }

    bool IEnemy.IsSummoned => SummonedBy is not null;

    /// <summary>The world's searches for ways that fit a body, which its enemies share and take turns at (issue #1510).</summary>
    internal FittedWaySearches FittedWays { set => _steering.FittedWays = value; }

    /// <summary>Centre of its feet in world coordinates.</summary>
    public Vector3 Position { get; private set; }

    /// <summary>Its movement in metres per second.</summary>
    public Vector3 Velocity { get; private set; }

    /// <summary>A push from a heavy blow (the club) - while it lasts the ghoul slides away and does nothing else.</summary>
    public Knockback Knockback { get; }

    /// <summary>The status effects it carries (issue #504), e.g. Marked.</summary>
    public StatusEffects Status { get; } = new();

    /// <summary>Its stagger from a charged melee blow (issue #1086).</summary>
    public Stagger Stagger { get; } = new();

    /// <summary>
    /// One stride of its crawl in metres: every hand and foot once. The stronger ghoul leaps out of a certain step (<see cref="GhoulLeap.Stride"/>),
    /// and the picture crawls by the same number; it was made for this one (tools/animation/ghul_kriech_tabelle.py checks it).
    /// </summary>
    internal const float StrideMetres = 1.5f;

    /// <summary>Its crawling speed in m/s (for drawing: how fast the arms move).</summary>
    public float Speed => _ghoul.Speed;

    /// <summary>The flat direction it looks in (length 1). Its head is at the front.</summary>
    public Vector3 Facing { get; private set; }

    /// <summary>What it is doing right now.</summary>
    public GhoulState State { get; private set; } = GhoulState.Lurking;

    /// <summary>How far the wind-up has come: 0 at its start, 1 at the blow. 0 in every other state. For drawing.</summary>
    public float WindUpProgress => State == GhoulState.WindingUp ? 1f - (float)_stateTicksLeft / _windUpTicks : 0f;

    /// <summary>
    /// How far the rest after a blow has come: 0 in the tick the blow lands, one step short of 1 in the last tick of the rest (then it chases
    /// again). It stands still while a knockback or a stun holds the rest. 0 in every other state. For drawing.
    /// </summary>
    public float RecoverProgress => State == GhoulState.Recovering ? 1f - (float)_stateTicksLeft / _recoverTicks : 0f;

    /// <summary>
    /// True while it announces a blow (issue #447): it is drawing back and alive. Its eyes glow red meanwhile. Taken from
    /// the wind-up itself (<see cref="GhoulBalance.WindUpTime"/>), no timing of its own. The same for a leap (issue #1581),
    /// until its claw strikes.
    /// </summary>
    public bool IsAnnouncingBlow => !IsDead && (State == GhoulState.WindingUp || (State == GhoulState.Leaping && Leap!.IsAnnounced));

    /// <summary>The end of its wind-up or of its leap, in which a charged blow counters it (issue #1087). Dead, it stands as it did at the death.</summary>
    public CounterWindow CounterWindow => State == GhoulState.Leaping
        ? CounterWindow.Of(Leap!.TicksToStrike, GhoulLeapMotion.StrikesAt, _counterTicks)
        : CounterWindow.Of(State == GhoulState.WindingUp ? _stateTicksLeft : 0, _windUpTicks, _counterTicks);

    /// <summary>True for the stronger variant (issue #336).</summary>
    public bool IsVariant => _variant is not null;

    /// <summary>
    /// How much bigger than the ordinary ghoul it is drawn: 1 for the ordinary one, <see cref="VariantBalance.SizeFactor"/>
    /// for the variant. Its bodies and its reach grow with it (<see cref="VariantBalance.BodyFactor"/>,
    /// <see cref="VariantBalance.ReachFactor"/>, issue #851).
    /// </summary>
    public float SizeScale => _variant?.SizeFactor ?? 1f;

    /// <summary>The chance that it drops a key when it dies: its variant's, or the one every enemy has.</summary>
    public float KeyChance { get; }

    /// <summary>The health it starts with (more for the variant).</summary>
    public int MaxHealth { get; }

    /// <summary>Current health; 0 when dead.</summary>
    public int Health { get; private set; }

    /// <summary>True once its health reached 0.</summary>
    public bool IsDead => Health == 0;

    bool IEnemy.CanBeHealed => true;

    float IEnemy.BodyMiddleHeight => BodySizes.Ghoul.Height * _body / 2f;

    int IEnemy.Heal(int amount)
    {
        var given = Healing.Amount(Health, MaxHealth, amount);
        Health += given;
        return given;
    }

    /// <summary>Elite for a variant ghoul (issue #1315), ordinary for the rest.</summary>
    public EnemyClass Class => IsVariant ? EnemyClass.Elite : EnemyClass.Normal;

    /// <summary>True when the dead body has disappeared - it is no longer drawn.</summary>
    public bool IsGone => IsDead && _corpseTicksLeft == 0;

    /// <summary>
    /// Coming out of the floor (issue #424): in a combat room it waits hidden until the room seals. While hidden or
    /// rising it cannot be hit (and the world does not let it act).
    /// </summary>
    public Emergence Emergence { get; } = new();

    /// <summary>Where it is drawn: its position, sunk into the floor while it is hidden or rising.</summary>
    public Vector3 ShownPosition => Position + Emergence.Offset;

    /// <summary>
    /// Moves it while it is still hidden (issue #445: it comes out elsewhere, away from the players) or out of a doorway
    /// that shuts (issue #558).
    /// </summary>
    internal void PlaceAt(Vector3 position) => Position = position;

    void IEnemy.PlaceAt(Vector3 position) => PlaceAt(position);

    (int X, int Z)? IEnemy.WaitingCell => _approach.WaitingCell;

    bool IEnemy.HasNoticed(Player player) => ReferenceEquals(_target, player) || (_alerted && _target is null);

    void IEnemy.TakeTurns(AttackTurns turns) => _turns = turns;

    // A push holds its wind-up up for as long as it lasts - its leap it does not.
    int? IEnemy.TicksToImpact => !IsAnnouncingBlow ? null
        : State == GhoulState.Leaping ? Leap!.TicksToStrike : _stateTicksLeft + Knockback.TicksLeft;

    bool IEnemy.IsHidden => Emergence.IsHidden;

    bool IEnemy.IsOut => Emergence.IsPresent;

    bool IEnemy.ComesOutThisTick => Emergence.EndsWithNextTick;

    // It waits inside the floor: sunk by its own height.
    void IEnemy.HideAt(Level level, Vector3 floor)
    {
        PlaceAt(floor);
        Emergence.Hide(new Vector3(0f, -BodySizes.Ghoul.Height * _body, 0f));
    }

    void IEnemy.Emerge(int ticks) => Emergence.Start(ticks);

    Knockback? IEnemy.Knockback => Knockback;

    float IEnemy.StepHeight => BodySizes.Player.StepHeight;

    bool IEnemy.WalksOnTheFloor => true;

    int IEnemy.Experience => SummonedBy is null ? _experience : 0;

    public bool IsHittable => !IsDead && Emergence.IsPresent;

    public CylinderBody Body => new(Position, BodySizes.Ghoul.Radius * _body, BodySizes.Ghoul.Height * _body);

    /// <summary>
    /// What a shot hits (issue #433): the torso, a little in front of its feet, and the head in front of that - the
    /// shape of the model, not the round body it walks with (<see cref="BodySizes.Ghoul"/>).
    /// </summary>
    public IReadOnlyList<CylinderBody> ShotBodies => IsVariant ? [TorsoBody, HeadBody, HumpBody] : [TorsoBody, HeadBody];

    private CylinderBody TorsoBody =>
        new(Position + Facing * (BodySizes.Ghoul.TorsoForward * _body), BodySizes.Ghoul.TorsoRadius * _body, BodySizes.Ghoul.TorsoHeight * _body);

    private CylinderBody HeadBody => new(
        Position + Facing * (BodySizes.Ghoul.HeadForward * _body) + new Vector3(0f, (BodySizes.Ghoul.HeadTop - BodySizes.Ghoul.HeadHeight) * _body, 0f),
        BodySizes.Ghoul.HeadRadius * _body,
        BodySizes.Ghoul.HeadHeight * _body);

    /// <summary>
    /// The hump and the bone crest of the stronger ghoul's model (issue #851): they stand above its torso, so a shot from
    /// the side at that height would pass through what is drawn. The head stays the highest shot body (the status marks
    /// above enemies read the head from it).
    /// </summary>
    private CylinderBody HumpBody => new(
        Position + Facing * (BodySizes.Ghoul.HumpForward * _body) + new Vector3(0f, BodySizes.Ghoul.TorsoHeight * _body, 0f),
        BodySizes.Ghoul.HumpRadius * _body,
        (BodySizes.Ghoul.HumpTop - BodySizes.Ghoul.TorsoHeight) * _body);

    /// <summary>
    /// The head: where it is drawn - pushed forward, high up, narrow (<see cref="BodySizes.Ghoul"/>). The rest, also
    /// its shoulders beside the head, is body.
    /// </summary>
    public HitZone ZoneAt(Vector3 point)
    {
        var high = point.Y >= Position.Y + ((BodySizes.Ghoul.HeadTop - BodySizes.Ghoul.HeadHeight) * _body);
        var flatOffset = (point - Position) with { Y = 0f };
        var forward = Vector3.Dot(flatOffset, Facing);
        var side = MathF.Abs(Vector3.Dot(flatOffset, new Vector3(Facing.Z, 0f, -Facing.X)));
        var onHead = forward >= BodySizes.Ghoul.HeadFrontStart * _body && side <= BodySizes.Ghoul.HeadWidth * _body / 2f;
        return high && onHead ? HitZone.Head : HitZone.Body;
    }

    public int TakeDamage(int damage, ICollection<GameEvent> events, bool critical = false, DamageKind kind = DamageKind.Strike)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        ArgumentNullException.ThrowIfNull(events);
        if (IsDead)
        {
            return 0;
        }

        Health = Math.Max(0, Health - damage);
        events.Add(new GhoulHit(Id, damage, critical) { Kind = kind, Place = Position });

        // Being hit wakes it up, even if it never saw the attacker.
        _alerted = true;
        if (IsDead)
        {
            _corpseTicksLeft = _corpseTicks;
            events.Add(new GhoulDied(Id) { Place = Position });
        }

        return damage;
    }

    /// <summary>
    /// One tick of behaviour: notice players, crawl, wind up, strike. <paramref name="obstacles"/> are the bodies it
    /// cannot crawl through (players, other ghouls, standing dummies, chests - not itself). <paramref name="paths"/>
    /// is the level it finds its way in, if that differs (chest cells are wall there, so it plans a way round them).
    /// </summary>
    public void Act(
        Level level, IReadOnlyList<Player> players, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events,
        Level? paths = null) =>
        Act(level, players, obstacles, events, paths, []);

    /// <summary>
    /// As the public one; <paramref name="others"/> are the enemies of the world (itself among them): before it announces a leap it asks which of
    /// them may get into its way.
    /// </summary>
    internal void Act(
        Level level, IReadOnlyList<Player> players, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events,
        Level? paths, IEnumerable<IEnemy> others)
    {
        _paths = paths;
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(obstacles);
        ArgumentNullException.ThrowIfNull(events);
        if (IsDead)
        {
            LieDead(level, obstacles, events);
            return;
        }

        // Knocked back by a heavy blow: it slides away and does nothing else meanwhile (its wind-up waits).
        if (Knockback.IsActive && State != GhoulState.Leaping)
        {
            BePushed(level, obstacles);
            Knockback.Tick();
            return;
        }

        if (Stun.Holds(Status))
        {
            BeStunned(level, obstacles, events);
            return;
        }

        if (_target is { IsDead: true } && State != GhoulState.Leaping)
        {
            // Its prey is dead: back to lurking (with online co-op it would look for the next player).
            State = GhoulState.Lurking;
            _target = null;
            _alerted = false;
        }

        if (State == GhoulState.Lurking)
        {
            // Online co-op rule 1: choose from THE players, not "the player" - and only living ones.
            _target = EnemySteering.ChooseTarget(players, Position, player => CanSee(level, player), _alerted);
            if (_target is null)
            {
                Stand(level, obstacles);
                return;
            }

            State = GhoulState.Chasing;
            events.Add(new GhoulNoticed(Id, _target.Id) { Place = Position });
        }

        var target = _target!;
        switch (State)
        {
            case GhoulState.Chasing:
                // It staggers (issue #1086): it does not come on and begins no blow. Asked in here and not as a case of its own, so a rest that ends in a stagger comes past it too.
                // Nor while it falls out of a leap that broke off (issue #1581).
                if (Stagger.IsActive || Leap is { IsFalling: true })
                {
                    Stand(level, obstacles);
                    break;
                }

                if (InReach(target))
                {
                    _surrounding.Arrive();
                }

                if (!InReach(target) || _steering.MustGoRoundTo(level, Position, Eye, target))
                {
                    Crawl(level, target, obstacles, others);
                    LeapIfItMay(level, target, obstacles, others, events);
                }
                else if (HoldsBack)
                {
                    FaceTowards(target.Position);
                    Stand(level, obstacles);
                }
                else if (_turns?.TryTake(this, [target], _windUpTicks) == false)
                {
                    AwaitTurn(level, target, obstacles);
                }
                else
                {
                    // Commit to a direction: the blow goes where it faces now. Stepping aside or away helps.
                    FaceTowards(target.Position);
                    State = GhoulState.WindingUp;
                    _stateTicksLeft = _windUpTicks;
                    events.Add(new GhoulWindUp(Id) { Place = Position });
                    Stand(level, obstacles);
                }

                break;

            case GhoulState.WindingUp:
                Stand(level, obstacles);
                if (--_stateTicksLeft == 0)
                {
                    var hit = Strikes(level, target);
                    if (hit)
                    {
                        target.TakeDamage(_attackDamage, events);
                    }

                    events.Add(new GhoulStruck(Id, hit) { Place = Position });
                    State = GhoulState.Recovering;
                    _stateTicksLeft = _recoverTicks;
                }

                break;

            case GhoulState.Recovering:
                if (--_stateTicksLeft > 0)
                {
                    Stand(level, obstacles);
                    break;
                }

                // Rested: carry on in the same tick (strike again at once if the player is still close).
                State = GhoulState.Chasing;
                goto case GhoulState.Chasing;

            case GhoulState.Leaping:
                LeapOn(level, target, obstacles, events);
                Knockback.Tick();
                break;
        }
    }

    // A blow it began in this tick would land too soon after it rose (issue #1567): it waits, looking at its target.
    private bool HoldsBack => _ticksOut + 1 + _windUpTicks < _firstBlowTicks;

    /// <summary>
    /// One tick stunned (issue #509): it stands still and does nothing else. A blow it is drawing back for breaks off -
    /// no blow comes; once the stun is over it chases again. Its other timers wait.
    /// </summary>
    private void BeStunned(Level level, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        BreakOffBlow();
        BreakOffLeap(events);
        Stand(level, obstacles);
    }

    bool IEnemy.BreakOffAttack(ICollection<GameEvent> events) => BreakOffBlow() || BreakOffLeap(events);

    // Drops the blow it is drawing back for; it chases again. False if it is not drawing back.
    private bool BreakOffBlow()
    {
        if (State != GhoulState.WindingUp)
        {
            return false;
        }

        State = GhoulState.Chasing;
        _stateTicksLeft = 0;
        return true;
    }

    /// <summary>
    /// A player it can see: closer than its sight range - along the floor, it crawls (<see cref="SightMeasure"/>) - and
    /// nothing in between (from eye to eye).
    /// </summary>
    private bool CanSee(Level level, Player player) =>
        EnemySteering.CanSee(level, Position, Eye, player, _ghoul.SightRange, SightMeasure.AlongTheFloor);

    private Vector3 Eye => Position + new Vector3(0f, BodySizes.Ghoul.EyeHeight * _body, 0f);

    /// <summary>Close enough to start a blow. Once it waits there for its turn, a push of the others does not take it out of reach.</summary>
    private bool InReach(Player player) => IsWithin(player, _attackReach + (_awaitsTurn && _turns is { } turns ? turns.WaitSlack : 0f));

    /// <summary>Close enough to be hit by the blow - a bit farther than where it starts.</summary>
    private bool InHitReach(Player player) => IsWithin(player, _hitReach);

    /// <summary>
    /// The blow lands on <paramref name="player"/>: in hit reach, in front - and nothing (wall, column, closed door) in
    /// between (issue #574: no blow round a corner the player stepped behind during the wind-up).
    /// </summary>
    private bool Strikes(Level level, Player player) =>
        InHitReach(player) && InFront(player) && EnemySteering.BlowReaches(level, Eye, player);

    // Up to its own height above it - or standing on something not too high for it (issue #1780: a chair was a safe place).
    private bool IsWithin(Player player, float reach)
    {
        var height = BodySizes.Ghoul.Height * _body;
        var above = player.Position.Y - Position.Y;
        return EnemySteering.FlatDistance(Position, player.Position) <= reach
            && above > -height
            && (above < height || RaisedStand.IsStruck(player, Position.Y, height, _raisedStand));
    }

    private bool InFront(Player player)
    {
        var toPlayer = (player.Position - Position) with { Y = 0f };
        return toPlayer.LengthSquared() < 0.0001f || Vector3.Dot(Vector3.Normalize(toPlayer), Facing) >= _attackCosine;
    }

    // The level to find its way in: the one with chests as walls - unless it stands in such a cell itself (sliding
    // round a chest), where a search could not even start.
    private Level WaysIn(Level level) => _paths is { } paths && !paths.CellAt(Position).IsSolid ? paths : level;

    /// <summary>
    /// One tick of crawling towards the target: straight at them if nothing is in the way, otherwise along the
    /// smoothed path from the grid search - searched again now and then, or when the target changed its cell.
    /// </summary>
    private void Crawl(Level level, Player target, IReadOnlyList<CylinderBody> obstacles, IEnumerable<IEnemy> others)
    {
        var ways = WaysIn(level);
        var next = _approach.Next(ways, level, Position, target, others);
        if (next is not { } point || EnemySteering.FlatDistance(Position, point) < 0.001f)
        {
            if (_approach.Waits)
            {
                FaceTowards(target.Position);
            }

            Stand(level, obstacles);
            return;
        }

        var heading = _steering.PastSolids(level, Position, point);
        if (Leap is null)   // one that leaps comes in its own way, past its target
        {
            heading = TurnedAside(ways, level, target, others) ?? heading;
        }

        _awaitsTurn = false;
        FaceTowards(heading);
        Move(level, Facing * (_ghoul.Speed * GraveChill.Pace(Status, _chill)), obstacles);
    }

    // Where it heads for to come from another side than the others (issue #1816); null: it goes its usual way.
    private Vector3? TurnedAside(Level ways, Level level, Player target, IEnumerable<IEnemy> others)
    {
        if (_approach.WaitingCell is not null || !ComesIntoReach(ways, level, Position, target))
        {
            _surrounding.KeepStraight();
            return null;
        }

        var place = _surrounding.Next(Position, target, _surrounding.Push(this, target, others), aside =>
            ComesIntoReach(ways, level, aside, target));
        return place == target.Position ? null : place;
    }

    // Straight on until it can strike. Not up to the target itself: by a wall a ghoul, wider than a player, has no room there.
    private bool ComesIntoReach(Level ways, Level level, Vector3 from, Player target)
    {
        var back = (from - target.Position) with { Y = 0f };
        var distance = back.Length();
        var place = distance <= _attackReach ? from : target.Position + (back * (_attackReach / distance));
        return _steering.IsFreeWay(ways, level, from, place);
    }

    /// <summary>Another attack is on its way to the target (issue #1403): it stays in reach, looks at the target and prowls round it.</summary>
    private void AwaitTurn(Level level, Player target, IReadOnlyList<CylinderBody> obstacles)
    {
        _awaitsTurn = true;
        FaceTowards(target.Position);
        var speed = _ghoul.Speed * _turns!.WaitPace * GraveChill.Pace(Status, _chill);
        var round = new ProwlRound(target.Position, _attackReach, speed, _turns.WaitSideTicks, _surrounding.Side);
        Move(level, _steering.Prowl(WaysIn(level), level, Position, Eye, Velocity, target, round, obstacles, Id), obstacles);
    }

    // Out of a leap that broke off in the air it still has some way on (issue #1581).
    private void Stand(Level level, IReadOnlyList<CylinderBody> obstacles) => Move(level, Leap?.Momentum ?? Vector3.Zero, obstacles);

    /// <summary>Moves with the same collision rules as the player: walls, steps, other bodies, gravity.</summary>
    private void Move(Level level, Vector3 flatVelocity, IReadOnlyList<CylinderBody> obstacles)
    {
        (Position, Velocity) = _steering.Walk(level, Position, Velocity, flatVelocity, obstacles);
        if (Leap is null)
        {
            return;
        }

        _setsDownItsHand = Leap.Moves(new Vector2(Velocity.X, Velocity.Z).Length());
        if (Velocity.Y >= 0f)
        {
            Leap.Touch();
        }
    }

    private void FaceTowards(Vector3 point) => Facing = EnemySteering.FacingTowards(Position, point, Facing);

    /// <summary>Advances the timers by one tick: it rises further out of the floor; a dead body disappears after a while.</summary>
    public void Tick(ICollection<GameEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        _ticksOut += Emergence.IsPresent ? 1 : 0;
        Emergence.Tick();
        Leap?.Cool();
        if (_corpseTicksLeft > 0)
        {
            _corpseTicksLeft--;
        }
    }
}
