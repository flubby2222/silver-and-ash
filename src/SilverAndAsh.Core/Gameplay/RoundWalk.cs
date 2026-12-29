using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// How an enemy on the floor goes round a column or the staircase (<see cref="ILevelSolid.StraightWayCircle"/>) with its
/// target right behind it (issue #1731). The grid search is too coarse there: it leads to the middle of the target's cell,
/// which may lie on this side of the solid, and with every cell the two change it may lead the other way round - so an
/// enemy stood still behind the column or stepped to and fro in front of it. This one goes along the circle to the target
/// and keeps to the side it once chose, as long as the other way is not much shorter. No chance is rolled.
/// </summary>
internal sealed class RoundWalk(float radius, float height, float stepHeight, float near, int ticksBetweenLooks)
{
    // How near the two have to be to the circle the walker goes on, in metres: farther away the ways of the grid are good enough.
    private const float TargetWithin = 1.5f;
    private const float WalkerWithin = 3f;

    // The way on the chosen side may be so much longer than half round before it turns back (radians, 60 degrees): a target that
    // steps to and fro behind the column does not make it do the same.
    private const float TurnsBackAfter = MathF.PI / 3f;

    // Radians between the places looked at along the circle: the straight pieces between them keep clear of the solid.
    private const float ArcStep = 0.25f;

    // The two counts below only run while it walks: nobody asks for the way during a blow, a rest or a stagger, so the side it
    // chose lasts through these.
    private GroundCircle? _round;
    private float _side;              // which way round: 1 or -1
    private int _ticksToLook;         // ticks of walking until it looks again whether the way is free
    private bool _isFree;             // what it saw then
    private int _ticksWithout;        // ticks of walking since it last went round something

    /// <summary>
    /// Where to head from <paramref name="position"/> to get round what stands between it and
    /// <paramref name="target"/>, as far away as the target. Null if nothing round does, if one of the two is not near it, or if the way
    /// is free on neither side (<paramref name="ways"/>: the map of the grid search, where a chest is a wall).
    /// </summary>
    public Vector3? Next(Level ways, Level level, Vector3 position, Vector3 target)
    {
        if (float.IsPositiveInfinity(stepHeight) || Between(level, position, target) is not { } circle)
        {
            _round = ++_ticksWithout > ticksBetweenLooks ? null : _round;
            return null;
        }

        var way = new Way(circle, position, target, circle.Radius + radius + ColumnDetour.Margin);
        var isKnown = _round == circle;
        _ticksWithout = 0;
        if (!isKnown || --_ticksToLook <= 0)
        {
            Choose(new FittedWay.Ground(ways, level, radius, height, stepHeight), way, isKnown ? _side : 0f);
            _round = circle;
            _ticksToLook = ticksBetweenLooks;
        }

        return _isFree ? way.Heading(_side) : null;
    }

    // The side it goes on already, if that is not much longer; otherwise the shorter one. The other one where that is not free.
    private void Choose(in FittedWay.Ground ground, in Way way, float current)
    {
        var shorter = way.Arc(1f) < way.Arc(-1f) ? 1f : -1f;
        _side = current != 0f && way.Arc(current) <= MathF.PI + TurnsBackAfter ? current : shorter;
        _isFree = IsFree(ground, way, _side);
        if (!_isFree && IsFree(ground, way, -_side))
        {
            _side = -_side;
            _isFree = true;
        }
    }

    // The one of the level's circles that bars the straight way and that both are near to; of several the nearest to the target.
    private GroundCircle? Between(Level level, Vector3 position, Vector3 target)
    {
        var (from, to) = (new Vector2(position.X, position.Z), new Vector2(target.X, target.Z));
        GroundCircle? nearest = null;
        var least = float.MaxValue;
        var circles = level.StraightWayCircles;
        for (var i = 0; i < circles.Count; i++)
        {
            var (circle, edge) = (circles[i], circles[i].Radius + radius);
            var distance = Vector2.Distance(to, circle.Centre) - circle.Radius;
            if (distance < least && distance <= radius + TargetWithin && Vector2.Distance(from, circle.Centre) <= edge + WalkerWithin
                && circle.Bars(from, to, radius))
            {
                (nearest, least) = (circle, distance);
            }
        }

        return nearest;
    }

    // All of the way, but for the last metres, where the target itself stands.
    private bool IsFree(in FittedWay.Ground ground, in Way way, float side)
    {
        var (first, arc) = way.OnTheCircle(side);
        var at = way.From;
        for (var done = 0f; ; done += ArcStep)
        {
            var next = way.PointAt(first + (side * MathF.Min(done, arc)));
            if (!FittedWay.IsFree(ground, at, next))
            {
                return false;
            }

            at = next;
            if (done >= arc)
            {
                var rest = EnemySteering.FlatDistance(at, way.To);
                return rest <= near || FittedWay.IsFree(ground, at, Vector3.Lerp(at, way.To, 1f - (near / rest)));
            }
        }
    }

    /// <summary>
    /// The way of a body from one place to another round a circle, <paramref name="Reach"/> metres from its middle: straight
    /// to the circle, along it, straight on to the target.
    /// </summary>
    private readonly record struct Way(GroundCircle Circle, Vector3 From, Vector3 To, float Reach)
    {
        /// <summary>The angle between the two seen from the middle, going round on that side: 0 to a full turn.</summary>
        public float Arc(float side)
        {
            var turn = (AngleOf(To) - AngleOf(From)) * side % MathF.Tau;
            return turn < 0f ? turn + MathF.Tau : turn;
        }

        /// <summary>The angle at which it comes to the circle on that side, and how far along it goes from there.</summary>
        public (float First, float Arc) OnTheCircle(float side)
        {
            var before = BesideTheTangent(From);
            return (AngleOf(From) + (side * before), MathF.Max(0f, Arc(side) - before - BesideTheTangent(To)));
        }

        /// <summary>Where to head now, as far away as the target.</summary>
        public Vector3 Heading(float side)
        {
            var (first, arc) = OnTheCircle(side);
            if (arc <= 0f)
            {
                return To;
            }

            // Outside the circle: to where it touches it. Already on it or inside: along it, across the radius.
            var touch = PointAt(first);
            var outside = DistanceOf(From) > Reach;
            var (sin, cos) = MathF.SinCos(first);
            var heading = outside && EnemySteering.FlatDistance(From, touch) > 0.01f
                ? Vector3.Normalize((touch - From) with { Y = 0f })
                : new Vector3(-sin * side, 0f, cos * side);
            return (From + (heading * EnemySteering.FlatDistance(From, To))) with { Y = To.Y };
        }

        public Vector3 PointAt(float angle)
        {
            var (sin, cos) = MathF.SinCos(angle);
            return new Vector3(Circle.Centre.X + (cos * Reach), From.Y, Circle.Centre.Y + (sin * Reach));
        }

        // The angle between a place and where the straight line from it touches the circle; 0 on the circle and inside.
        private float BesideTheTangent(Vector3 place) => MathF.Acos(MathF.Min(1f, Reach / DistanceOf(place)));

        private float AngleOf(Vector3 place) => MathF.Atan2(place.Z - Circle.Centre.Y, place.X - Circle.Centre.X);

        private float DistanceOf(Vector3 place) => Vector2.Distance(new Vector2(place.X, place.Z), Circle.Centre);
    }
}
