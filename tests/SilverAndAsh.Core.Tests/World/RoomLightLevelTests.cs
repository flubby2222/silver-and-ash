using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>The fixed lights as part of a level (issue #1409).</summary>
public class RoomLightLevelTests
{
    private static readonly Level Room = LevelParser.Parse("""
        #####
        #P..#
        #...#
        #####
        """);

    private static readonly RoomLight Torch = new(new Vector3(3f, 2f, 3f), RoomLightKind.Torch);

    [Fact]
    public void A_level_has_no_lights_until_some_are_put_in()
    {
        Assert.Empty(Room.Lights());
        Assert.Equal([Torch], Room.WithLights([Torch]).Lights());
    }

    [Fact]
    public void Every_copy_of_a_level_keeps_its_lights()
    {
        var lit = Room.WithLights([Torch]);
        var copies = new[]
        {
            lit.WithCells([(2, 2, Cell.Wall)]),
            lit.WithWallCutouts([]),
            lit.WithSolids([]),
            lit.WithColumns([new Column(6f, 4f)]),
            lit.WithPortals([]),
            lit.WithStairs([]),
            lit.WithEnemies([], []),
        };

        Assert.All(copies, copy => Assert.Equal([Torch], copy.Lights()));
    }

    [Theory]
    [InlineData(1f, 2f, 3f)]        // in the wall
    [InlineData(2.02f, 2f, 3f)]     // touching it
    [InlineData(3f, -0.5f, 3f)]     // under the floor
    [InlineData(3f, 9f, 3f)]        // over the ceiling
    [InlineData(3f, float.NaN, 3f)]
    public void A_light_must_stand_free_in_an_open_cell(float x, float y, float z) =>
        Assert.Throws<ArgumentException>(() => Room.WithLights([Torch with { Position = new Vector3(x, y, z) }]));

    [Fact]
    public void A_level_holds_no_more_lights_than_the_picture_can_number()
    {
        Assert.Equal(RoomLight.MostPerLevel, Room.WithLights(Enumerable.Repeat(Torch, RoomLight.MostPerLevel)).Lights().Count);
        Assert.Throws<ArgumentException>(() => Room.WithLights(Enumerable.Repeat(Torch, RoomLight.MostPerLevel + 1)));
    }
}
