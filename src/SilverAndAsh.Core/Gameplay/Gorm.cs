using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>Gorm's three attacks (decision record 0007) - each has its one answer.</summary>
public enum GormAttack
{
    /// <summary>Hammer blow: a shock wave along the floor - jump.</summary>
    Hammer,

    /// <summary>Chain swing: the chain round at chest height - duck in a dodge.</summary>
    Swing,

    /// <summary>Chain throw: a hook straight at the player, pulls them close - step aside or behind a pillar.</summary>
    Throw,

    /// <summary>
    /// Charge (issue #1231), only in phase 2: he runs at a player who keeps their distance, turning only slowly - step
    /// or dash aside.
    /// </summary>
    Charge,
}

/// <summary>What Gorm is doing right now.</summary>
public enum GormState
{
    /// <summary>Walking after the player (or standing close in front of them), choosing his next attack.</summary>
    Walking,

    /// <summary>Warning before an attack (<see cref="Gorm.Attack"/>): club raised, chain spun up or hook glowing.</summary>
    WindingUp,

    /// <summary>The hammer struck: its shock wave runs along the floor.</summary>
    Slamming,

    /// <summary>The hook flies.</summary>
    Throwing,

    /// <summary>The chain sweeps round in front of him, from his left to his right (<see cref="Gorm.SwingDirection"/>).</summary>
    Swinging,

    /// <summary>A hammer blow hit nobody: the club is stuck, he bends forward and takes double damage.</summary>
    Stuck,

    /// <summary>Resting after an attack - the moment to strike back.</summary>
    Recovering,

    /// <summary>At half health he roars, head thrown back (no attack meanwhile) - then phase 2 begins.</summary>
    Roaring,

    /// <summary>He runs his charge (issue #1231): fast, turning only by a limited rate, until he hits a player or a wall or has run its range.</summary>
    Charging,
}

/// <summary>A stone falling from the ceiling: its shadow lies at <paramref name="At"/> on the floor; <paramref name="Progress"/> runs from 0 (just loose) to 1 (it lands).</summary>
public readonly record struct FallingStone(Vector3 At, float Progress);

/// <summary>
/// Gorm, the Chained: the troll, boss of level 0 (decision record 0007). 3.2 m tall, slow, much health. He sleeps in
/// the boss room until a player enters it, then walks after the nearest living player and attacks: close up hammer or
/// chain swing (50/50), farther away the chain throw - never the same attack twice in a row, and after every attack
/// he rests a moment. Every attack is announced; each has its one answer (jump, duck in a dodge, step aside). A hammer
/// blow that hits nobody gets his club stuck: he bends forward (head lower) and takes double damage. His head is a
/// weak spot (<see cref="HitZone.BossHead"/>). At half health he roars once and phase 2 begins: walking, warnings
/// and pauses get faster, and every hammer blow shakes stones from the ceiling - each announced by its shadow on the
/// floor. When he dies, his body stays where it fell. His hook aims ahead of a running player and locks shortly before
/// the throw - stop or dodge then; after a long chase without an attack he stops and throws anyway, warned by the
/// swinging hook (issue #437). In phase 2 he also charges at a player who keeps their distance (issue #1231, see
/// Gorm.Charge.cs) - the first time right after his roar.
/// </summary>
public sealed partial class Gorm : IEnemy
{
    /// <summary>The name shown above his health bar.</summary>
    public const string Name = "GORM, THE CHAINED";

    /// <summary>How far his head comes down while the club is stuck (metres).</summary>
    public const float StuckBend = 0.8f;

    /// <summary>The hook is thrown from this high above his feet (metres) ...</summary>
    public const float HookHeight = 1.6f;

    /// <summary>... and this radius (metres) touches a player.</summary>
    public const float HookRadius = 0.3f;

    /// <summary>
    /// Metres he covers between two heavy steps (<see cref="GormStepped"/>, issue #298): at his walking speed of
    /// 2.5 m/s a step every 0.8 s - slow and heavy, slower than a player's two per second. In phase 2 he walks faster,
    /// so his steps come more often. Presentation, not a game rule - so not in balance.json.
    /// </summary>
    public const float StepLength = 2f;

    private readonly GormBalance _gorm;
    private readonly GraveChillBalance _chill;
    private readonly EnemySteering _steering;
    private readonly Random _random;
    private Level? _paths;

    private int _stateTicks;
    private int _stateTicksLeft;
    private GormAttack? _lastAttack;
    private readonly HashSet<int> _reachedByWave = [];
    private bool _waveHit;
    private Vector3 _hookDirection;
    private float _swingAngle;
    private readonly HashSet<Player> _sweptPlayers = new(ReferenceEqualityComparer.Instance);

    // Issue #590: the columns the current swing or shock wave has struck (each takes one blow per attack), the players a
    // column sheltered at the moment this attack broke it (only they keep that cover, to the end of the attack), and
    // the wear of the world's columns (null: columns cover, but never break).
    private readonly List<Column> _struckColumns = [];
    private readonly List<(int PlayerId, Column Column)> _shelteredAtBreak = [];
    private ColumnWear? _wear;
    private float _hookTravelled;

