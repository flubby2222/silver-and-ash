using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>What a bat is doing right now.</summary>
public enum BatState
{
    /// <summary>Hanging still in the air until it notices a player.</summary>
    Lurking,

    /// <summary>Flying round its target (or finding its way to it), spitting now and then.</summary>
    Circling,

    /// <summary>Hovering and screeching before a dive - the moment to step aside.</summary>
    Screeching,

    /// <summary>Diving straight at the spot where its target was when it screeched.</summary>
    Diving,

    /// <summary>Flying back up to its circling height after a dive.</summary>
    Rising,
}

/// <summary>
/// The vampire bat: a small flying enemy. It hangs still until it sees a player (or is hit), then circles them,
/// spits blood bolts now and then and every few seconds dives at them for a bite. Every attack has a warning: it glows
/// before a spit and screeches before a dive. At 0 health it tumbles to the floor, lies there for a moment and is gone.
/// <para>
/// It flies: no gravity while alive, floor heights do not matter, only walls (and the ceiling) stop it. Around
/// corners it finds its way with the same grid search as the ghoul (<see cref="Pathfinder"/>), in "flying mode".
/// </para>
/// </summary>
public sealed class Bat : IEnemy
{
    private const float HalfHeight = BodySizes.Bat.Height / 2f;

    private readonly BatBalance _bat;
    private readonly BloodBoltBalance _bolt;
    private readonly GraveChillBalance _chill;
    private readonly float _gravity;
    private readonly int _corpseTicks;
    private readonly int _spitTicks;
    private readonly int _spitWindUpTicks;
    private readonly int _counterTicks;
    private readonly int _diveTicks;
    private readonly int _screechTicks;
    private readonly EnemySteering _steering;
    private readonly int _experience;
    private readonly int _bobTicks;

    /// <summary>Pressed against a wall for this many ticks, it turns round and circles the other way.</summary>
    private static readonly int TurnRoundTicks = SimulationClock.SecondsToTicks(0.25f);

    // Places to dive from hold as long as the target stays this near to where it was (m) - and for one search of a way at least.
    private const float PlacesHoldFor = 0.5f;

    private readonly int _turnRoundMinTicks;
    private readonly int _turnRoundMaxTicks;
    private readonly int _repathTicks;

    /// <summary>
    /// Seconds between two wing beats that are reported (<see cref="BatFlapped"/>, issue #297) - the rhythm of the
    /// flapping sound, within the 0.3 to 0.5 s the audio designer asked for. Presentation only, not a game rule: no
    /// value of balance.json, and nothing the bat does depends on it.
    /// </summary>
    public const float FlapInterval = 0.4f;

    private static readonly int FlapTicks = SimulationClock.SecondsToTicks(FlapInterval);

    private readonly Random _random;
    private int _corpseTicksLeft;
    private Vector3 _velocity;
    private int _turnTicksLeft;

    // Ticks to the next reported wing beat. Starts from the bat's number, not from the world's random numbers (those
    // would change the run): several bats flap out of step with each other.
    private int _flapTicksLeft;

    private bool _alerted;
    private Player? _target;
    private int _spitTicksLeft;
    private bool _spitWarned;
    private int _diveTicksLeft;
    private int _stateTicksLeft;
    private Vector3 _diveGoal;
    private float _circleDirection = 1f;
    private int _blockedTicks;
    private int _bobTick;
    private AttackTurns? _turns;

    // Issue #1694: for how long of its circling no dive would have reached its target, and the places it tries for one: where
    // it flies now, for how long at most, the ones left after it, and where the target stood when it looked for them.
    private int _noWayInTicks;
    private Vector3? _divePlace;
    private int _placeTicksLeft;
    private List<Vector3> _placesLeft = [];
    private Vector3 _placesFor;

