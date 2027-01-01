using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// How a circling <see cref="Bat"/> gets past the boxes as high as it flies (issue #1732): pillars, corbels, the pieces of
/// <see cref="ILevelSolid.WayRoundBox"/>. It looks a little ahead on its circle; comes a box, it heads for the place where its
/// circle leads out behind it, round the corners <see cref="BoxDetour"/> names to everybody who goes straight. Without this it
/// pressed against the box, turned round and flew to and fro between two of them for good.
/// <para>
/// It keeps that place until nothing is in its way any more, neither straight there nor on its circle, or until it is there:
/// looking anew from every place it would find the box in its way in one tick and not in the next, and tremble. It looks anew
/// once its circle has changed: another way round, or the target walked on. As it turns round every few seconds, no place
/// outlives a dive or a push by long.
/// </para>
/// </summary>
internal sealed class BatBoxes
{
    // How far apart the places on its circle are that it looks at (m): less than the body is wide, so no box lies between two.
    private const float Step = 0.25f;

    // So many of them it looks ahead for a box (1.25 m), and so many more until it is past it.
    private const int StepsAhead = 5;
    private const int StepsPast = 16;

    // The place behind the box holds as long as the target stays this near to where it was (m).
    private const float HoldsFor = 0.5f;

    private Vector3? _behind;
    private BatCircle _circle;

    /// <summary>The velocity of a bat at <paramref name="position"/> that flies along <paramref name="circle"/>.</summary>
    public Vector3 VelocityAlong(BatCircle circle, Level level, Vector3 position)
    {
        if (_behind is not { } kept
            || circle.Direction != _circle.Direction
            || EnemySteering.FlatDistance(circle.Middle, _circle.Middle) > HoldsFor
            || EnemySteering.FlatDistance(position, kept) < Step)
        {
            _circle = circle;
            _behind = BehindTheBoxAhead(level, position);
        }

        var velocity = circle.VelocityAt(position);
        if (_behind is not { } behind)
        {
            return velocity;
        }

        var point = BoxDetour.Around(level, position, behind, BodySizes.Bat.Radius, BodySizes.Bat.Height, BodySizes.Bat.StepHeight);
        if (point == behind && BehindTheBoxAhead(level, position) is null)
        {
            _behind = null;
            return velocity;
        }

        return EnemySteering.FacingTowards(position, point, Vector3.Zero) * velocity.Length();
    }

    /// <summary>True if <paramref name="solid"/> is a box that stands in the way of a bat with the bottom of its body at <paramref name="feet"/>.</summary>
    public static bool IsInTheWay(ILevelSolid solid, float feet) =>
        solid.WayRoundBox(feet, BodySizes.Bat.Height, BodySizes.Bat.StepHeight) is not null;

    // The first place on its circle behind a box it is about to fly into, or null.
    private Vector3? BehindTheBoxAhead(Level level, Vector3 position)
    {
        var (place, last, met) = (position, StepsAhead, false);
        for (var step = 1; step <= last; step++)
        {
            place = AlongTheWalls(level, place, EnemySteering.FacingTowards(Vector3.Zero, _circle.VelocityAt(place), Vector3.Zero) * Step);
            var isInBox = IsInBox(level, place);
            if (met && !isInBox)
            {
                return place;
            }

            if (isInBox && !met)
            {
                (met, last) = (true, step + StepsPast);
            }
        }

        return null;
    }

    // The next place on its circle. Where the circle leads through a wall, it slides along that wall, as the bat does.
    private static Vector3 AlongTheWalls(Level level, Vector3 place, Vector3 step)
    {
        if (!IsInWall(level, place + step))
        {
            return place + step;
        }

        var (alongX, alongZ) = (place + step with { Z = 0f }, place + step with { X = 0f });
        return !IsInWall(level, alongX) ? alongX : !IsInWall(level, alongZ) ? alongZ : place;
    }

    private static bool IsInWall(Level level, Vector3 place) =>
        CharacterCollision.OverlapsCells(level, place, BodySizes.Bat.Radius, BodySizes.Bat.Height, BodySizes.Bat.StepHeight);

    // Asked in the cells the body reaches into only, so a tick costs no more the more props the level has.
    private static bool IsInBox(Level level, Vector3 place)
    {
        var (fromX, fromZ) = Level.ToGrid(place.X - BodySizes.Bat.Radius, place.Z - BodySizes.Bat.Radius);
        var (toX, toZ) = Level.ToGrid(place.X + BodySizes.Bat.Radius, place.Z + BodySizes.Bat.Radius);
        for (var z = fromZ; z <= toZ; z++)
        {
            for (var x = fromX; x <= toX; x++)
            {
                if (IsInBoxOf(level.SolidsInCell(x, z), place))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsInBoxOf(IReadOnlyList<ILevelSolid> solids, Vector3 place)
    {
        for (var i = 0; i < solids.Count; i++)
        {
            if (IsInTheWay(solids[i], place.Y)
                && solids[i].Overlaps(place, BodySizes.Bat.Radius, BodySizes.Bat.Height, BodySizes.Bat.StepHeight))
            {
                return true;
            }
        }

        return false;
    }
}
