using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Photos;

/// <summary>Issue #1403: the clips of the waiting ghouls show the place and the view their descriptions promise.</summary>
public class GhoulCrowdSceneTests
{
    private static GameWorld Build(string name) =>
        MotionScenes.Find(name)!.Build(new PhotoStudio(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")), Balance.Default)).World;

    [Theory]
    [InlineData("ghouls-wait-open", 0f, 1f)]
    [InlineData("ghouls-wait-corner", 1f, 1f)]
    public void The_player_looks_down_at_the_crowd_before_it(string name, float x, float z)
    {
        var forward = Build(name).Player.View.Forward;

        Assert.True(Vector3.Dot(Vector3.Normalize(forward with { Y = 0f }), Vector3.Normalize(new Vector3(x, 0f, z))) > 0.999f, $"looks along {forward}");

        // A ghoul is a metre high and strikes from 1.6 m: some 20 to 30 degrees down show it whole and the ones behind it too.
        Assert.InRange(MathF.Asin(forward.Y) * 180f / MathF.PI, -30f, -20f);
    }

    [Fact]
    public void The_corner_is_one_of_a_closed_room()
    {
        var world = Build("ghouls-wait-corner");
        var level = world.Level;

        Assert.Equal((8, 7), (level.Width, level.Depth));
        Assert.Equal((1, 1), (level.PlayerStartX, level.PlayerStartZ));
        for (var z = 0; z < level.Depth; z++)
        {
            for (var x = 0; x < level.Width; x++)
            {
                Assert.Equal(x is 0 or 7 || z is 0 or 6, level[x, z].IsSolid);
            }
        }

        Assert.Equal(4, world.Ghouls.Count());
    }
}
