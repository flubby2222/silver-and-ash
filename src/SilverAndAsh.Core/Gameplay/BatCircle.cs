using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The circle a <see cref="Bat"/> flies round its target, and how it gets past the boxes as high as it flies that stand in this
/// way (issue #1732): pillars, corbels, the pieces of <see cref="ILevelSolid.WayRoundBox"/>. Without this it pressed against
/// the box, turned round and flew to and fro between two of them. It holds nothing and changes nothing.
/// </summary>
/// <param name="Middle">Where its target stands.</param>
/// <param name="Radius">How far from it the bat flies (m).</param>
/// <param name="Direction">Which way round: +1 or -1.</param>
/// <param name="Speed">How fast it goes along the circle (m/s).</param>
internal readonly record struct BatCircle(Vector3 Middle, float Radius, float Direction, float Speed)
{
    // How far apart the places on its circle are that it looks at (m): less than the body is wide, so no box lies between two.
    private const float Step = 0.25f;

    // So many of them it looks ahead for a box (1.25 m), and so many more until it is past it.
    private const int StepsAhead = 5;
    private const int StepsPast = 16;

    /// <summary>The velocity at <paramref name="place"/> along the circle, plus a pull back onto it when too close or too far.</summary>
    public Vector3 VelocityAt(Vector3 place)
    {
        var offset = (place - Middle) with { Y = 0f };
        var distance = offset.Length();
        var outward = distance > 0.01f ? offset / distance : Vector3.UnitX;
        var along = new Vector3(-outward.Z, 0f, outward.X) * Direction;
        return along * Speed + outward * ((Radius - distance) * 2f);
    }

    /// <summary>
    /// The velocity of a bat at <paramref name="position"/> (the bottom of its body): <see cref="VelocityAt"/>. Only if a box
    /// is close ahead it heads, as fast, for the place where its circle leads out behind it, round the corners
    /// <see cref="BoxDetour"/> names to everybody who goes straight. A box its circle does not get past it meets like a wall.
    /// </summary>
    public Vector3 VelocityPastBoxes(Level level, Vector3 position)
    {
        var velocity = VelocityAt(position);
        if (BehindTheBoxAhead(level, position) is not { } behind)
        {
            return velocity;
        }

        var point = BoxDetour.Around(level, position, behind, BodySizes.Bat.Radius, BodySizes.Bat.Height, BodySizes.Bat.StepHeight);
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
            place = AlongTheWalls(level, place, EnemySteering.FacingTowards(Vector3.Zero, VelocityAt(place), Vector3.Zero) * Step);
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

    // The next place on its circle. Where that leads through a wall it slides along the wall, as the bat does: a place in
    // the wall it would never reach, and tremble in front of it.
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

    // Asked in the cells its body reaches into only, so a tick costs no more the more props a level has.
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
