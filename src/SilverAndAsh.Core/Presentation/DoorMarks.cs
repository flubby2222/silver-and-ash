using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>What a ray met on a <see cref="DrawnSurface"/>: the distance, the normal turned against the ray, and whether it moves.</summary>
public readonly record struct DrawnHit(float Distance, Vector3 Normal, bool Moves);

/// <summary>
/// The triangles the picture shows of one thing, where they stand in the world (issue #1569) - for a door its frame, its
/// leaves and its grate. Only to find the place of a mark on it: Core's rules of walking and shooting do not look at it.
/// </summary>
public sealed class DrawnSurface
{
    private readonly List<(Vector3 A, Vector3 AB, Vector3 AC, bool Moves)> _triangles = [];

    /// <summary>Whether nothing is drawn (a placeholder, a cracked wall).</summary>
    public bool IsEmpty => _triangles.Count == 0;

    /// <summary>
    /// Adds a part of a model: <paramref name="corners"/> (three numbers of <paramref name="indices"/> per triangle) moved
    /// into the world by <paramref name="place"/>. <paramref name="moves"/>: a leaf or a grate, which may go away again.
    /// </summary>
    public void Add(IReadOnlyList<Vector3> corners, IEnumerable<int> indices, Matrix4x4 place, bool moves)
    {
        ArgumentNullException.ThrowIfNull(corners);
        ArgumentNullException.ThrowIfNull(indices);
        foreach (var triangle in indices.Chunk(3))
        {
            var a = Vector3.Transform(corners[triangle[0]], place);
            _triangles.Add((a, Vector3.Transform(corners[triangle[1]], place) - a, Vector3.Transform(corners[triangle[2]], place) - a, moves));
        }
    }

    // The triangles whose box comes within `reach` of `point`: all a mark there can lie on. A door has a few thousand, and
    // a mark asks for its support many times over.
    internal DrawnSurface Around(Vector3 point, float reach)
    {
        var around = new DrawnSurface();
        var (min, max) = (point - new Vector3(reach), point + new Vector3(reach));
        foreach (var triangle in _triangles)
        {
            var (a, ab, ac, _) = triangle;
            var low = Vector3.Min(a, Vector3.Min(a + ab, a + ac));
            var high = Vector3.Max(a, Vector3.Max(a + ab, a + ac));
            if (Vector3.Max(low, max) == max && Vector3.Min(high, min) == min)
            {
                around._triangles.Add(triangle);
            }
        }

        return around;
    }

    // The same triangles in a surface of their own, to which more can be added without changing this one.
    internal DrawnSurface Copy()
    {
        var copy = new DrawnSurface();
        copy._triangles.AddRange(_triangles);
        return copy;
    }

    /// <summary>
    /// The first triangle, seen from either side, on the way from <paramref name="origin"/> along
    /// <paramref name="direction"/> (length 1) within <paramref name="reach"/> metres, or null.
    /// </summary>
    public DrawnHit? Cast(Vector3 origin, Vector3 direction, float reach) => Cast(origin, direction, reach, stillOnly: false);

    // How far the farthest corner lies from `from` along `direction` (length 1), 0 if none lies that way.
    internal float FarthestAlong(Vector3 from, Vector3 direction)
    {
        var farthest = 0f;
        foreach (var (a, ab, ac, _) in _triangles)
        {
            var at = Vector3.Dot(a - from, direction);
            farthest = MathF.Max(farthest, at + MathF.Max(0f, MathF.Max(Vector3.Dot(ab, direction), Vector3.Dot(ac, direction))));
        }

        return farthest;
    }

    // With `stillOnly` leaves and grates do not count.
    internal DrawnHit? Cast(Vector3 origin, Vector3 direction, float reach, bool stillOnly)
    {
        DrawnHit? nearest = null;
        foreach (var (a, ab, ac, moves) in _triangles)
        {
            if (stillOnly && moves)
            {
                continue;
            }

            // Möller-Trumbore: the ray and the triangle's plane meet where the barycentric coordinates u and v lie in it.
            var across = Vector3.Cross(direction, ac);
            var determinant = Vector3.Dot(ab, across);
            if (MathF.Abs(determinant) < 1e-10f)
            {
                continue;
            }

            var from = origin - a;
            var u = Vector3.Dot(from, across) / determinant;
            var side = Vector3.Cross(from, ab);
            var v = Vector3.Dot(direction, side) / determinant;
            var distance = Vector3.Dot(ac, side) / determinant;
            if (u < -1e-5f || v < -1e-5f || u + v > 1f + 1e-5f || distance < 0f || distance > reach)
            {
                continue;
            }

            if (nearest is null || distance < nearest.Value.Distance)
            {
                var normal = Vector3.Normalize(Vector3.Cross(ab, ac));
                nearest = new DrawnHit(distance, Vector3.Dot(normal, direction) > 0f ? -normal : normal, moves);
            }
        }

        return nearest;
    }
}