    /// <summary>
    /// Creates a bat whose body starts at <paramref name="position"/> (the bottom of its body, in the air).
    /// <paramref name="random"/> is the world's random generator (online co-op rule 3: no chance of its own); from it
    /// every bat gets its own circle - distance, direction and the beat of its rising and sinking - and the moments
    /// it turns round. It must be given (issue #484): a bat never makes up chance of its own.
    /// <paramref name="balance"/> sets its health, speeds and attack rhythm (the standard values if none is given).
    /// </summary>
    public Bat(int id, Vector3 position, Random random, Balance? balance = null)
    {
        ArgumentNullException.ThrowIfNull(random);
        Id = id;
        Position = position;

        balance ??= Balance.Default;
        _bat = balance.Bat;
        Knockback = new Knockback(_bat.KnockbackFactor);
        _chill = balance.StatusEffects.GraveChill;
        _gravity = balance.Player.Gravity;
        _experience = balance.Experience.Bat;
        _bolt = balance.BloodBolt;
        _corpseTicks = SimulationClock.SecondsToTicks(_bat.CorpseTime);
        _spitTicks = SimulationClock.SecondsToTicks(_bat.SpitInterval);
        _spitWindUpTicks = SimulationClock.SecondsToTicks(_bat.SpitWindUpTime);
        _counterTicks = SimulationClock.SecondsToTicks(balance.Counter.Window);
        _diveTicks = SimulationClock.SecondsToTicks(_bat.DiveInterval);
        _screechTicks = SimulationClock.SecondsToTicks(_bat.ScreechTime);
        _repathTicks = SimulationClock.SecondsToTicks(_bat.RepathTime);
        _steering = new EnemySteering(
            BodySizes.Bat.Radius, BodySizes.Bat.Height, _gravity, _repathTicks,
            BodySizes.Bat.StepHeight);
        _bobTicks = SimulationClock.SecondsToTicks(_bat.BobTime);
        _turnRoundMinTicks = SimulationClock.SecondsToTicks(_bat.TurnRoundMin);
        _turnRoundMaxTicks = SimulationClock.SecondsToTicks(_bat.TurnRoundMax);
        Health = _bat.MaxHealth;
        _flapTicksLeft = 1 + Math.Abs(id) % FlapTicks;

        // Always drawn in this order - the same seed must give the same bats.
        _random = random;
        CircleRadius = _bat.CircleRadiusMin + (float)_random.NextDouble() * (_bat.CircleRadiusMax - _bat.CircleRadiusMin);
        _circleDirection = _random.Next(2) == 0 ? 1f : -1f;
        _bobTick = _random.Next(_bobTicks);
        _turnTicksLeft = NextTurnTicks();
    }

    public int Id { get; }

    /// <summary>What it is doing right now.</summary>
    public BatState State { get; private set; } = BatState.Lurking;

    /// <summary>True while mirrors of a teleporter keep it from its target and it flies to a place to dive from instead of circling (<see cref="LookForTheTarget"/>).</summary>
    internal bool SeeksWayIn => _divePlace is not null;

    /// <summary>Its own distance to the player while circling, in metres (chosen at random when it is created).</summary>
    public float CircleRadius { get; }

    /// <summary>Which way round it circles: +1 or -1. Changes now and then.</summary>
    public float CircleDirection => _circleDirection;

    /// <summary>How far the spit warning has come: 0 before it, 1 at the spit. For drawing.</summary>
    public float SpitWindUpProgress => _spitWarned ? 1f - (float)_spitTicksLeft / _spitWindUpTicks : 0f;

    /// <summary>The last moment before its spit, in which a charged blow counters it (issue #1087) - never the screech or the dive. Dead, it stands as it did at the death.</summary>
    public CounterWindow CounterWindow => CounterWindow.Of(_spitWarned ? _spitTicksLeft : 0, _spitWindUpTicks, _counterTicks);

    /// <summary>How far the screech has come: 0 at its start, 1 at the dive. 0 in every other state. For drawing.</summary>
    public float ScreechProgress => State == BatState.Screeching ? 1f - (float)_stateTicksLeft / _screechTicks : 0f;

    /// <summary>Bottom centre of its body in world coordinates (it flies, so this is in the air).</summary>
    public Vector3 Position { get; private set; }

    /// <summary>A push from a heavy blow (the club) - while it lasts the bat is flung away and does nothing else.</summary>
    public Knockback Knockback { get; }

    /// <summary>The status effects it carries (issue #504), e.g. Marked.</summary>
    public StatusEffects Status { get; } = new();

    /// <summary>Its stagger from a charged melee blow (issue #1086).</summary>
    public Stagger Stagger { get; } = new();

