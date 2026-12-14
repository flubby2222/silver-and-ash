using System.Numerics;
using SilverAndAsh.Core.Presentation;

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
}
