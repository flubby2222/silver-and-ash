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

    // Three rooms round the walls (4, 1) and (4, 2): one on the left, one on the right, one below.
    private static readonly Level Rooms = LevelParser.Parse("""
        #########
        #P..#...#
        #...#...#
        ####.####
        #########
        """);

    private static readonly CellSet Left = new(from x in Enumerable.Range(1, 3) from z in Enumerable.Range(1, 2) select (x, z));
    private static readonly CellSet Right = new(from x in Enumerable.Range(5, 3) from z in Enumerable.Range(1, 2) select (x, z));

    [Fact]
    public void A_layer_lies_only_on_the_stone_of_its_room()
    {
        SurfaceLayer[] wide = [Moss(8f, 4f, 9f), SurfaceLayer.OnWall(SurfaceLayerKind.Soot, new Vector3(8f, 1f, 3f), RoomSide.East, 2f, 3f)];
        var free = SurfaceLayerGrid.Of(Rooms.WithLayers(wide));
        var bound = SurfaceLayerGrid.Of(Rooms.WithLayers(wide.Select(layer => layer.Within(Left))));

        // Unbound it goes through the wall; bound it stays on its floor and in the walls beside it, the same as before there.
        Assert.True(free.HasLayers(5, 1) && free.HasLayers(4, 3) && free.StreaksAt(4, 2).Count > 0);
        foreach (var (x, z) in Cells(bound))
        {
            var beside = Left.Contains(x - 1, z) || Left.Contains(x + 1, z) || Left.Contains(x, z - 1) || Left.Contains(x, z + 1);
            var own = Left.Contains(x, z) || (Rooms[x, z].IsSolid && beside);
            Assert.Equal(own ? free.PatchesAt(x, z) : [], bound.PatchesAt(x, z));
            Assert.Equal(own ? free.StreaksAt(x, z) : [], bound.StreaksAt(x, z));
        }
    }

    [Fact]
    public void A_layer_ends_at_the_open_floor_behind_a_door_of_its_room()
    {
        // The room ends at x = 2; the floor goes on, as it does behind a doorway.
        var room = new CellSet([(1, 1), (2, 1), (1, 2), (2, 2)]);
        var grid = SurfaceLayerGrid.Of(Rooms.WithLayers([Moss(5f, 4f, 9f).Within(room)]));

        Assert.False(Rooms[3, 1].IsSolid);
        Assert.True(grid.HasLayers(2, 1) && grid.HasLayers(2, 2));
        Assert.False(grid.HasLayers(3, 1) || grid.HasLayers(3, 2));
    }

    [Fact]
    public void In_a_wall_between_two_rooms_only_the_near_half_is_of_the_room_of_the_layer()
    {
        var grid = SurfaceLayerGrid.Of(Rooms.WithLayers([Moss(8f, 4f, 9f).Within(Left)]));

        var shared = grid.At(4, 1);
        Assert.Equal((1, 2), (shared.OfRoom, shared.Others));
        Assert.False(shared.IsOfAnother(new Vector2(0.7f, 1f)));
        Assert.True(shared.IsOfAnother(new Vector2(1.3f, 1f)));

        // Where a third room lies below, the nearest of all sides counts.
        var corner = grid.At(4, 2);
        Assert.Equal((1, 2 | 8), (corner.OfRoom, corner.Others));
        Assert.False(corner.IsOfAnother(new Vector2(0.3f, 1.6f)));
        Assert.True(corner.IsOfAnother(new Vector2(0.7f, 1.7f)));

        // A wall that only this room looks at is all its own, and an open cell knows no sides.
        Assert.Equal((2, 0), (grid.At(0, 1).OfRoom, grid.At(0, 1).Others));
        Assert.False(grid.At(0, 1).IsOfAnother(new Vector2(0.1f, 1f)));
        Assert.Equal((0, 0), (grid.At(3, 1).OfRoom, grid.At(3, 1).Others));
    }

    [Theory]
    [InlineData(SurfaceLayerKind.Soot)]
    [InlineData(SurfaceLayerKind.Water)]
    public void A_cell_with_nothing_but_a_streak_has_layers(SurfaceLayerKind kind)
    {
        var grid = SurfaceLayerGrid.Of(Rooms.WithLayers([StreakOnTheSharedWall(kind)]));

        var cells = Cells(grid).Where(cell => grid.StreaksAt(cell.X, cell.Z).Count > 0).ToList();
        Assert.Contains((4, 1), cells);
        Assert.All(cells, cell => Assert.Empty(grid.PatchesAt(cell.X, cell.Z)));
        Assert.Equal(cells, Cells(grid).Where(cell => grid.HasLayers(cell.X, cell.Z)));

        // As many streaks as patches: still something.
        var both = SurfaceLayerGrid.Of(Rooms.WithLayers([StreakOnTheSharedWall(kind), Moss(7f, 3f).Within(Left)]));
        Assert.Equal((1, 1), (both.PatchesAt(4, 1).Count, both.StreaksAt(4, 1).Count));
        Assert.True(both.HasLayers(4, 1));
    }

    [Theory]
    [InlineData(SurfaceLayerKind.Soot)]
    [InlineData(SurfaceLayerKind.Water)]
    public void A_wall_with_nothing_but_a_streak_knows_the_room_of_it(SurfaceLayerKind kind)
    {
        var wall = SurfaceLayerGrid.Of(Rooms.WithLayers([StreakOnTheSharedWall(kind)])).At(4, 1);

        // Without its room the streak would show on the side of the other room too.
        Assert.Equal((1, 2), (wall.OfRoom, wall.Others));
        Assert.False(wall.IsOfAnother(new Vector2(0.7f, 1f)));
        Assert.True(wall.IsOfAnother(new Vector2(1.3f, 1f)));
    }

    // It runs down the wall (4, 1) between the left and the right room, on the left one's side.
    private static SurfaceLayer StreakOnTheSharedWall(SurfaceLayerKind kind) =>
        SurfaceLayer.OnWall(kind, new Vector3(8f, 1f, 3f), RoomSide.East, 2f, 0.8f).Within(Left);

    [Fact]
    public void A_wall_between_two_rooms_with_layers_takes_none()
    {
        var grid = SurfaceLayerGrid.Of(Rooms.WithLayers([Moss(8f, 4f, 4f).Within(Left), Moss(10f, 4f, 4f).Within(Right)]));

        Assert.Equal([0], grid.PatchesAt(3, 1));
        Assert.Equal([1], grid.PatchesAt(5, 1));
        Assert.False(grid.HasLayers(4, 1));
        Assert.Equal([0], grid.PatchesAt(3, 0));
    }

    [Fact]
    public void A_grid_fits_as_long_as_nothing_changes_where_layers_lie()
    {
        // One layer in the left room only, one column there and one in the right room.
        var level = Rooms.WithColumns([new Column(4f, 4f), new Column(14f, 4f)]).WithLayers([Moss(3f, 3f).Within(Left)]);
        var grid = SurfaceLayerGrid.Of(level);

        Assert.True(grid.Fits(level));
        Assert.True(grid.Fits(level.WithColumns([new Column(4f, 4f)])));
        Assert.True(grid.Fits(level.WithCells([(6, 1, Cell.Wall)])));
        Assert.False(grid.Fits(level.WithColumns([new Column(14f, 4f)])));
        Assert.False(grid.Fits(level.WithCells([(2, 2, Cell.Wall)])));
        Assert.False(grid.Fits(level.WithLayers([Moss(3f, 3f, strength: 0.5f).Within(Left)])));
        Assert.False(grid.Fits(level.WithLayers([])));
    }

    [Fact]
    public void Where_a_grid_fits_a_new_one_would_be_the_same()
    {
        // The patch ends just at the edge of its last cells, where what is beside them counts as well.
        var level = Room.WithLayers([Moss(6.5f, 6.5f, 1f), SurfaceLayer.OnWall(SurfaceLayerKind.Water, new Vector3(2f, 3f, 5f), RoomSide.West, 2f, 1f)]);
        var grid = SurfaceLayerGrid.Of(level);
        var changes = Cells(grid).Where(cell => cell != (level.PlayerStartX, level.PlayerStartZ)).Select(cell => level.WithCells([(cell.X, cell.Z, level[cell.X, cell.Z].IsSolid ? Cell.Floor : Cell.Wall)]))
            .Concat(from x in Enumerable.Range(2, 9) from z in Enumerable.Range(2, 9) where !level[x / 2, z / 2].IsSolid select level.WithColumns([new Column(x, z)]))
            .ToList();
        var different = 0;
        foreach (var changed in changes)
        {
            var anew = SurfaceLayerGrid.Of(changed);
            var same = Cells(grid).All(cell => grid.PatchesAt(cell.X, cell.Z).SequenceEqual(anew.PatchesAt(cell.X, cell.Z))
                && grid.StreaksAt(cell.X, cell.Z).SequenceEqual(anew.StreaksAt(cell.X, cell.Z))
                && (!grid.HasLayers(cell.X, cell.Z) || grid.At(cell.X, cell.Z) == anew.At(cell.X, cell.Z)));
            Assert.True(same || !grid.Fits(changed));
            different += same ? 0 : 1;
        }

        // Counter-check: some changes do count, and some are far enough away.
        Assert.True(different > 0 && changes.Exists(grid.Fits));
    }

    [Fact]
    public void The_shader_gets_all_the_bits_in_one_number()
    {
        var packed = new SurfaceLayerGrid.Surroundings(0f, 5, 17, 9, 6).Packed;

        Assert.Equal((5, 17, 9, 6), (packed & 15, (packed >> 4) & 31, (packed >> 9) & 15, packed >> 13));
        Assert.Equal(packed, (int)(float)packed);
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
