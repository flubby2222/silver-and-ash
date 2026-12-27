using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The throwing knives in the hand, in flight and stuck (issue #821; the hand of issue #1459, <see cref="KnifeHandPose"/>):
/// which knives the hand shows, the throw and the reload tick by tick as the game runs them, and rule 30 of the art bible on
/// the checked-in files - no knife runs through the hand, the sleeve or another knife. What the hand does beyond that is in
/// <see cref="KnifeHandTests"/>.
/// <para>
/// Four tests still check the fan of cut-off knives in the sleeve that the hand replaced; the game does not draw it any more.
/// They have no counterpart and wait for the decision in issue #1459: The_knife_in_the_hand_is_cut_off_and_the_whole_one_has_its_grip,
/// The_sleeve_has_a_lid_at_its_hold_point, Behind_the_lid_the_cut_stumps_stand_in_each_other_as_the_art_bible_counts_them,
/// A_fan_one_degree_narrower_than_the_reload_closes_it_lets_the_grips_cut_each_other_in_front_of_the_lid.
/// </para>
/// </summary>
public class ThrowingKnivesPoseTests
{
    private static readonly RangedBalance Knives = Balance.Default.ThrowingKnives;
    private static readonly int CooldownTicks = SimulationClock.SecondsToTicks(Knives.Cooldown);
    private static readonly int ReloadTicks = SimulationClock.SecondsToTicks(Knives.ReloadTime);

    private static readonly Vector3[][] HandKnife = Mesh(ThrowingKnivesPose.HandFile, ThrowingKnivesPose.Knife);
    private static readonly Vector3[][] WholeKnife = Mesh(ThrowingKnivesPose.KnifeFile, ThrowingKnivesPose.Knife);
    private static readonly Vector3[][] Cuff = Mesh(ThrowingKnivesPose.SleeveFile, WeaponPose.Cuff);

    // The cuff's lid: the triangles that face along the sleeve and lie in the plane of the hold point (the file's
    // origin). Only through these a knife may go - that is where the grips end out of sight.
    private static readonly Vector3[][] Lid = [.. Cuff.Where(IsLid)];

    // ---- the files -------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(ThrowingKnivesPose.HandFile)]
    [InlineData(ThrowingKnivesPose.KnifeFile)]
    public void Both_files_have_the_one_part_and_the_blade_of_the_pose(string file)
    {
        var part = Assert.Single(WeaponPoseTests.Triangles(file));

        Assert.Equal(ThrowingKnivesPose.Knife, part.Name);
        Assert.Equal(Vector3.Zero, part.Pivot);
        Assert.Equal(ThrowingKnivesPose.BladeLength * ThrowingKnivesPose.FileScale, part.Corners.Max(corner => corner.Z), 3);
    }

    [Fact]
    public void The_knife_in_the_hand_is_cut_off_and_the_whole_one_has_its_grip()
    {
        static float Back(Vector3[][] mesh) => mesh.SelectMany(triangle => triangle).Min(corner => corner.Z);

        Assert.True(Back(WholeKnife) < Back(HandKnife) - 0.05f, $"whole {Back(WholeKnife)}, hand {Back(HandKnife)}");
        Assert.True(HandKnife.Length < WholeKnife.Length);
    }

    [Fact]
    public void The_sleeve_has_a_lid_at_its_hold_point()
    {
        Assert.NotEmpty(Lid);
        Assert.True(Lid.Length < Cuff.Length / 2, $"{Lid.Length} of {Cuff.Length} triangles count as lid");
    }

    // ---- which knives the hand shows -------------------------------------------------------------------------------

    // Issue #1459: one knife is held between thumb and forefinger as long as there is one, the others stand between the
    // other fingers and move up one after the other.
    [Theory]
    [InlineData(3, true, true, true)]
    [InlineData(2, true, true, false)]
    [InlineData(1, true, false, false)]
    [InlineData(0, false, false, false)]
    public void The_held_knife_is_there_to_the_last_and_the_ones_between_the_fingers_go_one_after_the_other(int rounds, bool held, bool first, bool second)
    {
        var magazine = new Magazine(ThrowingKnivesPose.Count, 1f);
        while (magazine.Rounds > rounds)
        {
            Assert.True(magazine.TryTake());
        }

        var stock = KnifeHandMotion.Stock(magazine, KnifeHandMotion.WaitTicks);

        Assert.Equal(held, stock.Shows(0));
        Assert.Equal(first, stock.Shows(1));
        Assert.Equal(second, stock.Shows(2));
    }

    [Fact]
    public void The_hand_shows_as_many_knives_as_the_magazine_holds_through_three_throws()
    {
        var world = World();
        var shown = new List<int>();
        foreach (var frame in Play(world, throws: 3, reload: false))
        {
            shown.Add(Enumerable.Range(0, ThrowingKnivesPose.Count).Count(frame.Picture.Stock.Shows));
            Assert.Equal(world.Player.Ranged.Magazine.Rounds, shown[^1]);
        }

        Assert.Equal([2, 1, 0], shown.Distinct());
    }

    [Fact]
    public void In_a_reload_the_hand_comes_back_with_all_knives_though_the_magazine_counts_them_at_the_end()
    {
        var world = World();
        var frames = Play(world, throws: 1, reload: true).Where(frame => frame.Reloading).ToList();

        Assert.Equal(ReloadTicks, frames.Count);
        Assert.All(frames, frame => Assert.Equal(frame.Progress >= KnifeHandMotion.RefilledAt ? Knives.MagazineSize : 2, frame.Picture.Stock.Count));
        Assert.Contains(frames, frame => frame.Picture.Stock.Count == 2);
        Assert.Contains(frames, frame => frame.Picture.Stock.Count == Knives.MagazineSize);

        // The knives change while the hand is down out of the picture: every corner of the three lies under its edge.
        var change = frames.First(frame => frame.Picture.Stock.Count == Knives.MagazineSize);
        for (var index = 0; index < ThrowingKnivesPose.Count; index++)
        {
            foreach (var corner in Placed(WholeKnife, change.Picture.Knife(index)).SelectMany(triangle => triangle))
            {
                Assert.True(corner.Y < -corner.Z * WeaponPoseTests.HalfHeight, $"knife {index}: {corner} is in the picture when the knives change");
            }
        }
    }

    // ---- the motion ------------------------------------------------------------------------------------------------

    [Fact]
    public void A_throw_starts_on_its_way_snaps_to_its_height_and_is_over_after_its_ticks()
    {
        // The rows of probe B (issue #1459): the hand turns forward out of the wrist, 18 degrees by tick 2, 40 by tick 7,
        // follows through to 41 at tick 12, and is up again with the next knife at tick 38, a little past its rest (1 degree,
        // not the probe's 9: tipped back that far the spare knife came within 24 pixels of the crosshair).
        Assert.Equal(18f, Throw(2f).ForwardDegrees, 3);
        Assert.Equal(40f, Throw(7f).ForwardDegrees, 3);
        Assert.Equal(41f, Throw(12f).ForwardDegrees, 3);
        Assert.Equal(-1f, Throw(38f).ForwardDegrees, 3);
        Assert.Equal(KnifeHandMotion.Rest, Throw(KnifeHandMotion.WaitTicks));
        Assert.Equal(KnifeHandMotion.Rest, Throw(-1f));

        // Already on its way in the first tick, and the fingers have let go of the knife by the second.
        Assert.True(Throw(1f).ForwardDegrees > 5f, $"{Throw(1f)}");
        Assert.Equal(1f, Throw(2f).Open, 3);

        // At its height the hand is in front of rest, lower and nearer to the middle of the picture, turned forward.
        var height = Throw(7f);
        Assert.Equal(-0.032f, height.Shift.X, 4);
        Assert.Equal(-0.006f, height.Shift.Y, 4);
        Assert.Equal(0.032f, height.Shift.Z, 4);
        Assert.True(height.ForwardDegrees > 30f);
    }

    // The hand at a tick of the wait after a throw, with knives left and no reload.
    private static KnifeHandRow Throw(float tick) => KnifeHandMotion.Posture(2, tick, 0f, 0f);

    [Fact]
    public void After_the_release_the_hand_never_jumps_from_one_tick_to_the_next()
    {
        for (var tick = 1; tick <= KnifeHandMotion.WaitTicks; tick++)
        {
            var (before, now) = (Throw(tick - 1), Throw(tick));

            Assert.True((now.Shift - before.Shift).Length() < 0.04f, $"tick {tick}: the hand moves {(now.Shift - before.Shift).Length()} m");
            Assert.True(MathF.Abs(now.ForwardDegrees - before.ForwardDegrees) < 12f, $"tick {tick}: forward {before.ForwardDegrees} -> {now.ForwardDegrees}");
            Assert.True(MathF.Abs(now.LeftDegrees - before.LeftDegrees) < 8f, $"tick {tick}: left {before.LeftDegrees} -> {now.LeftDegrees}");
            Assert.True(MathF.Abs(now.RollDegrees - before.RollDegrees) < 8f, $"tick {tick}: roll {before.RollDegrees} -> {now.RollDegrees}");
        }
    }

    [Fact]
    public void A_reload_starts_and_ends_at_rest_and_the_fingers_hold_the_new_knife_when_the_hand_comes_up()
    {
        // Not yet shown at its start (the weight of ReloadMotion is 0), at rest at its end, the fingers closed.
        static KnifeHandRow Reload(float progress) => KnifeHandMotion.Posture(3, KnifeHandMotion.WaitTicks, progress, 1f);
        Assert.Equal(KnifeHandMotion.Rest, KnifeHandMotion.Posture(3, KnifeHandMotion.WaitTicks, 0f, 0f));
        var end = Reload(1f);
        Assert.True(end.Shift.Length() < 1e-5f && MathF.Abs(end.ForwardDegrees) < 1e-3f && MathF.Abs(end.LeftDegrees) < 1e-3f && MathF.Abs(end.RollDegrees) < 1e-3f, $"{end}");
        Assert.Equal(0f, end.Open, 3);

        // Down, all three knives are wholly under the picture's edge (the new hand rests lower than the fan and need not go as far).
        var down = KnifeHandPose.Place(KnifeHandTests.HandRig, Reload(KnifeHandMotion.RefilledAt), new KnifeStock(true, 2));
        for (var index = 0; index < ThrowingKnivesPose.Count; index++)
        {
            Assert.All(
                Placed(WholeKnife, down.Knife(index)).SelectMany(triangle => triangle),
                corner => Assert.True(corner.Y < -corner.Z * WeaponPoseTests.HalfHeight, $"knife {index}: {corner} is in the picture"));
        }

        // From the way up on the fingers hold the knife.
        Assert.Equal(0f, Reload(0.34f).Open, 3);
        Assert.Equal(0f, Reload(0.72f).Open, 3);
        Assert.Equal(0f, Reload(0.88f).Open, 3);
    }

    [Fact]
    public void Through_a_reload_of_the_balance_the_hand_never_jumps_from_one_tick_to_the_next()
    {
        var frames = Play(World(), throws: 3, reload: true).Where(frame => frame.Reloading).ToList();

        Assert.Equal(ReloadTicks, frames.Count);
        foreach (var (before, now) in frames.Zip(frames.Skip(1)))
        {
            var moved = (now.Row.Shift - before.Row.Shift).Length();
            Assert.True(moved < 0.06f, $"progress {now.Progress}: the hand moves {moved} m in a tick");

            // The fingers (0 hold, 2 open) close softly around the new knife, also when the knives change.
            Assert.True(MathF.Abs(now.Row.Open - before.Row.Open) < 0.1f, $"progress {now.Progress}: the fingers jump");
        }
    }

    [Fact]
    public void The_knives_have_a_reload_motion()
    {
        Assert.True(ReloadMotion.HasMotion(WeaponKind.ThrowingKnives));
    }

    // ---- rule 30: nothing runs through the sleeve ------------------------------------------------------------------

    [Fact]
    public void At_rest_the_three_knives_stand_as_in_probe_B()
    {
        // The seats of probe B (issue #1452, ergebnis/messer_b.txt): the base of each blade seen from the wrist, and where
        // its tip points, both in the hand's file (+x left, y up, z forward).
        Vector3[] bases = [new(0.10090f, 0.09210f, -0.01407f), new(0.09983f, 0.05434f, 0.11813f), new(0.08685f, 0.00124f, 0.12281f)];
        Vector3[] tips = [new(-0.15720f, -0.22511f, 0.30598f), new(-0.23401f, -0.10708f, -0.32060f), new(-0.17323f, 0.08519f, -0.36297f)];
        var rest = KnifeHandPose.Place(KnifeHandTests.HandRig, KnifeHandMotion.Rest, new KnifeStock(true, 2));
        var wrist = Vector3.Transform(KnifeHandTests.HandRig.Pivots[KnifeHandPose.CuffIndex], WeaponPose.FileToCamera);
        for (var index = 0; index < ThrowingKnivesPose.Count; index++)
        {
            var at = Vector3.Transform(Vector3.Zero, rest.Knife(index));
            var tip = Vector3.TransformNormal(Vector3.UnitZ, rest.Knife(index));

            Assert.True((at - (wrist + Vector3.Transform(bases[index], WeaponPose.FileToCamera))).Length() < 1e-4f, $"knife {index} at {at}");
            Assert.True((tip - Vector3.Transform(tips[index], WeaponPose.FileToCamera)).Length() < 1e-4f, $"knife {index} points to {tip}");
        }

        // The hand itself stands unturned and unmoved, as its file has it.
        Assert.True((rest.Hand.Translation - wrist).Length() < 1e-5f, $"{rest.Hand.Translation}");
        Assert.True((Vector3.TransformNormal(Vector3.UnitZ, rest.Hand) - Vector3.UnitZ).Length() < 1e-5f);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(2)]
    [InlineData(1)]
    public void At_rest_no_knife_runs_through_the_hand_the_sleeve_or_another_knife(int rounds)
    {
        var picture = KnifeHandPose.Place(KnifeHandTests.HandRig, KnifeHandMotion.Rest, new KnifeStock(true, rounds - 1));

        KnifeHandTests.AssertNoKnifeRunsThroughAnything(picture, $"{rounds} knives");
    }

    [Fact]
    public void Through_three_throws_and_the_reload_no_knife_runs_through_the_hand_the_sleeve_or_another_knife()
    {
        var checkedFrames = 0;
        foreach (var frame in Play(World(), throws: 3, reload: true))
        {
            KnifeHandTests.AssertNoKnifeRunsThroughAnything(frame.Picture, frame.ToString());
            checkedFrames++;
        }

        Assert.Equal((3 * CooldownTicks) + ReloadTicks, checkedFrames);
    }

    [Fact]
    public void Behind_the_lid_the_cut_stumps_stand_in_each_other_as_the_art_bible_counts_them()
    {
        // Rule 30 names 108 pairs of triangles at the written file, all behind the lid. The count proves that the check
        // looks at the knives where they really stand - and that the pose is the accepted s12.
        var pairs = new[] { (0, 1), (1, 2), (0, 2) }
            .Select(pair => KnifeAgainstKnife(pair.Item1, pair.Item2, ThrowingKnivesPose.FanRestDegrees, FullSize))
            .ToList();

        Assert.Equal(0, pairs.Sum(pair => pair.InFront));
        Assert.Equal(108, pairs.Sum(pair => pair.Behind));
    }

    [Fact]
    public void A_fan_one_degree_narrower_than_the_reload_closes_it_lets_the_grips_cut_each_other_in_front_of_the_lid()
    {
        // Why the reload closes the fan to 16 and not to the 15 degrees of the motion probe: at 15 the grips of the
        // middle and the left knife touch each other just in front of the lid (rule 30 counts that).
        var (inFront, _) = KnifeAgainstKnife(1, 2, ThrowingKnivesPose.FanClosedDegrees - 1f, FullSize);

        Assert.True(inFront > 0, "One degree narrower the grips should cut each other in front of the lid.");
    }

    [Fact]
    public void The_check_of_rule_30_finds_knives_that_stand_too_deep_in_the_hand()
    {
        // The proof that the check can fail: pushed 3 cm down into the hand, the spare knives cut the palm.
        var rest = KnifeHandPose.Place(KnifeHandTests.HandRig, KnifeHandMotion.Rest, new KnifeStock(true, 2));
        var palm = KnifeHandTests.Drawn(rest).Single(part => part.Name == "hand").Triangles;
        var pairs = Enumerable.Range(1, ThrowingKnivesPose.Count - 1).Sum(index => KnifeHandTests.Cutting(
            KnifeHandTests.Triangles(KnifeHandTests.Knife, KnifeHandPose.Seat(index) * Matrix4x4.CreateTranslation(0f, -0.03f, 0f) * rest.Hand), palm));

        Assert.True(pairs > 0, "Knives pushed into the hand should run through its palm.");
    }

    // ---- within reach, beyond the near plane -----------------------------------------------------------------------

    [Fact]
    public void Through_three_throws_and_the_reload_knives_and_sleeve_stay_within_reach_and_beyond_the_near_plane()
    {
        var shrink = Matrix4x4.CreateScale(WeaponPose.ShrinkTowardsEye);
        foreach (var frame in Play(World(), throws: 3, reload: true))
        {
            // Every part of the hand's file that is drawn, set by its own frame: the palm and the two postures of thumb and
            // forefinger the drawn one lies between, the cuff, the forearm.
            var (from, _, _) = frame.Picture.Grip;
            string[] ofHand = ["hand", $"grip{from}", $"grip{from + 1}"];
            Reaches(KnifeHandPose.CuffIndex, frame.Picture.Hand, ofHand.Contains);
            Reaches(KnifeHandPose.CuffIndex, frame.Picture.Cuff, name => name == WeaponPose.Cuff);
            Reaches(KnifeHandPose.ForearmIndex, frame.Picture.Forearm, name => name == WeaponPose.Forearm);
            for (var index = 0; index < ThrowingKnivesPose.Count; index++)
            {
                if (!frame.Picture.Stock.Shows(index))
                {
                    continue;
                }

                var pose = frame.Picture.Knife(index);
                WeaponPoseTests.AssertWithinReach(ThrowingKnivesPose.KnifeFile, pose, _ => Matrix4x4.Identity);
                var nearest = Placed(WholeKnife, pose * shrink).SelectMany(triangle => triangle).Min(corner => corner.Z);
                Assert.True(nearest > 5f * WeaponPose.NearPlane, $"{frame}: knife {index} comes as near as {nearest} m to the eye's plane");
            }
        }

        // The frames of a picture take corners seen from their part's pivot; the file has them seen from its origin.
        static void Reaches(int pivot, Matrix4x4 frame, Func<string, bool> parts) => WeaponPoseTests.AssertWithinReach(
            KnifeHandPose.HandFile, Matrix4x4.CreateTranslation(-KnifeHandTests.HandRig.Pivots[pivot]) * frame, _ => Matrix4x4.Identity, parts);
    }

    [Fact]
    public void At_rest_all_three_knives_are_in_the_picture()
    {
        // The held knife is covered by the fingers at its tip and shows its grip, the spare ones show their blades: of each
        // knife the base of the blade and the end that stands out of the hand are in the picture.
        var rest = KnifeHandPose.Place(KnifeHandTests.HandRig, KnifeHandMotion.Rest, new KnifeStock(true, 2));
        for (var index = 0; index < ThrowingKnivesPose.Count; index++)
        {
            var pose = rest.Knife(index);
            foreach (var (name, end) in new[]
            {
                ("the tip", new Vector3(0f, 0f, ThrowingKnivesPose.BladeLength * ThrowingKnivesPose.FileScale)),
                ("the base of the blade", Vector3.Zero),
            })
            {
                var seen = Vector3.Transform(end, pose);
                Assert.True(
                    MathF.Abs(seen.X) < seen.Z * WeaponPoseTests.HalfWidth && MathF.Abs(seen.Y) < seen.Z * WeaponPoseTests.HalfHeight,
                    $"{name} of knife {index} at {seen} is outside the picture");
            }
        }
    }

    [Fact]
    public void A_knife_thrown_in_the_very_tick_the_knives_were_drawn_still_shows_its_throw()
    {
        // The game's frame reads the tick's events before the views are updated: the release comes before the first Step.
        var world = World();
        world.Player.Equip(1, WeaponKind.Pistol);
        var hands = new HandsMotion(world.Player.Id);
        Advance(PlayerInput.None with { Shoot = true });
        Assert.Equal(WeaponKind.ThrowingKnives, Assert.Single(world.Events.OfType<ShotFired>()).Weapon);
        Assert.Equal(0f, hands.KnifeTick, 3);

        Advance(PlayerInput.None);
        Assert.Equal(1f, hands.KnifeTick, 3);
        Assert.True(Throw(hands.KnifeTick).ForwardDegrees > 5f);

        // Another weapon in the hand ends it at once: drawn again, the hand comes up with the next knife and throws nothing.
        Advance(PlayerInput.None with { SelectSlot = 1 });
        Assert.Equal(WeaponKind.Pistol, hands.Ranged);
        Advance(PlayerInput.None with { SelectSlot = 0 });
        Assert.Equal(WeaponKind.ThrowingKnives, hands.Ranged);
        Assert.True(hands.KnifeTick >= 27f, $"the throw is shown again at {hands.KnifeTick}");

        void Advance(PlayerInput input)
        {
            world.Tick(input);
            foreach (var gameEvent in world.Events)
            {
                hands.OnEvent(gameEvent);
            }

            hands.Step(SimulationClock.SecondsPerTick, world.Player);
        }
    }

    // ---- the crosshair stays free (issue #849) ---------------------------------------------------------------------

    /// <summary>The crosshair's reach: no part of a knife in the hand comes nearer to the middle of the picture than this (pixels of a 480 pixel high picture).</summary>
    private const float CrosshairClearPixels = 24f;

    [Fact]
    public void At_rest_and_in_the_throw_no_part_of_hand_or_knife_comes_near_the_middle_of_the_picture()
    {
        var pictures = new List<(string Name, KnifeHandPicture Picture)>();
        for (var tick = 0; tick <= KnifeHandMotion.WaitTicks; tick++)
        {
            // The last tick is rest, with all three knives. The held one is the one thrown: it is out of the hand from the
            // tick of the throw until the hand has taken the next; both spare ones are always taken along.
            pictures.Add(($"throw tick {tick}", KnifeHandPose.Place(KnifeHandTests.HandRig, Throw(tick), new KnifeStock(tick >= KnifeHandMotion.NextKnifeAt, 2))));
        }

        pictures.AddRange(Play(World(), throws: 3, reload: false).Select(frame => (frame.ToString(), frame.Picture)));

        foreach (var (name, picture) in pictures)
        {
            foreach (var (part, triangles) in KnifeHandTests.Drawn(picture))
            {
                var near = KnifeHandTests.NearestToMiddle(triangles);
                Assert.True(near >= CrosshairClearPixels, $"{name}: {part} comes to {near:0.0} px of the middle (at least {CrosshairClearPixels} wanted)");
            }
        }
    }

    [Fact]
    public void Every_knife_in_the_hand_is_drawn_smaller_by_the_same_factor_and_the_whole_knife_keeps_its_size()
    {
        // The factor of probe B, the same for the held and the spare knives.
        const float HandScale = 0.4111f;
        Assert.InRange(HandScale, 0.4f, 0.9f);
        var bladeLength = ThrowingKnivesPose.BladeLength * ThrowingKnivesPose.FileScale;
        for (var index = 0; index < ThrowingKnivesPose.Count; index++)
        {
            var pose = KnifeHandPose.Seat(index);
            var along = Vector3.Transform(new Vector3(0f, 0f, bladeLength), pose) - Vector3.Transform(Vector3.Zero, pose);
            Assert.Equal(bladeLength * HandScale, along.Length(), 4);
        }

        // The whole knife (in flight, stuck) is drawn by its own scale, not by the one of the hand.
        var flying = ThrowingKnivesPose.Flying(Vector3.Zero, Vector3.UnitZ, 0f);
        Assert.Equal(ThrowingKnivesPose.ThrownBladeLength, (Vector3.Transform(new Vector3(0f, 0f, bladeLength), flying) - Vector3.Transform(Vector3.Zero, flying)).Length(), 4);
    }

    // ---- in flight and stuck ---------------------------------------------------------------------------------------

    [Fact]
    public void A_flying_knife_has_its_tip_at_the_point_of_the_world_state_whenever_it_points_ahead()
    {
        var point = new Vector3(3f, 1.4f, -2f);
        var direction = Vector3.Normalize(new Vector3(0.3f, -0.1f, 1f));
        var fullTurn = 360f / ThrowingKnivesPose.SpinDegreesPerMetre;
        var tipInFile = new Vector3(0f, 0f, ThrowingKnivesPose.BladeLength * ThrowingKnivesPose.FileScale);

        foreach (var rangeLeft in (float[])[0f, fullTurn, 3f * fullTurn])
        {
            var tip = Vector3.Transform(tipInFile, ThrowingKnivesPose.Flying(point, direction, rangeLeft));
            Assert.True((tip - point).Length() < 1e-3f, $"range left {rangeLeft}: the tip is at {tip}");
        }

        // Half a turn later the handle leads; the knife still turns around the base of its blade, behind the point -
        // one blade as it is drawn out of the hand (issue #831).
        var turned = ThrowingKnivesPose.Flying(point, direction, fullTurn / 2f);
        var basePoint = Vector3.Transform(Vector3.Zero, turned);
        Assert.True((basePoint - (point - (direction * ThrowingKnivesPose.ThrownBladeLength))).Length() < 1e-3f);
        Assert.True(Vector3.Dot(Vector3.Transform(tipInFile, turned) - basePoint, direction) < -0.1f);
    }

    [Fact]
    public void Out_of_the_hand_the_knife_shows_its_broad_side_to_who_looks_along_the_flight()
    {
        // Seen along the flight (+z), the knife is far broader across (x) than a blade on edge would be.
        static float Across(Matrix4x4 pose)
        {
            var corners = WholeKnife.SelectMany(triangle => triangle).Select(corner => Vector3.Transform(corner, pose).X).ToList();
            return corners.Max() - corners.Min();
        }

        var quarterTurn = 90f / ThrowingKnivesPose.SpinDegreesPerMetre;
        Assert.True(Across(ThrowingKnivesPose.Flying(Vector3.Zero, Vector3.UnitZ, 0f)) > 0.02f);
        Assert.True(Across(ThrowingKnivesPose.Flying(Vector3.Zero, Vector3.UnitZ, quarterTurn)) > 0.02f);
        Assert.True(Across(ThrowingKnivesPose.Stuck(Vector3.Zero, Vector3.UnitZ, 0)) > 0.02f);
    }

    [Fact]
    public void A_knife_thrown_in_the_game_turns_tick_by_tick_and_is_drawn_larger_than_in_the_hand()
    {
        // Issue #831: out of the hand a knife is drawn larger than it is (ThrownScale), so it can be found in flight
        // and in the wall; in the hand it keeps the size of the world.
        Assert.InRange(ThrowingKnivesPose.ThrownScale, 1.4f, 1.6f);
        Assert.Equal(ThrowingKnivesPose.BladeLength * ThrowingKnivesPose.ThrownScale, ThrowingKnivesPose.ThrownBladeLength, 5);
        Assert.Equal(ThrowingKnivesPose.StuckDepth * ThrowingKnivesPose.ThrownScale, ThrowingKnivesPose.ThrownStuckDepth, 5);

        var world = World("P\n.\n.\n.\n.\n.\n.\n.\n.\n.\n.");
        world.Tick(PlayerInput.None with { Shoot = true });
        var turns = new List<Vector3>();
        for (var tick = 0; tick < 6; tick++)
        {
            var knife = Assert.Single(world.FlyingKnives);
            var pose = ThrowingKnivesPose.Flying(knife.Position, knife.Direction, knife.RangeLeft);
            var basePoint = Vector3.Transform(Vector3.Zero, pose);
            var tip = Vector3.Transform(new Vector3(0f, 0f, ThrowingKnivesPose.BladeLength * ThrowingKnivesPose.FileScale), pose);

            Assert.Equal(ThrowingKnivesPose.ThrownBladeLength, (tip - basePoint).Length(), 3);
            Assert.True((basePoint - knife.Position).Length() < ThrowingKnivesPose.ThrownBladeLength + 1e-3f);
            turns.Add(Vector3.Normalize(tip - basePoint));
            world.Tick(PlayerInput.None);
        }

        Assert.True(turns.Zip(turns.Skip(1)).All(pair => (pair.First - pair.Second).Length() > 0.3f), string.Join(" ", turns));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void A_stuck_knife_has_part_of_its_blade_in_the_target_and_its_handle_hanging_up_outside(int id)
    {
        var point = new Vector3(2f, 1.2f, 5f);

        // Part of the blade, not all of it: at least 2 cm are in the target, and more than a third of the blade shows.
        // The knife is drawn at its size out of the hand (issue #831), the share of the blade in the target is the same.
        Assert.InRange(ThrowingKnivesPose.StuckDepth, 0.02f, ThrowingKnivesPose.BladeLength * 2f / 3f);
        Assert.InRange(ThrowingKnivesPose.ThrownStuckDepth, 0.02f, ThrowingKnivesPose.ThrownBladeLength * 2f / 3f);
        foreach (var direction in (Vector3[])[Vector3.UnitZ, Vector3.Normalize(new Vector3(1f, -0.2f, 0.4f)), -Vector3.UnitX])
        {
            var pose = ThrowingKnivesPose.Stuck(point, direction, id);
            var corners = WholeKnife.SelectMany(triangle => triangle).Select(corner => Vector3.Transform(corner, pose)).ToList();
            var tip = Vector3.Transform(new Vector3(0f, 0f, ThrowingKnivesPose.BladeLength * ThrowingKnivesPose.FileScale), pose);
            var pommel = corners.MinBy(corner => Vector3.Dot(corner - point, direction));

            // The tip is in the target, StuckDepth along the flight; the base of the blade and the grip are outside.
            Assert.True((tip - (point + (direction * ThrowingKnivesPose.ThrownStuckDepth))).Length() < 1e-3f, $"tip at {tip}");
            Assert.True(corners.Max(corner => Vector3.Dot(corner - point, direction)) < ThrowingKnivesPose.ThrownStuckDepth + 0.005f);
            Assert.True(Vector3.Dot(pommel - point, direction) < -0.08f, $"the pommel is {Vector3.Dot(pommel - point, direction)} m along the flight");

            // The handle hangs higher than a knife that sticks straight would have it.
            var straight = point - (direction * (ThrowingKnivesPose.ThrownBladeLength - ThrowingKnivesPose.ThrownStuckDepth + 0.09f));
            Assert.True(pommel.Y > straight.Y + 0.02f, $"pommel {pommel}, straight {straight}");
        }
    }

    [Fact]
    public void Knives_stuck_side_by_side_hang_to_different_sides()
    {
        static Vector3 Base(int id) => Vector3.Transform(Vector3.Zero, ThrowingKnivesPose.Stuck(Vector3.Zero, Vector3.UnitZ, id));

        Assert.True(Base(0).X * Base(1).X < 0f, $"{Base(0)} and {Base(1)}");
        Assert.Equal(Base(0), Base(2));
    }

    // ---- helpers ---------------------------------------------------------------------------------------------------

    private static GameWorld World(string map = "P\n.\n.\n.\n.\n.\n.\n.\n.")
    {
        var world = new GameWorld(LevelParser.Parse(map), 1, Balance.Default);
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        return world;
    }

    /// <summary>
    /// Plays the game tick by tick as the view follows it: <paramref name="throws"/> throws one cooldown apart, then -
    /// if asked - R and the whole reload.
    /// </summary>
    private static IEnumerable<KnifeHandTests.Frame> Play(GameWorld world, int throws, bool reload) => KnifeHandTests.Play(
        world,
        tick => PlayerInput.None with
        {
            Shoot = tick < throws * CooldownTicks && tick % CooldownTicks == 0,
            Reload = reload && tick == throws * CooldownTicks,
        },
        (throws * CooldownTicks) + (reload ? ReloadTicks : 0));

    // Rule 30 for one frame - no knife through the hand, the sleeve or another knife, over the whole length of the knives,
    // which have no hidden stumps any more - is KnifeHandTests.AssertNoKnifeRunsThroughAnything.

    // The pose of the accepted probe (issue #204): the knives at their full size. Rule 30 counts its pairs of triangles.
    private const float FullSize = 1f;

    private static readonly Dictionary<(int, int, float, float), (int InFront, int Behind)> KnifePairs = [];

    // Pairs of triangles of two knives in the hand that cut each other: in front of the lid and wholly behind it.
    private static (int InFront, int Behind) KnifeAgainstKnife(int index, int other, float fan, float scale)
    {
        lock (KnifePairs)
        {
            if (KnifePairs.TryGetValue((index, other, fan, scale), out var known))
            {
                return known;
            }

            var first = Placed(HandKnife, ThrowingKnivesPose.InSleeve(index, fan, scale));
            var second = Placed(HandKnife, ThrowingKnivesPose.InSleeve(other, fan, scale));
            var (inFront, behind) = (0, 0);
            foreach (var a in first)
            {
                foreach (var b in second)
                {
                    var cuts = CutPoints(a, b).Concat(CutPoints(b, a)).ToList();
                    if (cuts.Count == 0)
                    {
                        continue;
                    }

                    if (cuts.Any(point => !BehindLid(point)))
                    {
                        inFront++;
                    }
                    else
                    {
                        behind++;
                    }
                }
            }

            return KnifePairs[(index, other, fan, scale)] = (inFront, behind);
        }
    }

    private static Vector3[][] Mesh(string file, string partName)
    {
        var part = WeaponPoseTests.Triangles(file).Single(candidate => candidate.Name == partName);
        var triangles = new Vector3[part.Triangles.Length / 3][];
        for (var i = 0; i < triangles.Length; i++)
        {
            triangles[i] = [part.Corners[part.Triangles[3 * i]], part.Corners[part.Triangles[(3 * i) + 1]], part.Corners[part.Triangles[(3 * i) + 2]]];
        }

        return triangles;
    }

    private static bool IsLid(Vector3[] triangle)
    {
        var normal = Vector3.Normalize(Vector3.Cross(triangle[1] - triangle[0], triangle[2] - triangle[0]));
        return MathF.Abs(normal.Z) > 0.9f && triangle.All(corner => MathF.Abs(corner.Z) < 0.01f);
    }

    // The lid is a shallow cone, so "behind it" is not a plane: a point of the sleeve's file space lies behind the lid
    // if the way forward along the sleeve (+z) goes through it.
    private static bool BehindLid(Vector3 point) =>
        Lid.Any(triangle => ClubBendTests.Hit(point, Vector3.UnitZ, triangle) is > 1e-4f);

    private static Vector3[][] Placed(Vector3[][] mesh, Matrix4x4 pose) =>
        [.. mesh.Select(triangle => triangle.Select(corner => Vector3.Transform(corner, pose)).ToArray())];

    // Where the edges of the one triangle go through the other.
    private static IEnumerable<Vector3> CutPoints(Vector3[] edges, Vector3[] triangle)
    {
        for (var i = 0; i < 3; i++)
        {
            var from = edges[i];
            var along = edges[(i + 1) % 3] - from;
            if (ClubBendTests.Hit(from, along, triangle) is { } t and > 1e-4f and < 1f - 1e-4f)
            {
                yield return from + (along * t);
            }
        }
    }
}
