using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Whether a body as wide as an enemy has room among the props of a generated level (issue #1443), and a way from its place
/// to the doors of its room.
/// </summary>
internal static class RoomWalk
{
    // The body is tried at points this far apart: a way of 1.2 m leaves a body 1 m wide only 0.2 m to spare.
    private const float Step = 0.1f;

    private static readonly int StepsPerCell = (int)MathF.Round(Level.CellSize / Step);

    /// <summary>True if the body touches none of <paramref name="props"/>.</summary>
    public static bool StandsFree(IEnumerable<Prop> props, Vector3 position, float radius, float height) =>
        !props.Any(prop => prop.Overlaps(position, radius, height, BodySizes.Player.StepHeight));

    /// <summary>
    /// Fills the room and its doors with the body from its place on, point by point: true if it gets to every door. Next to
    /// walls the body counts as a square, which only makes the ways narrower.
    /// </summary>
    public static bool ReachesEveryDoor(
        GeneratedLevel generated, IReadOnlyList<Prop> props, PlacedRoom room, Vector3 start, float radius, float height)
    {
        var doors = generated.Doors.Where(door => door.Joins(room.Index)).SelectMany(door => door.Cells).ToList();
        var open = room.FloorCells.Concat(doors).ToHashSet();
        var near = props.Where(prop => open.Contains(Level.ToGrid(prop.Centre.X, prop.Centre.Y))).ToList();
        var seen = new HashSet<(int X, int Z)>();
        var next = new Queue<(int X, int Z)>();
        Visit(((int)MathF.Round(start.X / Step), (int)MathF.Round(start.Z / Step)));
        while (next.TryDequeue(out var point))
        {
            Visit((point.X + 1, point.Z));
            Visit((point.X - 1, point.Z));
            Visit((point.X, point.Z + 1));
            Visit((point.X, point.Z - 1));
        }

        return doors.All(door => seen.Contains(((door.X * StepsPerCell) + (StepsPerCell / 2), (door.Z * StepsPerCell) + (StepsPerCell / 2))));

        void Visit((int X, int Z) point)
        {
            if (!seen.Contains(point) && Fits(new Vector3(point.X * Step, start.Y, point.Z * Step)))
            {
                seen.Add(point);
                next.Enqueue(point);
            }
        }

        bool Fits(Vector3 at)
        {
            var half = radius - 0.01f;
            return open.Contains(Level.ToGrid(at.X - half, at.Z - half)) && open.Contains(Level.ToGrid(at.X + half, at.Z - half))
                && open.Contains(Level.ToGrid(at.X - half, at.Z + half)) && open.Contains(Level.ToGrid(at.X + half, at.Z + half))
                && StandsFree(near, at, radius, height);
        }
    }
}