    // Issue #437: ticks of the locked aim before the throw, of chasing until the chase throw, and of its warning.
    private readonly int _lockTicks;
    private readonly int _chaseThrowTicks;
    private readonly int _chaseWarnTicks;

    // Walking ticks without an attack since his last one (or since he lost his target).
    private int _chaseTicks;

    // Distance walked since his latest step (issue #298); standing still starts the count anew.
    private float _strideDistance;

    private readonly IReadOnlySet<(int X, int Z)>? _arena;
    private readonly int _stoneTicks;
    private readonly List<(Vector3 At, int TicksLeft)> _stones = [];

    /// <summary>
    /// Creates Gorm at <paramref name="position"/> (centre of his feet), looking along <paramref name="facing"/>.
    /// Stones fall only on the cells of <paramref name="arena"/> (his boss room) - without one, on any open cell.
    /// <paramref name="random"/> is the world's random generator (online co-op rule 3): where his stones fall and which
    /// of his attacks he picks. It must be given (issue #484): Gorm never makes up chance of his own.
    /// </summary>
    public Gorm(
        int id, Vector3 position, Random random, Vector3? facing = null, Balance? balance = null,
        IReadOnlySet<(int X, int Z)>? arena = null)
    {
        ArgumentNullException.ThrowIfNull(random);
        Id = id;
        Position = position;
        Facing = facing ?? Vector3.UnitZ;

        balance ??= Balance.Default;
        _gorm = balance.Gorm;
        _chill = balance.StatusEffects.GraveChill;
        _steering = new EnemySteering(
            BodySizes.Gorm.Radius, BodySizes.Gorm.Height, balance.Player.Gravity,
            SimulationClock.SecondsToTicks(_gorm.RepathTime));
        _stoneTicks = Math.Max(1, SimulationClock.SecondsToTicks(_gorm.StoneWarning));
        _lockTicks = SimulationClock.SecondsToTicks(_gorm.HookLockTime);
        _chaseThrowTicks = SimulationClock.SecondsToTicks(_gorm.ChaseThrowTime);
        _chaseWarnTicks = Math.Min(_chaseThrowTicks, SimulationClock.SecondsToTicks(_gorm.ChaseWarnTime));
        _random = random;
        _arena = arena;
        Health = _gorm.MaxHealth;
    }

    /// <summary>
    /// True once he has roared into phase 2 (<see cref="BeginPhase2"/>, on the drop of the boss music, issue #1226):
    /// faster, and his hammer brings down stones.
    /// </summary>
    public bool IsInPhase2 { get; private set; }

    /// <summary>How far round its spot a stone hits (metres) - for the size of its shadow.</summary>
    public float StoneReach => _gorm.StoneRadius;

    /// <summary>The stones falling right now - their shadows on the floor.</summary>
    public IEnumerable<FallingStone> Stones =>
        _stones.Select(stone => new FallingStone(stone.At, 1f - ((float)stone.TicksLeft / _stoneTicks)));

    public int Id { get; }

    /// <summary>Centre of his feet in world coordinates.</summary>
    public Vector3 Position { get; private set; }

    /// <summary>Moves him out of a doorway that shuts (issue #558), like every other enemy.</summary>
    void IEnemy.PlaceAt(Vector3 position) => Position = position;

    // Gorm never waits inside the floor or the ceiling: he stands in his room from the start.
    bool IEnemy.IsHidden => false;

    bool IEnemy.IsOut => true;

    bool IEnemy.ComesOutThisTick => false;

    // He never hides (the boss room stays as it was, issue #424): he stands there from the start.
    void IEnemy.HideAt(Level level, Vector3 floor)
    {
    }

    void IEnemy.Emerge(int ticks)
    {
    }

    // He stands firm: no blow pushes him, no whip pulls him.
    Knockback? IEnemy.Knockback => null;

    float IEnemy.StepHeight => BodySizes.Player.StepHeight;

    bool IEnemy.WalksOnTheFloor => true;

    // His reward is his loot, not experience.
    int IEnemy.Experience => 0;

    Vector3 IEnemy.ShownPosition => Position;

    /// <summary>The status effects he carries (issue #504), e.g. Marked - on him with their full effect.</summary>
    public StatusEffects Status { get; } = new();

    /// <summary>His movement in metres per second.</summary>
    public Vector3 Velocity { get; private set; }

    /// <summary>The flat direction he looks in (length 1).</summary>
    public Vector3 Facing { get; private set; }

    public int Health { get; private set; }

    public int MaxHealth => _gorm.MaxHealth;

    public bool IsDead => Health == 0;

    int IEnemy.Heal(int amount)
    {
        var given = Healing.Amount(Health, MaxHealth, amount);
        Health += given;
        return given;
    }

    /// <summary>The boss (issue #1315): his bar stands in the HUD, none over his head.</summary>
    public EnemyClass Class => EnemyClass.Boss;

    public bool IsHittable => !IsDead;

    /// <summary>What he is doing right now.</summary>
    public GormState State { get; private set; } = GormState.Walking;

