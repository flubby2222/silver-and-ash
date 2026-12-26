using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>Moss, earth, soot and water as plain data of a level (issue #1585).</summary>
public class SurfaceLayerTests
{
    private static readonly Level Room = LevelParser.Parse("""
        #####
        #P..#
        #...#
        #####
        """);

    private static readonly SurfaceLayer Moss = SurfaceLayer.Round(SurfaceLayerKind.Moss, new Vector3(8f, 0.5f, 3f), 2f, 0.9f, 0.8f);
    private static readonly SurfaceLayer Soot = SurfaceLayer.OnWall(SurfaceLayerKind.Soot, new Vector3(2f, 3f, 3f), RoomSide.West, 1.5f, 0.6f);

    [Fact]
    public void A_level_has_no_layers_until_some_are_put_in()
    {
        Assert.Empty(Room.Layers());
        Assert.Equal([Moss, Soot], Room.WithLayers([Moss, Soot]).Layers());
    }

    [Fact]
    public void Every_copy_of_a_level_keeps_its_layers()
    {
        var level = Room.WithLayers([Moss, Soot]);
        var copies = new[]
        {
            level.WithCells([(2, 2, Cell.Wall)]),
            level.WithWallCutouts([]),
            level.WithSolids([]),
            level.WithColumns([new Column(6f, 4f)]),
            level.WithPortals([]),
            level.WithStairs([]),
            level.WithProps([]),
            level.WithLights([]),
            level.WithEnemies([], []),
        };

        Assert.All(copies, copy => Assert.Equal([Moss, Soot], copy.Layers()));
    }

    [Fact]
    public void Putting_layers_in_keeps_the_rest_of_the_level()
    {
        var light = new RoomLight(new Vector3(3f, 2f, 3f), RoomLightKind.Torch);
        var hole = new WallCutout(1, 1, RoomSide.West, 0.5f, 1.5f, 0f, 2f);
        var level = Room.WithLights([light]).WithWallCutouts([hole]).WithColumns([new Column(6f, 4f)]).WithLayers([Moss]);

        Assert.Equal([light], level.Lights());
        Assert.Equal([hole], level.WallCutouts);
        Assert.Single(level.Columns);
    }

    [Fact]
    public void A_layer_outside_the_level_is_refused()
    {
        Assert.Throws<ArgumentException>(() => Room.WithLayers([Moss.MovedTo(new Vector3(11f, 0f, 3f), null)]));
        Assert.Throws<ArgumentException>(() => Room.WithLayers([default]));
    }

    [Fact]
    public void A_streak_needs_a_wall_and_a_patch_has_none()
    {
        Assert.Equal(RoomSide.West, Soot.Side);
        Assert.Null(Moss.Side);
        Assert.Throws<ArgumentException>(() => SurfaceLayer.Round(SurfaceLayerKind.Water, Vector3.One, 1f, 1f));
        Assert.Throws<ArgumentException>(() => SurfaceLayer.OnWall(SurfaceLayerKind.Earth, Vector3.One, RoomSide.East, 1f, 1f));
    }

    [Fact]
    public void Damp_lies_round_a_place_and_never_as_a_streak()
    {
        var damp = SurfaceLayer.Round(SurfaceLayerKind.Damp, new Vector3(8f, 0f, 3f), 0.7f, 1f);

        Assert.Null(damp.Side);
        Assert.Equal([damp], Room.WithLayers([damp]).Layers());
        Assert.Throws<ArgumentException>(() => SurfaceLayer.OnWall(SurfaceLayerKind.Damp, Vector3.One, RoomSide.East, 1f, 1f));
    }

    [Theory]
    [InlineData(0f, 1f, 1f)]
    [InlineData(float.NaN, 1f, 1f)]
    [InlineData(1f, 0f, 1f)]
    [InlineData(1f, 1.01f, 1f)]
    [InlineData(1f, float.NaN, 1f)]
    [InlineData(1f, 1f, 0f)]
    public void Numbers_out_of_range_are_refused(float reach, float strength, float thirdNumber)
    {
        Assert.Throws<ArgumentException>(() => SurfaceLayer.Round(SurfaceLayerKind.Moss, Vector3.One, reach, strength, thirdNumber));
        Assert.Throws<ArgumentException>(() => SurfaceLayer.OnWall(SurfaceLayerKind.Soot, Vector3.One, RoomSide.East, reach, thirdNumber, strength));
    }

    [Fact]
    public void A_moved_layer_keeps_everything_but_its_place()
    {
        var soot = Soot.MovedTo(new Vector3(3f, 3f, 2f), RoomSide.North);

        Assert.Equal((RoomSide.North, new Vector3(3f, 3f, 2f)), (soot.Side!.Value, soot.Position));
        Assert.Equal((Soot.Kind, Soot.Reach, Soot.Width, Soot.Strength), (soot.Kind, soot.Reach, soot.Width, soot.Strength));
        Assert.Null(Moss.MovedTo(Vector3.One, RoomSide.North).Side);
    }

    [Fact]
    public void A_layer_keeps_its_room_when_it_is_moved_and_the_same_cells_are_the_same_room()
    {
        var room = new CellSet([(1, 1), (2, 1)]);
        var bound = Moss.Within(room);

        Assert.Null(Moss.Room);
        Assert.Same(room, bound.MovedTo(new Vector3(3f, 0f, 3f), null).Room);
        Assert.Equal(Moss, bound.Within(null));
        Assert.Equal(bound, Moss.Within(new CellSet([(2, 1), (1, 1)])));
        Assert.NotEqual(bound, Moss.Within(new CellSet([(1, 1)])));
        Assert.True(room.Contains(2, 1) && !room.Contains(1, 2));
    }
}
