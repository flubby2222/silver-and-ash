using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Tests.Presentation;

namespace SilverAndAsh.Core.Tests.Discovery;

/// <summary>Issue #1312, round 3: the black shell of a piece breaks into nine fragments that together are the piece.</summary>
public class ShellSplitTests
{
    public static TheoryData<string> EveryLyingModel
    {
        get
        {
            var files = WeaponLoot.WithModel.Select(kind => WeaponLoot.ModelOf(kind)!.File)
                .Concat(ItemLoot.WithModel.Select(kind => ItemLoot.LieOf(kind)!.Value.File)).Distinct().ToList();
            return [.. files];
        }
    }

    private static IReadOnlyList<Vector3> Corners(string file) =>
        GlbVertices.Triangles(File.ReadAllBytes(RepositoryFiles.Find("assets/models/" + file)));

    [Theory]
    [MemberData(nameof(EveryLyingModel))]
    public void Every_triangle_of_every_lying_model_is_in_exactly_one_of_nine_groups_none_empty(string file)
    {
        var corners = Corners(file);
        var groups = ShellSplit.Assign(corners, 7);

        Assert.Equal(corners.Count / 3, groups.Length);
        Assert.All(groups, group => Assert.InRange(group, 0, ChestShatter.ShardCount - 1));
        Assert.Equal(ChestShatter.ShardCount, groups.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(EveryLyingModel))]
    public void The_same_seed_gives_the_same_cut_and_the_borders_lie_between_groups(string file)
    {
        var corners = Corners(file);

        Assert.Equal(ShellSplit.Assign(corners, 7), ShellSplit.Assign(corners, 7));
        var groups = ShellSplit.Assign(corners, 7);
        var edges = ShellSplit.Edges(corners, groups);
        Assert.Contains(edges, edge => edge.GroupA >= 0 && edge.GroupB >= 0);
        Assert.All(edges, edge => Assert.NotEqual(edge.GroupA, edge.GroupB));
    }

    [Fact]
    public void A_box_cut_into_squares_breaks_into_nine_as_well()
    {
        var corners = ShellSplit.BoxCorners(new Vector3(0.16f, 0.16f, 0.16f), 2);

        Assert.Equal(48 * 3, corners.Count);
        Assert.Equal(ChestShatter.ShardCount, ShellSplit.Assign(corners, 1).Distinct().Count());
    }

    [Fact]
    public void A_cut_follows_where_the_triangles_lie_two_far_apart_pieces_never_share_a_group_with_the_middle()
    {
        // Nine small triangles in a row along x: nine seeds, one triangle each; the far ends are in different groups.
        var corners = Enumerable.Range(0, 9).SelectMany(i => new[] { new Vector3(i, 0, 0), new Vector3(i + 0.5f, 0, 0), new Vector3(i, 0.5f, 0) }).ToList();
        var groups = ShellSplit.Assign(corners, 3);

        Assert.Equal(9, groups.Distinct().Count());
    }

    [Fact]
    public void Fewer_triangles_than_fragments_are_refused()
    {
        Assert.Throws<ArgumentException>(() => ShellSplit.Assign([Vector3.Zero, Vector3.UnitX, Vector3.UnitY], 1));
    }

    [Fact]
    public void An_edge_inside_one_group_is_not_a_border_but_an_open_edge_is()
    {
        // Two triangles sharing an edge: in one group the shared edge is not listed (4 open edges), in two groups it is.
        Vector3[] corners = [Vector3.Zero, Vector3.UnitX, Vector3.UnitY, Vector3.UnitX, new Vector3(1, 1, 0), Vector3.UnitY];

        Assert.Equal(4, ShellSplit.Edges(corners, [0, 0]).Count);
        var split = ShellSplit.Edges(corners, [0, 1]);
        Assert.Equal(5, split.Count);
        Assert.Single(split, edge => edge.GroupA >= 0 && edge.GroupB >= 0);
    }
}
