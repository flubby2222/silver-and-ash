using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The fallen crypt warden as far as the room matters to him (issue #1546): the points of the model along the fall, tick by
/// tick. Built once from the model and the table, so that a death only has to look at the few of them that lie at stone
/// (issue #1633). It does not change after that.
/// </summary>
public sealed class CryptWardenDeathBody
{
    // The way out of the stone is worked out from here on (before that he is still on his way out), every so many ticks.
    private const int FreeFrom = 16;
    private const int Every = 4;

    // So many points of a part, one after the other, share a box.
    private const int PerRun = 24;

    // The points of each part around its pivot, in runs with the box round each and round the part.
    private readonly (PointRun[] Runs, Vector3 Min, Vector3 Max)[] _parts;

    // The frames of all parts at every tick looked at.
    private readonly Matrix4x4[][] _frames;

    /// <summary><paramref name="triangles"/> are those of each part, three corners each around its pivot.</summary>
    public CryptWardenDeathBody(CryptWardenDeathTable table, IReadOnlyList<IReadOnlyList<Vector3>> triangles)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(triangles);
        _parts = [.. triangles.Select(part => Part(CornersAndEdges(part)))];
        var frames = new List<Matrix4x4[]>();
        for (var tick = FreeFrom; tick < table.Samples + Every - 1; tick += Every)
        {
            var each = new Matrix4x4[CryptWardenLook.Parts.Count];
            table.Frames(tick, each);
            frames.Add(each);
        }

        _frames = [.. frames];
    }

    /// <summary>
    /// Goes through the reckoning once on a small room of its own, with a wall, a column and a portal in his way, so that
    /// the runtime has translated all of it before the first death (issue #1633). Changes nothing.
    /// </summary>
    public void Rehearse()
    {
        var room = LevelParser.Parse(string.Join('\n', ".....", "..P..", "....."));
        var middle = room.CellCenter(2, 1);
        room = room.WithColumns([new Column(middle.X - 1.5f, middle.Z)])
            .WithPortals([new BossPortal(middle.X, middle.Z, middle.Y, false)]);
        _ = WayOut(room, Matrix4x4.CreateTranslation(middle));
    }

    /// <summary>How many points there are along the fall.</summary>
    public int Points => _frames.Length * _parts.Sum(part => part.Runs.Sum(run => run.Points.Length));

    /// <summary>
    /// The flat way in metres that keeps him out of walls, columns and stairs (<see cref="GhoulDeathRoom"/>), worked out
    /// once at death, <paramref name="place"/> being where he stood and looked (figure space -> world).
    /// </summary>
    public Vector3 WayOut(Level level, Matrix4x4 place) => WayOut(level, place, out _);

    /// <summary>The same; <paramref name="workedOut"/> is how many of the points had to be looked at.</summary>
    public Vector3 WayOut(Level level, Matrix4x4 place, out int workedOut)
    {
        ArgumentNullException.ThrowIfNull(level);
        var runs = new PointRuns(_frames.Length * _parts.Length);
        foreach (var frames in _frames)
        {
            for (var part = 0; part < frames.Length; part++)
            {
                var (each, min, max) = _parts[part];
                runs.Add(each, min, max, frames[part] * place);
            }
        }

        var way = GhoulDeathRoom.WayOut(level, place.Translation, runs);
        workedOut = runs.WorkedOut;
        return new(way.X, 0f, way.Y);
    }

    // The corners of the triangles and the middle of their edges (a corner of the wall or a column can stick in between
    // two corners), each place once.
    private static Vector3[] CornersAndEdges(IReadOnlyList<Vector3> triangles)
    {
        var points = new HashSet<Vector3>();
        for (var i = 0; i < triangles.Count; i++)
        {
            points.Add(triangles[i]);
            points.Add((triangles[i] + triangles[i % 3 == 2 ? i - 2 : i + 1]) / 2f);
        }

        return [.. points];
    }

    private static (PointRun[] Runs, Vector3 Min, Vector3 Max) Part(Vector3[] points)
    {
        PointRun[] runs = [.. points.Chunk(PerRun).Select(run => new PointRun(run, run.Aggregate(Vector3.Min), run.Aggregate(Vector3.Max)))];
        return (runs, points.Aggregate(Vector3.Min), points.Aggregate(Vector3.Max));
    }
}