    /// <summary>Middle of its body - where it spits from.</summary>
    public Vector3 Centre => Position + new Vector3(0f, HalfHeight, 0f);

    /// <summary>Current health; 0 when dead.</summary>
    public int Health { get; private set; }

    /// <summary>True once its health reached 0.</summary>
    public bool IsDead => Health == 0;

    bool IEnemy.CanBeHealed => true;

    float IEnemy.BodyMiddleHeight => BodySizes.Bat.Height / 2f;

    int IEnemy.Heal(int amount)
    {
        var given = Healing.Amount(Health, MaxHealth, amount);
        Health += given;
        return given;
    }

    /// <summary>Health at full strength.</summary>
    public int MaxHealth => _bat.MaxHealth;

    /// <summary>Ordinary (issue #1315): a bat has no variant.</summary>
    public EnemyClass Class => EnemyClass.Normal;

    /// <summary>True when the dead body has disappeared - it is no longer drawn.</summary>
    public bool IsGone => IsDead && _corpseTicksLeft == 0;

    /// <summary>
    /// Coming out of the ceiling (issue #424): in a combat room it waits hidden until the room seals. While hidden or
    /// sinking it cannot be hit (and the world does not let it act).
    /// </summary>
    public Emergence Emergence { get; } = new();

    /// <summary>Where it is drawn: its position, pulled up into the ceiling while it is hidden or sinking.</summary>
    public Vector3 ShownPosition => Position + Emergence.Offset;

    /// <summary>
    /// Moves it while it is still hidden (issue #445: it comes out elsewhere, away from the players) or out of a doorway
    /// that shuts (issue #558).
    /// </summary>
    internal void PlaceAt(Vector3 position) => Position = position;

    void IEnemy.PlaceAt(Vector3 position) => PlaceAt(position);

    bool IEnemy.HasNoticed(Player player) => ReferenceEquals(_target, player) || (_alerted && _target is null);

    void IEnemy.TakeTurns(AttackTurns turns) => _turns = turns;

    // The spit it glows for, the dive it screeches for, or the rest of the dive. A push holds each up for as long as it lasts.
    int? IEnemy.TicksToImpact => this switch
    {
        { IsDead: true } => null,
        { State: BatState.Screeching } => _stateTicksLeft + BatAttackTimes.TicksOfDive(Centre, _diveGoal, _bat) + Knockback.TicksLeft,
        { State: BatState.Diving } => BatAttackTimes.TicksOfDive(Centre, _diveGoal, _bat) + Knockback.TicksLeft,
        { _spitWarned: true, _target: { } target } => _spitTicksLeft + TicksOfSpit(target) - 1 + Knockback.TicksLeft,
        _ => null,
    };

    bool IEnemy.IsHidden => Emergence.IsHidden;

    bool IEnemy.IsOut => Emergence.IsPresent;

    bool IEnemy.ComesOutThisTick => Emergence.EndsWithNextTick;

    // It waits inside the ceiling of its cell: lifted from where it hovers up to there.
    void IEnemy.HideAt(Level level, Vector3 floor)
    {
        PlaceAt(HoverPosition(level, floor));
        Emergence.Hide(new Vector3(0f, level.CellAt(Position).CeilingHeight - Position.Y, 0f));
    }

    void IEnemy.Emerge(int ticks) => Emergence.Start(ticks);

    Knockback? IEnemy.Knockback => Knockback;

    float IEnemy.StepHeight => BodySizes.Bat.StepHeight;

    bool IEnemy.WalksOnTheFloor => false;

    int IEnemy.Experience => _experience;

    public bool IsHittable => !IsDead && Emergence.IsPresent;

    public CylinderBody Body => new(Position, BodySizes.Bat.Radius, BodySizes.Bat.Height);

    /// <summary>A bat is too small for a head zone: everything is body.</summary>
    public HitZone ZoneAt(Vector3 point) => HitZone.Body;

    public int TakeDamage(int damage, ICollection<GameEvent> events, bool critical = false, DamageKind kind = DamageKind.Strike)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        ArgumentNullException.ThrowIfNull(events);
        if (IsDead)
        {
            return 0;
        }

        var taken = Math.Min(damage, Health);
        Health -= taken;
        events.Add(new BatHit(Id, taken) { Kind = kind, Place = Centre });

