using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// Whether a leaping body has room (issue #1581): the whole way must be free, from where it stands over the point it leaps at to where it has
/// run out. Rather no leap than one that ends at a wall, over an edge or in somebody.
/// </summary>
internal static class LeapRoom
{
    /// <summary>The way is looked at in steps of this many metres.</summary>
    private const float Step = 0.2f;

    /// <summary>So much more room to every side than the body needs (metres): it bows onto its line, and others move on meanwhile.</summary>
    private const float Margin = 0.1f;

    /// <summary>A floor this much (metres) higher or lower counts as an edge.</summary>
    private const float EvenFloor = 0.05f;

    // Where the floor under the body is asked, as shares of its radius: the middle and all round it.
    private static readonly Vector3[] Footing =
    [
        Vector3.Zero, Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ,
        new(0.707f, 0f, 0.707f), new(-0.707f, 0f, 0.707f), new(0.707f, 0f, -0.707f), new(-0.707f, 0f, -0.707f),
    ];

    /// <summary>
    /// True if <paramref name="body"/> gets from where it stands to <paramref name="takeOff"/> and from there to <paramref name="end"/> without
    /// touching a wall, a column, a prop, the ceiling or one of <paramref name="others"/>, over floor of the same height all the way.
    /// <paramref name="rise"/>: how high it flies at most.
    /// </summary>
    public static bool IsFree(
        Level level, CylinderBody body, Vector3 takeOff, Vector3 end, float rise, IReadOnlyList<CylinderBody> others)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(others);
        var wide = new CylinderBody(body.Position, body.Radius + Margin, body.Height + rise);
        return IsFree(level, wide, body.Position, takeOff, others) && IsFree(level, wide, takeOff, end, others);
    }

    private static bool IsFree(Level level, CylinderBody body, Vector3 from, Vector3 to, IReadOnlyList<CylinderBody> others)
    {
        var steps = Math.Max(1, (int)MathF.Ceiling(EnemySteering.FlatDistance(from, to) / Step));
        for (var i = 0; i <= steps; i++)
        {
            var place = Vector3.Lerp(from, to, (float)i / steps) with { Y = body.Position.Y };
            if (!Stands(level, body with { Position = place }) || others.Any(other => Touch(body with { Position = place }, other)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool Stands(Level level, CylinderBody body)
    {
        var (at, radius) = (body.Position, body.Radius);
        foreach (var offset in Footing)
        {
            var cell = level.CellAt(at + (offset * radius));
            if (cell.IsSolid || MathF.Abs(cell.FloorHeight - at.Y) > EvenFloor || cell.CeilingHeight < at.Y + body.Height)
            {
                return false;
            }
        }

        return !CharacterCollision.Overlaps(level, at, radius, body.Height, EvenFloor) && !IsInMirrors(level, body);
    }

    // Between the mirrors of a teleporter there is floor, but no room for a leap.
    private static bool IsInMirrors(Level level, CylinderBody body)
    {
        for (var i = 0; i < level.Solids.Count; i++)
        {
            if (level.Solids[i] is { Openings.Count: > 0, WayRound: { } circle }
                && Vector2.Distance(circle.Centre, new Vector2(body.Position.X, body.Position.Z)) < circle.Radius + body.Radius)
            {
                return true;
            }
        }

        return false;
    }

    private static bool Touch(CylinderBody body, CylinderBody other) =>
        EnemySteering.FlatDistance(body.Position, other.Position) < body.Radius + other.Radius
        && other.Position.Y < body.Position.Y + body.Height
        && body.Position.Y < other.Position.Y + other.Height;
}
