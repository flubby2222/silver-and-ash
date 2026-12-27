using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>Issue #1532: the stone of a model as a body for shots, reckoned from its triangles alone.</summary>
public class DrawnStoneTests
{
    // The faces of a box, each as two triangles that look out of it.
    private static readonly int[] BoxFaces =
    [
        0, 1, 3, 0, 3, 2, 4, 6, 7, 4, 7, 5, 0, 4, 5, 0, 5, 1, 2, 3, 7, 2, 7, 6, 0, 2, 6, 0, 6, 4, 1, 5, 7, 1, 7, 3,
    ];

    // Two boxes that reach into each other: a base 2 m wide and 1 m high, and a shaft 1 m wide from 0.5 m to 3 m.
    private static readonly DrawnStone BaseAndShaft = Stone(
        (new Vector3(-1f, 0f, -1f), new Vector3(1f, 1f, 1f)), (new Vector3(-0.5f, 0.5f, -0.5f), new Vector3(0.5f, 3f, 0.5f)));

    [Theory]
    [InlineData(0f, 0.2f, 0f, true)]
    [InlineData(0f, 0.7f, 0f, true)] // In both boxes at once.
    [InlineData(0f, 2f, 0f, true)]
    [InlineData(0.9f, 0.9f, -0.9f, true)]
    [InlineData(0.9f, 1.1f, -0.9f, false)] // Over the base, beside the shaft.
    [InlineData(0.6f, 2f, 0f, false)]
    [InlineData(0f, 3.1f, 0f, false)]
    [InlineData(0f, -0.1f, 0f, false)]
    [InlineData(1.1f, 0.5f, 0f, false)]
    [InlineData(0f, 0.5f, 1.1f, false)]
    [InlineData(0.5f, 0.8f, 0.5f, true)] // Under an edge of the shaft, in the base.
    public void A_point_lies_in_the_stone_or_not(float x, float y, float z, bool inside)
    {
        Assert.Equal(inside, BaseAndShaft.Contains(new Vector3(x, y, z)));
    }

    [Fact]
    public void Every_point_of_a_fine_grid_lies_where_the_boxes_say()
    {
        // The grid runs along the edges of the boxes and across the diagonals of their faces, where two triangles meet.
        for (var x = -1.25f; x <= 1.25f; x += 0.125f)
        {
            for (var z = -1.25f; z <= 1.25f; z += 0.125f)
            {
                for (var y = 0.0625f; y < 3.5f; y += 0.125f)
                {
                    var (wide, side) = (MathF.Max(MathF.Abs(x), MathF.Abs(z)), new Vector3(x, y, z));
                    if (wide is 1f or 0.5f)
                    {
                        continue; // On a face: neither in nor out.
                    }

                    Assert.True(BaseAndShaft.Contains(side) == ((wide < 1f && y < 1f) || (wide < 0.5f && y < 3f)), $"{side}");
                }
            }
        }
    }

    [Fact]
    public void The_nearest_face_gives_direction_and_distance()
    {
        Assert.Equal(Vector3.UnitX, BaseAndShaft.NormalAt(new Vector3(0.501f, 2f, 0.1f)));
        Assert.Equal(-Vector3.UnitZ, BaseAndShaft.NormalAt(new Vector3(0.1f, 2f, -0.499f)));
        Assert.Equal(Vector3.UnitY, BaseAndShaft.NormalAt(new Vector3(0.8f, 0.999f, 0.1f)));
        Assert.Equal(0.25f, BaseAndShaft.DistanceTo(new Vector3(0.75f, 2f, 0f)), 0.0001f);
        Assert.Equal(0.1f, BaseAndShaft.DistanceTo(new Vector3(0.4f, 2f, 0f)), 0.0001f);

        // Beyond a corner: 0.3 and 0.4 away along the axes.
        Assert.Equal(0.5f, BaseAndShaft.DistanceTo(new Vector3(1.3f, 0.5f, 1.4f)), 0.0001f);
        Assert.Equal((new Vector3(-1f, 0f, -1f), new Vector3(1f, 3f, 1f)), (BaseAndShaft.Min, BaseAndShaft.Max));
    }

