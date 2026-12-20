using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

// Issue #1231: the charge - in phase 2 his answer to a player who keeps their distance. A warning he does not shorten,
// then a run at a player that turns only by ChargeTurnRate (step or dash aside in time and he runs past), then a long
// rest. It ends on a player (damage and a knock away), on a wall or other obstacle, or after ChargeRunLength metres.
// Issue #1253: a crash sends out a small shock wave (Gorm.CrashWave.cs).
// Issue #1232: a column does not stop him - it breaks at once, and he runs on through its place.
public sealed partial class Gorm
{
    // A player counts as run into this much beyond touching his body (metres): the collision stops him right at
    // their body, so "touching" must allow for rounding.
    private const float ChargeContactMargin = 0.1f;

    // How far ahead of his shoulders the arms still hit (metres): a player's width and the contact margin. Further ahead
    // only his body hits; a deeper strip would not let a dodge started at 4 m get clear (issue #1250). The depth hangs on
    // ChargeSpeed: contact is checked at the end of each tick, so the strip must be deeper than a tick's way (0.27 m at
    // 16 m/s, 0.43 m with a dash against him); from about 0.45 m a tick on, a player could skip over it.
    private const float ArmDepth = BodySizes.Player.Radius + ChargeContactMargin;

    // Moving less than this share of a tick's run straight ahead means something stopped him: a crash.
    private const float ChargeBlockedShare = 0.5f;

    private const float DegreesToRadians = MathF.PI / 180f;

    // The first charge follows right on the roar (issue #1231); set when phase 2 begins, cleared when it starts.
    private bool _openingCharge;

    private int _chargeCooldownTicks;
    private float _chargeTravelled;

    /// <summary>
    /// Ticks since the run began (0 in the tick it starts): for drawing the stride, which has no state progress of its
    /// own (the run has no set length).
    /// </summary>
    public int ChargeTicks { get; private set; }

    /// <summary>True if the run followed a warning (the wind-up), false if he broke into it from his walk (issue #1239).</summary>
    public bool ChargeWarned { get; private set; }

    /// <summary>How the last run ended - null while he runs and before the first run. For drawing his rest after it.</summary>
    public GormChargeEnding? ChargeEnding { get; private set; }

    // The charge, if he chooses it now: only in phase 2, once its waiting time is over, at a player in sight and within
    // reach - and either farther than ChargeMinDistance or right after the roar. Draws no random number.
    private GormAttack? ChooseCharge(Level level, Player target, float distance) =>
        IsInPhase2
        && _chargeCooldownTicks == 0
        && distance <= _gorm.ChargeRange
        && (_openingCharge || distance > _gorm.ChargeMinDistance)
        && IsInSight(level, target.Position)
            ? GormAttack.Charge
            : null;

    // Issue #1239: the warning of this charge - the full one right after the roar, a later one as short as set (0: none).
    private float ChargeWarning => _openingCharge ? _gorm.ChargeWindUp : _gorm.ChargeRepeatWindUp;

    // Issue #1239: a later charge without a warning starts to run in the tick he chooses it - no wind-up, no roar, no
    // GormWindUp event; the GormChargeStarted of the run is the first the world hears of it. False if he waits for a
    // warning (or chooses no charge), then the normal walk goes on.
    private bool StartUnwarnedCharge(Level level, Player target, float distance, ICollection<GameEvent> events)
    {
        if (ChargeWarning > 0f || ChooseCharge(level, target, distance) is null)
        {
            return false;
        }

        FaceTowards(target.Position);
        Attack = GormAttack.Charge;
        _lastAttack = GormAttack.Charge;
        StartCharge(events);
        return true;
    }

    // The waiting time between two charges runs every tick, whatever he does.
    private void CoolCharge()
    {
        if (_chargeCooldownTicks > 0)
        {
            _chargeCooldownTicks--;
        }
    }

    // The end of the warning: he starts to run in the direction he faces.
    private void StartCharge(ICollection<GameEvent> events)
    {
        _openingCharge = false;
        _chargeTravelled = 0f;
        ChargeTicks = 0;
        ChargeEnding = null;
        ChargeWarned = State == GormState.WindingUp;
        Begin(GormState.Charging, 0f);
        events.Add(new GormChargeStarted(Id) { Place = Position });
    }

    // One tick of the run: turn towards the target by at most the turn rate, run on, then see what he ran into.
    private void RunCharge(
        Level level, Player? target, IReadOnlyList<Player> players, IReadOnlyList<CylinderBody> obstacles,
        ICollection<GameEvent> events)
    {
        if (target is not null)
        {
            TurnTowards(target.Position, _gorm.ChargeTurnRate * DegreesToRadians * SimulationClock.SecondsPerTick);
        }

        ChargeTicks++;
        var before = Position;
        // An attack like the bat's dive: the grave chill slows his walking, not his charge.
        var speed = _gorm.ChargeSpeed;
        var ground = BreakThroughColumns(level, speed * SimulationClock.SecondsPerTick, events);
        Move(ground, Facing * speed, obstacles);
        CountSteps(before, events);
        var ahead = Vector3.Dot((Position - before) with { Y = 0f }, Facing);
        _chargeTravelled += MathF.Max(0f, ahead);

        var victim = players.FirstOrDefault(player => !player.IsDead && RunsInto(player));
        if (victim is not null)
        {
            HitWithCharge(victim, events);
            EndCharge(GormChargeEnding.Hit);
            return;
        }

        if (ahead < speed * SimulationClock.SecondsPerTick * ChargeBlockedShare)
        {
            events.Add(new GormChargeCrashed(Id, ColumnAhead(level)) { Place = Position });
            StartCrashWave();
            EndCharge(GormChargeEnding.Crashed);
            return;
        }

        if (_chargeTravelled >= _gorm.ChargeRunLength)
        {
            EndCharge(GormChargeEnding.RanOut);
        }
    }