/// <summary>
/// Where the picture puts the mark of a hit (issue #1569): the place and the normal, what of the surface around carries it
/// (<see cref="Supports"/>) and whether it is still there (<see cref="IsStillThere"/>).
/// </summary>
public sealed class MarkPlace
{
    /// <summary>How far above or below the mark the drawn surface may lie and still carry a part of the mark, in metres.</summary>
    public const float SupportReach = 0.025f;

    /// <summary>How far from its point a part of a mark may lie, in metres: <see cref="Supports"/> knows the surface that far.</summary>
    public const float SupportRange = 0.15f;

    private readonly DrawnSurface? _surface;
    private readonly Door? _door;
    private readonly float _openFraction;
    private readonly float _grateHeight;
    private readonly float _supportReach;

    internal MarkPlace(Vector3 point, Vector3 normal, DrawnSurface? surface = null, Door? door = null, float supportReach = SupportReach)
    {
        _supportReach = supportReach;
        Point = point;
        Normal = normal;
        _surface = surface?.Around(point, SupportRange);
        _door = door;
        _openFraction = door?.OpenFraction ?? 0f;
        _grateHeight = door?.GrateHeight ?? 0f;
    }

    public Vector3 Point { get; }

    /// <summary>Points out of the surface.</summary>
    public Vector3 Normal { get; }

    /// <summary>
    /// False once a mark on a leaf or a grate has lost it: the door has moved since the hit. Every other mark stays.
    /// </summary>
    public bool IsStillThere => _door is null || (_door.OpenFraction == _openFraction && _door.GrateHeight == _grateHeight);

    /// <summary>The mark where Core says the shot ended: on a wall, a column, the floor or the ceiling.</summary>
    public static MarkPlace AsHit(BulletImpact impact)
    {
        ArgumentNullException.ThrowIfNull(impact);
        return new MarkPlace(impact.Point, impact.Normal);
    }

    /// <summary>
    /// Whether there is surface under <paramref name="point"/> (a point in the plane of the mark, at most
    /// <see cref="SupportRange"/> from it): a part of the mark that would hang over an edge of the stone is left out. Always
    /// true for a mark as Core hit it.
    /// </summary>
    public bool Supports(Vector3 point) =>
        _surface is null || _surface.Cast(point + (Normal * _supportReach), -Normal, 2f * _supportReach) is not null;
}

/// <summary>
/// The marks of hits at doors (issue #1569). For Core a closed or barred door is a wall across its whole cell, so a shot
/// ends on the face of that cell - but the picture shows a frame, leaves and a grate set back into the doorway or a little
/// in front of the wall. The mark goes along the flight of the shot onto what is drawn there; where nothing is drawn near
/// that face there is no mark. Every other hit stays as Core says, unless drawn stone of a door stands before it. No
/// measures of any frame in here: only the triangles of what is drawn.
/// </summary>
public static class DoorMarks
{
    /// <summary>How far drawn stone of a door may stand out of the wall face (the boss portal's buttresses: 0.3 m).</summary>
    public const float OutOfWall = 0.35f;

    /// <summary>How far past the middle of the doorway a mark may go: the leaves and grates are thinner than this.</summary>
    public const float PastThePlane = 0.2f;

    // A flat shot would reach far along the doorway for its depth: its way is counted as if it were at least this steep.
    private const float Shallowest = 0.25f;
    private const float Tolerance = 0.005f;

    /// <summary>
    /// Where the mark of <paramref name="impact"/> goes, or null for none. <paramref name="drawnOf"/> gives what the picture
    /// shows of a door; it is asked only for a hit in a doorway.
    /// </summary>
    public static MarkPlace? Place(BulletImpact impact, IReadOnlyList<Door> doors, Func<Door, DrawnSurface> drawnOf)
    {
        ArgumentNullException.ThrowIfNull(impact);
        ArgumentNullException.ThrowIfNull(doors);
        ArgumentNullException.ThrowIfNull(drawnOf);
        var door = DoorAt(doors, impact.Point);
        return door is null ? MarkPlace.AsHit(impact) : OnDoor(impact, door, drawnOf(door));
    }

    /// <summary>The door in whose doorway, or just in front of it, <paramref name="point"/> lies, or null.</summary>
    public static Door? DoorAt(IReadOnlyList<Door> doors, Vector3 point)
    {
        ArgumentNullException.ThrowIfNull(doors);
        foreach (var door in doors)
        {
            var outOfWall = Passage(door) * OutOfWall;
            var min = door.BoxMin - outOfWall - new Vector3(Tolerance);
            var max = door.BoxMax + outOfWall + new Vector3(Tolerance);
            if (Vector3.Clamp(point, min, max) == point)
            {
                return door;
            }
        }

        return null;
    }