        // Being hit wakes it up, even if it never saw the attacker.
        _alerted = true;
        if (IsDead)
        {
            _corpseTicksLeft = _corpseTicks;
            events.Add(new BatDied(Id) { Place = Centre });
        }

        return taken;
    }

    /// <summary>
    /// One tick of behaviour: notice players, circle, spit, screech, dive, bite, rise. A spit is only reported
    /// (<see cref="BatSpat"/>) - the world turns it into a blood bolt. <paramref name="paths"/> is the level it finds its
    /// way in, if that differs (the cells of teleporters are wall there, so it plans a way round the mirrors).
    /// </summary>
    public void Act(Level level, IReadOnlyList<Player> players, ICollection<GameEvent> events, Level? paths = null)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(events);
        if (IsDead)
        {
            return;
        }

        Flap(events);

        // Flung away by a heavy blow: it flies with the push (walls stop it) and does nothing else meanwhile.
        if (Knockback.IsActive)
        {
            (Position, _) = CharacterCollision.Move(
                level, Position, Knockback.Velocity, BodySizes.Bat.Radius, SimulationClock.SecondsPerTick, BodySizes.Bat.Height, BodySizes.Bat.StepHeight);
            Knockback.Tick();
            return;
        }

        if (Stun.Holds(Status))
        {
            BeStunned();
            return;
        }

        if (_target is { IsDead: true })
        {
            // Its prey is dead: it hangs still where it is (with online co-op it would look for the next player).
            State = BatState.Lurking;
            _target = null;
            _alerted = false;
            _spitWarned = false;
        }

        if (State == BatState.Lurking)
        {
            // Online co-op rule 1: choose from THE players, not "the player" - and only living ones.
            _target = EnemySteering.ChooseTarget(players, Position, player => CanSee(level, player), _alerted);
            if (_target is null)
            {
                return;
            }

            State = BatState.Circling;
            _spitTicksLeft = _spitTicks;
            _diveTicksLeft = _diveTicks;
            CircleAnew();
        }

        var target = _target!;
        switch (State)
        {
            // It staggers (issue #1086): it hangs still in the air and begins nothing. A spit it already glows for still
            // comes, unless the stagger was a counter (issue #1087): then it glows no more.
            case BatState.Circling when Stagger.IsActive:
                if (_spitWarned)
                {
                    Spit(level, target, events);
                }

                break;

            case BatState.Circling:
                LookForTheTarget(level, target);
                Circle(level, target, paths ?? level);
                Spit(level, target, events);
                PrepareDive(level, target, events);
                break;

            case BatState.Screeching:
                if (--_stateTicksLeft == 0)
                {
                    State = BatState.Diving;
                }

                break;

            case BatState.Diving:
                Dive(level, players, events);
                break;

            case BatState.Rising when !Stagger.IsActive:
                Rise(level);
                break;
        }
    }

    /// <summary>
    /// One tick stunned (issue #509, provisional): it hangs still in the air where it is - it does not fall - and does
    /// nothing else. Every attack breaks off: the glow before a spit, the screech before a dive and a dive under way
    /// (it rises again afterwards). Once the stun is over it carries on: a spit or a dive that was due is announced
    /// anew, with its full warning.
    /// </summary>
    private void BeStunned()
    {
        BreakOffSpit();
        State = State switch
        {
            BatState.Screeching => BatState.Circling,
            BatState.Diving => BatState.Rising,
            _ => State,
        };
    }

    // Only the spit it warns of (issue #1087): a screech and a dive run on, as before.
    bool IEnemy.BreakOffAttack(ICollection<GameEvent> events) => BreakOffSpit();

    // Drops the spit it glows for; it will be announced anew, with its full warning. False if it does not glow.
    private bool BreakOffSpit()
    {
        if (!_spitWarned)
        {
            return false;
        }

        _spitWarned = false;
        _spitTicksLeft = _spitWindUpTicks;
        return true;
    }

    /// <summary>
    /// One tick of rising after a dive, up to its circling height. Stone of a boss portal overhead ends the
    /// climb early: it circles on from where it is and climbs once it is clear of the stone (issue #627). A chill
    /// (issue #508) slows the climb; the dive before it is an attack and keeps its speed.
    /// </summary>
    private void Rise(Level level)
    {
        var height = CircleHeight(level);
        var climb = _bat.ClimbSpeed * GraveChill.Pace(Status, _chill) * SimulationClock.SecondsPerTick;
        var climbed = ClimbClearOfStone(level, MathF.Min(height, Position.Y + climb));
        if (Position.Y >= height || !climbed)
        {
            State = BatState.Circling;
            _diveTicksLeft = _diveTicks;
        }
    }

    /// <summary>
    /// Climbs or sinks to <paramref name="height"/> (the bottom of its body) - unless its body would reach into stone
    /// there: the walls only stop it on the ground plane at its present height (<see cref="CharacterCollision.Move"/>),
    /// so a bat beside a boss portal could rise into stone that juts out above it (issue #627). Then it keeps its
    /// height for this tick. False if it was held. A column or a wall it is pressed against does not hold it: they
    /// stand in its way at every height alike (issue #635).
    /// </summary>
    private bool ClimbClearOfStone(Level level, float height)
    {
        var there = Position with { Y = height };
        if (height != Position.Y
            && CharacterCollision.BlockedAtHeight(level, there, BodySizes.Bat.Radius, BodySizes.Bat.Height, BodySizes.Bat.StepHeight))
        {
            return false;
        }

        Position = there;
        return true;
    }

    /// <summary>
    /// Reports a wing beat every <see cref="FlapInterval"/> while it is awake (anything but hanging still unnoticed) -
    /// only for the sound; the counter keeps running while it lurks, so waking up does not flap at once.
    /// </summary>
    private void Flap(ICollection<GameEvent> events)
    {
        if (--_flapTicksLeft > 0)
        {
            return;
        }

        _flapTicksLeft = FlapTicks;
        if (State != BatState.Lurking)
        {
            events.Add(new BatFlapped(Id, Centre) { Place = Centre });
        }
    }

    /// <summary>
    /// Counts down to the next spit. When it is near, it starts glowing - but only while it can see its target;
    /// otherwise it waits. After the glow it spits at the target's chest (a bit below the eyes).
    /// </summary>
    private void Spit(Level level, Player target, ICollection<GameEvent> events)
    {
        if (!_spitWarned)
        {
            if (_spitTicksLeft > _spitWindUpTicks)
            {
                _spitTicksLeft--;
            }

            // The bolt flies on in the tick it is spat, so that one is no tick of its own.
            if (_spitTicksLeft <= _spitWindUpTicks && CanSee(level, target) && MayBegin(target, _spitTicksLeft + TicksOfSpit(target) - 1))
            {
                _spitWarned = true;
                events.Add(new BatSpitWindUp(Id) { Place = Centre });
            }

            return;
        }

        if (--_spitTicksLeft > 0)
        {
            return;
        }

        events.Add(new BatSpat(Id, Centre, Vector3.Normalize(SpitAim(target) - Centre)) { Place = Centre });
        _turns?.LetGo(this, TicksOfSpit(target) - 1);
        _spitWarned = false;
        _spitTicksLeft = _spitTicks;
    }

    private Vector3 SpitAim(Player target) => target.EyePosition - new Vector3(0f, _bat.SpitAimBelowEyes, 0f);

    private int TicksOfSpit(Player target) => BatAttackTimes.TicksOfSpit(Centre, SpitAim(target), _bolt);

    // Whether nothing else lands on the target at the same time (issue #1403). If not, it flies on and asks again.
    private bool MayBegin(Player target, int ticksToImpact) => _turns?.TryTake(this, [target], ticksToImpact) != false;

    /// <summary>
    /// Counts down to the next dive. When it is due and the target is in sight, the bat stops and screeches - and
    /// fixes the spot it will dive at: where the target is NOW. Whoever moves away during the screech is missed.
    /// While it glows for a spit, the dive waits until the spit is out - and where it would end
    /// at a mirror of a teleporter, until it is where one gets through between them (issue #1694); that it gets there is up
    /// to <see cref="LookForTheTarget"/>.
    /// </summary>
    private void PrepareDive(Level level, Player target, ICollection<GameEvent> events)
    {
        if (_diveTicksLeft > 0)
        {
            _diveTicksLeft--;
        }

        if (_diveTicksLeft > 0)
        {
            return;
        }

        if (_spitWarned || !CanSee(level, target) || DiveFromHere(level, target) == BatDiveEnd.AtAMirror)
        {
            _turns?.IsDue(this);
            return;
        }

        if (!MayBegin(target, _screechTicks + BatAttackTimes.TicksOfDive(Centre, target, _bat)))
        {
            return;
        }

        State = BatState.Screeching;
        _stateTicksLeft = _screechTicks;
        _diveGoal = BatDive.GoalAt(target);
        events.Add(new BatScreeched(Id) { Place = Centre });
    }

    /// <summary>
    /// One tick of the dive: straight at the fixed spot. Touching a living player is a bite; reaching the spot (or a
    /// wall or the floor) without one is a miss. Either way it rises again afterwards.
    /// </summary>
    private void Dive(Level level, IReadOnlyList<Player> players, ICollection<GameEvent> events)
    {
        var toGoal = _diveGoal - Centre;
        var distance = toGoal.Length();
        var step = MathF.Min(_bat.DiveSpeed * SimulationClock.SecondsPerTick, distance);
        var next = distance > 0.0001f ? Position + toGoal / distance * step : Position;

        var blocked = BatDive.IsStoppedAt(level, next);
        if (!blocked)
        {
            Position = next;
        }

        var victim = players.FirstOrDefault(player => !player.IsDead && BatDive.Touches(Position, player.Body));
        if (victim is not null)
        {
            victim.TakeDamage(_bat.BiteDamage, events);
            events.Add(new BatBit(Id, victim.Id));
            State = BatState.Rising;
        }
        else if (blocked || step >= distance)
        {
            events.Add(new BatDiveMissed(Id) { Place = Centre });
            State = BatState.Rising;
        }
    }

    private BatDiveEnd DiveFromHere(Level level, Player target) => BatDive.EndFrom(level, Position, target, DiveStep);

    private float DiveStep => _bat.DiveSpeed * SimulationClock.SecondsPerTick;

    /// <summary>
    /// Behind the mirrors of a teleporter its target may stay out of reach for good: they do not stop its circle, and
    /// where the room is narrow it turns round at the walls before it comes to an open side (issue #1694). Once no dive
    /// would have reached its target for as long as it circles one way at most (<see cref="BatBalance.TurnRoundMax"/>) and
    /// mirrors are to blame, it stops circling and flies to a place a dive gets through from - and to another one if it
    /// does not get there in that time. When a dive would bite, or no place is left, it circles again for at least that
    /// long: so it never changes its mind from tick to tick, and never waits anywhere for good. Only seeing the target is
    /// not enough: a glimpse past the edge of a mirror again and again would bring nothing but spit that ends in the mirror.
    /// </summary>
    private void LookForTheTarget(Level level, Player target)
    {
        var dive = CanSee(level, target) ? DiveFromHere(level, target) : BatDiveEnd.Elsewhere;
        if (dive == BatDiveEnd.Bite && (IsFarEnough(target) || IsAtItsPlace))
        {
            CircleAnew();
            return;
        }

        _noWayInTicks++;
        _placeTicksLeft--;
        if (!SeeksWayIn)
        {
            if (_noWayInTicks >= _turnRoundMaxTicks && (dive == BatDiveEnd.AtAMirror || MirrorsHide(level, target)))
            {
                LookForPlaces(level, target);
            }
        }
        else if (EnemySteering.FlatDistance(target.Position, _placesFor) > PlacesHoldFor && _turnRoundMaxTicks - _placeTicksLeft >= _repathTicks)
        {
            LookForPlaces(level, target);
        }
        else if (_placeTicksLeft <= 0)
        {
            TryNextPlace();
        }
    }

    // From nearer a dive would bite before the player could get out of its way.
    private bool IsFarEnough(Player target) => EnemySteering.FlatDistance(Position, target.Position) >= BatDive.LeastFar;

    private bool IsAtItsPlace => _divePlace is { } place && EnemySteering.FlatDistance(Position, place) < 0.05f;

    private void LookForPlaces(Level level, Player target)
    {
        _placesFor = target.Position;
        _placesLeft = BatDive.PlacesFor(level, Position, target, DiveStep, _bat.SightRange, _bat.CircleHeightMin);
        TryNextPlace();
    }

    // On to the next place, or back to circling if there is none.
    private void TryNextPlace()
    {
        if (_placesLeft.Count == 0)
        {
            CircleAnew();
            return;
        }

        _divePlace = _placesLeft[0];
        _placesLeft.RemoveAt(0);
        _placeTicksLeft = _turnRoundMaxTicks;
    }

    private void CircleAnew()
    {
        _noWayInTicks = 0;
        _divePlace = null;
    }

    // True if mirrors (a solid with open sides) are in the line from its body to the target's eyes.
    private bool MirrorsHide(Level level, Player target)
    {
        var steps = Math.Max(1, (int)MathF.Ceiling(Vector3.Distance(Centre, target.EyePosition) / LineOfSight.StepLength));
        for (var step = 1; step <= steps; step++)
        {
            var point = Vector3.Lerp(Centre, target.EyePosition, (float)step / steps);
            var solids = level.SolidsAt(point.X, point.Z);
            for (var i = 0; i < solids.Count; i++)
            {
                if (solids[i].Openings.Count > 0 && solids[i].HidesAt(point))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// One tick of circling: flies round the target at its own <see cref="CircleRadius"/>, rising and sinking a
    /// little. If a wall is between them, it first finds its way round. It turns round now and then - and whenever it
    /// is pressed against a wall. While mirrors keep it from the target for good it flies to a place to dive from instead
    /// (<see cref="LookForTheTarget"/>).
    /// </summary>
    private void Circle(Level level, Player target, Level paths)
    {
        // Now and then it turns round, at random - harder to predict, harder to hit.
        if (--_turnTicksLeft <= 0)
        {
            _circleDirection = -_circleDirection;
            _turnTicksLeft = NextTurnTicks();
        }

        Vector3 velocity;
        if (_divePlace is { } place)
        {
            velocity = ToThePlace(level, place, paths);
        }
        else if (_steering.CanGoStraight(level, Position, target.Position))
        {
            _steering.ForgetWay();
            velocity = RoundTheTarget(target);
        }
        else
        {
            velocity = AlongPath(level, target, paths);
        }

        if (velocity.Length() > _bat.FlySpeed)
        {
            velocity = Vector3.Normalize(velocity) * _bat.FlySpeed;
        }

        // A chill (issue #508) slows its flight - round the target as well as up and down.
        var pace = GraveChill.Pace(Status, _chill);
        velocity *= pace;

        var (position, slid) = CharacterCollision.Move(
            level, Position, velocity, BodySizes.Bat.Radius, SimulationClock.SecondsPerTick, BodySizes.Bat.Height, BodySizes.Bat.StepHeight);

        // A wall took most of the movement away for a while: circle the other way round.
        _blockedTicks = velocity.Length() > 0.5f && slid.Length() < velocity.Length() / 2f ? _blockedTicks + 1 : 0;
        if (_blockedTicks >= TurnRoundTicks)
        {
            _circleDirection = -_circleDirection;
            _blockedTicks = 0;
        }

        // Up and down: a slow wave between the lowest and the highest circling height.
        _bobTick++;
        var height = CircleHeight(level);
        var maxClimb = _bat.ClimbSpeed * pace * SimulationClock.SecondsPerTick;
        Position = position;
        ClimbClearOfStone(level, Position.Y + Math.Clamp(height - Position.Y, -maxClimb, maxClimb));
    }

    /// <summary>A random time until it turns round next, between <see cref="BatBalance.TurnRoundMin"/> and <see cref="BatBalance.TurnRoundMax"/>.</summary>
    private int NextTurnTicks() => _random.Next(_turnRoundMinTicks, _turnRoundMaxTicks + 1);

    /// <summary>The velocity along the circle, plus a pull back onto it when too close or too far.</summary>
    private Vector3 RoundTheTarget(Player target)
    {
        var offset = (Position - target.Position) with { Y = 0f };
        var distance = offset.Length();
        var outward = distance > 0.01f ? offset / distance : Vector3.UnitX;
        var along = new Vector3(-outward.Z, 0f, outward.X) * _circleDirection;
        return along * _bat.CircleSpeed + outward * ((CircleRadius - distance) * 2f);
    }

    /// <summary>The velocity towards the next point of the way round the walls (searched again now and then).</summary>
    private Vector3 AlongPath(Level level, Player target, Level paths) =>
        Towards(level, _steering.NextWaypoint(paths, level, Position, target.Position) ?? ThroughTheMirrors(level, target.Position, paths));

    /// <summary>The velocity on the way to a place, straight or round the walls, as the enemies on the floor go; it stops right there.</summary>
    private Vector3 ToThePlace(Level level, Vector3 place, Level paths)
    {
        var velocity = Towards(level, _steering.NextPoint(paths, level, Position, place) ?? ThroughTheMirrors(level, place, paths));
        return velocity * MathF.Min(1f, EnemySteering.FlatDistance(Position, place) / (_bat.FlySpeed * SimulationClock.SecondsPerTick));
    }

    // The next point where the map with the closed teleporters knows no way: the bat is among the mirrors itself, or they
    // stand in the only way. It is kept like every other way, so it is not dropped again with the step out of their cell.
    private Vector3? ThroughTheMirrors(Level level, Vector3 goal, Level paths) =>
        ReferenceEquals(paths, level) ? null : _steering.NextWaypoint(level, level, Position, goal);

    /// <summary>The velocity towards <paramref name="point"/>, past the solids in the way; none without a point or right above it.</summary>
    private Vector3 Towards(Level level, Vector3? point) => point is not { } next
        ? Vector3.Zero
        : EnemySteering.FacingTowards(Position, _steering.PastSolids(level, Position, next), Vector3.Zero) * _bat.FlySpeed;

    /// <summary>
    /// The height it wants to be at while circling: a slow wave between <see cref="BatBalance.CircleHeightMin"/> and
    /// <see cref="BatBalance.CircleHeightMax"/> above the floor below it - but never too close to the ceiling. On its
    /// way to a place to dive from it stays at the lowest: from high up a dive would hit a mirror before it is down.
    /// </summary>
    private float CircleHeight(Level level)
    {
        var cell = level.CellAt(Position);
        var middle = (_bat.CircleHeightMin + _bat.CircleHeightMax) / 2f;
        var swing = (_bat.CircleHeightMax - _bat.CircleHeightMin) / 2f;
        var wave = SeeksWayIn ? -1f : MathF.Sin(2f * MathF.PI * _bobTick / _bobTicks);
        var highest = cell.CeilingHeight - BodySizes.Bat.CeilingGap - BodySizes.Bat.Height;
        return MathF.Min(cell.FloorHeight + middle + swing * wave, highest);
    }

    /// <summary>
    /// A player it can see: closer than its sight range - through the air, it flies (<see cref="SightMeasure"/>) - and
    /// nothing in between (from its body to their eyes).
    /// </summary>
    private bool CanSee(Level level, Player player) =>
        EnemySteering.CanSee(level, Position, Centre, player, _bat.SightRange, SightMeasure.ThroughTheAir);

    /// <summary>One tick of the body: it sinks further out of the ceiling; dead it falls to the floor and disappears after a while.</summary>
    public void Tick(Level level, ICollection<GameEvent> events)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(events);
        Emergence.Tick();
        if (!IsDead)
        {
            return;
        }

        // Dead: gravity takes over until it lies on the floor.
        (Position, _velocity, _) = CharacterCollision.MoveVertically(
            level, Position, _velocity, BodySizes.Bat.Radius, BodySizes.Bat.Height, _gravity, SimulationClock.SecondsPerTick);

        if (_corpseTicksLeft > 0)
        {
            _corpseTicksLeft--;
        }
    }

    /// <summary>
    /// Where a bat starting in a cell hovers: <see cref="BodySizes.Bat.HoverHeight"/> above the floor, but always
    /// with some room below the ceiling.
    /// </summary>
    public static Vector3 HoverPosition(Level level, Vector3 floorPosition)
    {
        ArgumentNullException.ThrowIfNull(level);
        var ceiling = level.CellAt(floorPosition).CeilingHeight;
        var highest = ceiling - BodySizes.Bat.CeilingGap - BodySizes.Bat.Height;
        return floorPosition with { Y = MathF.Min(floorPosition.Y + BodySizes.Bat.HoverHeight, highest) };
    }
}
