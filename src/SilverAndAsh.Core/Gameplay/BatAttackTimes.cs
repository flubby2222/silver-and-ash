using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// How long an attack of a <see cref="Bat"/> is under way until it touches a player who stands still (issue #1403). It
/// holds nothing and changes nothing.
/// </summary>
internal static class BatAttackTimes
{
    /// <summary>The ticks a dive from <paramref name="centre"/> at <paramref name="target"/>, as it stands now, takes to the bite; at least 1.</summary>
    public static int TicksOfDive(Vector3 centre, Player target, BatBalance bat) =>
        TicksOfDive(centre, target.Position + new Vector3(0f, target.Body.Height / 2f, 0f), bat);

    /// <summary>The ticks a dive from <paramref name="centre"/> (the middle of the bat) at <paramref name="goal"/>, the middle of the player, takes to the bite; at least 1.</summary>
    public static int TicksOfDive(Vector3 centre, Vector3 goal, BatBalance bat)
    {
        // It bites once it is near enough on the ground plane and low enough, whichever comes later.
        var low = goal.Y + ((BodySizes.Player.Height + BodySizes.Bat.Height) / 2f);
        var sinks = centre.Y > low ? (centre.Y - low) / (centre.Y - goal.Y) : 0f;
        return Ticks(centre, goal, MathF.Max(sinks, ShareUntilNear(centre, goal, BodySizes.Bat.Radius)), bat.DiveSpeed);
    }

    /// <summary>The ticks a blood bolt from <paramref name="centre"/> at <paramref name="aim"/>, a point in the middle axis of the player, takes to the hit; at least 1.</summary>
    public static int TicksOfSpit(Vector3 centre, Vector3 aim, BloodBoltBalance bolt) =>
        Ticks(centre, aim, ShareUntilNear(centre, aim, bolt.Radius), bolt.Speed);

    // The share of the way after which a body of this radius touches the player's on the ground plane.
    private static float ShareUntilNear(Vector3 from, Vector3 to, float radius)
    {
        var flat = EnemySteering.FlatDistance(from, to);
        var near = radius + BodySizes.Player.Radius;
        return flat > near ? (flat - near) / flat : 0f;
    }

    private static int Ticks(Vector3 from, Vector3 to, float share, float speed) =>
        Math.Max(1, (int)MathF.Ceiling(Vector3.Distance(from, to) * share / (speed * SimulationClock.SecondsPerTick)));
}
