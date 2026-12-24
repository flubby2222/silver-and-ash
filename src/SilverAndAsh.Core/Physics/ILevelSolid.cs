using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Physics;

/// <summary>
/// A solid that stands in a <see cref="Level"/> (issue #694, <see cref="Level.Solids"/>): a column, the staircase, the
/// stone of a boss portal. Walking, shots, sight, the search for a free place and way-finding ask every solid of the
/// level these questions and none for a certain kind, so a new kind is one more implementation, in
/// <see cref="Level.WithSolids"/>. A solid never changes; one that goes is left out of the next copy of the level.
/// <para>
/// The members with a body answer for a solid that reaches from floor to ceiling with an upright side, like a column.
/// Only one that is open above or below, or has edges thinner than a ray's step, answers them itself.
/// </para>
/// </summary>
public interface ILevelSolid : ISolid
{
    /// <summary>True if <paramref name="point"/> lies in it: sight and shots end there.</summary>
    bool Contains(Vector3 point);

    /// <summary>
    /// The outward direction of its surface between the free point <paramref name="free"/> and the point
    /// <paramref name="blocked"/> right next to it. Null if <paramref name="blocked"/> does not lie in it, or there is no
    /// such direction.
    /// </summary>
    Vector3? SideNormal(Vector3 free, Vector3 blocked);

    /// <summary>
    /// True if a body reaches into it, that is if <see cref="ISolid.PushOut"/> would push it by more than a rounding error
    /// (<see cref="CharacterCollision.Epsilon"/>). The body is the one described there.
    /// </summary>
    bool Overlaps(Vector3 position, float radius, float height, float stepHeight);

    /// <summary>
    /// True if the square of half-width <paramref name="halfWidth"/> around <paramref name="point"/> (on the ground plane:
    /// X, Z) lies less than <paramref name="gap"/> metres from its ground plan, at any height: nothing is put down there.
    /// </summary>
    bool Covers(Vector2 point, float halfWidth, float gap);

    /// <summary>
    /// The circle an enemy walks round where the solid stands in its straight way (<see cref="ColumnDetour"/>), or null if
    /// way-finding keeps clear of the solid by other means - then <see cref="BlocksStraightWay"/> says where.
    /// </summary>
    GroundCircle? WayRound { get; }

    /// <summary>
    /// True if no straight way of the grid search (<see cref="Pathfinder.CanWalkStraight"/>) leads over
    /// <paramref name="point"/> (X, Z). False everywhere for a solid with a <see cref="WayRound"/>: the ways lead through
    /// it, and the walker goes round it.
    /// </summary>
    bool BlocksStraightWay(Vector2 point);

    /// <summary>
    /// True if it stops a body at every height alike. Then a flier pressed against it may still climb or sink beside it
    /// (<see cref="CharacterCollision.BlockedAtHeight"/>).
    /// </summary>
    bool StopsAtEveryHeight => true;

    /// <summary>
    /// The highest top of it under the body's circle that is not above the feet by more than
    /// <paramref name="stepHeight"/> - floor to stand on. Minus infinity if there is none.
    /// </summary>
    float TopUnder(Vector3 position, float radius, float stepHeight) => float.NegativeInfinity;

    /// <summary>
    /// The lowest bottom of it over the body's circle that is not below the head - a ceiling. Plus infinity if there is
    /// none.
    /// </summary>
    float BottomOver(Vector3 position, float radius, float height) => float.PositiveInfinity;

    /// <summary>
    /// True if a ray at <paramref name="point"/> could step over an edge of it within the next
    /// <paramref name="distance"/> metres and has to take short steps (<see cref="Raycast.PortalStepLength"/>).
    /// </summary>
    bool HasThinEdgesNear(Vector3 point, float distance) => false;

    /// <summary>
    /// The flat way (X, Z) that brings <paramref name="point"/> out of it, on the side of <paramref name="towards"/> - a free
    /// place on the ground plane; zero if it does not lie in it (<see cref="Contains"/>). For the picture: a dying ghoul is
    /// moved out of the stone (<see cref="Presentation.GhoulDeathRoom"/>). By default the shortest of the straight ways along
    /// X and Z that lead towards that place, at the height of the point; a round solid goes straight away from its middle.
    /// </summary>
    Vector2 WayOut(Vector2 towards, Vector3 point)
    {
        if (!Contains(point))
        {
            return Vector2.Zero;
        }

        var side = towards - new Vector2(point.X, point.Z);
        var (best, shortest) = (Vector2.Zero, LongestWayOut);
        foreach (var way in (ReadOnlySpan<Vector2>)[Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY])
        {
            if (Vector2.Dot(way, side) > 0f && FreeAfter(point, way, shortest) is { } length)
            {
                (best, shortest) = (way * length, length);
            }
        }

        return best;
    }

    // No way out is looked for further than this, in metres.
    private const float LongestWayOut = 8f;

    // The steps of the search for a way out, in metres: stone is far thicker, and a gap thinner than this is no way out.
    private const float WayOutStep = 0.05f;

    // How far along way a point in it comes free; null if not before limit.
    private float? FreeAfter(Vector3 point, Vector2 way, float limit)
    {
        var step = new Vector3(way.X, 0f, way.Y);
        for (var far = WayOutStep; far < limit; far += WayOutStep)
        {
            if (Contains(point + (step * far)))
            {
                continue;
            }

            var (inside, free) = (far - WayOutStep, far);
            for (var halving = 0; halving < 6; halving++)
            {
                var half = (inside + free) / 2f;
                (inside, free) = Contains(point + (step * half)) ? (half, free) : (inside, half);
            }

            return free;
        }

        return null;
    }
}
