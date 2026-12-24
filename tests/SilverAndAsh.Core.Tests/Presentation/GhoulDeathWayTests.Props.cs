using System.Numerics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

public partial class GhoulDeathWayTests
{
    // How deep in millimetres the body may still lap into a prop: a place is looked for with a few points of the body only,
    // and without air to the stone (the measured most is 47 mm).
    private const float PropMost = 55f;

    [Theory]
    [MemberData(nameof(Deaths))]
    public void Between_low_props_the_body_lies_outside_of_them(GhoulDeathStyle style, bool strong)
    {
        LowProp[] props = [new(Middle + 0.7f, Middle, 0.25f, 0.5f), new(Middle - 0.6f, Middle + 0.6f, 0.25f, 0.5f), new(Middle - 0.6f, Middle - 0.7f, 0.25f, 0.5f)];
        var level = With(props);
        var body = DyingGhoul.Of(strong);
        var untouched = 0f;
        foreach (var (name, motion) in DyingGhoul.MainPoses)
        {
            var play = new GhoulDeathPlay(DyingGhoul.Table, style, strong, body.Pose(motion));
            foreach (var turn in Turns)
            {
                var place = Matrix4x4.CreateScale(strong ? 1.3f : 1f) *
                    Matrix4x4.CreateRotationY(turn * MathF.PI / 180f) * Matrix4x4.CreateTranslation(Middle, 0f, Middle);
                var way = new GhoulDeathWay(level, play, place, BeginsWith(play, place));
                var moved = place * Matrix4x4.CreateTranslation(way.At(GhoulDeathTable.Samples));

                var depth = DepthInProps(body, props, End(play, moved));

                Assert.True(depth <= PropMost, $"{name}, turned by {turn}: {depth:0} mm in a prop.");
                untouched = MathF.Max(untouched, DepthInProps(body, props, End(play, place)));
            }
        }

        Assert.True(untouched > 100f, "Without the way out it would lie in a prop - otherwise this test shows nothing.");
    }

    // The search for a place runs in the tick the ghoul dies: however many solids are near, it asks them only so often.
    [Theory]
    [MemberData(nameof(Deaths))]
    public void Among_many_solids_without_a_free_place_they_are_asked_only_so_often(GhoulDeathStyle style, bool strong)
    {
        LowProp[] props =
        [
            .. from x in Enumerable.Range(-8, 17) from z in Enumerable.Range(-8, 17)
               select new LowProp(Middle + (0.3f * x), Middle + (0.3f * z), 0.03f, 2f),
        ];
        var level = With(props);
        var play = new GhoulDeathPlay(DyingGhoul.Table, style, strong, DyingGhoul.Of(strong).Pose(DyingGhoul.MainPoses[0].Motion));
        var place = Matrix4x4.CreateScale(strong ? 1.3f : 1f) * Matrix4x4.CreateTranslation(Middle, 0f, Middle);

        _ = new GhoulDeathWay(level, play, place, BeginsWith(play, place));

        // A little over the search itself: before it, the points are looked through once for whether it is needed at all.
        Assert.InRange(props.Sum(prop => prop.Asked), 1, GhoulDeathPlace.MostAsks + 50_000);
    }

    // The empty hall with props standing in it.
    private static Level With(IEnumerable<LowProp> props)
    {
        var level = Hall(Stone.Wall);
        return level.WithSolids([.. level.Solids, .. props]);
    }

    // How deep in millimetres the deepest corner of the body lies in a prop.
    private static float DepthInProps(DyingGhoul body, LowProp[] props, Matrix4x4[] toWorld) =>
        toWorld.Select((frame, part) => body.Corners[part].Max(corner =>
            props.Max(prop => prop.Depth(Vector3.Transform(corner, frame))))).Max();
}
