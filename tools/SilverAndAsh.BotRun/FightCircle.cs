using System.Globalization;
using System.Numerics;

namespace SilverAndAsh.BotRun;

/// <summary>The rule that turns the bot the other way round its target (issue #1514); Stay: none does.</summary>
internal enum CircleRule
{
    Stay,
    GroundEnds,
    Back,
    Open,
}

/// <summary>
/// How often each rule turned the bot round in a run, and how many of those turns came within
/// <see cref="CircleCourse.QuickTicks"/> of the one before - many of them mean the bot trembles instead of going round.
/// <see cref="Waited"/> counts the ticks it stood because the side it held ended.
/// </summary>
internal readonly record struct CircleTurns(int GroundEnds, int Back, int Open, int Quick, int Waited = 0)
{
    public CircleTurns With(CircleRule rule, bool quick) => new(
        GroundEnds + (rule == CircleRule.GroundEnds ? 1 : 0), Back + (rule == CircleRule.Back ? 1 : 0),
        Open + (rule == CircleRule.Open ? 1 : 0), Quick + (quick ? 1 : 0), Waited);

    public string Text() => string.Create(CultureInfo.InvariantCulture,
        $"circle turns: ground ends {GroundEnds}, back {Back}, open {Open} | within {CircleCourse.QuickTicks} ticks of the one before {Quick} | ticks waited {Waited}");
}

/// <summary>
/// The way round the bot is on: the side and since when. After a turn it holds the new side for
/// <see cref="HoldTicks"/>, whichever rule turned it. The rules judge the ground 2 m ahead of where the bot stands, and
/// one step later they can see it the other way: without the hold two of them, or one and itself, take turns tick by tick.
/// </summary>
internal sealed class CircleCourse
{
    /// <summary>A new side is held this long (ticks) before a rule may turn it again.</summary>
    public const int HoldTicks = 30;

    /// <summary>A turn this soon (ticks) after the one before counts as quick.</summary>
    public const int QuickTicks = 12;

    private long? _turnedAt;

    /// <summary>+1 or -1, as for <see cref="FightCircle.Direction"/>.</summary>
    public int Side { get; private set; } = 1;

    public CircleTurns Turns { get; private set; }

    /// <summary>
    /// The side to go on at <paramref name="tick"/>, by <see cref="FightCircle.Decide"/>. 0: none - neither side is
    /// free, or the side held ends here and the bot waits instead of turning back.
    /// </summary>
    public int Next(
        long tick, Vector2 from, Vector2 target, float preferred, Func<Vector2, bool> isFree, Func<Vector2, float> openness,
        Vector2? front = null)
    {
        if (tick - _turnedAt < HoldTicks)
        {
            if (isFree(from + (FightCircle.Direction(from, target, preferred, Side) * FightCircle.Probe)))
            {
                return Side;
            }

            Turns = Turns with { Waited = Turns.Waited + 1 };
            return 0;
        }

        var (side, rule) = FightCircle.Decide(Side, from, target, preferred, isFree, openness, front);
        if (side != 0 && side != Side)
        {
            Turns = Turns.With(rule, tick - _turnedAt <= QuickTicks);
            _turnedAt = tick;
            Side = side;
        }

        return side;
    }
}

/// <summary>
/// Going round the target instead of standing or walking to and fro (issue #1514): sideways, leaning in or out until the
/// distance is the preferred one. Side +1 and -1 are the two ways round. It changes side when the ground ahead ends or
/// when the other way leads into clearly more open ground, so it keeps out of corners.
/// </summary>
internal static class FightCircle
{
    /// <summary>How far ahead a side is judged (metres).</summary>
    public const float Probe = 2f;

    /// <summary>The other side must have this many more open directions to be worth turning round for.</summary>
    public const float TurnForOpenness = 2f;

    /// <summary>
    /// A way whose end lies this far behind a guarded target is kept: beyond 60 degrees from where it looks to the back
    /// (the cosine of 120 degrees).
    /// </summary>
    private const float WellBehind = -0.5f;

    /// <summary>Ways that differ less than this in how far in front of the target they lead count as alike.</summary>
    private const float SameFront = 0.05f;

    /// <summary>The unit direction round <paramref name="target"/> on side <paramref name="side"/>, at <paramref name="preferred"/> metres.</summary>
    public static Vector2 Direction(Vector2 from, Vector2 target, float preferred, int side)
    {
        var offset = target - from;
        var distance = offset.Length();
        var towards = distance > 0.0001f ? offset / distance : Vector2.UnitY;
        var along = new Vector2(-towards.Y, towards.X) * side;
        return Vector2.Normalize(along + (towards * Math.Clamp(distance - preferred, -1f, 1f)));
    }

    /// <summary>
    /// The side to go round on: <paramref name="current"/> as long as it leads over free ground and the other is not clearly
    /// more open. With <paramref name="front"/> (where a guarded target looks) the side that leads away from its front wins,
    /// until it leads well behind the target; more open ground never turns it back towards the front.
    /// 0 when neither side is free.
    /// </summary>
    public static int Side(
        int current, Vector2 from, Vector2 target, float preferred, Func<Vector2, bool> isFree, Func<Vector2, float> openness,
        Vector2? front = null) => Decide(current, from, target, preferred, isFree, openness, front).Side;

    /// <summary><see cref="Side"/>, with the rule that turns the side round.</summary>
    public static (int Side, CircleRule Rule) Decide(
        int current, Vector2 from, Vector2 target, float preferred, Func<Vector2, bool> isFree, Func<Vector2, float> openness,
        Vector2? front = null)
    {
        Vector2 Ahead(int side) => from + (Direction(from, target, preferred, side) * Probe);
        var here = isFree(Ahead(current));
        var there = isFree(Ahead(-current));
        if (!here || !there)
        {
            return here ? (current, CircleRule.Stay) : there ? (-current, CircleRule.GroundEnds) : (0, CircleRule.Stay);
        }

        if (front is { } facing)
        {
            var mine = Frontness(Ahead(current) - target, facing);
            var other = Frontness(Ahead(-current) - target, facing);
            if (mine > WellBehind && other < mine - SameFront)
            {
                return (-current, CircleRule.Back);
            }

            // Otherwise the two rules would turn the side round in turn, tick by tick.
            if (other > mine + SameFront)
            {
                return (current, CircleRule.Stay);
            }
        }

        return openness(Ahead(-current)) > openness(Ahead(current)) + TurnForOpenness
            ? (-current, CircleRule.Open)
            : (current, CircleRule.Stay);
    }

    // How far in front of the target a spot lies: 1 straight ahead of it, -1 straight behind.
    private static float Frontness(Vector2 offset, Vector2 facing) =>
        offset.LengthSquared() > 0.0001f ? Vector2.Dot(Vector2.Normalize(offset), facing) : 0f;
}