    // Issue #1232: every standing column his body touches on this tick's run of `step` metres breaks at once, the same
    // way as under its last blow, and he runs on through its place. Returns the level to run in: without the broken
    // columns (the world takes them out only after he acted). Without column wear nothing breaks - the column stops him
    // like a wall.
    private Level BreakThroughColumns(Level level, float step, ICollection<GameEvent> events)
    {
        if (_wear is null)
        {
            return level;
        }

        var from = new Vector2(Position.X, Position.Z);
        var ahead = new Vector2(Facing.X, Facing.Z);
        foreach (var column in StandingColumns(level)
            .Where(column => Vector2.Dot(column.Centre - from, ahead) > 0f
                && DistanceToSegment(column.Centre, from, from + (ahead * step)) <= BodySizes.Gorm.Radius + Column.Radius)
            .ToList())
        {
            _wear.Shatter(column, Position.Y + (BodySizes.Gorm.Height / 2f), events);
        }

        return level.Columns.Any(_wear.IsBroken) ? level.WithColumns(StandingColumns(level)) : level;
    }

    // A living player he touches in front of him, at the height of his body - with his body or, issue #1250, with his
    // outstretched arms.
    private bool RunsInto(Player player)
    {
        var offset = (player.Position - Position) with { Y = 0f };
        return (TouchesBody(offset) || TouchesArms(offset))
            && player.Position.Y < Position.Y + BodySizes.Gorm.Height
            && player.Position.Y + player.CollisionHeight > Position.Y;
    }

    // His round body, ahead of him.
    private bool TouchesBody(Vector3 offset) =>
        offset.Length() <= BodySizes.Gorm.Radius + BodySizes.Player.Radius + ChargeContactMargin
        && Vector3.Dot(offset, Facing) > 0f;

    // Issue #1250: the club arm hangs far out to his left (the chain side is Right), so on that side the hit is a strip
    // ChargeClubReach wide and ArmDepth deep ahead of the shoulders (a player behind them is not hit). The chain arm
    // reaches only 0.77 m out, inside his body, so it has no strip; stretched 2.35 m forward it lies in front of the
    // body's circle (1.35 m), which hits a few ticks later (a tick is 0.27 m of running).
    private bool TouchesArms(Vector3 offset) =>
        Vector3.Dot(offset, Facing) is > 0f and var ahead
        && ahead <= ArmDepth
        && Vector3.Dot(offset, Right) is < 0f and var side
        && -side <= _gorm.ChargeClubReach + BodySizes.Player.Radius;

    // Damage, then a knock straight away from him (along his run if they stand right on his line).
    private void HitWithCharge(Player victim, ICollection<GameEvent> events)
    {
        victim.TakeDamage(_gorm.ChargeDamage, events);
        var away = (victim.Position - Position) with { Y = 0f };
        var direction = away.LengthSquared() > 0.0001f ? Vector3.Normalize(away) : Facing;
        victim.PullTo(victim.Position + (direction * _gorm.ChargeKnockback), _gorm.ChargeKnockbackTime);
        events.Add(new GormChargeHit(Id, victim.Id) { Place = victim.Position });
    }

    // The standing column right in front of him that stopped him (only without column wear, issue #1232), or null for a
    // wall or other obstacle.
    private Column? ColumnAhead(Level level) =>
        StandingColumns(level)
            .Select(column => (Column: column, Offset: new Vector3(column.X - Position.X, 0f, column.Z - Position.Z)))
            .Where(near => near.Offset.Length() <= BodySizes.Gorm.Radius + Column.Radius + ChargeContactMargin
                && Vector3.Dot(near.Offset, Facing) > 0f)
            .OrderBy(near => near.Offset.Length())
            .Select(near => (Column?)near.Column)
            .FirstOrDefault();

    // The run is over: he stands winded (not shortened in phase 2), and the next charge waits.
    private void EndCharge(GormChargeEnding ending)
    {
        ChargeEnding = ending;
        _chargeCooldownTicks = SimulationClock.SecondsToTicks(_gorm.ChargeCooldown);
        Begin(GormState.Recovering, _gorm.ChargeRecoverTime);
    }

    // Turns his facing towards `point` by at most `maxAngle` radians.
    private void TurnTowards(Vector3 point, float maxAngle)
    {
        var wanted = EnemySteering.FacingTowards(Position, point, Facing);
        var angle = MathF.Atan2(Vector3.Dot(wanted, Right), Vector3.Dot(wanted, Facing));
        Facing = Vector3.Normalize(Turned(Math.Clamp(angle, -maxAngle, maxAngle)));
    }
}
