using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>Issue #1585: the modelled flames of a room burn on their wicks, each for itself.</summary>
public class FlameMotionTests
{
    private const int Loop = 600;
    private static readonly Vector3 Foot = new(0.3f, 0.4f, -0.2f);

    [Fact]
    public void The_foot_of_a_flame_never_moves_and_its_tip_does()
    {
        var tips = new HashSet<Vector3>();
        for (var tick = 0; tick < Loop; tick++)
        {
            var pose = FlameMotion.At(1, Foot, tick, seed: 5);

            Assert.True(Vector3.Distance(Foot, Vector3.Transform(Foot, pose)) < 0.0001f);
            var tip = Vector3.Transform(Foot + new Vector3(0f, 0.1f, 0f), pose);
            Assert.True(Vector3.Distance(tip, Foot + new Vector3(0f, 0.1f, 0f)) < 0.03f, $"The tip jumps to {tip}.");
            tips.Add(tip);
        }

        Assert.True(tips.Count >= 4, $"Only {tips.Count} poses in {Loop} ticks.");
    }

    [Fact]
    public void Flames_of_one_model_and_of_two_models_do_not_move_together()
    {
        Assert.Contains(Enumerable.Range(0, Loop), tick => FlameMotion.At(0, Foot, tick, 1) != FlameMotion.At(1, Foot, tick, 1));
        Assert.Contains(Enumerable.Range(0, Loop), tick => FlameMotion.At(0, Foot, tick, 1) != FlameMotion.At(0, Foot, tick, 2));
    }

    [Fact]
    public void A_mesh_is_split_into_the_flames_that_do_not_touch_each_with_its_foot()
    {
        // Two flames of two triangles. The two of the first share an edge, but by corners of their own, as a hard edge has.
        Vector3[] positions =
        [
            new(0f, 0f, 0f), new(1f, 0f, 0f), new(0f, 1f, 0f),
            new(1f, 0f, 0f), new(0f, 1f, 0f), new(1f, 2f, 0f),
            new(5f, 3f, 0f), new(5f, 4f, 0f), new(6f, 4f, 0f), new(5f, 5f, 0f),
        ];
        ushort[] indices = [6, 7, 8, 0, 1, 2, 7, 8, 9, 3, 4, 5];

        var flames = FlameMotion.Split(positions, indices);

        Assert.Equal(2, flames.Count);
        Assert.Equal((new Vector3(5f, 3f, 0f), [0, 6]), (flames[0].Foot, flames[0].Triangles.ToArray()), Same);
        Assert.Equal((new Vector3(0.5f, 0f, 0f), [3, 9]), (flames[1].Foot, flames[1].Triangles.ToArray()), Same);

        static bool Same((Vector3 Foot, int[] Triangles) a, (Vector3 Foot, int[] Triangles) b) =>
            Vector3.Distance(a.Foot, b.Foot) < 0.0001f && a.Triangles.SequenceEqual(b.Triangles);
    }
}