    /// <summary>The attack he is winding up or carrying out (null while walking).</summary>
    public GormAttack? Attack { get; private set; }

    /// <summary>How far the current state has come: 0 at its start, 1 at its end. For drawing (wind-up, stuck club).</summary>
    public float StateProgress => _stateTicks == 0 ? 0f : 1f - ((float)_stateTicksLeft / _stateTicks);

    /// <summary>Where the shock wave started and how far it has run (metres) - null while there is none.</summary>
    public (Vector3 Origin, float Radius)? Shockwave { get; private set; }

    /// <summary>How far his shock wave reaches (metres) - for the warning circle before the hammer.</summary>
    public float ShockwaveReach => _gorm.ShockwaveRadius;

    /// <summary>How far his chain swing reaches (metres) and at which heights above his feet it passes - for drawing.</summary>
    public (float Reach, float Low, float High) SwingArea => (_gorm.SwingReach, _gorm.SwingLow, _gorm.SwingHigh);

    /// <summary>The flat direction the sweeping chain points in right now - null unless he is swinging.</summary>
    public Vector3? SwingDirection => State == GormState.Swinging ? Turned(_swingAngle) : null;

    // Half the swing's arc in radians: it runs from -half (his left) to +half (his right).
    private float SwingHalfArc => _gorm.SwingArc * MathF.PI / 360f;

    // His right hand side, flat ("right" of +Z is -X).
    private Vector3 Right => new(-Facing.Z, 0f, Facing.X);

    // A flat direction turned by `angle` from his facing towards his right (negative = to his left).
    private Vector3 Turned(float angle) => (Facing * MathF.Cos(angle)) + (Right * MathF.Sin(angle));

    /// <summary>Where the hook is while it flies - null otherwise. The chain runs from his hand to it.</summary>
    public Vector3? Hook { get; private set; }

    /// <summary>
    /// Where his locked hook will fly (issue #437): set in the last moments of the throw's wind-up
    /// (<see cref="GormBalance.HookLockTime"/>), while he stands rigid; null otherwise.
    /// </summary>
    public Vector3? HookAim { get; private set; }

    /// <summary>
    /// The warning before his chase throw (issue #437): his hook swings at his side, from 0 at its start to 1 when he
    /// throws - null while there is none.
    /// </summary>
    public float? ChaseWarning
    {
        get
        {
            var start = _chaseThrowTicks - _chaseWarnTicks;
            if (State != GormState.Walking || _chaseThrowTicks == 0 || _chaseWarnTicks == 0 || _chaseTicks < start)
            {
                return null;
            }

            return (float)(_chaseTicks - start) / _chaseWarnTicks;
        }
    }

    /// <summary>
    /// Where a hook that missed lies on the floor (issue #437) until his pause ends and the chain draws it back - null
    /// otherwise. It fell from where <see cref="HookStopped"/> says.
    /// </summary>
    public Vector3? LyingHook { get; private set; }

    /// <summary>Where the hook leaves his hand.</summary>
    public Vector3 Hand => Position + new Vector3(0f, HookHeight, 0f) + (Facing * BodySizes.Gorm.Radius);

    public CylinderBody Body => new(Position, BodySizes.Gorm.Radius, BodySizes.Gorm.Height);

    /// <summary>What a shot hits: his round body, and while he is bent over the head that hangs in front of it (issue #1249).</summary>
    public IReadOnlyList<CylinderBody> ShotBodies => CrouchHead is { } head ? [Body, head] : [Body];

    /// <summary>The shot body round his bent head - null while he stands up straight.</summary>
    private CylinderBody? CrouchHead => State switch
    {
        GormState.Slamming => HeadBodyAt(BodySizes.Gorm.SlamHeadForward, BodySizes.Gorm.SlamHeadMiddle),
        GormState.Stuck => HeadBodyAt(BodySizes.Gorm.StuckHeadForward, BodySizes.Gorm.StuckHeadMiddle),
        _ => null,
    };

    private CylinderBody HeadBodyAt(float forward, float middle) => new(
        Position + (Facing * forward) + new Vector3(0f, middle - (BodySizes.Gorm.CrouchHeadHeight / 2f), 0f),
        BodySizes.Gorm.CrouchHeadRadius,
        BodySizes.Gorm.CrouchHeadHeight);

    /// <summary>
    /// His head: the top of his body, at the front, as wide as it is drawn - lower while the club is stuck (he bends
    /// forward). The rest is body.
    /// </summary>
    public HitZone ZoneAt(Vector3 point)
    {
        if (CrouchHead is { } bent && bent.Contains(point, 0.01f))
        {
            return HitZone.BossHead;
        }

        var top = Position.Y + BodySizes.Gorm.Height - (State == GormState.Stuck ? StuckBend : 0f);
        var onHeadHeight = point.Y >= top - BodySizes.Gorm.HeadHeight && point.Y <= top;
        var flatOffset = (point - Position) with { Y = 0f };
        var forward = Vector3.Dot(flatOffset, Facing);
        var side = MathF.Abs(Vector3.Dot(flatOffset, new Vector3(Facing.Z, 0f, -Facing.X)));
        return onHeadHeight && forward > 0f && side <= BodySizes.Gorm.HeadWidth / 2f ? HitZone.BossHead : HitZone.Body;
    }