    [Fact]
    public void A_turned_and_mirrored_piece_stops_shots_where_its_model_stands()
    {
        // A slab that reaches from the origin 2 m along +X, turned by 30 degrees: no box square to the walls has its shape.
        var stone = Stone((new Vector3(0f, 0f, -0.1f), new Vector3(2f, 1f, 0.1f)));
        var body = new FittedBody(new Vector2(-0.2f), new Vector2(0.2f), 0f, 1f, IsRound: false) { Stone = stone };
        foreach (var mirrored in (bool[])[false, true])
        {
            var model = new FittedModel("slab", new Vector3(5f, 1f, 5f), 30f, FittedModelKind.Stone, body) { IsMirrored = mirrored };
            var solid = FittingSolid.Of(model)!;
            Vector3 Place(float x, float y, float z) => Vector3.Transform(new Vector3(x, y, z), model.Placement);

            Assert.True(solid.Contains(Place(1.9f, 0.5f, 0f)));
            Assert.False(solid.Contains(Place(1.9f, 0.5f, 0.12f)));
            Assert.False(solid.Contains(Place(-0.1f, 0.5f, 0f)));
            Assert.False(solid.HidesAt(Place(1.9f, 0.5f, 0f)));
            Assert.True(solid.HidesAt(Place(-0.1f, 0.5f, 0f)));

            var normal = solid.SideNormal(Place(1f, 0.5f, 0.1001f), Place(1f, 0.5f, 0.0999f))!.Value;
            Assert.True(Vector3.Distance(normal, Place(0f, 0f, 1f) - Place(0f, 0f, 0f)) < 0.001f, $"{normal}");
            Assert.Null(solid.SideNormal(Place(1f, 0.5f, 0.2f), Place(1f, 0.5f, 0.15f)));

            // The rays ask the solid only within its extent: all of the slab has to lie in it, and the body too.
            var extent = solid.Extent!.Value;
            Assert.All((Vector3[])[Place(2f, 0f, 0.1f), Place(2f, 0f, -0.1f), new Vector3(4.8f, 0f, 4.8f), new Vector3(5.2f, 0f, 5.2f)], corner => Assert.True(
                corner.X >= extent.Min.X - 0.001f && corner.X <= extent.Max.X + 0.001f && corner.Z >= extent.Min.Y - 0.001f && corner.Z <= extent.Max.Y + 0.001f));
        }
    }

    [Fact]
    public void A_ray_goes_in_short_steps_near_the_stone_and_nowhere_outside_the_extent()
    {
        var stone = Stone((new Vector3(0f, 0f, -0.01f), new Vector3(1f, 1f, 0.01f)));
        var body = new FittedBody(new Vector2(-0.2f), new Vector2(0.2f), 0f, 1f, IsRound: false);
        var splinter = new FittedModel("splinter", new Vector3(5f, 0f, 5f), 40f, FittedModelKind.Stone, body with { Stone = stone });
        var solid = FittingSolid.Of(splinter)!;
        bool IsNear(float x, float y, float z) => solid.HasThinEdgesNear(Vector3.Transform(new Vector3(x, y, z), splinter.Placement), 0.1f);

        Assert.True(IsNear(0.5f, 0.5f, 0.1f) && IsNear(1.09f, 1.09f, -0.1f));
        Assert.False(IsNear(0.5f, 0.5f, 0.12f) || IsNear(1.11f, 0.5f, 0f) || IsNear(0.5f, 1.11f, 0f));
        Assert.False(FittingSolid.Of(splinter with { Body = body })!.HasThinEdgesNear(splinter.Position, 0.1f));

        var extent = solid.Extent!.Value;
        for (var x = 3f; x < 7f; x += 0.05f)
        {
            for (var z = 3f; z < 7f; z += 0.05f)
            {
                var isInside = x >= extent.Min.X && x <= extent.Max.X && z >= extent.Min.Y && z <= extent.Max.Y;
                Assert.True(isInside || !solid.HasThinEdgesNear(new Vector3(x, 0.5f, z), 0.1f), $"Near at {x}, {z}, outside of its extent.");
            }
        }
    }

    [Fact]
    public void A_stone_without_a_triangle_is_refused()
    {
        Assert.Throws<ArgumentException>(() => new DrawnStone([Vector3.Zero], []));
    }

    private static DrawnStone Stone(params (Vector3 Min, Vector3 Max)[] boxes)
    {
        var corners = new List<Vector3>();
        var indices = new List<int>();
        foreach (var (min, max) in boxes)
        {
            indices.AddRange(BoxFaces.Select(corner => corner + corners.Count));
            for (var corner = 0; corner < 8; corner++)
            {
                corners.Add(new Vector3((corner & 4) == 0 ? min.X : max.X, (corner & 2) == 0 ? min.Y : max.Y, (corner & 1) == 0 ? min.Z : max.Z));
            }
        }

        return new DrawnStone(corners, indices);
    }
}
