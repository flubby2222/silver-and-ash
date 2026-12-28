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
    /// <summary>
    /// True if <paramref name="point"/> lies in it: shots end there, and so do blows, thrown weapons and spit - everything
    /// with a body of its own. Sight too, unless <see cref="HidesAt"/> says otherwise.
    /// </summary>
    bool Contains(Vector3 point);

    /// <summary>
    /// True if nobody sees through it at <paramref name="point"/> (issue #1007). The same as <see cref="Contains"/> for
    /// everything massive; a solid that stops only the one or the other answers it itself.
    /// </summary>
    bool HidesAt(Vector3 point) => Contains(point);

    /// <summary>
    /// True if a blow - of a player or of an enemy - ends in it at <paramref name="point"/> (issue #1475). The same as
    /// <see cref="Contains"/> for everything that stands in the way of a body.
    /// </summary>
    bool StopsBlowAt(Vector3 point) => Contains(point);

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
    /// way-finding keeps clear of the solid by other means - then <see cref="BlocksStraightWay"/> or
    /// <see cref="StraightWayCircle"/> says where, or <see cref="WayRoundBox"/> what to go round instead.
    /// </summary>
    GroundCircle? WayRound { get; }

    /// <summary>
    /// The directions (X, Z; length 1) from the middle of <see cref="WayRound"/> in which a walker gets into it, between
    /// the parts of the solid, like the open sides of a teleporter (issue #1611). Empty for a solid that is full inside.
    /// </summary>
    IReadOnlyList<Vector2> Openings => [];

    /// <summary>
    /// The rectangle a walker goes round (<see cref="BoxDetour"/>, issue #1007), if the solid stands in the way of a body
    /// with its feet at <paramref name="feet"/>, <paramref name="height"/> metres high, that climbs
    /// <paramref name="stepHeight"/>. Null if it does not, or for a solid with a <see cref="WayRound"/>.
    /// </summary>
    GroundBox? WayRoundBox(float feet, float height, float stepHeight) => null;

    /// <summary>
    /// True if no straight way of the grid search (<see cref="Pathfinder.CanWalkStraight"/>) leads over
    /// <paramref name="point"/> (X, Z). False everywhere for a solid with a <see cref="WayRound"/> or a
    /// <see cref="WayRoundBox"/>: the ways lead through it, and the walker goes round it - unless it also has a
    /// <see cref="StraightWayCircle"/>, which says so better.
    /// </summary>
    bool BlocksStraightWay(Vector2 point);

    /// <summary>
    /// The circle through which no straight way of the grid search leads (issue #1495), or null. Unlike
    /// <see cref="BlocksStraightWay"/> it is asked for the way as a whole and as wide as the round body
    /// (<see cref="GroundCircle.Bars"/>), not point by point for the square around it: that square reaches into a column on
    /// the corner of a cell from the middle of the cell already, and Gorm would never go straight beside one.
    /// </summary>
    GroundCircle? StraightWayCircle => null;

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
    /// The rectangle that holds all of it, or null if it names none (issue #1007). Outside of it no point is answered with
    /// yes by <see cref="Contains"/>, <see cref="HidesAt"/>, <see cref="BlocksStraightWay"/> or
    /// <see cref="HasThinEdgesNear"/>: rays and straight ways ask the solid only in the cells it reaches into
    /// (<see cref="Level.SolidsAt"/>). Without one it is asked everywhere.
    /// </summary>
    GroundBox? Extent => null;

    /// <summary>
    /// True if a ray at <paramref name="point"/> could step over an edge of it within the next
    /// <paramref name="distance"/> metres and has to take short steps (<see cref="Raycast.PortalStepLength"/>).
    /// </summary>
    bool HasThinEdgesNear(Vector3 point, float distance) => false;
}
