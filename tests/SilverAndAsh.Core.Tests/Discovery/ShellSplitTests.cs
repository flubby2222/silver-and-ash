using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Tests.Presentation;

namespace SilverAndAsh.Core.Tests.Discovery;

/// <summary>Issue #1312, round 3: the black shell of a piece breaks into nine fragments that together are the piece.</summary>
public class ShellSplitTests
{
    // No fragment may hold more than this share of the surface of its piece.
    private const float MostOfTheSurface = 0.25f;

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

    [Theory]
    [MemberData(nameof(EveryLyingModel))]
    public void Prepared_no_fragment_of_any_model_is_a_large_flat_face_the_shape_stays_the_same(string file)
    {
        var raw = Corners(file);
        var corners = ShellSplit.Prepare(raw);
        var groups = ShellSplit.Assign(corners, 7);
        var total = ShellSplit.Area(corners);

        Assert.Equal(ShellSplit.Area(raw), total, total * 0.001f);
        Assert.All(ShellSplit.GroupAreas(corners, groups), area => Assert.True(area <= total * MostOfTheSurface, $"{file}: a fragment holds {area / total:P0} of the surface"));
        Assert.Equal(ChestShatter.ShardCount, groups.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(EveryLyingModel))]
    public void No_fragment_is_above_the_largest_share_whatever_the_seed(string file)
    {
        // Issue #999: the coil of the whip packs so much surface into one spot that the cut alone leaves a third of it in
        // one fragment. The game cuts with seed 1312.
        var corners = ShellSplit.Prepare(Corners(file));
        var total = ShellSplit.Area(corners);

        // The share the cut promises lies within the rule of this class.
        Assert.True(ShellSplit.LargestShare <= MostOfTheSurface);

        foreach (var seed in Enumerable.Range(0, 25).Append(1312))
        {
            var groups = ShellSplit.Assign(corners, seed);
            var largest = ShellSplit.GroupAreas(corners, groups).Max();

            Assert.True(largest <= total * (ShellSplit.LargestShare + 0.001f), $"{file}, seed {seed}: a fragment holds {largest / total:P1} of the surface");
            Assert.Equal(ChestShatter.ShardCount, groups.Distinct().Count());
        }
    }

    [Fact]
    public void A_single_large_triangle_is_split_until_none_is_larger_than_the_fine_share()
    {
        Vector3[] big = [Vector3.Zero, new Vector3(4, 0, 0), new Vector3(0, 4, 0)];
        var fine = ShellSplit.Prepare(big);

        Assert.True(fine.Count > 3 * 9);
        Assert.Equal(8f, ShellSplit.Area(fine) * 1f, 0.01f);
        Assert.All(Enumerable.Range(0, fine.Count / 3), triangle => Assert.True(ShellSplit.Area([fine[triangle * 3], fine[(triangle * 3) + 1], fine[(triangle * 3) + 2]]) <= (ShellSplit.FineArea * 8f) + 0.0001f));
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
