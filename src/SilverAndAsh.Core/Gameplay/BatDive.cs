using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>What a dive of a bat comes to.</summary>
internal enum BatDiveEnd
{
    /// <summary>It touches the player.</summary>
    Bite,

    /// <summary>A mirror of a teleporter stops it.</summary>
    AtAMirror,

    /// <summary>It ends at a wall, at the floor or in the air.</summary>
    Elsewhere,
}

/// <summary>
/// The straight dive of a <see cref="Bat"/> at a player: where it goes, what stops it, and from which places one gets
/// through between the mirrors of a teleporter (issue #1694). It holds nothing and changes nothing.
/// </summary>
internal static class BatDive
{
    /// <summary>From this far on (m, on the ground plane) a player has the usual time to get out of the way of a dive.</summary>
    public const float LeastFar = 2.5f;

    // The places it could dive from: rings round the player (m), this many places on each. The far ones come first: from
    // there a dive takes as long as one from its circle, so a player has the usual time to get out of its way.
    private static readonly float[] FarRings = [4f, 3.25f, LeastFar];
    private static readonly float[] NearRings = [1.75f, 1f, 0f];
    private const int PlacesOnARing = 16;

    // At most so many places are tried in a row, and no two of them closer together than this (m).
    private const int MostPlaces = 4;
    private const float Apart = 1f;

    /// <summary>Where a dive at <paramref name="player"/> aims: at the middle of the body.</summary>
    public static Vector3 GoalAt(Player player) => player.Position + new Vector3(0f, player.Body.Height / 2f, 0f);

    /// <summary>True if the floor or something solid stops a dive before the body gets to <paramref name="next"/>.</summary>
    public static bool IsStoppedAt(Level level, Vector3 next) =>
        next.Y < level.CellAt(next).FloorHeight
        || CharacterCollision.Overlaps(level, next, BodySizes.Bat.Radius, BodySizes.Bat.Height, BodySizes.Bat.StepHeight);

    /// <summary>Does a bat at <paramref name="place"/> touch <paramref name="body"/>? (Two upright cylinders.)</summary>
    public static bool Touches(Vector3 place, CylinderBody body) =>
        EnemySteering.FlatDistance(place, body.Position) <= BodySizes.Bat.Radius + body.Radius
        && place.Y < body.Position.Y + body.Height
        && body.Position.Y < place.Y + BodySizes.Bat.Height;

    /// <summary>
    /// What a dive from <paramref name="from"/> (the bottom of the bat) at <paramref name="target"/> as it stands now would
    /// come to: the same steps of <paramref name="stepLength"/> as in the dive itself.
    /// </summary>
    public static BatDiveEnd EndFrom(Level level, Vector3 from, Player target, float stepLength)
    {
        var way = GoalAt(target) - CentreAt(from);
        var distance = way.Length();
        for (var flown = stepLength; flown < distance + stepLength; flown += stepLength)
        {
            var place = from + (way * MathF.Min(1f, flown / distance));
            if (IsStoppedAt(level, place))
            {
                return IsAtAMirror(level, place) ? BatDiveEnd.AtAMirror : BatDiveEnd.Elsewhere;
            }

            if (Touches(place, target.Body))
            {
                return BatDiveEnd.Bite;
            }
        }

        return BatDiveEnd.Elsewhere;
    }

    /// <summary>
    /// The places round <paramref name="target"/>, at most <paramref name="height"/> above the floor, that a bat at
    /// <paramref name="from"/> tries one after the other: free, with the target in sight, and a dive from there bites. The
    /// far ones first, of those the nearest to it. Empty if there is none.
    /// </summary>
    public static List<Vector3> PlacesFor(Level level, Vector3 from, Player target, float stepLength, float sightRange, float height)
    {
        var tried = new List<Vector3>();
        foreach (var rings in new[] { FarRings, NearRings })
        {
            var places = rings
                .SelectMany(radius => Enumerable.Range(0, PlacesOnARing).Select(i => PlaceOnRing(level, target.Position, radius, i, height)))
                .OfType<Vector3>()
                .Where(place => EnemySteering.CanSee(level, place, CentreAt(place), target, sightRange, SightMeasure.ThroughTheAir)
                    && EndFrom(level, place, target, stepLength) == BatDiveEnd.Bite)
                .OrderBy(place => EnemySteering.FlatDistance(from, place));
            foreach (var place in places)
            {
                if (tried.Count < MostPlaces && tried.All(other => EnemySteering.FlatDistance(place, other) >= Apart))
                {
                    tried.Add(place);
                }
            }
        }

        return tried;
    }

    // The place number i on a ring round the middle, or null if a bat does not fit in there.
    private static Vector3? PlaceOnRing(Level level, Vector3 middle, float radius, int i, float height)
    {
        var (sin, cos) = MathF.SinCos(MathF.Tau * i / PlacesOnARing);
        var flat = middle + new Vector3(sin * radius, 0f, cos * radius);
        var cell = level.CellAt(flat);
        if (cell.IsSolid)
        {
            return null;
        }

        var highest = cell.CeilingHeight - BodySizes.Bat.CeilingGap - BodySizes.Bat.Height;
        var place = flat with { Y = MathF.Min(cell.FloorHeight + height, highest) };
        return IsStoppedAt(level, place) ? null : place;
    }

    /// <summary>True if <paramref name="place"/> is within the ring of the mirrors of a teleporter.</summary>
    public static bool IsAmongMirrors(Level level, Vector3 place)
    {
        for (var i = 0; i < level.Solids.Count; i++)
        {
            if (level.Solids[i].Openings.Count > 0 && level.Solids[i].WayRound is { } ring
                && Vector2.Distance(ring.Centre, new Vector2(place.X, place.Z)) < ring.Radius)
            {
                return true;
            }
        }

        return false;
    }

    // True if the body of a bat there reaches into a mirror (a solid with open sides).
    private static bool IsAtAMirror(Level level, Vector3 place)
    {
        for (var i = 0; i < level.Solids.Count; i++)
        {
            if (level.Solids[i].Openings.Count > 0
                && level.Solids[i].Overlaps(place, BodySizes.Bat.Radius, BodySizes.Bat.Height, BodySizes.Bat.StepHeight))
            {
                return true;
            }
        }

        return false;
    }

    private static Vector3 CentreAt(Vector3 bottom) => bottom + new Vector3(0f, BodySizes.Bat.Height / 2f, 0f);
}
