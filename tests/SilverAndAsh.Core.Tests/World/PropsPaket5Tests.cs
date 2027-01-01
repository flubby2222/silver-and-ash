using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>Issue #1544: the candle group and the rubble heap of Props Paket 5.</summary>
public class PropsPaket5Tests
{
    [Fact]
    public void The_candle_group_shines_from_the_same_place_as_in_the_hall_of_Gorm()
    {
        var lines = File.ReadAllLines(RepositoryFiles.Find("assets/rooms/boss/great-hall.fittings"));
        var at = Array.FindIndex(lines, line => line.StartsWith("prop prop_kerzengruppe ", StringComparison.Ordinal));
        var prop = lines[at].Split(' ');
        var light = lines.Skip(at).First(line => line.StartsWith("light candelabrum ", StringComparison.Ordinal)).Split(' ');
        var turns = int.Parse(prop[5], CultureInfo.InvariantCulture) / 90;

        var group = new Prop(PropLibrary.CandleGroup, Number(prop[2]), Number(prop[4]), Number(prop[3]), turns);

        Assert.Equal(RoomLightKind.Candelabrum, group.Light!.Value.Kind);
        Assert.Equal(0f, Vector3.Distance(new Vector3(Number(light[2]), Number(light[3]), Number(light[4])), group.Light.Value.Position), 0.001f);
    }

    // Rule of issue #1544: like the iron ball of a shackle. Through the middle tick by tick as in the empty hall; from where
    // that ends, a shot back at its middle ends on it (on its top: it is wider than the shot is steep).
    [Fact]
    public void A_player_walks_through_the_candle_group_and_a_shot_ends_at_it()
    {
        static List<Vector3> WayThrough(GameWorld world)
        {
            var way = new List<Vector3>();
            var forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };
            Assert.True(RunUntil(world, forward, 2 * SimulationClock.TicksPerSecond, w =>
            {
                way.Add(w.Player.Position);
                return w.Player.Position.Z > 6f;
            }), $"stopped at {world.Player.Position}");
            return way;
        }

        var hall = LevelParser.Parse("..P..\n.....\n.....\n.....\n..D..\n.....");
        var world = new GameWorld(hall.WithProps([new Prop(PropLibrary.CandleGroup, 5f, 5f)]));

        Assert.Equal(WayThrough(new GameWorld(hall)), WayThrough(world));

        var prop = world.Level.Props[0];
        PhotoStudio.Face(world.Player, new Vector3(5f, prop.Top / 2f, 5f));
        var impact = Assert.Single(Run(world, PlayerInput.None with { Shoot = true }, 1).OfType<BulletImpact>());
        Assert.InRange(Vector2.Distance(new Vector2(impact.Point.X, impact.Point.Z), prop.Centre), 0f, prop.Kind.Body.HalfSize.X + 0.001f);
        Assert.InRange(impact.Point.Y, prop.Foot, prop.Top + 0.001f);
    }

    // The bodies are measured on the models, but a box or a circle is not the model: nothing of it may be seen in a wall.
    [Fact]
    public void Neither_piece_reaches_into_a_wall_of_the_test_room()
    {
        var level = LevelParser.Parse(File.ReadAllText(RepositoryFiles.Find("assets/levels/props.txt")));

        foreach (var kind in (PropKind[])[PropLibrary.CandleGroup, PropLibrary.RubbleHeap])
        {
            var piece = Assert.Single(level.Props, prop => prop.Kind == kind);
            var corners = GlbMeshes.Read(File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{PropModels.FileName(kind.Model, broken: false)}")))
                .Values.SelectMany(mesh => mesh.Corners);

            Assert.All(corners, corner =>
            {
                var place = piece.Centre + Prop.Turn(new Vector2(corner.X, corner.Z), piece.Turns);
                Assert.False(level.CellAt(new Vector3(place.X, 0f, place.Y)).IsSolid, $"{kind.Name} reaches into the wall at {place}");
            });
        }
    }

    private static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);
}
