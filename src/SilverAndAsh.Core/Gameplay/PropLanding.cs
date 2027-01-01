using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Where a prop whose support broke comes down (issue #1443): off to the side of the blow - to the left of the one who
/// struck, else to the right, ahead or behind -, where its whole footprint lies on the floor, away from walls, doors,
/// other props and figures. With no such place it drops straight down onto whatever is below it.
/// </summary>
public static class PropLanding
{
    // A footprint may touch a wall or a neighbour, but not reach into it by more than this.
    private const float Play = 0.001f;

    // A support lies at most this far above the foot of what falls onto it.
    private const float Level0 = 0.01f;

    /// <summary>
    /// The place <paramref name="from"/> comes down at in <paramref name="level"/> (which holds the props still standing),
    /// struck from the direction <paramref name="blow"/>. <paramref name="distance"/> is how far it flies to the side,
    /// <paramref name="bodies"/> are the figures and other round bodies it must not come down on,
    /// <paramref name="taken"/> the props that are on their way down already, <paramref name="closed"/> the cells it must
    /// keep free (doorways).
    /// </summary>
    public static Prop Of(
        Level level, Prop from, Vector3 blow, float distance, IReadOnlyList<CylinderBody> bodies, IReadOnlyList<Prop> taken,
        IReadOnlySet<(int X, int Z)> closed)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(bodies);
        ArgumentNullException.ThrowIfNull(taken);
        ArgumentNullException.ThrowIfNull(closed);
        var flat = new Vector2(blow.X, blow.Z);
        var ahead = flat.LengthSquared() > 1e-8f ? Vector2.Normalize(flat) : Vector2.UnitY;
        var left = new Vector2(ahead.Y, -ahead.X);
        var (x, z) = Level.ToGrid(from.Centre.X, from.Centre.Y);
        var floor = level.CellCenter(x, z).Y;
        foreach (var way in new[] { left, -left, ahead, -ahead })
        {
            var centre = from.Centre + (way * distance);
            // Turned a quarter as it comes down, the picture with it.
            var landed = new Prop(from.Kind, centre.X, centre.Y, floor, (from.Turns + 1) % 4)
            {
                Pose = from.Pose with { Degrees = from.Pose.Degrees + 90f },
            };
            if (IsFree(level, from, landed, bodies, taken, closed))
            {
                return landed;
            }
        }

        return StraightDown(level, from, taken);
    }

    /// <summary><paramref name="from"/> dropped where it is, onto the floor or the highest prop below it.</summary>
    public static Prop StraightDown(Level level, Prop from, IReadOnlyList<Prop> taken)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(taken);
        var (x, z) = Level.ToGrid(from.Centre.X, from.Centre.Y);
        var height = level.Props.Concat(taken)
            .Where(other => other.Top <= from.Foot + Level0 && PropStrike.Overlap(other.Ground, from.Ground))
            .Select(other => other.Top)
            .Append(level.CellCenter(x, z).Y)
            .Max();
        return new Prop(from.Kind, from.Centre.X, from.Centre.Y, height, from.Turns) { Pose = from.Pose };
    }

    /// <summary>
    /// The first living body - players, then enemies - in which <paramref name="landed"/> would stand (issue #1737), or
    /// null. An enemy that still waits inside the floor or the ceiling has none there.
    /// </summary>
    internal static CylinderBody? BodyUnder(Prop landed, IEnumerable<Player> players, IEnumerable<IEnemy> enemies) =>
        players.Where(player => !player.IsDead).Select(player => player.Body)
            .Concat(enemies.Where(enemy => !enemy.IsDead && !enemy.IsHidden).Select(enemy => enemy.Body))
            .Where(body => landed.Overlaps(body.Position, body.Radius, body.Height, stepHeight: 0f))
            .Select(body => (CylinderBody?)body)
            .FirstOrDefault();

    private static bool IsFree(
        Level level, Prop from, Prop landed, IReadOnlyList<CylinderBody> bodies, IReadOnlyList<Prop> taken,
        IReadOnlySet<(int X, int Z)> closed)
    {
        // The floor under its footprint, and under the middle of its way: no wall, no step, no doorway.
        var ground = landed.Ground;
        var min = ground.Min + new Vector2(Play);
        var max = ground.Max - new Vector2(Play);
        var halfWay = (from.Centre + landed.Centre) / 2f;
        Vector2[] points = [min, max, new Vector2(min.X, max.Y), new Vector2(max.X, min.Y), landed.Centre, halfWay];
        foreach (var point in points)
        {
            var (x, z) = Level.ToGrid(point.X, point.Y);
            var cell = level[x, z];
            if (cell.IsSolid || cell.FloorHeight != landed.Foot || closed.Contains((x, z)))
            {
                return false;
            }
        }

        var footprint = new GroundBox(min, max);
        return !level.Props.Concat(taken).Any(other => PropStrike.Overlap(other.Ground, footprint))
            && !bodies.Any(body => Reaches(body, ground));
    }

    private static bool Reaches(CylinderBody body, GroundBox ground)
    {
        var centre = new Vector2(body.Position.X, body.Position.Z);
        return Vector2.Distance(centre, Vector2.Clamp(centre, ground.Min, ground.Max)) < body.Radius;
    }
}
