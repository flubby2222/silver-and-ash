using System.Numerics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Presentation.Coat;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The hunter as a whole figure (issue #948, model of issue #938): assets/models/hunter.glb.</summary>
public class HunterLookTests
{
    private static string ModelPath => RepositoryFiles.Find($"assets/models/{HunterLook.FileName}");

    [Fact]
    public void The_file_has_exactly_the_parts_of_the_look_and_none_moves()
    {
        var parts = GlbScene.Read(File.ReadAllBytes(ModelPath));

        Assert.Equal(HunterLook.Parts.Select(part => part.Name).Order(), parts.Select(part => part.Name).Order());
        Assert.All(HunterLook.Parts, part => Assert.Null(part.Parent));
        Assert.All(parts, part => Assert.Equal(Vector3.Zero, part.Pivot));
    }

    [Fact]
    public void The_figure_stands_on_the_floor_and_is_as_high_as_the_look_says()
    {
        var parts = GlbScene.Read(File.ReadAllBytes(ModelPath));

        Assert.InRange(parts.Min(part => part.PositionMin.Y), -0.01f, 0.03f);
        Assert.InRange(parts.Max(part => part.PositionMax.Y), HunterLook.Height - 0.03f, HunterLook.Height + 0.03f);
    }

    /// <summary>
    /// The pistol in the figure's hand is the game's pistol (assets/models/pistol.glb, issue #1447): the same triangles in
    /// the same size, only moved and turned into the hand.
    /// </summary>
    [Theory]
    [InlineData("barrel")]
    [InlineData("cock")]
    [InlineData("fittings")]
    [InlineData("stock")]
    public void The_figure_holds_the_pistol_of_the_game(string name)
    {
        var held = GlbMeshes.Read(File.ReadAllBytes(ModelPath))[name];
        var pistol = GlbMeshes.Read(File.ReadAllBytes(RepositoryFiles.Find("assets/models/pistol.glb")))[name];

        var expected = EdgeLengths(pistol);
        var actual = EdgeLengths(held);

        Assert.Equal(expected.Length, actual.Length);
        Assert.All(expected.Zip(actual), pair => Assert.Equal(pair.First, pair.Second, 0.0002f));
    }

    /// <summary>The pistol hand lies against the grip and no face of it cuts into the pistol (issue #1447).</summary>
    [Fact]
    public void The_pistol_hand_holds_the_grip_without_cutting_into_the_pistol()
    {
        var parts = GlbMeshes.Read(File.ReadAllBytes(ModelPath));
        var hand = parts["hand_r"];
        var pistol = new[] { "barrel", "cock", "fittings", "stock" }.Select(name => parts[name]).ToArray();

        Assert.Empty(HandZone.Cutting(hand.Corners, hand.Triangles, pistol));
        var closest = hand.Corners.Min(corner => parts["stock"].Corners.Min(other => Vector3.Distance(corner, other)));
        Assert.InRange(closest, 0f, 0.01f);
    }

    private static float[] EdgeLengths(GlbMesh mesh) =>
    [
        .. Enumerable.Range(0, mesh.Triangles.Count)
            .Select(i => Vector3.Distance(
                mesh.Corners[mesh.Triangles[i]], mesh.Corners[mesh.Triangles[(i / 3 * 3) + ((i + 1) % 3)]]))
            .Order(),
    ];
}
