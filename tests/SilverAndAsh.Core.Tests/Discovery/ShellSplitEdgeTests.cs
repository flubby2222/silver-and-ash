using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Discovery;

/// <summary>Issue #1312, Stryker round: the cube grid of a model-less piece, the borders between fragments, the guards and the fill of empty groups.</summary>
public class ShellSplitEdgeTests
{
    private static readonly Vector3 A = new(0f, 0f, 0f);
    private static readonly Vector3 B = new(1f, 0f, 0f);
    private static readonly Vector3 C = new(0f, 1f, 0f);
    private static readonly Vector3 D = new(1f, 1f, 0f);

    [Theory]
    [InlineData(1, 12)]
    [InlineData(2, 48)]
    [InlineData(3, 108)]
    public void A_box_is_cut_into_squares_two_triangles_each_on_six_faces(int cells, int triangles)
    {
        Assert.Equal(triangles * 3, ShellSplit.BoxCorners(new Vector3(1f, 2f, 3f), cells).Count);
    }

    [Fact]
    public void The_box_surface_is_the_surface_of_the_box_and_every_corner_lies_on_it()
    {
        var size = new Vector3(1f, 2f, 3f);
        var corners = ShellSplit.BoxCorners(size, 2);

        Assert.Equal(2f * ((1f * 2f) + (2f * 3f) + (1f * 3f)), ShellSplit.Area(corners), 0.001f);
        Assert.All(corners, corner => Assert.True(
            MathF.Abs(MathF.Abs(corner.X) - 0.5f) < 0.0001f || MathF.Abs(MathF.Abs(corner.Y) - 1f) < 0.0001f || MathF.Abs(MathF.Abs(corner.Z) - 1.5f) < 0.0001f));
        Assert.All(corners, corner => Assert.True(MathF.Abs(corner.X) <= 0.5001f && MathF.Abs(corner.Y) <= 1.0001f && MathF.Abs(corner.Z) <= 1.5001f));
    }

    [Fact]
    public void Each_face_of_the_box_is_covered_once_with_its_triangles_facing_out()
    {
        var corners = ShellSplit.BoxCorners(new Vector3(2f, 2f, 2f), 2);
        var outward = 0;
        var area = new Dictionary<Vector3, float>();
        for (var triangle = 0; triangle < corners.Count / 3; triangle++)
        {
            var a = corners[triangle * 3];
            var b = corners[(triangle * 3) + 1];
            var c = corners[(triangle * 3) + 2];
            var normal = Vector3.Cross(b - a, c - a);
            var centre = (a + b + c) / 3f;
            var face = Vector3.Normalize(normal);
            area[face] = area.GetValueOrDefault(face) + (normal.Length() / 2f);
            if (Vector3.Dot(normal, centre) > 0f)
            {
                outward++;
            }
        }

        Assert.Equal(6, area.Count);
        Assert.All(area.Values, value => Assert.Equal(4f, value, 0.001f));
        Assert.Equal(corners.Count / 3, outward);
    }

