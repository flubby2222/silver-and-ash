using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The club and the whip in the closed fist (issue #1379, the accepted round 9), with the whip's model of issue #984 and its
/// charge of issue #983: every corner as drawn, through real strikes (<see cref="PlayedStrikes"/>).
/// </summary>
public class ClubAndWhipInFistTests
{
    // Where the handle's neck is measured (metres in its file): in front of the silver ring, behind the wrap the lash comes out of.
    private const float NeckZ = 0.306f;

    [Theory]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.Whip)]
    public void A_strike_begins_where_the_weapon_is_ends_where_it_rests_and_jumps_nowhere(WeaponKind kind)
    {
        // The head of the weapon: a point 0.3 m in front of the fist. A thousandth of a swing moves it by millimetres.
        var head = new Vector3(0f, 0f, 0.3f);
        var drawn = kind == WeaponKind.Club ? ClubStrike.Drawn : WhipStrike.Drawn;
        foreach (var windUp in (float[])[0f, 0.25f, 0.5f, 0.75f, 1f])
        {
            var heads = DrawnStrike.Poses(kind, windUp, 1000).Select(pose => Vector3.Transform(head, FistGrip.WeaponInFist(0f) * FistGrip.Hold(pose, 0f).Unit)).ToList();
            var rest = Vector3.Transform(head, FistGrip.WeaponInFist(0f) * FistGrip.Hold(ArmSwing.Lerp(ArmSwing.Rest, drawn, windUp), 0f).Unit);
            var farthest = heads.Zip(heads.Skip(1), Vector3.Distance).Max();

            Assert.True(Vector3.Distance(rest, heads[0]) < 0.0001f, $"{kind}, wind-up {windUp}: the strike begins {Vector3.Distance(rest, heads[0])} m off.");
            Assert.True(Vector3.Distance(rest, heads[^1]) < 0.0001f, $"{kind}, wind-up {windUp}: the strike ends {Vector3.Distance(rest, heads[^1])} m off.");
            Assert.True(farthest < 0.012f, $"{kind}, wind-up {windUp}: the head jumps {farthest:0.0000} m at once.");
        }
    }

    [Theory]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.Whip)]
    public void The_arm_hits_in_the_moment_the_hit_stop_holds_the_picture(WeaponKind kind)
    {
        // The club flies into the hit and is stopped there: nowhere else does its head lose so much speed at once. The whip's
        // wrist stands still at the crack and then jerks back: nowhere else does it gain so much. Measured as in the test above.
        const int steps = 1000;
        var head = new Vector3(0f, 0f, 0.3f);
        foreach (var windUp in (float[])[0f, 0.5f, 1f])
        {
            var heads = DrawnStrike.Poses(kind, windUp, steps).Select(pose => Vector3.Transform(head, FistGrip.WeaponInFist(0f) * FistGrip.Hold(pose, 0f).Unit)).ToList();
            var speeds = heads.Zip(heads.Skip(1), Vector3.Distance).ToList();
            var gains = speeds.Zip(speeds.Skip(1), (before, after) => after - before).ToList();
            var hit = (gains.IndexOf(kind == WeaponKind.Club ? gains.Min() : gains.Max()) + 1) / (float)steps;

            Assert.True(MathF.Abs(hit - HitStop.ImpactShare(kind)) < 0.003f, $"{kind}, wind-up {windUp}: hits at {hit} of the swing, the picture is held at {HitStop.ImpactShare(kind)}.");
        }
    }

    [Fact]
    public void The_whips_loop_goes_from_charging_to_holding_to_the_release_without_a_jump()
    {
        // Issue #983: every link of the coil from frame to frame, a quarter of a tick each, through the charge, the hold and the
        // first moments of the strike until the lash sinks behind the hand, and again when it is back in its coil.
        var drawn = new DrawnHands();
        foreach (var held in PlayedStrikes.Holds(WeaponKind.Whip))
        {
            List<Vector3>? before = null;
            foreach (var (hands, name) in PlayedStrikes.Play(WeaponKind.Whip, held, framesPerTick: 4))
            {
                var (picture, parts) = drawn.WhipParts(hands);
                var links = picture.InWorld ? null : parts.Skip(1).Select(Middle).ToList();
                if (links is not null && before is not null)
                {
                    var farthest = links.Zip(before, Vector3.Distance).Max();
                    Assert.True(farthest < (hands.Swing < 1f ? 0.012f : 0.006f), $"{name}: a link of the loop jumps {farthest:0.0000} m at once.");
                }

                before = links;
            }
        }
    }

    [Fact]
    public void The_lash_leaves_the_handle_never_thinner_than_the_handles_neck()
    {
        // Issue #984: right after the release it was only half as thick (0.52). Now it swells while it is thrown, no more than by half.
        var drawn = new DrawnHands();
        foreach (var (hands, name) in PlayedStrikes.All(WeaponKind.Whip))
        {
            var (picture, parts) = drawn.WhipParts(hands);
            var file = picture.Strike ? "whip_strike.glb" : "whip_rest.glb";
            var thickness = SeenRadius(file, WhipPose.Segment(1), parts[1], z: 0f) / SeenRadius(file, WhipPose.Handle, parts[0], NeckZ);
            Assert.True(thickness is >= 1f and <= 1.6f, $"{name}: at its root the lash is {thickness:0.00} times as thick as the neck.");
        }
    }

    [Fact]
    public void The_whip_never_pierces_the_sleeve_and_its_lash_not_the_fist_either()
    {
        // Rule W7 of the art bible in every frame, coiled as well as thrown: hand and lash share one depth. The handle runs
        // through the closed fist, but not through the sleeve.
        var drawn = new DrawnHands();
        foreach (var (hands, name) in PlayedStrikes.All(WeaponKind.Whip, framesPerTick: 2))
        {
            drawn.Melee(hands);
            var lash = drawn.Held.Skip(1).SelectMany(part => part).ToArray();
            Vector3[] whip = [.. drawn.Held[0], .. lash];
            Assert.True(ClubBendTests.PiercingPairs(lash, drawn.Fist) == 0, $"{name}: the lash pierces the fist.");
            Assert.True(ClubBendTests.PiercingPairs(whip, drawn.Arm.Cuff) == 0, $"{name}: the whip pierces the cuff.");
            Assert.True(ClubBendTests.PiercingPairs(whip, drawn.Arm.Forearm) == 0, $"{name}: the whip pierces the forearm.");
        }
    }

    [Fact]
    public void At_the_hit_the_thrown_lash_ends_beside_the_crosshair_more_than_four_fifths_of_the_whips_range_away()
    {
        // As drawn on its curve (WhipLash): shorter than the reach of the rules, which the lash laid out straight has (WhipPoseTests).
        var drawn = new DrawnHands();
        var range = Balance.Default.Whip.Range;
        var hits = 0;
        foreach (var (hands, name) in PlayedStrikes.All(WeaponKind.Whip, framesPerTick: 4).Where(frame => frame.Hands.Swing is > 0.38f and < 0.42f))
        {
            var tip = drawn.WhipParts(hands).Parts[^1].MaxBy(corner => corner.Length());
            var offAxis = MathF.Acos(tip.Z / tip.Length()) * 180f / MathF.PI;
            Assert.InRange(tip.Length(), 0.8f * range, range);
            Assert.True(offAxis < 5f, $"{name}: the tip lies {offAxis:0.0} degrees beside the crosshair.");
            hits++;
        }

        Assert.True(hits > 0, "No frame shows the hit.");
    }

    private static Vector3 Middle(Vector3[] corners) => corners.Aggregate(Vector3.Zero, (sum, corner) => sum + corner) / corners.Length;

    // How thick a part is seen at z of its file, along which it runs: how far the corners there lie from their middle at most, by
    // their distance from the eye.
    private static float SeenRadius(string file, string part, Vector3[] placed, float z)
    {
        var (_, _, corners, triangles) = WeaponPoseTests.Triangles(file).Single(found => found.Name == part);
        var ring = triangles.Select((index, at) => (corners[index].Z, Placed: placed[at]))
            .Where(corner => MathF.Abs(corner.Z - z) < 0.0025f)
            .Select(corner => corner.Placed)
            .Distinct()
            .ToArray();
        var middle = Middle(ring);
        return ring.Max(corner => Vector3.Distance(corner, middle)) / middle.Length();
    }
}
