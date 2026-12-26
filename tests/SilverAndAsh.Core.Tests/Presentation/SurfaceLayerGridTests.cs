using System.Numerics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>Which layers count in which cell, and what stands round it (issue #1545).</summary>
public class SurfaceLayerGridTests
{
    // 5 x 4 cells of floor inside, wall round them; the cell (4, 2) is wall too.
    private static readonly Level Room = LevelParser.Parse("""
        #######
        #P....#
        #...#.#
        #.....#
        #.....#
        #######
        """);

    private static SurfaceLayer Moss(float x, float z, float reach = 1.5f, float strength = 0.8f) =>
        SurfaceLayer.Round(SurfaceLayerKind.Moss, new Vector3(x, 0f, z), reach, strength);

    [Fact]
    public void Without_layers_no_cell_has_any()
    {
        var grid = SurfaceLayerGrid.Of(Room);

        Assert.All(Cells(grid), cell => Assert.Empty(grid.PatchesAt(cell.X, cell.Z).Concat(grid.StreaksAt(cell.X, cell.Z))));
    }

    [Fact]
    public void Where_a_cell_does_not_list_a_layer_it_would_change_nothing()
    {
        SurfaceLayer[] layers =
        [
            Moss(5f, 5f), Moss(3.2f, 8.9f, 2.4f, 1f), SurfaceLayer.Round(SurfaceLayerKind.Earth, new Vector3(9f, 0.5f, 3f), 2f, 1f, 0.4f),
            SurfaceLayer.OnWall(SurfaceLayerKind.Soot, new Vector3(2f, 1f, 5f), RoomSide.West, 2.4f, 1.2f),
            SurfaceLayer.OnWall(SurfaceLayerKind.Soot, new Vector3(6f, 1f, 2f), RoomSide.North, 1.4f, 0.8f, 0.8f),
            SurfaceLayer.OnWall(SurfaceLayerKind.Water, new Vector3(12f, 3f, 7f), RoomSide.East, 3f, 0.9f),
            SurfaceLayer.OnWall(SurfaceLayerKind.Water, new Vector3(7f, 3f, 10f), RoomSide.South, 2f, 1.1f),
            SurfaceLayer.Round(SurfaceLayerKind.Damp, new Vector3(5.9f, 0f, 8.2f), 0.9f, 1f),
        ];
        var grid = SurfaceLayerGrid.Of(Room.WithLayers(layers));
        var listed = 0;
        foreach (var (x, z) in Cells(grid))
        {
            var here = grid.PatchesAt(x, z).Concat(grid.StreaksAt(x, z)).ToHashSet();
            listed += here.Count;
            foreach (var number in Enumerable.Range(0, layers.Length).Where(number => !here.Contains(number)))
            {
                foreach (var point in PointsIn(x, z))
                {
                    Assert.True(Effect(layers[number], point) <= 0f, $"Layer {number} is missing in cell ({x}, {z}) at {point}.");
                }
            }
        }

        // Counter-check: the layers do lie somewhere, and not simply everywhere.
        Assert.InRange(listed, layers.Length, layers.Length * Cells(grid).Count() / 2);
    }

    [Fact]
    public void Too_many_in_one_cell_leave_the_strongest()
    {
        var patches = Enumerable.Range(0, SurfaceLayerGrid.MostPatches + 3).Select(i => Moss(5f, 5f, strength: 0.05f * (i + 1)));
        var streaks = Enumerable.Range(0, SurfaceLayerGrid.MostStreaks + 2)
            .Select(i => SurfaceLayer.OnWall(SurfaceLayerKind.Water, new Vector3(2f, 3f, 5f), RoomSide.West, 2f, 1f, 0.1f * (i + 1)));
        var grid = SurfaceLayerGrid.Of(Room.WithLayers(patches.Concat(streaks)));

        Assert.Equal(Enumerable.Range(3, SurfaceLayerGrid.MostPatches).Reverse(), grid.PatchesAt(2, 2));
        Assert.Equal(Enumerable.Range(SurfaceLayerGrid.MostPatches + 5, SurfaceLayerGrid.MostStreaks).Reverse(), grid.StreaksAt(1, 2));
    }

    [Fact]
    public void Walls_and_columns_round_a_cell_are_known_and_how_far_they_are()
    {
        var grid = SurfaceLayerGrid.Of(Room.WithColumns([new Column(6f, 8f)]));

        Assert.Equal((1 | 4, 0), (grid.At(1, 1).Walls, grid.At(1, 1).Columns));       // the corner toward -x and -z
        Assert.Equal((0, 8), (grid.At(2, 3).Walls, grid.At(2, 3).Columns));           // the column on its corner (+x, +z)
        Assert.Equal(2, grid.At(3, 2).Walls);                                         // the single wall cell toward +x
        var (first, second) = grid.At(1, 1).Near(new Vector2(0.3f, 0.8f));
        Assert.Equal((0.3f, 0.8f), (first, second));
        Assert.Equal(0.5f, grid.At(2, 3).Near(new Vector2(1f, 2f)).First, 0.001f);    // one metre from its middle
        Assert.Equal((9f, 9f), SurfaceLayerGrid.Of(Room).At(2, 3).Near(new Vector2(1f, 1f)));
    }

    [Fact]
    public void A_much_higher_floor_counts_as_a_wall_and_a_step_does_not()
    {
        var step = Cell.Floor with { FloorHeight = SurfaceLayerGrid.WallFromHeight - 0.05f };
        var ledge = Cell.Floor with { FloorHeight = SurfaceLayerGrid.WallFromHeight + 0.05f };
        var grid = SurfaceLayerGrid.Of(Room.WithCells([(2, 3, step), (3, 4, ledge)]));

        Assert.Equal(0, grid.At(1, 3).Walls & 2);
        Assert.Equal(2, grid.At(2, 4).Walls & 2);
        Assert.Equal(0f, grid.At(0, 3).Floor);      // a wall cell stands on the floor beside it
    }

    [Theory]
    [InlineData(0.35f, 0)]
    [InlineData(0.45f, 2)]
    public void The_line_between_a_step_and_a_wall_lies_at_forty_centimetres(float height, int walls)
    {
        var grid = SurfaceLayerGrid.Of(Room.WithCells([(2, 3, Cell.Floor with { FloorHeight = height })]));

        Assert.Equal(walls, grid.At(1, 3).Walls & 2);
    }

    [Fact]
    public void Outside_the_level_there_is_nothing()
    {
        var grid = SurfaceLayerGrid.Of(Room.WithLayers([Moss(2f, 2f, 3f)]));

        Assert.NotEmpty(grid.PatchesAt(0, 0));
        Assert.Empty(grid.PatchesAt(-1, 0));
        Assert.Empty(grid.StreaksAt(0, grid.Depth));
        Assert.Equal(default, grid.At(grid.Width, 0));
    }

    private static IEnumerable<(int X, int Z)> Cells(SurfaceLayerGrid grid) =>
        from z in Enumerable.Range(0, grid.Depth) from x in Enumerable.Range(0, grid.Width) select (x, z);

    private static IEnumerable<Vector3> PointsIn(int x, int z) =>
        from i in Enumerable.Range(0, 9)
        from j in Enumerable.Range(0, 9)
        from y in new[] { 0f, 0.5f, 1.2f, 2f, 2.8f, 3.4f }
        select new Vector3((x + (i / 8f)) * Level.CellSize, y, (z + (j / 8f)) * Level.CellSize);

    // What the layer does at a point with the dots at their most.
    private static float Effect(SurfaceLayer layer, Vector3 point) => SurfaceLayer.IsStreak(layer.Kind)
        ? SurfaceLayerLook.StreakAt(layer, point) is { } value ? SurfaceLayerLook.Darker(value, 1f, SurfaceLayerLook.SootSteps, 0f) : 0f
        : SurfaceLayerLook.Share(layer, point);
}
