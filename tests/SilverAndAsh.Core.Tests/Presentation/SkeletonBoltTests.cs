using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The bolt in the hand of the crossbow skeleton and the one it drops (issue #334), without the rest of the figure.</summary>
public class SkeletonBoltTests
{
    private const int Shaft = CrossbowSkeletonBones.Bolt;
    private const int Tip = CrossbowSkeletonBones.BoltTip;
    private const float Floor = 0.5f;

    private static readonly Vector3 Hand = new(0.3f, 1.1f, 0.2f);

    // Where the bolt lies on the crossbow: aimed upwards and to the side.
    private static readonly Quaternion Groove = Quaternion.CreateFromYawPitchRoll(0.4f, -0.6f, 0f);
    private static readonly Vector3 ShaftInGroove = new(0.1f, 1.3f, 0.5f);
    private static readonly Vector3 TipInGroove = ShaftInGroove + Vector3.Transform(CrossbowSkeletonBones.Pivots[Tip] - CrossbowSkeletonBones.Pivots[Shaft], Groove);

    private static BonePlacement[] Figure()
    {
        var bones = Enumerable.Repeat(new BonePlacement(Quaternion.Identity, Vector3.Zero), CrossbowSkeletonBones.Pivots.Count).ToArray();
        bones[CrossbowSkeletonBones.HandLeft] = new BonePlacement(Quaternion.Identity, Hand);
        bones[Shaft] = new BonePlacement(Groove, ShaftInGroove);
        bones[Tip] = new BonePlacement(Groove, TipInGroove);
        return bones;
    }

    private static BonePlacement[] Empty() => Enumerable.Repeat(BonePlacement.Absent, CrossbowSkeletonBones.Pivots.Count).ToArray();

    private static Vector3 Along(BonePlacement part) => Vector3.Transform(Vector3.UnitZ, part.Turn);

    [Fact]
    public void Before_it_reaches_into_the_quiver_there_is_no_bolt_and_none_to_drop()
    {
        var bolt = new SkeletonBolt();
        foreach (var film in new float?[] { null, CrossbowSkeletonActs.BoltInHandAt - 1f })
        {
            var bones = Figure();
            bolt.Place(film, bones, Quaternion.Identity, Vector3.Zero);
            Assert.False(bones[Shaft].IsThere);
            Assert.False(bones[Tip].IsThere);

            bolt.Drop(Floor);
            var world = Empty();
            bolt.Fall(world);
            Assert.False(world[Shaft].IsThere);
        }
    }

    [Fact]
    public void It_leaves_the_quiver_in_the_hand_point_down_and_ends_in_the_groove()
    {
        var bolt = new SkeletonBolt();
        var bones = Figure();
        bolt.Place(CrossbowSkeletonActs.BoltInHandAt, bones, Quaternion.Identity, Vector3.Zero);
        Assert.True(Vector3.Distance(Hand, bones[Shaft].Of(CrossbowBolts.Middle - CrossbowSkeletonBones.Pivots[Shaft])) < 0.03f);
        Assert.True(Vector3.Distance(Hand, bones[Tip].Of(CrossbowBolts.Middle - CrossbowSkeletonBones.Pivots[Tip])) < 0.03f);
        Assert.True(Along(bones[Shaft]).Y < -0.9f, "Its point is down in the quiver.");

        foreach (var film in new[] { CrossbowSkeletonActs.BoltLiesAt - 0.001f, CrossbowSkeletonActs.BoltLiesAt })
        {
            bones = Figure();
            bolt.Place(film, bones, Quaternion.Identity, Vector3.Zero);
            Assert.True(Vector3.Distance(ShaftInGroove, bones[Shaft].Place) < 0.002f);
            Assert.True(Vector3.Distance(TipInGroove, bones[Tip].Place) < 0.002f);
        }
    }

    [Fact]
    public void Dropped_it_falls_in_one_piece_lies_level_and_is_gone_after_a_while()
    {
        var bolt = new SkeletonBolt();
        var place = new Vector3(3f, Floor, 4f);
        bolt.Place(CrossbowSkeletonActs.BoltLiesAt, Figure(), Quaternion.Identity, place);
        bolt.Drop(Floor);

        // From 1.28 m, with 9.81 m/s²: 0.51 s.
        for (var tick = 0; tick < 90; tick++)
        {
            var world = Empty();
            bolt.Fall(world);
            var (shaft, tip) = (world[Shaft], world[Tip]);
            Assert.Equal(ShaftInGroove.X + place.X, shaft.Place.X, 0.0001f);
            Assert.Equal(ShaftInGroove.Z + place.Z, shaft.Place.Z, 0.0001f);
            var tipOnShaft = Vector3.Transform(tip.Place - shaft.Place, Quaternion.Inverse(shaft.Turn));
            Assert.True(Vector3.Distance(CrossbowSkeletonBones.Pivots[Tip] - CrossbowSkeletonBones.Pivots[Shaft], tipOnShaft) < 0.001f, $"tick {tick}: the point has come off");
            Assert.True(Vector3.Distance(Along(shaft), Along(tip)) < 0.001f, $"tick {tick}: the point is bent");
            var fallen = MathF.Min(ShaftInGroove.Y - 0.02f, 9.81f / 2f * tick * tick / 3600f);
            Assert.Equal(ShaftInGroove.Y + Floor - fallen, shaft.Place.Y, 0.001f);
            if (tick > 31)
            {
                Assert.Equal(0f, Along(shaft).Y, 0.001f);
            }
        }

        var after = Empty();
        bolt.Fall(after);
        Assert.False(after[Shaft].IsThere);
        Assert.False(after[Tip].IsThere);
    }

    [Fact]
    public void With_a_new_bolt_in_the_hand_the_dropped_one_is_gone()
    {
        var bolt = new SkeletonBolt();
        bolt.Place(CrossbowSkeletonActs.BoltLiesAt, Figure(), Quaternion.Identity, Vector3.Zero);
        bolt.Drop(0f);

        var world = Figure();
        bolt.Fall(world);
        Assert.Equal(ShaftInGroove, world[Shaft].Place);

        world = Empty();
        bolt.Fall(world);
        Assert.False(world[Shaft].IsThere);
    }
}
