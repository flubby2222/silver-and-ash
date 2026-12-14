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
public readonly record struct StairsBody(float X, float Z) : ISolid
{
    /// <summary>Radius in metres of the circle it fills: the reach of the steps round the pole (tools/models/stairs.py).</summary>
    public const float Radius = 1.2f;

    /// <summary>Its middle on the ground plane (X, Z).</summary>
    public Vector2 Centre => new(X, Z);

    /// <summary>True if <paramref name="point"/> lies inside its circle (any height).</summary>
    public bool Contains(Vector3 point) =>
        Vector2.DistanceSquared(new Vector2(point.X, point.Z), Centre) < Radius * Radius;

    /// <summary>Pushes a body out of the staircase and lets it slide round it, at every height.</summary>
    public bool PushOut(ref Vector3 position, ref Vector3 velocity, float radius, float height, float stepHeight) =>
        CharacterCollision.PushOutOfCircle(ref position, ref velocity, radius, Centre, Radius);
}
