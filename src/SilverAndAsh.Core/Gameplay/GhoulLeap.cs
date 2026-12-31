using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>Where in its leap a ghoul is (issue #1581).</summary>
public enum GhoulLeapPhase
{
    /// <summary>It does not leap.</summary>
    None,

    /// <summary>It gathers itself for the leap, still on the floor.</summary>
    Announcing,

    /// <summary>In the air. The point it leaps at no longer moves.</summary>
    Flying,

    /// <summary>On the floor again, running out the speed of the flight.</summary>
    Landing,

    /// <summary>Running on in a bow until it faces its way again.</summary>
    TurningBack,
}

/// <summary>
/// The leap of one stronger ghoul (issue #1581): when it may leap, how far the leap has come and what is left of its speed when it is torn
/// from the air. It is the clock and the measure; the ghoul moves itself by it (<see cref="Ghoul"/>), along the way of
/// <see cref="GhoulLeapMotion"/>. It leaps past its target, on the side on which the arm is free in that stride: every other half stride it is
/// the other one, and everything is mirrored.
/// </summary>
public sealed class GhoulLeap
{
    private const float Dt = SimulationClock.SecondsPerTick;
    private const float Rad = MathF.PI / 180f;

    /// <summary>The most it turns in one tick, on the floor (radians).</summary>
    internal const float MostTurn = 4.1f * Rad;

    // The bow back begins and ends softly: its turning grows by this share of MostTurn a tick.
    private const float TurnGrowth = 0.1f;

    // It never bows for longer than this: then its way leads round something, and it goes on as ever.
    private const int MostTurnBackTicks = 75;

    // If its target has come nearer than its shortest flight, it lands at most this far (metres) beyond them: the claw still strikes beside it.
    private const float MostPast = 0.7f;

    // Stopped in its leap it keeps this share of its speed from one tick to the next: nothing that flies stands still at once.
    private const float MomentumKept = 0.8f;

    private readonly GhoulLeapBalance _values;
    private readonly Random _random;
    private readonly int _cooldownTicks;
    private int _cooldownLeft;
    private float _turnLeft;
    private float _turning;

    internal GhoulLeap(GhoulLeapBalance values, int seed)
    {
        ArgumentNullException.ThrowIfNull(values);
        _values = values;
        _random = new Random(seed);
        _cooldownTicks = SimulationClock.SecondsToTicks(values.Cooldown);
    }

    /// <summary>Where in the leap it is.</summary>
    public GhoulLeapPhase Phase { get; private set; }

    /// <summary>How many ticks ago it announced the leap; the ticks of <see cref="GhoulLeapMotion"/>.</summary>
    public int Ticks { get; private set; }

    /// <summary>False if it has its target on its right when it passes it, true if on its left.</summary>
    public bool IsMirrored { get; private set; }

    /// <summary>True once its claw has hit in this leap.</summary>
    public bool HasHit { get; private set; }

    /// <summary>The point it leaps at, set at the take-off: where its target stood then, even if it <see cref="FallsShort"/> of it.</summary>
    public Vector3 Aim { get; private set; }

    /// <summary>True if its target was farther away at the take-off than it can fly or has room to: it lands before <see cref="Aim"/> and hits nobody.</summary>
    public bool FallsShort { get; private set; }

    /// <summary>Where in its stride it is, in strides (a whole number is the beginning of one). The picture crawls by it, too.</summary>
    public float Stride { get; private set; }

    /// <summary>How far away its target was when it announced the leap: 0 for <see cref="GhoulLeapMotion.Near"/>, 1 for <see cref="GhoulLeapMotion.Far"/>.</summary>
    internal float Far { get; private set; }

    /// <summary>True while it falls after a leap that was broken off in the air.</summary>
    public bool IsFalling { get; private set; }

    /// <summary>True from the announcement until the strike.</summary>
    internal bool IsAnnounced => Phase is GhoulLeapPhase.Announcing or GhoulLeapPhase.Flying && Ticks < GhoulLeapMotion.StrikesAt;

    /// <summary>The ticks to the strike; 0 when none is announced.</summary>
    public int TicksToStrike => IsAnnounced ? GhoulLeapMotion.StrikesAt - Ticks : 0;

    /// <summary>The height of the floor it took off from.</summary>
    internal float Floor { get; private set; }

    /// <summary>The speed of the flight, metres per second.</summary>
    internal float FlightSpeed { get; private set; }

    /// <summary>How high its feet are above <see cref="Floor"/> in this tick.</summary>
    internal float Rise => Phase == GhoulLeapPhase.Flying ? GhoulLeapMotion.Rise[Ticks - GhoulLeapMotion.TakesOffAt] : 0f;

    /// <summary>
    /// It has moved on with <paramref name="speed"/> (metres per second). True if it now sets down the hand it leaps from and has not leapt for
    /// long enough: then it may leap (<see cref="Wants"/>).
    /// </summary>
    internal bool Moves(float speed)
    {
        if (Phase is GhoulLeapPhase.Announcing or GhoulLeapPhase.Landing)
        {
            return false;   // there its stride follows the movement of the leap
        }

        var before = HalfStrides(Stride);
        Stride += speed * Dt / Ghoul.StrideMetres;
        return Phase == GhoulLeapPhase.None && _cooldownLeft == 0 && HalfStrides(Stride) > before;
    }

    /// <summary>Whether it leaps at a target <paramref name="distance"/> metres away, now that it could. Rolls the chance.</summary>
    internal bool Wants(float distance) =>
        distance >= _values.MinDistance && distance <= _values.MaxDistance && _random.NextSingle() < _values.Chance;

    /// <summary>Begins to announce a leap at a target <paramref name="distance"/> metres away, <paramref name="turn"/> (radians) off the line past it.</summary>
    internal void Announce(float distance, float turn)
    {
        var half = HalfStrides(Stride);
        IsMirrored = (half & 1) != 0;
        Stride = GhoulLeapMotion.StartsInPhase + (half / 2f);
        Phase = GhoulLeapPhase.Announcing;
        Ticks = 0;
        HasHit = false;
        IsFalling = false;
        Far = (distance - GhoulLeapMotion.Near) / (GhoulLeapMotion.Far - GhoulLeapMotion.Near);
        _turnLeft = turn;
        _cooldownLeft = _cooldownTicks;
    }

    /// <summary>The side of the line on which the target is while <see cref="Moves"/> says it may leap: true on its left.</summary>
    internal bool WouldBeMirrored => (HalfStrides(Stride) & 1) != 0;

    /// <summary>One tick further.</summary>
    internal void Step() => Ticks++;

    /// <summary>How far it gets in all while it announces a leap at a target <paramref name="distance"/> metres away.</summary>
    internal static float Approach(float distance)
    {
        var far = (distance - GhoulLeapMotion.Near) / (GhoulLeapMotion.Far - GhoulLeapMotion.Near);
        var sum = 0f;
        for (var tick = 1; tick <= GhoulLeapMotion.TakesOffAt; tick++)
        {
            sum += StepAt(tick, far);
        }

        return sum;
    }

    /// <summary>How far it runs on after a flight with <paramref name="flightSpeed"/> until it runs with <paramref name="speed"/> again, in metres.</summary>
    internal static float RunOut(float flightSpeed, float speed)
    {
        var sum = 0f;
        for (var i = 1; i < GhoulLeapMotion.Carry.Length; i++)
        {
            sum += speed + ((flightSpeed - speed) * GhoulLeapMotion.Carry[i]);
        }

        return sum * Dt;
    }

    /// <summary>Its speed in this tick of the announcement, metres per second.</summary>
    internal float ApproachSpeed => StepAt(Ticks, Far) / Dt;

    /// <summary>How far it is still turned off its line in this tick of the announcement, radians.</summary>
    internal float TurnOff => _turnLeft * GhoulLeapMotion.TurnLeft[Ticks];

    /// <summary>
    /// The direction of the line from <paramref name="from"/> that passes <paramref name="aim"/> on the side of this stride
    /// (<paramref name="mirrored"/>), and the way until it is level with it. Null if it is too close to pass it.
    /// </summary>
    internal static (float Yaw, float Length)? LinePast(Vector3 from, Vector3 aim, bool mirrored)
    {
        var way = (aim - from) with { Y = 0f };
        var distance = way.Length();
        if (distance <= GhoulLeapMotion.PassesAt + 0.01f)
        {
            return null;
        }

        var off = MathF.Asin(GhoulLeapMotion.PassesAt / distance);
        var length = MathF.Sqrt((distance * distance) - (GhoulLeapMotion.PassesAt * GhoulLeapMotion.PassesAt));
        return (MathF.Atan2(way.X, way.Z) + (mirrored ? -off : off), length);
    }

    /// <summary>Whether a flight of <paramref name="length"/> metres is neither too short nor too far for it.</summary>
    internal bool CanFly(float length) => length >= Shortest && length <= Longest;

    /// <summary>
    /// How far it flies at somebody with whom it would be level after <paramref name="length"/> metres: at most as far as it can, and at least its
    /// shortest flight, if it does not land farther than <see cref="MostPast"/> beyond them.
    /// </summary>
    internal float Reach(float length) =>
        length < Shortest && length >= Shortest - MostPast ? Shortest : MathF.Min(length, Longest);

    /// <summary>Its shortest flight, metres.</summary>
    internal float Shortest => _values.MinFlight;

    /// <summary>Its longest flight, metres.</summary>
    internal float Longest => _values.MaxFlight;

    /// <summary>The speed of a flight of <paramref name="length"/> metres.</summary>
    internal static float SpeedFor(float length) => length / ((GhoulLeapMotion.LandsAt - GhoulLeapMotion.TakesOffAt) * Dt);

    /// <summary>
    /// It takes off from the height <paramref name="floor"/> to fly <paramref name="length"/> metres, until it is level with <paramref name="aim"/>
    /// or, if it <paramref name="fallsShort"/>, not so far.
    /// </summary>
    internal void TakeOff(Vector3 aim, float length, float floor, bool fallsShort = false)
    {
        Phase = GhoulLeapPhase.Flying;
        (Aim, Floor, FlightSpeed, FallsShort) = (aim, floor, SpeedFor(length), fallsShort);
    }

    /// <summary>True in the tick in which its claw strikes.</summary>
    internal bool StrikesNow => Phase == GhoulLeapPhase.Flying && Ticks == GhoulLeapMotion.StrikesAt;

    /// <summary>What its claw does where it strikes; at <see cref="GhoulLeapBalance.HitRadius"/> from <see cref="Aim"/> it ends.</summary>
    internal bool IsInHitCircle(Vector3 position) => EnemySteering.FlatDistance(position, Aim) <= _values.HitRadius;

    /// <summary>The damage of the strike.</summary>
    internal int Damage => _values.Damage;

    /// <summary>Its claw has hit: that takes some of its speed.</summary>
    internal void Hit() => HasHit = true;

    /// <summary>Its first hand is on the floor again: it goes on in its stride.</summary>
    internal void Land()
    {
        Phase = GhoulLeapPhase.Landing;
        Stride = MathF.Floor(Stride) + 1f + GhoulLeapMotion.LandsInPhase + (IsMirrored ? 0.5f : 0f);
    }

    /// <summary>Its speed in this tick from the take-off to the end of its run-out, if it crawls with <paramref name="speed"/>.</summary>
    internal float SpeedNow(float speed)
    {
        var carried = Ticks <= GhoulLeapMotion.LandsAt ? 1f : GhoulLeapMotion.Carry[Ticks - GhoulLeapMotion.LandsAt];
        var pace = HasHit && Ticks >= GhoulLeapMotion.StrikesAt ? GhoulLeapMotion.PaceAfterHit[Ticks - GhoulLeapMotion.StrikesAt] : 1f;
        return (speed + ((FlightSpeed - speed) * carried)) * pace;
    }

    /// <summary>It has run on with <paramref name="speed"/> after the landing. Its hands and feet carry it farther there than in the crawl, but never go slower.</summary>
    internal void RunsOn(float speed, float crawlSpeed) =>
        Stride += MathF.Max(speed / GhoulLeapMotion.StrideAfterLanding, crawlSpeed / Ghoul.StrideMetres) * Dt;

    /// <summary>The run-out is over: it turns back.</summary>
    internal void TurnBack()
    {
        Phase = GhoulLeapPhase.TurningBack;
        _turning = 0f;
    }

    /// <summary>How far it turns in this tick if it is <paramref name="off"/> radians off its way.</summary>
    internal float Turn(float off)
    {
        var wanted = Math.Clamp(off * 0.12f, -MostTurn, MostTurn);
        _turning += Math.Clamp(wanted - _turning, -MostTurn * TurnGrowth, MostTurn * TurnGrowth);
        return _turning;
    }

    /// <summary>True if it faces its way again (<paramref name="off"/> radians off) or has bowed for long enough.</summary>
    internal bool HasTurnedBack(float off) =>
        MathF.Abs(off) < 3f * Rad || Ticks > GhoulLeapMotion.EndsAt + MostTurnBackTicks;

    /// <summary>The leap is over.</summary>
    internal void End() => Phase = GhoulLeapPhase.None;

    /// <summary>
    /// The leap breaks off, wherever it is; in the air it falls and keeps some of <paramref name="velocity"/> for a moment. Returns whether an
    /// announced strike is off with it.
    /// </summary>
    internal bool BreakOff(Vector3 velocity)
    {
        var announced = IsAnnounced;
        Fall(velocity);
        End();
        return announced;
    }

    /// <summary>
    /// It is stopped at <paramref name="velocity"/>, out of the air it falls. Its leap stands still, not ended: so a dead ghoul stays as it died.
    /// </summary>
    internal void Fall(Vector3 velocity)
    {
        IsFalling = Phase == GhoulLeapPhase.Flying;
        Momentum = velocity with { Y = 0f };
    }

    /// <summary>What is left of its speed after it was stopped in its leap; soon zero.</summary>
    internal Vector3 Momentum { get; private set; }

    /// <summary>It has reached the floor.</summary>
    internal void Touch() => IsFalling = false;

    /// <summary>One tick has passed for the time between two leaps and for what is left of its speed.</summary>
    internal void Cool()
    {
        _cooldownLeft = Math.Max(0, _cooldownLeft - 1);
        Momentum = Momentum.Length() > 0.1f ? Momentum * MomentumKept : Vector3.Zero;
    }

    // How often the hand it leaps from has been set down, counted from the beginning.
    private static int HalfStrides(float stride) => (int)MathF.Floor((stride - GhoulLeapMotion.StartsInPhase) * 2f);

    private static float StepAt(int tick, float far) =>
        MathF.Max(0f, float.Lerp(GhoulLeapMotion.NearSteps[tick], GhoulLeapMotion.FarSteps[tick], far));
}
