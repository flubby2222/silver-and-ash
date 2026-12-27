using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// A free-standing column (issue #539): part of the level, from floor to ceiling, with its middle at
/// (<paramref name="X"/>, <paramref name="Z"/>) in world metres. Seen from above it is a circle of <see cref="Radius"/>
/// (the twelve-sided model lies inside it, measured over its corners). It blocks every figure, sight and every shot at
/// every height - like a wall, but round.
/// </summary>
/// <param name="X">World X of its middle, in metres.</param>
/// <param name="Z">World Z of its middle, in metres.</param>
public readonly record struct Column(float X, float Z) : ILevelSolid
{
    /// <summary>Radius in metres of the circle it fills (the accepted probe, issue #539: twelve sides over 0.5 m).</summary>
    public const float Radius = 0.5f;

    /// <summary>Its middle on the ground plane (X, Z).</summary>
    public Vector2 Centre => new(X, Z);

    private GroundCircle Circle => new(Centre, Radius);

    /// <summary>An enemy walks round it; its cell stays open for the grid search, which only avoids it (issue #1495).</summary>
    GroundCircle? ILevelSolid.WayRound => Circle;

    /// <summary>A column in the middle of cell (<paramref name="x"/>, <paramref name="z"/>).</summary>
    public static Column AtCell(int x, int z) => new((x + 0.5f) * Level.CellSize, (z + 0.5f) * Level.CellSize);

    /// <summary>True if <paramref name="point"/> lies inside its circle (any height).</summary>
    public bool Contains(Vector3 point) => Circle.Contains(point);

    /// <summary>The direction from its middle out to <paramref name="free"/>.</summary>
    public Vector3? SideNormal(Vector3 free, Vector3 blocked) => Circle.SideNormal(free, blocked);

    /// <summary>True if a body reaches into it, at every height.</summary>
    public bool Overlaps(Vector3 position, float radius, float height, float stepHeight) => Circle.Overlaps(position, radius);

    /// <summary>True if the square around <paramref name="point"/> lies less than <paramref name="gap"/> from it.</summary>
    public bool Covers(Vector2 point, float halfWidth, float gap) => Circle.Covers(point, halfWidth, gap);

    /// <summary>Never point by point: <see cref="ILevelSolid.StraightWayCircle"/> answers for the whole way.</summary>
    public bool BlocksStraightWay(Vector2 point) => false;

    /// <summary>No straight way leads through it (issue #1495): enemies plan their way round it.</summary>
    GroundCircle? ILevelSolid.StraightWayCircle => Circle;

    /// <summary>The square around its circle.</summary>
    GroundBox? ILevelSolid.Extent => Circle.Extent;

    /// <summary>
    /// Pushes a body out of the column and lets it slide round it. A column reaches from floor to ceiling, so it stops
    /// every body at every height.
    /// </summary>
    public bool PushOut(ref Vector3 position, ref Vector3 velocity, float radius, float height, float stepHeight) =>
        CharacterCollision.PushOutOfCircle(ref position, ref velocity, radius, Centre, Radius);
}
