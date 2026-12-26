using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.BotRun;

/// <summary>
/// Whether a body has a way to a place (issue #1509), found without the game's way search: a flood fill over the floor
/// in steps of <see cref="Step"/>, wherever the body (with <see cref="Slack"/> to spare) stands free of walls, props and
/// other solids, as the game's own collision says.
/// </summary>
internal static class FurnishedWay
{
    public const float Step = 0.1f;

    /// <summary>A gap must be this much wider than the body on each side, so a razor-thin one is no way.</summary>
    public const float Slack = 0.05f;

    /// <summary>
    /// True if a body from <paramref name="start"/> can get within <paramref name="reach"/> (flat) of
    /// <paramref name="target"/>, with no prop in between.
    /// </summary>
    public static bool Exists(Level level, Vector3 start, float radius, float height, Vector3 target, float reach)
    {
        var seen = new HashSet<(int X, int Z)> { (0, 0) };
        var ahead = new Queue<(int X, int Z)>();
        ahead.Enqueue((0, 0));
        while (ahead.TryDequeue(out var from))
        {
            var at = At(start, from);
            if (Play.Distance(at, target) <= reach && InView(level, at, target))
            {
                return true;
            }

            foreach (var (x, z) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var to = (X: from.X + x, Z: from.Z + z);
                if (seen.Add(to) && !CharacterCollision.Overlaps(level, At(start, to), radius + Slack, height))
                {
                    ahead.Enqueue(to);
                }
            }
        }

        return false;
    }

    private static Vector3 At(Vector3 start, (int X, int Z) step) => start + new Vector3(step.X * Step, 0f, step.Z * Step);

    // No prop between the two at chest height (a blow goes over a pumpkin, not through a crate).
    private static bool InView(Level level, Vector3 from, Vector3 to)
    {
        var way = (to - from) with { Y = 0f };
        var steps = (int)MathF.Ceiling(way.Length() / Step);
        for (var i = 1; i < steps; i++)
        {
            var point = from + (way * ((float)i / steps)) + new Vector3(0f, 1f, 0f);
            if (level.Props.Any(prop => prop.Contains(point)))
            {
                return false;
            }
        }

        return true;
    }
}
