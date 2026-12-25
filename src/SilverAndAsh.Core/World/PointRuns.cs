using System.Numerics;
using System.Runtime.CompilerServices;

namespace SilverAndAsh.Core.World;

/// <summary>A few points around a figure that lie near each other, with the box round them.</summary>
internal sealed record PointRun(Vector3[] Points, Vector3 Min, Vector3 Max);

/// <summary>
/// Many points in their order, kept in groups of runs with a box round each group and each run (issue #1633). A group is
/// given by its runs around a figure and the matrix that puts them into the world; points are only worked out when somebody
/// asks for them - whoever can tell from a box that a group or a run does not matter saves all of its points. One instance
/// per question.
/// </summary>
internal sealed class PointRuns(int groups)
{
    // A box is widened by so much (metres), so that rounding never lets a point lie outside it.
    private const float Slack = 0.001f;

    private readonly List<Group> _groups = new(groups);

    /// <summary>How many groups there are.</summary>
    public int Count => _groups.Count;

    /// <summary>How many points have been worked out so far: the work done, free of the speed of the machine.</summary>
    public int WorkedOut { get; private set; }

    /// <summary>
    /// Appends a group: the points of <paramref name="runs"/>, which lie between <paramref name="min"/> and
    /// <paramref name="max"/>, put into the world by <paramref name="toWorld"/>.
    /// </summary>
    public void Add(PointRun[] runs, Vector3 min, Vector3 max, in Matrix4x4 toWorld) =>
        _groups.Add(new(runs, toWorld, Around(min, max, toWorld)));

    /// <summary>How many runs <paramref name="group"/> has.</summary>
    public int RunsIn(int group) => _groups[group].Runs.Length;

    /// <summary>The box round group <paramref name="group"/> in the world.</summary>
    public (Vector3 Min, Vector3 Max) Box(int group) => _groups[group].Box;

    /// <summary>The box round run <paramref name="run"/> of <paramref name="group"/> in the world.</summary>
    public (Vector3 Min, Vector3 Max) Box(int group, int run)
    {
        var (runs, toWorld) = (_groups[group].Runs, _groups[group].ToWorld);
        return Around(runs[run].Min, runs[run].Max, toWorld);
    }

    /// <summary>The points of run <paramref name="run"/> of <paramref name="group"/> in the world.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public Vector3[] Points(int group, int run)
    {
        var found = _groups[group];
        found.World ??= new Vector3[found.Runs.Length][];
        if (found.World[run] is null)
        {
            var local = found.Runs[run].Points;
            var world = new Vector3[local.Length];
            for (var i = 0; i < world.Length; i++)
            {
                world[i] = Vector3.Transform(local[i], found.ToWorld);
            }

            found.World[run] = world;
            WorkedOut += world.Length;
        }

        return found.World[run];
    }

    /// <summary>All points, group after group and run after run.</summary>
    public List<Vector3> All()
    {
        var all = new List<Vector3>();
        for (var group = 0; group < Count; group++)
        {
            for (var run = 0; run < RunsIn(group); run++)
            {
                all.AddRange(Points(group, run));
            }
        }

        return all;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static (Vector3 Min, Vector3 Max) Around(Vector3 min, Vector3 max, in Matrix4x4 toWorld)
    {
        var centre = Vector3.Transform((min + max) / 2f, toWorld);
        var half = (max - min) / 2f;
        var reach = (Vector3.Abs(new(toWorld.M11, toWorld.M12, toWorld.M13)) * half.X)
            + (Vector3.Abs(new(toWorld.M21, toWorld.M22, toWorld.M23)) * half.Y)
            + (Vector3.Abs(new(toWorld.M31, toWorld.M32, toWorld.M33)) * half.Z)
            + new Vector3(Slack);
        return (centre - reach, centre + reach);
    }

    private sealed class Group(PointRun[] runs, Matrix4x4 toWorld, (Vector3 Min, Vector3 Max) box)
    {
        public PointRun[] Runs => runs;

        public Matrix4x4 ToWorld => toWorld;

        public (Vector3 Min, Vector3 Max) Box => box;

        public Vector3[][]? World { get; set; }
    }
}
