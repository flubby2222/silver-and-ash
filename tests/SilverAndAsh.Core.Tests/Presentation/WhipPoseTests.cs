using System.Numerics;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The whip in the hand (issue #786): its rig, when the strike file is shown, how the lash rolls out and how far it
/// reaches, the loop while charging (issue #983) - checked on the checked-in files, frame by frame as the game draws it. How it
/// sits in the fist and strikes: <see cref="ClubAndWhipInFistTests"/>.
/// </summary>
public class WhipPoseTests
{
    private const float Tolerance = 1e-4f;

    [Fact]
    public void The_whip_is_a_handle_with_a_chain_of_fourteen_links()
    {
        var parts = WhipPose.Parts;

        Assert.Equal(1 + WhipPose.SegmentCount, parts.Count);
        Assert.Equal(new RigPart(WhipPose.Handle, null), parts[0]);
        Assert.Equal(new RigPart("seg01", WhipPose.Handle), parts[1]);
        for (var link = 2; link <= WhipPose.SegmentCount; link++)
        {
            Assert.Equal(new RigPart(WhipPose.Segment(link), WhipPose.Segment(link - 1)), parts[link]);
        }
    }

    [Theory]
    [InlineData("whip_rest.glb")]
    [InlineData("whip_strike.glb")]
    public void Both_whip_files_have_the_parts_of_the_rig(string file)
    {
        var scene = Scene(file);

        Assert.Equal(WhipPose.Parts.Select(part => part.Name), scene.Select(part => part.Name));
    }

    [Fact]
    public void A_swing_shows_the_strike_file_and_throws_the_lash_out_of_its_coil_in_one_piece()
    {
        // The real swing at 60 frames a second. Since issue #1379 the strike file is there for the whole swing, first and last
        // coiled as the loop of the rest file; in between its lash is thrown into the world (WhipLash).
        var drawn = new DrawnHands();
        var shown = PlayedStrikes.Play(WeaponKind.Whip, heldTicks: 1)
            .Select(frame => (Progress: frame.Hands.Swing, drawn.WhipParts(frame.Hands).Picture))
            .ToList();
        Assert.All(shown, step => Assert.Equal(step.Progress < 1f, step.Picture.Strike));
        var swing = shown.Where(step => step.Progress < 1f).ToList();
        var frames = swing.Count;

        Assert.False(swing[0].Picture.InWorld, "In the swing's first frame the lash is still coiled.");
        Assert.False(shown[^1].Picture.InWorld, "A finished swing (progress 1) shows the coil again.");

        // Thrown in one piece: out within the strike (its first quarter), still out after the hold (the hit), back
        // before the swing ends.
        var first = swing.FindIndex(step => step.Picture.InWorld);
        var last = swing.FindLastIndex(step => step.Picture.InWorld);
        Assert.InRange(first, 1, frames);
        Assert.All(swing.Skip(first).Take(last - first + 1), step => Assert.True(step.Picture.InWorld));
        Assert.True(swing[first].Progress < WeaponPose.StrikeEnd, $"Out only at progress {swing[first].Progress:0.000}.");
        Assert.True(swing[last].Progress > WeaponPose.HoldEnd);
        Assert.True(last < frames - 1, "The lash should be back in its coil before the swing ends.");
    }

    [Fact]
    public void At_the_hit_the_lash_lies_straight_and_only_its_first_link_carries_the_shortening_and_the_aim()
    {
        var turns = new Matrix4x4[WhipPose.Parts.Count];
        var aimed = WhipPose.LashTurns(WeaponPose.HoldEnd, new WhipLoop(Sway: 20f, Tension: 1f), turns);

        // Whatever the loop was like at the release, nothing of it is left at the hit.
        Assert.Equal(1f, aimed);
        Assert.Equal(Matrix4x4.Identity, turns[0]);
        AssertNear(Matrix4x4.CreateScale(WhipPose.LashScale) * Matrix4x4.CreateRotationY(Radians(WhipPose.AimYawDegrees)) * Rig.Lift(WhipPose.AimLiftDegrees), turns[1]);
        for (var link = 2; link < turns.Length; link++)
        {
            AssertNear(Matrix4x4.Identity, turns[link]);
        }
    }

    [Fact]
    public void The_lash_rolls_out_from_the_hand_to_the_tip()
    {
        // At the start every joint is curled down the full way, tighter the longer the charge was held (issue #983); half-way
        // to the hit the joints near the hand are straighter than those near the tip.
        var start = new Matrix4x4[WhipPose.Parts.Count];
        WhipPose.LashTurns(0f, default, start);
        AssertNear(Rig.Lift(-WhipPose.CoilCurlDegrees), start[WhipPose.SegmentCount]);
        WhipPose.LashTurns(0f, new WhipLoop(Sway: 0f, Tension: 1f), start);
        AssertNear(Rig.Lift(-(WhipPose.CoilCurlDegrees + WhipPose.TightDegrees)), start[WhipPose.SegmentCount]);

        var half = new Matrix4x4[WhipPose.Parts.Count];
        WhipPose.LashTurns(WeaponPose.HoldEnd / 2f, default, half);
        var bends = Enumerable.Range(2, WhipPose.SegmentCount - 1).Select(link => Bend(half[link])).ToList();

        Assert.True(bends[0] < bends[^1] - 5f, $"Near the hand {bends[0]:0.0} degrees, at the tip {bends[^1]:0.0}.");
        Assert.Equal(bends.Order(), bends);
    }

    [Fact]
    public void On_the_way_back_the_lash_rolls_up_downwards_into_the_coil_it_starts_from()
    {
        // Since issue #1379 the lash no longer sags out of the picture: it is drawn back into the coil, the tip first.
        var end = new Matrix4x4[WhipPose.Parts.Count];
        var start = new Matrix4x4[WhipPose.Parts.Count];
        WhipPose.LashTurns(1f, default, end);
        WhipPose.LashTurns(0f, default, start);

        AssertNear(Rig.Lift(-WhipPose.CoilCurlDegrees), end[WhipPose.SegmentCount]);
        Assert.True(Vector3.TransformNormal(Vector3.UnitZ, end[WhipPose.SegmentCount]).Y < 0f);
        Assert.All(start.Zip(end), pair => AssertNear(pair.First, pair.Second));

        var half = new Matrix4x4[WhipPose.Parts.Count];
        WhipPose.LashTurns(0.65f, default, half);
        var bends = Enumerable.Range(2, WhipPose.SegmentCount - 1).Select(link => Bend(half[link])).ToList();
        Assert.True(bends[0] < bends[^1] - 5f, $"Near the hand {bends[0]:0.0} degrees, at the tip {bends[^1]:0.0}.");
        Assert.Equal(bends.Order(), bends);
    }

    [Fact]
    public void At_the_hit_the_tip_of_the_lash_lies_about_as_far_from_the_eyes_as_the_whip_reaches()
    {
        // The lash laid out straight at the end of the hold, unshrunk.
        var range = Balance.Default.Whip.Range;
        var tip = TipDistance(WeaponPose.HoldEnd);

        Assert.InRange(tip, 0.9f * range, 1.1f * range);
    }

    [Fact]
    public void At_the_hit_the_tip_of_the_lash_lies_on_the_axis_of_the_view()
    {
        // The swing holds the handle across the body to the right; the aim turns the lash towards the crosshair, so the
        // whip is seen to hit what it is aimed at (camera space: +z ahead). The lash laid out straight, unshrunk.
        var tip = TipAt(WeaponPose.HoldEnd);
        var off = MathF.Acos(Vector3.Dot(Vector3.Normalize(tip), Vector3.UnitZ)) * 180f / MathF.PI;

        Assert.True(off < 5f, $"The tip lies {off:0.0} degrees off the view's axis, at {tip}.");
    }

    [Fact]
    public void Everything_drawn_of_the_whip_with_the_weapons_stays_within_reach_of_the_eyes()
    {
        // The whole whip in its coil (also swinging while charging), of the thrown lash only the handle (the lash is drawn in
        // the world's depth). Through every strike at 60 and 240 frames a second, every corner as drawn (issue #1379).
        var drawn = new DrawnHands();
        foreach (var (hands, name) in PlayedStrikes.All(WeaponKind.Whip).Concat(PlayedStrikes.All(WeaponKind.Whip, framesPerTick: 4)))
        {
            var (picture, parts) = drawn.WhipParts(hands);
            var farthest = parts.Take(picture.InWorld ? 1 : parts.Count).Max(part => part.Max(corner => corner.Length()));
            Assert.True(farthest <= WeaponPose.Reach, $"{name}: a corner of the whip lies {farthest:0.0000} m from the eyes.");
        }
    }

    [Fact]
    public void The_near_plane_cuts_the_whip_open_nowhere_within_the_picture()
    {
        // As for the club: the end of the handle may come closer than the near plane, but only beside the picture. The whole
        // whip as drawn through every strike, the thrown lash too (it starts at the handle).
        var drawn = new DrawnHands();
        foreach (var (hands, name) in PlayedStrikes.All(WeaponKind.Whip))
        {
            foreach (var (corners, part) in drawn.WhipParts(hands).Parts.Zip(WhipPose.Parts))
            {
                PlayedStrikes.AssertNotCutOpenWithinThePicture(corners, $"{name}, {part.Name}");
            }
        }
    }

    [Fact]
    public void At_rest_the_loop_hangs_as_in_the_file_and_charging_swings_it_at_the_handle_and_curls_every_other_joint_tighter()
    {
        // Issue #983, version A "Spannen": it replaces the loop whirling round the handle.
        var turns = new Matrix4x4[WhipPose.Parts.Count];
        WhipPose.RestTurns(default, turns);
        Assert.All(turns, turn => AssertNear(Matrix4x4.Identity, turn));

        WhipPose.RestTurns(new WhipLoop(Sway: 12f, Tension: 0.5f), turns);
        AssertNear(Matrix4x4.Identity, turns[0]);
        AssertNear(Matrix4x4.CreateRotationX(Radians(12f)), turns[1]);
        Assert.All(turns.Skip(2), turn => AssertNear(Rig.Lift(-0.5f * WhipPose.TightDegrees), turn));
    }

    [Theory]
    [InlineData(60f)]
    [InlineData(144f)]
    public void Charging_swings_the_loop_and_curls_it_tighter_and_after_the_release_it_hangs_still_again(float framesPerSecond)
    {
        // As HandsMotion does it: the arm draws back over the charge time from balance.json, the loop steps every frame.
        var frame = 1f / framesPerSecond;
        var chargeTime = Balance.Default.Whip.ChargeTime;
        var charge = new WhipCharge();
        var windUp = 0f;
        var widest = 0f;
        for (var step = 1; step * frame <= 0.6f * chargeTime; step++)
        {
            var fraction = step * frame / chargeTime;
            windUp = WeaponPose.WindUpStep(windUp, 0.25f + (0.75f * fraction), frame);
            charge.Step(frame, windUp, charging: true, fraction);
            Assert.Equal(fraction, charge.Loop.Tension, Tolerance);
            widest = MathF.Max(widest, MathF.Abs(charge.Loop.Sway));
        }

        // It swings, as in the accepted probe (issue #983, about 2.3 degrees): the steady pull of the arm alone would hold it
        // 0.8 degrees off (91 * 0.75 / 9^2). And it never flies up over the handle.
        Assert.InRange(widest, 1.5f, 45f);

        // Released: the strike takes the loop over as it is, and the one it returns to starts still.
        var held = charge.Loop;
        charge.Release();
        Assert.Equal(held, charge.Released);
        Assert.Equal(default, charge.Loop);

        // The arm coming back may set it swinging once more, but after two seconds it hangs as in the file, not curled.
        for (var step = 0; step * frame < 2f; step++)
        {
            windUp = WeaponPose.WindUpStep(windUp, 0f, frame);
            charge.Step(frame, windUp, charging: false, 0f);
            Assert.Equal(0f, charge.Loop.Tension);
            Assert.InRange(charge.Loop.Sway, -45f, 45f);
        }

        Assert.InRange(charge.Loop.Sway, -0.5f, 0.5f);
    }

    [Fact]
    public void Turns_for_another_number_of_parts_are_refused()
    {
        var turns = new Matrix4x4[WhipPose.Parts.Count - 1];

        Assert.Throws<ArgumentException>(() => WhipPose.LashTurns(0.5f, default, turns));
        Assert.Throws<ArgumentException>(() => WhipPose.RestTurns(default, turns));
    }

    [Fact]
    public void The_whip_is_scaled_around_the_grip_and_bends_there_like_the_club()
    {
        Assert.Equal(
            Matrix4x4.CreateScale(WhipPose.Scale) * WeaponPose.ClubBend(0.3f, 0.5f),
            WeaponPose.MeleeBend(WeaponKind.Whip, 0.3f, 0.5f));
    }

    // The farthest corner of the lash's last link from the eyes (camera space), the lash laid out straight at progress: unshrunk,
    // against the handle its links turn on, before WhipLash lays it along its curve (ClubAndWhipInFistTests measures that).
    private static float TipDistance(float progress) => TipAt(progress).Length();

    // That corner itself.
    private static Vector3 TipAt(float progress)
    {
        var scene = Scene("whip_strike.glb");
        var rig = new Rig(WhipPose.Parts, scene.Select(part => part.Pivot).ToArray());
        var turns = new Matrix4x4[rig.Count];
        var frames = new Matrix4x4[rig.Count];
        WhipPose.LashTurns(progress, default, turns);
        rig.Pose(turns, WhipPose.LashReference(WeaponPose.SwingCurve(progress), windUp: 0f), frames);
        var tip = WeaponPoseTests.Triangles("whip_strike.glb").Single(part => part.Name == WhipPose.Segment(WhipPose.SegmentCount));
        return tip.Corners.Select(corner => Vector3.Transform(corner, frames[^1])).MaxBy(corner => corner.Length());
    }

    private static IReadOnlyList<GlbPart> Scene(string file) =>
        GlbScene.Read(File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{file}")));

    // How far a turn bends the lash's +z away from straight (degrees).
    private static float Bend(Matrix4x4 turn) =>
        MathF.Acos(Math.Clamp(Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, turn)).Z, -1f, 1f)) * 180f / MathF.PI;

    private static float Radians(float degrees) => degrees * MathF.PI / 180f;

    private static void AssertNear(Matrix4x4 expected, Matrix4x4 actual)
    {
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                Assert.True(
                    MathF.Abs(expected[row, column] - actual[row, column]) < Tolerance,
                    $"Expected {expected}, got {actual}.");
            }
        }
    }
}
