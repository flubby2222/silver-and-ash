using System.Numerics;

namespace SilverAndAsh.BotRun;

/// <summary>
/// What the bot takes into account when a danger is coming: what it can do (<paramref name="CanJump"/>,
/// <paramref name="CanDodge"/>), what it wanted to do (<paramref name="Intent"/>, a unit direction or zero), the dangers,
/// how far the ground is free in a direction, how open a spot is, and the bodies around.
/// </summary>
internal sealed record EvasionView(
    FightMover Mover, Vector2 From, Vector2 Intent, IReadOnlyList<Danger> Dangers, Func<Vector2, float> Free,
    Func<Vector2, float> Openness, IReadOnlyList<Foe> Foes, Vector2? Previous, bool CanJump, bool CanDodge,
    float Feet = 0f, float Rising = 0f, Vector2 Velocity = default);

/// <summary>Where to move instead (a unit direction, zero to stand), and how; <paramref name="Safe"/> false: nothing gets clear.</summary>
internal readonly record struct Evasion(Vector2 Direction, EvadeKind Kind, bool Safe);

/// <summary>
/// Gets the bot out of the way of what is coming (issue #1514). It keeps what it wants to do as long as that is not hit.
/// Otherwise it walks (or stands) where nothing hits - that costs no stamina. When walking does not get clear, it waits
/// until the hit is <see cref="LeadTime"/> away and then pays for it: a jump (one segment, only against what goes along
/// the floor) before a dodge (two), so a dodge stays in reserve wherever there is another way. Among equal ways the one with more open ground (away from
/// corners), more room to the enemies and nearer to what it wanted wins.
/// </summary>
internal static class FightEvasion
{
    /// <summary>A jump or a dodge is paid for only when the hit is this close (seconds).</summary>
    public const float LeadTime = 0.35f;

    /// <summary>A way is judged by where it leads in this time (seconds).</summary>
    public const float Look = 0.6f;

    /// <summary>What one more open direction round the end of a way is worth.</summary>
    public const float OpennessWeight = 2f;

    /// <summary>What it is worth to go the way it wanted.</summary>
    public const float IntentWeight = 3f;

    /// <summary>What a metre more of room beside a danger is worth.</summary>
    public const float ClearWeight = 2f;

    private const int Directions = 16;

    /// <summary>Null when what the bot wants to do is not hit; otherwise what it does instead.</summary>
    public static Evasion? Choose(EvasionView view)
    {
        if (FirstHit(view, Motion(view, view.Intent, EvadeKind.Walk)) is null)
        {
            return null;
        }

        var walks = Ways(view, EvadeKind.Walk, withStand: true).ToList();
        if (Best(view, walks.Where(each => each.Hit is null)) is { } walk)
        {
            return new(walk.Direction, EvadeKind.Walk, true);
        }

        // Nothing walks clear: the way that is hit latest.
        var latest = walks.Max(each => each.Hit!.Value);
        var wait = Best(view, walks.Where(each => each.Hit!.Value >= latest - 0.001f))!.Value;
        // Also while all that is about to hit cannot be paid off yet (a charge that has not set off).
        if (latest > LeadTime
            || view.Dangers.Where(each => each.HitAt(wait.Motion) <= LeadTime).All(each => each.TooEarlyToPay))
        {
            return new(wait.Direction, EvadeKind.Walk, true);
        }

        return Paid(view, EvadeKind.Jump, view.CanJump && view.Dangers.Any(each => each.IsJumpable))
            ?? Paid(view, EvadeKind.Dodge, view.CanDodge)
            ?? new Evasion(wait.Direction, EvadeKind.Walk, false);
    }

    // The best jump or dodge that gets clear, if it may be done.
    private static Evasion? Paid(EvasionView view, EvadeKind kind, bool allowed) =>
        allowed && Best(view, Ways(view, kind, withStand: kind == EvadeKind.Jump).Where(each => each.Hit is null)) is { } way
            ? new Evasion(way.Direction, kind, true)
            : null;

    private static IEnumerable<(Vector2 Direction, FightMotion Motion, float? Hit)> Ways(EvasionView view, EvadeKind kind, bool withStand)
    {
        if (withStand)
        {
            var stand = Motion(view, Vector2.Zero, kind);
            yield return (Vector2.Zero, stand, FirstHit(view, stand));
        }

        for (var i = 0; i < Directions; i++)
        {
            var (sin, cos) = MathF.SinCos(i * MathF.Tau / Directions);
            var motion = Motion(view, new Vector2(sin, cos), kind);
            yield return (motion.Direction, motion, FirstHit(view, motion));
        }
    }

    private static (Vector2 Direction, FightMotion Motion, float? Hit)? Best(
        EvasionView view, IEnumerable<(Vector2 Direction, FightMotion Motion, float? Hit)> ways) => ways
        .Select(way => (Way: way, Score: Score(view, way.Motion)))
        .OrderByDescending(each => each.Score)
        .Select(each => ((Vector2, FightMotion, float?)?)each.Way)
        .FirstOrDefault();

    private static FightMotion Motion(EvasionView view, Vector2 direction, EvadeKind kind) => new(
        view.Mover, view.From, direction, direction == Vector2.Zero ? 0f : view.Free(direction), kind, view.Feet, view.Rising,
        view.Mover.LagTo(direction, view.Velocity));

    private static float? FirstHit(EvasionView view, FightMotion motion)
    {
        float? first = null;
        foreach (var danger in view.Dangers)
        {
            if (danger.HitAt(motion) is { } at && (first is null || at < first))
            {
                first = at;
            }
        }

        return first;
    }

    // Higher is better: open ground at the end, room to the bodies, the way it wanted, the way of the tick before.
    private static float Score(EvasionView view, FightMotion motion)
    {
        var end = motion.At(Look).Position;
        var score = FightRetreat.Score(view.From, end, IntentWeight * Vector2.Dot(motion.Direction, view.Intent), view.Foes);
        score += OpennessWeight * view.Openness(end);
        score += view.Previous is { } before ? FightRetreat.KeepHeading * Vector2.Dot(motion.Direction, before) : 0f;
        foreach (var danger in view.Dangers)
        {
            score += ClearWeight * danger.Clear(motion);
        }

        return score;
    }
}
