using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>How long a slow bolt flies until it touches a player who stands still (issues #334, #1403).</summary>
internal static class BoltFlight
{
    /// <summary>
    /// The ticks a bolt of <paramref name="radius"/> takes at <paramref name="speed"/> m/s from <paramref name="from"/> to
    /// the body round <paramref name="aim"/>, a point in the middle axis of a player; at least 1. It flies on in the tick in
    /// which it is shot, so that one counts.
    /// </summary>
    public static int Ticks(Vector3 from, Vector3 aim, float radius, float speed)
    {
        var way = Vector3.Distance(from, aim) * ShareUntilNear(from, aim, radius);
        return Math.Max(1, (int)MathF.Ceiling(way / (speed * SimulationClock.SecondsPerTick)));
    }

    /// <summary>The share of the way after which a body of <paramref name="radius"/> touches the player's on the ground plane.</summary>
    public static float ShareUntilNear(Vector3 from, Vector3 to, float radius)
    {
        var flat = EnemySteering.FlatDistance(from, to);
        var near = radius + BodySizes.Player.Radius;
        return flat > near ? (flat - near) / flat : 0f;
    }
}
