using System.Numerics;

namespace SilverAndAsh.BotRun;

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
        Vector2? front = null)
    {
        Vector2 Ahead(int side) => from + (Direction(from, target, preferred, side) * Probe);
        var here = isFree(Ahead(current));
        var there = isFree(Ahead(-current));
        if (!here || !there)
        {
            return here ? current : there ? -current : 0;
        }

        if (front is { } facing)
        {
            var mine = Frontness(Ahead(current) - target, facing);
            var other = Frontness(Ahead(-current) - target, facing);
            if (mine > WellBehind && other < mine - SameFront)
            {
                return -current;
            }

            // Otherwise the two rules would turn the side round in turn, tick by tick.
            if (other > mine + SameFront)
            {
                return current;
            }
        }

        return openness(Ahead(-current)) > openness(Ahead(current)) + TurnForOpenness ? -current : current;
    }

    // How far in front of the target a spot lies: 1 straight ahead of it, -1 straight behind.
    private static float Frontness(Vector2 offset, Vector2 facing) =>
        offset.LengthSquared() > 0.0001f ? Vector2.Dot(Vector2.Normalize(offset), facing) : 0f;
}
