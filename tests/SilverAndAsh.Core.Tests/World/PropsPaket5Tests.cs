using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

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
