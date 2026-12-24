using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Presentation.Coat;

namespace SilverAndAsh.Core.Tests.Presentation.Coat;

/// <summary>What the coat's swing reads from the hunter's model (issue #1135).</summary>
public class CoatShapeTests(HunterCoat coat) : IClassFixture<HunterCoat>
{
    [Fact]
    public void Both_halves_come_left_first_with_their_triangles()
    {
        var left = coat.Parts[CoatShape.LeftHalf];
        var right = coat.Parts[CoatShape.RightHalf];

        Assert.Equal(left.Corners.Count, coat.Shape.LeftCount);
        Assert.Equal(left.Corners.Concat(right.Corners), coat.Shape.Corners);
        Assert.Equal(left.Triangles.Concat(right.Triangles.Select(i => i + left.Corners.Count)), coat.Shape.Triangles);
        Assert.Equal(coat.Shape.Corners.Count, coat.Rig.CornerCount);
    }

    [Fact]
    public void The_parts_of_the_model_are_read_with_whole_triangles()
    {
        Assert.Equal(HunterLook.Parts.Select(part => part.Name).Order(), coat.Parts.Keys.Order());
        Assert.All(coat.Parts.Values, part =>
        {
            Assert.Equal(0, part.Triangles.Count % 3);
            Assert.All(part.Triangles, i => Assert.InRange(i, 0, part.Corners.Count - 1));
        });
    }

    [Fact]
    public void The_legs_are_split_at_the_middle()
    {
        Assert.All(coat.Shape.LeftLeg.Take(coat.Parts["leg_hose"].Corners.Count(c => c.X < 0f)), c => Assert.True(c.X < 0f));
        Assert.Equal(
            coat.Parts["leg_hose"].Corners.Count + coat.Parts["boot_l"].Corners.Count + coat.Parts["boot_r"].Corners.Count,
            coat.Shape.LeftLeg.Count + coat.Shape.RightLeg.Count);
    }

    [Fact]
    public void The_hand_holds_the_coat_where_the_model_already_passes_through_it()
    {
        var zone = HandZone.Corners(
            [.. coat.Shape.Corners], [.. coat.Shape.Triangles],
            new[] { "arm_l", "hand_l", "cuff_-1", "ruffle_-1_0", "ruffle_-1_1", "body" }.Select(name => coat.Parts[name]));

        Assert.NotEmpty(zone);
        Assert.True(coat.Shape.Holding.Count > coat.Parts["arm_l"].Corners.Count + coat.Parts["hand_l"].Corners.Count);
    }

    [Theory]
    [InlineData(CoatShape.LeftHalf)]
    [InlineData("leg_hose")]
    [InlineData("hand_l")]
    public void A_model_without_a_part_the_coat_needs_is_refused(string missing)
    {
        var parts = coat.Parts.Where(part => part.Key != missing).ToDictionary();

        var refused = Assert.Throws<InvalidDataException>(() => CoatShape.From(parts));
        Assert.Contains(missing, refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_file_that_is_no_model_is_refused()
    {
        Assert.Throws<InvalidDataException>(() => GlbMeshes.Read("not a model"u8));
    }
}
