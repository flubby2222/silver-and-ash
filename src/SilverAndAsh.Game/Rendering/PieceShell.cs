using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The black shell of one piece cut into nine fragments (issue #1312): the triangles of its lying model (or of its box) in the
/// frame the piece is drawn in (before scale, turn and place), the group of each, the middle of each group and the borders of the
/// groups. Worked out once per piece by <see cref="ShellSplit"/>, not per picture.
/// </summary>
internal sealed class PieceShell
{
    private PieceShell(IReadOnlyList<Vector3> raw, int seed)
    {
        var corners = ShellSplit.Prepare(raw).ToArray();
        Corners = corners;
        Groups = ShellSplit.Assign(corners, seed);
        Edges = ShellSplit.Edges(corners, Groups);
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (var corner in corners)
        {
            min = Vector3.Min(min, corner);
            max = Vector3.Max(max, corner);
        }

        Middle = (min + max) / 2f;
        var sums = new Vector3[ChestShatter.ShardCount];
        var counts = new int[ChestShatter.ShardCount];
        for (var triangle = 0; triangle < Groups.Length; triangle++)
        {
            sums[Groups[triangle]] += corners[triangle * 3] + corners[(triangle * 3) + 1] + corners[(triangle * 3) + 2];
            counts[Groups[triangle]] += 3;
        }

        Centres = [.. sums.Select((sum, group) => sum / counts[group])];
    }

    /// <summary>Three corners per triangle.</summary>
    public Vector3[] Corners { get; }

    /// <summary>The group (0 to 8) of every triangle.</summary>
    public int[] Groups { get; }

    /// <summary>The borders of the fragments (and the open edges of the model).</summary>
    public IReadOnlyList<ShellEdge> Edges { get; }

    /// <summary>The middle of the box round the shell.</summary>
    public Vector3 Middle { get; }

    /// <summary>The middle of each fragment.</summary>
    public IReadOnlyList<Vector3> Centres { get; }

    /// <summary>The shell of <paramref name="piece"/>: its model as it lies, or a box cut into squares where it has none.</summary>
    public static PieceShell Of(Equipment piece, LootModels models, int seed)
    {
        if (!models.TryGet(piece, out var model))
        {
            var box = ShellSplit.BoxCorners(PickupView.BoxOf(piece), 2).Select(corner => corner + new Vector3(0f, LootShimmer.BoxHeight, 0f)).ToList();
            return new PieceShell(box, seed);
        }

        var count = model.Model.Rig.Count;
        var turns = Enumerable.Repeat(Matrix4x4.Identity, count).ToArray();
        var frames = new Matrix4x4[count];
        var corners = new List<Vector3>();
        foreach (var frame in model.Frames)
        {
            model.Model.Rig.Pose(turns, frame, frames);
            foreach (var part in model.Shown)
            {
                var (positions, indices) = model.Model.Geometry(part);
                corners.AddRange(indices.Select(index => Vector3.Transform(positions[index], frames[part])));
            }
        }

        return new PieceShell([.. corners], seed);
    }
}