    [Fact]
    public void A_box_with_no_cells_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ShellSplit.BoxCorners(Vector3.One, 0));
    }

    [Fact]
    public void A_closed_box_split_into_two_groups_has_borders_only_between_the_groups()
    {
        var corners = ShellSplit.BoxCorners(Vector3.One, 2);
        var groups = Enumerable.Range(0, corners.Count / 3).Select(triangle => corners[triangle * 3].X > 0.4f ? 1 : 0).ToArray();

        var borders = ShellSplit.Edges(corners, groups);

        Assert.NotEmpty(borders);
        Assert.All(borders, edge => Assert.True(edge.GroupA >= 0 && edge.GroupB >= 0 && edge.GroupA != edge.GroupB));
        Assert.Empty(ShellSplit.Edges(corners, new int[corners.Count / 3]));
    }

    [Fact]
    public void A_lone_triangle_has_three_open_edges()
    {
        var edges = ShellSplit.Edges([A, B, C], [4]);

        Assert.Equal(3, edges.Count);
        Assert.All(edges, edge => Assert.Equal(new[] { 4, -1 }, new[] { edge.GroupA, edge.GroupB }));
    }

    [Fact]
    public void An_edge_inside_one_group_is_not_a_border_but_the_rim_is()
    {
        var edges = ShellSplit.Edges([A, B, D, A, D, C], [2, 2]);

        Assert.Equal(4, edges.Count);
        Assert.All(edges, edge => Assert.Equal(-1, edge.GroupB));
    }

    [Fact]
    public void An_edge_between_two_groups_names_both_and_is_found_whichever_way_each_triangle_runs_along_it()
    {
        // The two triangles walk the shared edge A-D in opposite directions (as in a closed model).
        var edges = ShellSplit.Edges([A, B, D, A, D, C], [0, 1]);

        Assert.Equal(5, edges.Count);
        var shared = Assert.Single(edges, edge => edge.GroupB >= 0);
        Assert.Equal(0, shared.GroupA);
        Assert.Equal(1, shared.GroupB);
        Assert.Equal(new[] { A, D }.Order(Comparer<Vector3>.Create(Compare)), new[] { shared.From, shared.To }.Order(Comparer<Vector3>.Create(Compare)));
    }

    [Fact]
    public void Corners_closer_than_the_weld_count_as_one_and_farther_ones_do_not()
    {
        var near = new Vector3(0.00002f, 0f, 0f);
        var far = new Vector3(0.0005f, 0f, 0f);

        Assert.Single(ShellSplit.Edges([A, B, D, A + near, D, C], [0, 1]), edge => edge.GroupB >= 0);
        Assert.DoesNotContain(ShellSplit.Edges([A, B, D, A + far, D, C], [0, 1]), edge => edge.GroupB >= 0);
    }

    [Fact]
    public void An_edge_of_no_length_is_ignored()
    {
        var edges = ShellSplit.Edges([A, A, B], [0]);

        Assert.DoesNotContain(edges, edge => edge.From == edge.To);
    }

    [Fact]
    public void Surfaces_are_added_up_per_triangle_and_per_group()
    {
        var corners = new[] { A, B, C, A, new Vector3(2f, 0f, 0f), new Vector3(0f, 2f, 0f), A, B, C };
        var groups = new[] { 3, 5, 3 };

        Assert.Equal(3f, ShellSplit.Area(corners), 0.0001f);
        var areas = ShellSplit.GroupAreas(corners, groups);
        Assert.Equal(9, areas.Length);
        Assert.Equal(1f, areas[3], 0.0001f);
        Assert.Equal(2f, areas[5], 0.0001f);
        Assert.Equal(3f, areas.Sum(), 0.0001f);
    }

    [Fact]
    public void One_big_triangle_is_halved_until_no_piece_is_larger_than_its_share_and_keeps_its_surface()
    {
        var big = new[] { A, new Vector3(4f, 0f, 0f), new Vector3(0f, 4f, 0f) };

        var fine = ShellSplit.Prepare(big);

        // 4 steps of splitting into four give 256 triangles; 3 steps would still leave 64 that are larger than 1/150.
        Assert.Equal(256 * 3, fine.Count);
        Assert.Equal(ShellSplit.Area(big), ShellSplit.Area(fine), 0.001f);
        Assert.All(Enumerable.Range(0, fine.Count / 3), triangle =>
            Assert.True(ShellSplit.Area([fine[triangle * 3], fine[(triangle * 3) + 1], fine[(triangle * 3) + 2]]) <= ShellSplit.Area(big) * ShellSplit.FineArea));
    }

    [Fact]
    public void Small_triangles_stay_as_they_are()
    {
        var corners = ShellSplit.BoxCorners(Vector3.One, 8);

        Assert.Equal(corners, ShellSplit.Prepare(corners));
    }

    [Fact]
    public void Triangles_that_all_lie_on_one_spot_still_make_nine_groups_with_nothing_left_out()
    {
        var corners = Enumerable.Repeat(new[] { A, B, C }, 12).SelectMany(triangle => triangle).ToArray();

        var groups = ShellSplit.Assign(corners, 3);

        Assert.Equal(12, groups.Length);
        Assert.Equal(Enumerable.Range(0, ChestShatter.ShardCount), groups.Distinct().Order());
    }

    [Fact]
    public void Exactly_nine_triangles_are_enough_and_each_gets_its_own_group()
    {
        var corners = Enumerable.Range(0, 9).SelectMany(i => new[] { new Vector3(i, 0f, 0f), new Vector3(i + 1f, 0f, 0f), new Vector3(i, 1f, 0f) }).ToArray();

        var groups = ShellSplit.Assign(corners, 0);

        Assert.Equal(Enumerable.Range(0, 9), groups.Order());
    }

    [Fact]
    public void A_number_of_corners_that_is_no_multiple_of_three_is_refused_and_so_is_nothing()
    {
        var corners = ShellSplit.BoxCorners(Vector3.One, 2).Append(A).ToArray();

        Assert.Throws<ArgumentException>(() => ShellSplit.Assign(corners, 0));
        Assert.Throws<ArgumentNullException>(() => ShellSplit.Assign(null!, 0));
        Assert.Throws<ArgumentNullException>(() => ShellSplit.Prepare(null!));
        Assert.Throws<ArgumentNullException>(() => ShellSplit.Area(null!));
        Assert.Throws<ArgumentNullException>(() => ShellSplit.Edges(null!, [0]));
        Assert.Throws<ArgumentNullException>(() => ShellSplit.Edges([A, B, C], null!));
        Assert.Throws<ArgumentNullException>(() => ShellSplit.GroupAreas(null!, [0]));
        Assert.Throws<ArgumentNullException>(() => ShellSplit.GroupAreas([A, B, C], null!));
    }

    [Fact]
    public void Different_seeds_pick_different_starting_triangles_so_the_cut_differs_but_stays_the_same_per_seed()
    {
        var corners = ShellSplit.Prepare(ShellSplit.BoxCorners(new Vector3(1f, 0.5f, 2f), 4));

        var first = ShellSplit.Assign(corners, 1);

        Assert.Equal(first, ShellSplit.Assign(corners, 1));
        Assert.Contains(Enumerable.Range(2, 20), seed => !first.SequenceEqual(ShellSplit.Assign(corners, seed)));
    }

    private static int Compare(Vector3 x, Vector3 y) => x.X != y.X ? x.X.CompareTo(y.X) : x.Y.CompareTo(y.Y);

    // A strip of 27 triangles side by side whose heights go 1, 2, 3 in turn (so their surfaces differ): the cut must come out as
    // runs of neighbours, exactly as the first version cut it.
    private static Vector3[] Strip() => Enumerable.Range(0, 27)
        .SelectMany(i => new[] { new Vector3(i, 0f, 0f), new Vector3(i + 1f, 0f, 0f), new Vector3(i, 1f + (i % 3), 0f) }).ToArray();

    // The first seed triangle is drawn from the hash, which differs a little between platforms; the fixed cuts below only hold where it
    // cannot tip over to the next triangle, so that is checked first (a platform where it could would fail here and not silently).
    private static void AssertFirstSeedIsSafe(int seed, int triangles)
    {
        var place = ChestReveal.Hash(0, seed) * triangles;

        Assert.InRange(place - MathF.Floor(place), 0.05f, 0.95f);
    }

    [Fact]
    public void A_strip_of_triangles_is_cut_into_runs_of_neighbours_the_same_way_every_time()
    {
        AssertFirstSeedIsSafe(0, 27);
        AssertFirstSeedIsSafe(1, 27);
        Assert.Equal([1, 1, 5, 5, 5, 3, 3, 3, 6, 6, 6, 6, 2, 2, 2, 7, 7, 7, 4, 4, 4, 8, 8, 8, 0, 0, 0], ShellSplit.Assign(Strip(), 0));
        Assert.Equal([1, 1, 7, 7, 5, 5, 5, 2, 2, 2, 8, 8, 8, 4, 4, 4, 0, 0, 0, 0, 6, 6, 6, 6, 3, 3, 3], ShellSplit.Assign(Strip(), 1));
    }

    [Fact]
    public void Triangles_on_one_spot_are_shared_out_the_same_way_as_in_the_first_version_when_every_group_but_one_is_empty()
    {
        AssertFirstSeedIsSafe(3, 12);
        var corners = Enumerable.Repeat(new[] { A, B, C }, 12).SelectMany(triangle => triangle).ToArray();

        Assert.Equal("0,1,2,3,4,5,7,8,6,6,6,6", string.Join(",", ShellSplit.Assign(corners, 3)));
    }

    [Fact]
    public void Edges_that_differ_only_in_the_depth_are_not_the_same_edge()
    {
        var back = new Vector3(0f, 0f, 0.5f);

        var edges = ShellSplit.Edges([A, B, D, A + back, D + back, C + back], [0, 1]);

        Assert.Equal(6, edges.Count);
        Assert.All(edges, edge => Assert.Equal(-1, edge.GroupB));
    }
}
