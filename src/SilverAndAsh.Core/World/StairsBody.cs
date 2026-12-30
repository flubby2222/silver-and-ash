using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// The body of the spiral staircase of a boss room (issue #1001): part of the level from the moment it starts to rise,
/// from floor to ceiling, with its middle at (<paramref name="X"/>, <paramref name="Z"/>) in world metres. Seen from above
/// it is a circle of <see cref="Radius"/> - the steps round the pole. Like a <see cref="Column"/> it blocks every figure,
/// sight and every shot at every height; only it is wider, and it is not drawn as part of the level.
/// </summary>
/// <param name="X">World X of its middle, in metres.</param>
/// <param name="Z">World Z of its middle, in metres.</param>
public readonly record struct StairsBody(float X, float Z) : ILevelSolid
{
    /// <summary>Radius in metres of the circle it fills: the reach of the steps round the pole (tools/models/gorms_halle/loch_bauen.py).</summary>
    public const float Radius = 1.2f;

    /// <summary>Its middle on the ground plane (X, Z).</summary>
    public Vector2 Centre => new(X, Z);

    private GroundCircle Circle => new(Centre, Radius);

    /// <summary>None: the cells it stands on are walls for the ways of the enemies (<c>GameWorld.EnemyPaths</c>).</summary>
    GroundCircle? ILevelSolid.WayRound => null;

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

    /// <summary>
    /// No straight way leads through it (issue #1495). The wall in its cell is not enough: its steps reach 0.2 m beyond
    /// that cell.
    /// </summary>
    GroundCircle? ILevelSolid.StraightWayCircle => Circle;

    /// <summary>The square around its circle.</summary>
    GroundBox? ILevelSolid.Extent => Circle.Extent;

    /// <summary>Pushes a body out of the staircase and lets it slide round it, at every height.</summary>
    public bool PushOut(ref Vector3 position, ref Vector3 velocity, float radius, float height, float stepHeight) =>
        CharacterCollision.PushOutOfCircle(ref position, ref velocity, radius, Centre, Radius);
}
