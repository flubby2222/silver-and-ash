using System.Numerics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

public partial class GhoulDeathWayTests
{
    // How deep in millimetres the body may still lap into a prop: a place is looked for with a few points of the body only,
    // and without air to the stone (the measured most is 47 mm).
    private const float PropMost = 55f;

    // No body slides further than 1.2 m to be free. The stronger ghoul finds no quite free place that near between these
    // three in a few falls; what stays in one then, measured at most 101 mm (11 of its 192 falls over PropMost).
    private const float StrongPropMost = 110f;

    // The most a death may ask the solids around it, whatever the code allows itself: the search and the one look before it.
    private const int MostAsked = 550_000;

    [Theory]
    [MemberData(nameof(Deaths))]
    public void Between_low_props_the_body_lies_outside_of_them(GhoulDeathStyle style, bool strong)
    {
        LowProp[] props = [new(Middle + 0.7f, Middle, 0.25f, 0.5f), new(Middle - 0.6f, Middle + 0.6f, 0.25f, 0.5f), new(Middle - 0.6f, Middle - 0.7f, 0.25f, 0.5f)];
        var level = With(props);
        var body = DyingGhoul.Of(strong);
        var untouched = 0f;
        var most = strong ? StrongPropMost : PropMost;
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

                Assert.True(depth <= most, $"{name}, turned by {turn}: {depth:0} mm in a prop.");
                untouched = MathF.Max(untouched, DepthInProps(body, props, End(play, place)));
            }
        }

        Assert.True(untouched > StrongPropMost, "Without the way out it would lie in a prop - otherwise this test shows nothing.");
    }

    // The same with the props a level really has (issue #1007), round ones and boxes, each close beside the ghoul. Not for
    // the stronger ghoul: its points are further apart, and a thing as small as the bucket can stand between them.
    [Fact]
    public void Beside_every_prop_of_the_library_a_ghoul_lies_outside_of_it()
    {
        var body = DyingGhoul.Of(strong: false);
        // Not the rug (issue #1531): it is flatter than what is allowed to lie in a prop, so nothing is left of it to ask.
        Assert.All(PropLibrary.Kinds.Where(kind => kind.Name != "rug"), kind =>
        {
            // Without its outermost centimetres: what lies in there lies too deep.
            const float Most = PropMost / 1000f;
            var core = kind.Body with { HalfSize = kind.Body.HalfSize - new Vector2(Most), Height = kind.Body.Height - Most };
            var x = Middle + kind.Body.HalfSize.X + 0.35f;
            var level = Hall(Stone.Wall).WithProps([new Prop(kind, x, Middle)]);
            var inside = new Prop(kind with { Body = core }, x, Middle);
            bool LiesIn(Matrix4x4[] toWorld) =>
                toWorld.Where((frame, part) => body.Corners[part].Any(corner => inside.Contains(Vector3.Transform(corner, frame)))).Any();

            var untouched = 0;
            foreach (var style in Enum.GetValues<GhoulDeathStyle>())
            {
                var play = new GhoulDeathPlay(DyingGhoul.Table, style, false, body.Pose(DyingGhoul.MainPoses[0].Motion));
                foreach (var turn in Turns)
                {
                    var place = Matrix4x4.CreateRotationY(turn * MathF.PI / 180f) * Matrix4x4.CreateTranslation(Middle, 0f, Middle);
                    var way = new GhoulDeathWay(level, play, place, BeginsWith(play, place));

                    Assert.False(LiesIn(End(play, place * Matrix4x4.CreateTranslation(way.At(GhoulDeathTable.Samples)))), $"{style}, turned by {turn}");
                    untouched += LiesIn(End(play, place)) ? 1 : 0;
                }
            }

            Assert.True(untouched > 0, "Without the way out it would lie in the prop - otherwise this test shows nothing.");
        });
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
        Assert.InRange(props.Sum(prop => prop.Asked), 1, MostAsked);
    }

    // Two tables side by side along the wall and the ghoul between them and the wall: the nearest free place for the whole
    // body is often beyond them, and the body must not slide there through a table top.
    [Theory]
    [MemberData(nameof(Deaths))]
    public void On_its_way_the_body_does_not_pass_through_a_table(GhoulDeathStyle style, bool strong)
    {
        const float Gap = 0.9f;
        var wall = (Size - 1) * Level.CellSize;
        LowProp[] tables = [.. new[] { -0.75f, 0.75f }.Select(x => new LowProp(Middle + x, wall - Gap - 0.385f, 0.75f, 0.78f, 0.385f))];
        var level = With(tables);
        var feet = new Vector3(Middle, 0f, wall - (Gap / 2f));
        var longest = 0f;
        foreach (var (name, motion) in DyingGhoul.MainPoses)
        {
            var play = new GhoulDeathPlay(DyingGhoul.Table, style, strong, DyingGhoul.Of(strong).Pose(motion));
            foreach (var turn in Turns)
            {
                var place = Matrix4x4.CreateScale(strong ? 1.3f : 1f) *
                    Matrix4x4.CreateRotationY(turn * MathF.PI / 180f) * Matrix4x4.CreateTranslation(feet);
                var way = GhoulDeathRoom.WayOut(level, play, _ => place);

                // Every centimetre of the way of the feet, a little above the floor.
                var steps = (int)MathF.Ceiling(way.Length() / 0.01f);
                var deepest = Enumerable.Range(0, steps + 1).Max(step =>
                    tables.Max(table => table.Depth(feet + (way * (step / MathF.Max(steps, 1f))) + new Vector3(0f, 0.1f, 0f))));

                // A way may graze a corner between two places it was looked at.
                Assert.True(deepest <= 60f, $"{name}, turned by {turn}: the way of {way.Length():0.00} m leads {deepest:0} mm into a table.");
                longest = MathF.Max(longest, way.Length());
            }
        }

        Assert.True(longest > Gap, "No body is moved further than the gap is wide - then this test shows nothing.");
    }

    // The wall pushes the body out of it and into something that stood clear of the fall: that is seen too.
    [Fact]
    public void Pushed_out_of_the_wall_into_a_prop_it_is_moved_on()
    {
        var wall = (Size - 1) * Level.CellSize;
        LowProp prop = new(Middle, wall - 1.6f, 0.25f, 0.5f);
        var level = With([prop]);
        var feet = new Vector3(Middle, 0f, wall - 0.5f);

        // One point of the body over the floor, one in the wall: pushed out, the first comes to lie in the prop.
        Vector3[] points = [new(Middle, 0.2f, wall - 1f), new(Middle, 0.2f, wall + 0.6f)];
        Assert.True(prop.Depth(points[0]) == 0f && prop.Depth(points[0] - new Vector3(0f, 0f, 0.61f)) > 100f);

        var way = GhoulDeathRoom.WayOut(level, feet, points);

        Assert.All(points, point =>
        {
            var moved = point + new Vector3(way.X, 0f, way.Y);
            Assert.Equal(0f, prop.Depth(moved));
            Assert.True(moved.Z <= wall + 0.001f, $"Still in the wall at {moved.Z}.");
        });
    }

    // The push out of the wall alone would take the feet through a thin prop behind them: they go round it. The only point
    // of the body is apart from the feet, so what the feet can meet is looked for round them too. The same where no place is
    // quite free, because a second point is stuck in a long prop.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nor_does_the_push_out_of_the_wall_lead_the_feet_through_a_prop(bool stuck)
    {
        var wall = (Size - 1) * Level.CellSize;
        LowProp prop = new(Middle, wall - 0.85f, 0.25f, 0.5f, 0.1f);
        var feet = new Vector3(Middle, 0f, wall - 0.5f);
        LowProp large = new(Middle + 6f, wall - 0.5f, 3f, 0.5f, 2f);
        Vector3[] points = stuck
            ? [new(Middle, 0.2f, wall + 0.6f), new(Middle + 5f, 0.2f, wall - 0.5f)]
            : [new(Middle, 0.2f, wall + 0.6f)];

        var way = GhoulDeathRoom.WayOut(With([prop, large]), feet, points);

        Assert.True(points[0].Z + way.Y <= wall + 0.001f, "Still in the wall.");
        var move = new Vector3(way.X, 0f, way.Y);
        Assert.All(Enumerable.Range(0, 101), step => Assert.Equal(0f, prop.Depth(feet + (move * (step / 100f)) + new Vector3(0f, 0.1f, 0f))));
    }

    // A point this deep in a long prop is free only when the body slides so far.
    [Theory]
    [InlineData(1.0f, true)]
    [InlineData(1.4f, false)]
    public void It_slides_no_further_than_a_good_metre_to_be_free(float deep, bool moved)
    {
        LowProp prop = new(Middle + 1.5f, Middle, 1.5f, 0.5f, 5f);
        var feet = new Vector3(Middle - 0.2f, 0f, Middle);
        Vector3[] points = [new(Middle + deep, 0.2f, Middle)];

        var way = GhoulDeathRoom.WayOut(With([prop]), feet, points);

        Assert.Equal(moved, way != Vector2.Zero);
        Assert.InRange(way.Length(), 0f, 1.2f);
    }

    // One point can be freed, one is too deep in a long prop for any place: the body goes where only that one stays in.
    [Fact]
    public void Where_no_place_is_quite_free_the_fewest_points_stay_in()
    {
        LowProp small = new(Middle + 0.5f, Middle, 0.25f, 0.5f);
        LowProp large = new(Middle + 6f, Middle, 3f, 0.5f);
        var feet = new Vector3(Middle, 0f, Middle);
        Vector3[] points =
        [
            new(Middle + 0.4f, 0.2f, Middle), new(Middle + 0.5f, 0.2f, Middle), new(Middle + 0.6f, 0.2f, Middle),
            new(Middle + 5f, 0.2f, Middle),
        ];

        var way = GhoulDeathRoom.WayOut(With([small, large]), feet, points);

        var move = new Vector3(way.X, 0f, way.Y);
        Assert.All(points[..3], point => Assert.Equal(0f, small.Depth(point + move)));
        Assert.True(large.Depth(points[3] + move) > 100f, "No place is quite free - otherwise this test shows nothing.");
    }

    // Fewer points would stay in if the body slid on into the wall: that is no bargain.
    [Fact]
    public void Where_no_place_is_quite_free_no_point_is_put_into_a_wall_for_it()
    {
        var wall = (Size - 1) * Level.CellSize;
        LowProp bench = new(Middle, wall - 0.9f, 3f, 0.5f, 0.25f);
        LowProp large = new(Middle + 6f, wall - 0.5f, 3f, 0.5f, 2f);
        var feet = new Vector3(Middle, 0f, wall - 0.4f);
        Vector3[] points =
        [
            new(Middle - 0.1f, 0.2f, wall - 0.7f), new(Middle, 0.2f, wall - 0.7f), new(Middle + 0.1f, 0.2f, wall - 0.7f),
            new(Middle, 0.2f, wall - 0.02f), new(Middle + 5f, 0.2f, wall - 0.5f),
        ];
        Assert.All(points[..3], point => Assert.True(bench.Depth(point) > 0f));

        var way = GhoulDeathRoom.WayOut(With([bench, large]), feet, points);

        Assert.All(points, point => Assert.True(point.Z + way.Y <= wall + 0.001f, $"In the wall at {point.Z + way.Y}."));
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