    public int TakeDamage(int damage, ICollection<GameEvent> events, bool critical = false, DamageKind kind = DamageKind.Strike)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        ArgumentNullException.ThrowIfNull(events);
        if (IsDead)
        {
            return 0;
        }

        // The club is stuck: every hit counts double (or what the balancing says).
        if (State == GormState.Stuck)
        {
            damage = (int)MathF.Round(damage * _gorm.StuckDamageMultiplier, MidpointRounding.AwayFromZero);
        }

        // Reported is what he really lost - a deadly hit counts only his last health.
        var taken = Math.Min(damage, Health);
        Health -= taken;
        events.Add(new GormHit(Id, taken, critical) { Kind = kind, Place = Position });
        if (IsDead)
        {
            Velocity = Vector3.Zero;
            Shockwave = null;
            Hook = null;
            HookAim = null;
            LyingHook = null;
            _stones.Clear();
            events.Add(new GormDied(Id) { Place = Position });
        }

        return taken;
    }

    /// <summary>
    /// He breaks off whatever he is doing and roars into phase 2 - once. Nothing happens if he is dead or already in
    /// phase 2. His health does not call it (issue #1226): in a world the music does, on the tick its drop begins
    /// (<see cref="Audio.WorldMusic"/>).
    /// </summary>
    public void BeginPhase2(ICollection<GameEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (IsDead || IsInPhase2)
        {
            return;
        }

        IsInPhase2 = true;
        Shockwave = null;
        Hook = null;
        HookAim = null;
        LyingHook = null;
        Attack = null;
        Begin(GormState.Roaring, _gorm.RoarTime);
        _openingCharge = true;
        events.Add(new GormRoared(Id) { Place = Position });
    }

    /// <summary>
    /// One tick of behaviour: walk, choose and carry out an attack, rest. <paramref name="obstacles"/> are the bodies
    /// he cannot walk through. <paramref name="paths"/> is the level he finds his way in, if that differs (chest cells
    /// are wall there, so he plans a way round them). <paramref name="columns"/> counts the blows his swing and shock
    /// wave deal the columns of the level (issue #590); without it the columns cover but never break.
    /// </summary>
    public void Act(
        Level level, IReadOnlyList<Player> players, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events,
        Level? paths = null, ColumnWear? columns = null)
    {
        _paths = paths;
        _wear = columns;
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(obstacles);
        ArgumentNullException.ThrowIfNull(events);
        if (IsDead)
        {
            return;
        }

        // Online co-op rule 1: the nearest of THE living players.
        var target = EnemySteering.NearestLiving(players, Position);
        DropStones(players, events);
        CoolCharge();
        RunCrashWave(level, players, events);
        switch (State)
        {
            case GormState.Walking:
                WalkUnlessStaggering(level, target, obstacles, events);
                break;

            case GormState.WindingUp:
                WindUp(level, target, players, obstacles, events);
                break;

            case GormState.Slamming:
                Stand(level, obstacles);
                RunShockwave(level, players, events);
                break;

            case GormState.Throwing:
                Stand(level, obstacles);
                FlyHook(level, players, events);
                break;

            case GormState.Swinging:
                Stand(level, obstacles);
                SweepChain(level, players, events);
                break;

            case GormState.Charging:
                RunCharge(level, target, players, obstacles, events);
                break;

            case GormState.Stuck:
                Stand(level, obstacles);
                if (--_stateTicksLeft == 0)
                {
                    events.Add(new ClubFreed(Id));
                    Rest();
                }

                break;

            case GormState.Recovering:
            case GormState.Roaring:
                Stand(level, obstacles);
                if (--_stateTicksLeft == 0)
                {
                    State = GormState.Walking;
                    Attack = null;
                    LyingHook = null;
                }
                else
                {
                    AnnounceRoarBreak(events);
                }

                break;
        }
    }

    /// <summary>
    /// How far into his roar (0..1 of the roaring state) his jaw is wide open: <see cref="GormRoarBroke"/> comes in the
    /// tick that reaches it (issue #1241). The picture (<c>GormRoar.OpenAt</c>) takes it from here and lays out its crouch
    /// and rearing so that the jaw is open at this point; a test holds the two together.
    /// </summary>
    public const float RoarOpensAt = 28f / 104f;

    // Issue #1241: once, in the tick his roar reaches the point where his jaw is wide open (GormRoar.OpenAt).
    private void AnnounceRoarBreak(ICollection<GameEvent> events)
    {
        if (State != GormState.Roaring || _stateTicksLeft >= _stateTicks)
        {
            return;
        }

        var before = (_stateTicks - _stateTicksLeft - 1) / (float)_stateTicks;
        if (before < RoarOpensAt && StateProgress >= RoarOpensAt)
        {
            events.Add(new GormRoarBroke(Id) { Place = Position });
        }
    }

    // The wind-up: he turns towards the target - until his aim locks in the last moments before a throw (issue #437).
    private void WindUp(
        Level level, Player? target, IReadOnlyList<Player> players, IReadOnlyList<CylinderBody> obstacles,
        ICollection<GameEvent> events)
    {
        if (target is not null && HookAim is null)
        {
            FaceTowards(target.Position);
        }

        Stand(level, obstacles);
        if (--_stateTicksLeft == 0)
        {
            Release(level, target, players, events);
            return;
        }

        if (Attack == GormAttack.Throw && HookAim is null && _stateTicksLeft <= _lockTicks)
        {
            LockAim(level, target, events);
        }
    }

    // Issue #437: his aim locks on where the target will be when the hook arrives if it keeps its pace; from now on he
    // stands rigid. Without a living target he throws straight on.
    private void LockAim(Level level, Player? target, ICollection<GameEvent> events)
    {
        var aim = target is null ? Position + (Facing * _gorm.FarRange) : AimAt(level, target);
        FaceTowards(aim);
        HookAim = aim;
        events.Add(new GormHookLocked(Id, aim));
    }

    // Where the target will be at the hook's arrival - the rest of the lock plus the flight - at most HookLeadMax
    // ahead. The flight time depends on where the hook flies, so a few rounds settle it (the hook is three times as fast
    // as a player). If a pillar hides that point, he aims where the target stands.
    private Vector3 AimAt(Level level, Player target)
    {
        var velocity = target.Velocity with { Y = 0f };
        var untilThrow = _stateTicksLeft * SimulationClock.SecondsPerTick;
        var lead = Vector3.Zero;
        for (var round = 0; round < 4; round++)
        {
            var flight = MathF.Max(0f, EnemySteering.FlatDistance(Position, target.Position + lead) - BodySizes.Gorm.Radius) / _gorm.HookSpeed;
            lead = velocity * (_gorm.HookLead * (untilThrow + flight));
            var length = lead.Length();
            if (length > _gorm.HookLeadMax)
            {
                lead *= _gorm.HookLeadMax / length;
            }
        }

        var aim = target.Position + lead;
        return IsInSight(level, aim) ? aim : target.Position;
    }

    // A clear line from his hand to a player's middle standing at `feet`: whether the hook's flight is free. This is no
    // noticing like EnemySteering.CanSee (the ghoul's and the bat's) - he always knows where the players are, there is
    // no sight range - so it starts at the hand that throws, not at his eyes, and ends at the body the hook catches.
    private bool IsInSight(Level level, Vector3 feet) =>
        LineOfSight.IsClear(level, Hand, feet + new Vector3(0f, BodySizes.Player.Height / 2f, 0f));

    // Issue #437: chasing a player for long without an attack, he throws anyway - even right after a throw. The count
    // waits at its end while the target is out of sight or reach, and the warning (ChaseWarning) goes on meanwhile.
    private GormAttack? ChaseThrow(Level level, Player target, float distance)
    {
        if (_chaseThrowTicks == 0 || ++_chaseTicks < _chaseThrowTicks)
        {
            return null;
        }

        _chaseTicks = _chaseThrowTicks;
        return distance <= _gorm.FarRange && IsInSight(level, target.Position) ? GormAttack.Throw : null;
    }

    // In phase 2 walking, warnings and pauses take less time.
    private float Quicker(float seconds) => IsInPhase2 ? seconds / _gorm.Phase2SpeedUp : seconds;

    // Each stone counts down its shadow, then lands: whoever stands within its radius is hit.
    private void DropStones(IReadOnlyList<Player> players, ICollection<GameEvent> events)
    {
        for (var index = _stones.Count - 1; index >= 0; index--)
        {
            var (at, ticksLeft) = _stones[index];
            if (--ticksLeft > 0)
            {
                _stones[index] = (at, ticksLeft);
                continue;
            }

            _stones.RemoveAt(index);
            events.Add(new StoneLanded(at));
            foreach (var player in players.Where(player => !player.IsDead && EnemySteering.FlatDistance(at, player.Position) <= _gorm.StoneRadius))
            {
                player.TakeDamage(_gorm.StoneDamage, events);
                events.Add(new StoneHit(player.Id));
            }
        }
    }

    // Phase 2: the hammer blow shakes stones loose, each at a random spot of open floor in his room near the player.
    private void LoosenStones(Level level, Player target, ICollection<GameEvent> events)
    {
        const int Tries = 30;
        for (var stone = 0; stone < _gorm.StoneCount; stone++)
        {
            for (var attempt = 0; attempt < Tries; attempt++)
            {
                var angle = _random.NextSingle() * 2f * MathF.PI;
                var distance = _gorm.StoneSpread * MathF.Sqrt(_random.NextSingle());
                var x = target.Position.X + (MathF.Cos(angle) * distance);
                var z = target.Position.Z + (MathF.Sin(angle) * distance);
                // Outside the level counts as wall (see Level's indexer).
                var cell = Level.ToGrid(x, z);
                if (level[cell.X, cell.Z].IsSolid || _arena?.Contains(cell) == false || InAStandingColumn(level, x, z)
                    || InPortalStone(level, x, z))
                {
                    continue;
                }

                var at = new Vector3(x, level[cell.X, cell.Z].FloorHeight, z);
                _stones.Add((at, _stoneTicks));
                events.Add(new StoneFalling(at));
                break;
            }
        }
    }

    // A stone never falls into a standing column - the column stands on open floor, but its round is no floor (issue #608).
    private bool InAStandingColumn(Level level, float x, float z) =>
        StandingColumns(level).Any(column => Vector2.Distance(column.Centre, new Vector2(x, z)) < Column.Radius);

    // Nor into the stone of a boss door's portal: it stands in the open door cells, but its jambs, plinth and
    // buttresses are no floor (issue #627).
    private static bool InPortalStone(Level level, float x, float z) =>
        level.Portals.Any(portal => portal.Covers(new Vector2(x, z), 0f));

    // Issue #509: a stun only makes him stagger - while it lasts he stands and starts no attack. It reaches him only
    // here, while he walks: a wind-up, an attack and a pause go on as if nothing had happened.
    private void WalkUnlessStaggering(Level level, Player? target, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        if (Stun.Holds(Status))
        {
            Stand(level, obstacles);
            return;
        }

        Walk(level, target, obstacles, events);
    }

    // Walking: close enough for an attack? Otherwise on towards the target (stopping close in front of them).
    private void Walk(Level level, Player? target, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        if (target is null)
        {
            _chaseTicks = 0;
            Stand(level, obstacles);
            return;
        }

        var distance = EnemySteering.FlatDistance(Position, target.Position);
        if (StartUnwarnedCharge(level, target, distance, events))
        {
            _chaseTicks = 0;
            return;
        }

        var attack = ChooseCharge(level, target, distance) ?? ChooseAttack(level, target, distance) ?? ChaseThrow(level, target, distance);
        if (attack is { } chosen)
        {
            _chaseTicks = 0;
            FaceTowards(target.Position);
            Begin(GormState.WindingUp, chosen switch
            {
                GormAttack.Hammer => Quicker(_gorm.HammerWindUp),
                GormAttack.Swing => Quicker(_gorm.SwingWindUp),
                GormAttack.Charge => ChargeWarning,
                _ => Quicker(_gorm.ThrowWindUp),
            });
            Attack = chosen;
            _lastAttack = chosen;
            events.Add(new GormWindUp(Id, chosen) { Place = Position });
            Stand(level, obstacles);
            return;
        }

        if (distance <= _gorm.StopDistance)
        {
            FaceTowards(target.Position);
            Stand(level, obstacles);
            return;
        }

        var next = NextPoint(level, target);
        if (next is not { } point || EnemySteering.FlatDistance(Position, point) < 0.001f)
        {
            Stand(level, obstacles);
            return;
        }

        FaceTowards(ColumnDetour.Around(level, Position, point, BodySizes.Gorm.Radius));
        var before = Position;
        var speed = (IsInPhase2 ? _gorm.Speed * _gorm.Phase2SpeedUp : _gorm.Speed) * GraveChill.Pace(Status, _chill);
        Move(level, Facing * speed, obstacles);
        CountSteps(before, events);
    }

    // Issue #298: a step for every full StepLength walked on the floor. Only counts - draws no random number and
    // changes nothing about where he goes.
    private void CountSteps(Vector3 before, ICollection<GameEvent> events)
    {
        _strideDistance += EnemySteering.FlatDistance(before, Position);
        while (_strideDistance >= StepLength)
        {
            _strideDistance -= StepLength;
            events.Add(new GormStepped(Id) { Place = Position });
        }
    }

    // Close up hammer or chain swing (50/50), farther away the throw - never the same twice in a row.
    private GormAttack? ChooseAttack(Level level, Player target, float distance)
    {
        if (distance <= _gorm.NearRange)
        {
            var options = new[] { GormAttack.Hammer, GormAttack.Swing }.Where(attack => attack != _lastAttack).ToList();
            return options[_random.Next(options.Count)];
        }

        return distance <= _gorm.FarRange && _lastAttack != GormAttack.Throw && IsInSight(level, target.Position) ? GormAttack.Throw : null;
    }

    // One tick of the swing: the chain moves on from where it was. Every living player it passes over (within reach,
    // at chest height) is hit - once per swing - unless a column stands between him and them (issue #590). Behind him
    // the chain never comes.
    private void SweepChain(Level level, IReadOnlyList<Player> players, ICollection<GameEvent> events)
    {
        var from = _swingAngle;
        _stateTicksLeft--;
        _swingAngle = -SwingHalfArc + (2f * SwingHalfArc * StateProgress);
        StrikeColumns(level, column => SwingPasses(column, from), Position with { Y = Position.Y + ((_gorm.SwingLow + _gorm.SwingHigh) / 2f) }, players, events);

        var low = Position.Y + _gorm.SwingLow;
        var high = Position.Y + _gorm.SwingHigh;
        foreach (var player in players.Where(player => !player.IsDead && !_sweptPlayers.Contains(player)))
        {
            var offset = (player.Position - Position) with { Y = 0f };
            var bearing = MathF.Atan2(Vector3.Dot(offset, Right), Vector3.Dot(offset, Facing));
            if (bearing < from || bearing > _swingAngle || offset.Length() > _gorm.SwingReach
                || IsCovered(level, Position, player))
            {
                continue;
            }

            if (player.Position.Y < high && player.Position.Y + player.CollisionHeight > low)
            {
                _sweptPlayers.Add(player);
                player.TakeDamage(_gorm.SwingDamage, events);
            }
        }

        if (_stateTicksLeft == 0)
        {
            events.Add(new GormSwung(Id, _sweptPlayers.Count > 0));
            Rest();
        }
    }

    // The end of the wind-up: the blow, the swing or the throw.
    private void Release(Level level, Player? target, IReadOnlyList<Player> players, ICollection<GameEvent> events)
    {
        switch (Attack)
        {
            case GormAttack.Hammer:
                Shockwave = (Position, 0f);
                _reachedByWave.Clear();
                _waveHit = false;
                _struckColumns.Clear();
                _shelteredAtBreak.Clear();
                State = GormState.Slamming;
                events.Add(new GormSlammed(Id) { Place = Position });
                if (IsInPhase2 && target is not null)
                {
                    LoosenStones(level, target, events);
                }

                break;

            case GormAttack.Swing:
                // The chain starts at his left and sweeps over the front to his right (see SweepChain).
                _swingAngle = -SwingHalfArc;
                _sweptPlayers.Clear();
                _struckColumns.Clear();
                _shelteredAtBreak.Clear();
                Begin(GormState.Swinging, Quicker(_gorm.SwingTime));
                events.Add(new GormSwingStarted(Id) { Place = Position });
                break;

            case GormAttack.Charge:
                StartCharge(events);
                break;

            default:
                // Straight ahead at hand height: he has turned to his locked aim (issue #437).
                HookAim = null;
                _hookDirection = Facing;
                _hookTravelled = 0f;
                Hook = Hand;
                State = GormState.Throwing;
                events.Add(new GormThrew(Id, Hand, _hookDirection) { Place = Hand });
                break;
        }
    }

    // The shock wave runs outwards; every living player it reaches who is not high enough in the air is hit once -
    // unless a column stands between its start and them (issue #590).
    private void RunShockwave(Level level, IReadOnlyList<Player> players, ICollection<GameEvent> events)
    {
        var (origin, radius) = Shockwave!.Value;
        radius = MathF.Min(_gorm.ShockwaveRadius, radius + (_gorm.ShockwaveSpeed * SimulationClock.SecondsPerTick));
        Shockwave = (origin, radius);
        StrikeColumns(level, column => Vector2.Distance(new Vector2(origin.X, origin.Z), column.Centre) - Column.Radius <= radius, origin, players, events);

        foreach (var player in players.Where(player => !player.IsDead && !_reachedByWave.Contains(player.Id)))
        {
            if (EnemySteering.FlatDistance(origin, player.Position) > radius)
            {
                continue;
            }

            _reachedByWave.Add(player.Id);
            if (IsCovered(level, origin, player))
            {
                continue;
            }

            var aboveFloor = player.Position.Y - level.CellAt(player.Position).FloorHeight;
            if (aboveFloor < _gorm.ShockwaveHeight)
            {
                player.TakeDamage(_gorm.HammerDamage, events);
                events.Add(new ShockwaveHit(player.Id));
                _waveHit = true;
            }
        }

        if (radius < _gorm.ShockwaveRadius)
        {
            return;
        }

        Shockwave = null;
        if (_waveHit)
        {
            Rest();
            return;
        }

        // Nobody hit: the club is stuck.
        Begin(GormState.Stuck, _gorm.StuckTime);
        events.Add(new ClubStuck(Id));
    }

    // Issue #590: every standing column that this tick's part of the attack reaches (`reaches`) and that no other
    // column covers takes one blow - once per attack. `source` is where the attack comes from, at the height it strikes.
    private void StrikeColumns(Level level, Func<Column, bool> reaches, Vector3 source, IReadOnlyList<Player> players, ICollection<GameEvent> events)
    {
        foreach (var column in StandingColumns(level).Where(column => !_struckColumns.Contains(column) && reaches(column)).ToList())
        {
            if (IsCovered(level, Position, new Vector3(column.X, 0f, column.Z), except: column))
            {
                continue;
            }

            _struckColumns.Add(column);
            _wear?.Strike(column, source.Y, events);
            if (_wear?.IsBroken(column) == true)
            {
                KeepShelteredAtBreak(column, source, players);
            }
        }
    }

    // Issue #590: the blow that breaks a column is still caught - but only for the players standing behind it right
    // now. The cover ends with the break: whoever steps into its shadow afterwards is hit.
    private void KeepShelteredAtBreak(Column column, Vector3 source, IReadOnlyList<Player> players)
    {
        foreach (var player in players.Where(player => !player.IsDead && Shades(column, source, player.Position)))
        {
            _shelteredAtBreak.Add((player.Id, column));
        }
    }

    // Issue #590: the columns of the level that have not broken.
    private IEnumerable<Column> StandingColumns(Level level) =>
        level.Columns.Where(column => _wear is null || !_wear.IsBroken(column));

    // Issue #590: true if a standing column stands on the flat line from `from` to the middle of `to`. Only
    // free-standing columns cover; walls are as before.
    private bool IsCovered(Level level, Vector3 from, Vector3 to, Column? except = null) =>
        StandingColumns(level).Any(column => column != except && Shades(column, from, to));

    // Issue #590: a player is covered by a standing column - or still by one this attack broke, if it sheltered him at
    // the moment it broke and he is still behind it.
    private bool IsCovered(Level level, Vector3 from, Player player) =>
        IsCovered(level, from, player.Position)
        || _shelteredAtBreak.Any(shelter => shelter.PlayerId == player.Id && Shades(shelter.Column, from, player.Position));

    // Issue #590: `column` stands on the flat line from `from` to `to`.
    private static bool Shades(Column column, Vector3 from, Vector3 to) =>
        DistanceToSegment(column.Centre, new Vector2(from.X, from.Z), new Vector2(to.X, to.Z)) < Column.Radius;

    // Issue #590: the chain passed over part of `column` this tick - it lies within reach, and the angles it fills seen
    // from him overlap the arc the chain swept since `from`.
    private bool SwingPasses(Column column, float from)
    {
        var offset = new Vector3(column.X - Position.X, 0f, column.Z - Position.Z);
        var distance = offset.Length();
        if (distance - Column.Radius > _gorm.SwingReach || distance < 0.001f)
        {
            return false;
        }

        var bearing = MathF.Atan2(Vector3.Dot(offset, Right), Vector3.Dot(offset, Facing));
        var halfWidth = MathF.Asin(MathF.Min(1f, Column.Radius / distance));
        return bearing + halfWidth >= from && bearing - halfWidth <= _swingAngle;
    }

    private static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
    {
        var line = end - start;
        var lengthSquared = line.LengthSquared();
        var along = lengthSquared < 1e-8f ? 0f : Math.Clamp(Vector2.Dot(point - start, line) / lengthSquared, 0f, 1f);
        return Vector2.Distance(point, start + (line * along));
    }

    // The hook flies straight on until it touches a player (damage, pull), a wall or pillar, or has flown its range.
    private void FlyHook(Level level, IReadOnlyList<Player> players, ICollection<GameEvent> events)
    {
        var from = Hook!.Value;
        var step = _gorm.HookSpeed * SimulationClock.SecondsPerTick;
        var to = from + (_hookDirection * step);
        _hookTravelled += step;

        var victim = players.FirstOrDefault(player => !player.IsDead && Touches(player, to));
        if (victim is not null)
        {
            victim.TakeDamage(_gorm.ThrowDamage, events);
            var towards = (victim.Position - Position) with { Y = 0f };
            var away = towards.LengthSquared() > 0.0001f ? Vector3.Normalize(towards) : Facing;
            victim.PullTo(Position + (away * _gorm.PullDistance), _gorm.PullTime);
            events.Add(new HookHit(victim.Id));
            Hook = null;
            Rest();
            return;
        }

        if (!LineOfSight.IsClear(level, from, to) || _hookTravelled >= _gorm.FarRange + 3f)
        {
            events.Add(new HookStopped(to));
            Hook = null;
            LyingHook = new Vector3(from.X, level.CellAt(from).FloorHeight, from.Z);
            Rest();
            return;
        }

        Hook = to;
    }

    private static bool Touches(Player player, Vector3 point) =>
        EnemySteering.FlatDistance(player.Position, point) <= BodySizes.Player.Radius + HookRadius
        && point.Y >= player.Position.Y - HookRadius
        && point.Y <= player.Position.Y + player.CollisionHeight + HookRadius;

    private void Rest()
    {
        Begin(GormState.Recovering, Quicker(_gorm.PauseTime));
    }

    private void Begin(GormState state, float seconds)
    {
        State = state;
        _stateTicks = Math.Max(1, SimulationClock.SecondsToTicks(seconds));
        _stateTicksLeft = _stateTicks;
    }

    // Straight at the target if nothing is in the way, otherwise along the smoothed path of the grid search.
    private Vector3? NextPoint(Level level, Player target)
    {
        // With chests as walls. He never stands in a chest's cell himself (his body and the chest's are too wide for
        // that), so the search can always start.
        var ways = _paths ?? level;
        return _steering.NextPoint(ways, ways, Position, target.Position);
    }

    private void Stand(Level level, IReadOnlyList<CylinderBody> obstacles)
    {
        _strideDistance = 0f;
        Move(level, Vector3.Zero, obstacles);
    }

    private void Move(Level level, Vector3 flatVelocity, IReadOnlyList<CylinderBody> obstacles) =>
        (Position, Velocity) = _steering.Walk(level, Position, Velocity, flatVelocity, obstacles);

    private void FaceTowards(Vector3 point) => Facing = EnemySteering.FacingTowards(Position, point, Facing);
}