    private static MarkPlace? OnDoor(BulletImpact impact, Door door, DrawnSurface drawn)
    {
        var passage = Passage(door);
        var flight = Vector3.Normalize(impact.Direction == Vector3.Zero ? -impact.Normal : impact.Direction);
        var steep = MathF.Max(MathF.Abs(Vector3.Dot(flight, passage)), Shallowest);
        var onFace = IsDoorFace(door, impact);

        // From before the stone that may stand out of the wall: up to the hit - and on the face of a shut door on into the
        // doorway, to the leaves or the grate in its middle.
        var back = NotBehindTheShooter(impact, OutOfWall / steep);
        var depth = onFace ? (Vector3.Dot(door.BoxMax - door.BoxMin, passage) / 2f) + PastThePlane : 0f;
        var start = impact.Point - (flight * back);
        var nothing = drawn.IsEmpty;
        var seen = onFace && !nothing ? WithDoorway(door, drawn) : drawn;
        if (!onFace && HiddenByFrame(impact, door, drawn, flight, back) is { } before)
        {
            return before;
        }

        if (seen.Cast(start, flight, back + (depth / steep) + Tolerance) is { } hit)
        {
            return new MarkPlace(start + (flight * hit.Distance), hit.Normal, seen, hit.Moves ? door : null);
        }

        if (!onFace)
        {
            return MarkPlace.AsHit(impact);
        }

        // Nothing drawn at all (a placeholder fills the cell, a cracked wall): the face is what is seen, as long as it stands.
        // A wall that fell in the tick of the hit has nothing left to carry the mark.
        return nothing && door.Blocks ? new MarkPlace(impact.Point, impact.Normal, door: door) : null;
    }

    // Through an open doorway Core ends on a side, the floor or the ceiling of its cell, and the drawn frame may stand before
    // that spot, farther back along the shot than `searched`. Only its still stone counts: a mark is never pulled onto a leaf
    // or a grate. And only stone standing at most OutOfWall out of the very surface that was hit: the post on the other side,
    // behind a shooter who stands in the doorway, is not before that spot.
    private static MarkPlace? HiddenByFrame(BulletImpact impact, Door door, DrawnSurface drawn, Vector3 flight, float searched)
    {
        var tolerance = new Vector3(Tolerance);
        if (Vector3.Clamp(impact.Point, door.BoxMin - tolerance, door.BoxMax + tolerance) != impact.Point)
        {
            return null;
        }

        var passage = Passage(door);
        var along = Vector3.Dot(flight, passage);
        var face = Vector3.Dot(along >= 0f ? door.BoxMin : door.BoxMax, passage);
        var deep = MathF.Abs(Vector3.Dot(impact.Point, passage) - face);
        var back = NotBehindTheShooter(impact, MathF.Min(
            (OutOfWall + deep) / MathF.Max(MathF.Abs(along), Shallowest),
            OutOfWall / MathF.Abs(Vector3.Dot(flight, impact.Normal))));
        var start = impact.Point - (flight * back);
        return back > searched && drawn.Cast(start, flight, back - searched, stillOnly: true) is { } hit
            ? new MarkPlace(start + (flight * hit.Distance), hit.Normal, drawn)
            : null;
    }

    // Who stands in a doorway has a swung leaf behind them: the way back from a hit ends where the shot started.
    internal static float NotBehindTheShooter(BulletImpact impact, float back) =>
        impact.Flown > 0f ? MathF.Min(back, impact.Flown) : back;

    // Behind the face of a shut door the level draws the doorway cell itself: its floor, its ceiling and its two sides,
    // seen through every gap of the door - a shot at the threshold ends on the floor there.
    private static DrawnSurface WithDoorway(Door door, DrawnSurface drawn)
    {
        var seen = drawn.Copy();
        var (min, max) = (door.BoxMin, door.BoxMax);
        var across = Vector3.One - Passage(door) - Vector3.UnitY;
        var width = across * (max - min);
        var length = Passage(door) * (max - min);
        var height = Vector3.UnitY * (max.Y - min.Y);
        foreach (var (start, first, second) in new[]
        {
            (min, width, length),
            (min + height, width, length),
            (min, height, length),
            (min + width, height, length),
        })
        {
            seen.Add([start, start + first, start + first + second, start + second], [0, 1, 2, 0, 2, 3], Matrix4x4.Identity, moves: false);
        }

        return seen;
    }

    // Whether the shot ended on one of the two faces a shut door puts across its doorway - which no wall or floor draws. Such
    // a face looks out of the doorway: only the filled cell of the door has it, so the hit itself says that the door was shut
    // when it fell. The door's state now does not: the same tick may have freed it after the shot (the last enemy of a room).
    // A wall or a step beside an open doorway, on the same plane, looks into it.
    private static bool IsDoorFace(Door door, BulletImpact impact)
    {
        var passage = Passage(door);
        var along = Vector3.Dot(impact.Point, passage);
        var facing = Vector3.Dot(impact.Normal, passage);
        return (facing < -0.9f && MathF.Abs(along - Vector3.Dot(door.BoxMin, passage)) < Tolerance)
            || (facing > 0.9f && MathF.Abs(along - Vector3.Dot(door.BoxMax, passage)) < Tolerance);
    }

    private static Vector3 Passage(Door door) => door.Side is RoomSide.East or RoomSide.West ? Vector3.UnitX : Vector3.UnitZ;
}
