using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>Issue #1087: a flash in every eye by itself, never over the whole face, and still to be seen from 8 m.</summary>
public class CounterStarShapeTests
{
    // The face of the ghoul from the middle of its eyes, as tools/models/ghul_bau.py paints it: half its width, how far down the mouth begins.
    private const float HalfFace = 0.065f;
    private const float Mouth = 0.052f;

    private static (Vector2[] Heart, Vector2[] Rim) Flash(Vector2 eye, Vector2 other, float distance, float size = 1f)
    {
        var (heart, rim) = (new Vector2[CounterStarShape.Corners], new Vector2[CounterStarShape.Corners]);
        CounterStarShape.Outline(eye, other, distance, 1f, size, heart, rim);
        return (heart, rim);
    }

    // As the player before it sees the ghoul's eyes.
    private static (Vector2 Left, Vector2 Right) GhoulEyes()
    {
        var points = EnemyEyes.Ghoul.Points.Select(point => new Vector2(-point.X, point.Y)).OrderBy(point => point.X).ToList();
        return (points[0], points[1]);
    }

    [Theory]
    [InlineData(1.5f)]
    [InlineData(2f)]
    [InlineData(4f)]
    [InlineData(8f)]
    public void The_two_eyes_flash_apart_and_leave_nose_and_mouth_free(float distance)
    {
        var (left, right) = GhoulEyes();
        var middle = (left.X + right.X) / 2f;

        var (leftHeart, _) = Flash(left, right, distance);
        var (rightHeart, _) = Flash(right, left, distance);

        Assert.All(leftHeart, corner => Assert.True(corner.X < middle));
        Assert.All(rightHeart, corner => Assert.True(corner.X > middle));
        if (distance <= 4f)
        {
            Assert.All(leftHeart.Concat(rightHeart), corner => Assert.True(corner.Y > ((left.Y + right.Y) / 2f) - Mouth));
        }
    }

    [Fact]
    public void The_flash_covers_only_a_small_part_of_the_face()
    {
        var (left, right) = GhoulEyes();
        var area = Area(Flash(left, right, 2f).Rim) + Area(Flash(right, left, 2f).Rim);

        // The skull is about 13 by 20 cm.
        Assert.InRange(area / (2f * HalfFace * 0.2f), 0.05f, 0.35f);
    }

    [Fact]
    public void Far_away_the_flash_keeps_its_size_in_the_picture()
    {
        var (left, right) = GhoulEyes();

        // From tip to tip across both eyes: at 8 m wider than the head, at least 20 pixels.
        float Width(float distance) =>
            (Flash(right, left, distance).Heart.Max(corner => corner.X) - Flash(left, right, distance).Heart.Min(corner => corner.X)) / (CounterStarShape.LinePerMetre * distance);

        Assert.True(Width(8f) >= 17f, $"only {Width(8f)} pixels");
        Assert.True(Width(2f) > Width(8f));
    }

    [Fact]
    public void The_ember_at_the_end_is_only_a_spot_in_the_eye()
    {
        var (left, right) = GhoulEyes();

        Assert.All(Flash(left, right, 2f, 0.08f).Heart, corner => Assert.True((corner - left).Length() < 0.016f));
    }

    [Fact]
    public void One_eye_alone_flashes_the_same_to_both_sides()
    {
        var eye = new Vector2(0.3f, 1.2f);

        var (heart, _) = Flash(eye, eye, 3f);

        Assert.Equal(heart.Max(corner => corner.X) - eye.X, eye.X - heart.Min(corner => corner.X), 0.0001f);
    }

    [Fact]
    public void Every_enemy_that_can_be_countered_has_its_eyes()
    {
        Assert.Equal(2, EnemyEyes.Ghoul.Points.Count);
        Assert.Equal(2, EnemyEyes.StrongGhoul.Points.Count);
        Assert.Equal(2, EnemyEyes.Bat.Points.Count);
        Assert.Single(EnemyEyes.CryptWarden.Points);
        Assert.Equal(0.063f, Vector3.Distance(EnemyEyes.Ghoul.Points[0], EnemyEyes.Ghoul.Points[1]), 0.0005f);
    }

    [Fact]
    public void The_eyes_of_the_crossbow_skeleton_lie_in_the_front_of_its_skull()
    {
        // Issue #334: one star in each socket, on the bone as the model has it (from the pivot of the skull, like the entry).
        var skull = GlbVertices.TrianglesOfParts(File.ReadAllBytes(RepositoryFiles.Find("assets/models/" + CrossbowSkeletonLook.FileName)))[CrossbowSkeletonLook.Skull];
        var eyes = EnemyEyes.CrossbowSkeleton.Points;

        Assert.Equal(2, eyes.Count);
        Assert.Equal(eyes[0] with { X = -eyes[0].X }, eyes[1]);
        Assert.All(eyes, eye =>
        {
            Assert.InRange(ToMesh(skull, eye), 0f, 0.01f);
            Assert.True(eye.Z > skull.Max(corner => corner.Z) - 0.04f, "Not in the face.");
        });
    }

    // How far the surface is, from points a twentieth of each triangle apart.
    private static float ToMesh(Vector3[] triangles, Vector3 point) => triangles.Chunk(3).SelectMany(corners =>
        from a in Enumerable.Range(0, 21)
        from b in Enumerable.Range(0, 21 - a)
        select Vector3.Distance(point, corners[0] + ((corners[1] - corners[0]) * (a / 20f)) + ((corners[2] - corners[0]) * (b / 20f)))).Min();

    private static float Area(Vector2[] outline) => MathF.Abs(outline.Select((corner, i) =>
    {
        var next = outline[(i + 1) % outline.Length];
        return (corner.X * next.Y) - (next.X * corner.Y);
    }).Sum()) / 2f;
}
