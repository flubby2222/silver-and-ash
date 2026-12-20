using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

public class GhoulPoseTests
{
    private const float Tolerance = 0.0001f;

    [Fact]
    public void Resting_only_the_jaw_hangs_open()
    {
        var angles = AnglesOf(new GhoulMotion(0f, 0f, 0f, 0f));

        Assert.Equal(GhoulPose.JawResting, angles[GhoulPose.Jaw], Tolerance);
        Assert.True(GhoulPose.JawResting < 0f, "The jaw opens downward.");
        Assert.All(angles.Where(pair => pair.Key != GhoulPose.Jaw), pair => Assert.Equal(0f, pair.Value, Tolerance));
    }

    [Fact]
    public void Wound_up_it_rears_up_lifts_its_arms_and_opens_its_mouth_wider()
    {
        var angles = AnglesOf(new GhoulMotion(1f, 0f, 0f, 0f));

        Assert.Equal(GhoulPose.TorsoWoundUp, angles[GhoulPose.Torso], Tolerance);
        Assert.Equal(GhoulPose.HeadWoundUp, angles[GhoulPose.Head], Tolerance);
        Assert.Equal(GhoulPose.JawWoundUp, angles[GhoulPose.Jaw], Tolerance);
        Assert.Equal(GhoulPose.UpperArmLeftWoundUp, angles[GhoulPose.UpperArmLeft], Tolerance);
        Assert.Equal(GhoulPose.UpperArmRightWoundUp, angles[GhoulPose.UpperArmRight], Tolerance);
        Assert.Equal(GhoulPose.ForearmLeftWoundUp, angles[GhoulPose.ForearmLeft], Tolerance);
        Assert.Equal(GhoulPose.ForearmRightWoundUp, angles[GhoulPose.ForearmRight], Tolerance);
        Assert.True(GhoulPose.TorsoWoundUp > 0f && GhoulPose.UpperArmRightWoundUp > 90f, "Rearing up and arms raised high.");
        Assert.True(GhoulPose.JawWoundUp < GhoulPose.JawResting, "The jaw opens further.");
    }

    [Fact]
    public void Halfway_wound_up_is_halfway_between_rest_and_wound_up()
    {
        var rest = AnglesOf(new GhoulMotion(0f, 0f, 0f, 0f));
        var full = AnglesOf(new GhoulMotion(1f, 0f, 0f, 0f));
        var half = AnglesOf(new GhoulMotion(0.5f, 0f, 0f, 0f));

        Assert.All(half, pair => Assert.Equal((rest[pair.Key] + full[pair.Key]) / 2f, pair.Value, Tolerance));
    }

    [Fact]
    public void The_blow_throws_the_torso_down_and_the_arms_forward()
    {
        var angles = AnglesOf(new GhoulMotion(0f, 1f, 0f, 0f));

        Assert.Equal(GhoulPose.TorsoLunge, angles[GhoulPose.Torso], Tolerance);
        Assert.True(angles[GhoulPose.Torso] < 0f);
        Assert.Equal(GhoulPose.UpperArmLunge, angles[GhoulPose.UpperArmLeft], Tolerance);
        Assert.Equal(GhoulPose.UpperArmLunge, angles[GhoulPose.UpperArmRight], Tolerance);
    }

    [Fact]
    public void Crawling_swings_the_arms_in_turn_and_each_leg_with_the_other_arm()
    {
        // The rule changed with the crawl of issue #1293 (hands and toes stay where they land): half a cycle later, each side has the
        // pose the other side had - arms and legs alternate.
        var first = AnglesOf(new GhoulMotion(0f, 0f, 0f, 1f));
        var half = AnglesOf(new GhoulMotion(0f, 0f, MathF.PI, 1f));

        Assert.Equal(first[GhoulPose.UpperArmRight], half[GhoulPose.UpperArmLeft], 5f);
        Assert.Equal(first[GhoulPose.UpperArmLeft], half[GhoulPose.UpperArmRight], 5f);
        Assert.Equal(first[GhoulPose.ThighRight], half[GhoulPose.ThighLeft], 5f);
        Assert.Equal(first[GhoulPose.ShinLeft], half[GhoulPose.ShinRight], 5f);
        Assert.True(MathF.Abs(first[GhoulPose.UpperArmLeft] - first[GhoulPose.UpperArmRight]) > 20f, "The arms are not in the same place.");
    }

    [Fact]
    public void Crawling_raises_the_hips_to_a_good_half_metre_and_the_pose_repeats_every_cycle()
    {
        var model = ModelOfGhoul();
        var hips = Enumerable.Range(0, 72)
            .Select(i => model.Pivots[Part(GhoulPose.ThighLeft)].Y + GhoulPose.Sway(new GhoulMotion(0f, 0f, i * MathF.PI / 36f, 1f)).RootLift)
            .ToList();

        Assert.InRange(hips.Average(), 0.54f, 0.60f);
        Assert.InRange(hips.Min(), 0.52f, 0.60f);
        var one = AnglesOf(new GhoulMotion(0f, 0f, 1.1f, 1f));
        var next = AnglesOf(new GhoulMotion(0f, 0f, 1.1f + (2f * MathF.PI), 1f));
        var before = AnglesOf(new GhoulMotion(0f, 0f, 1.1f - (4f * MathF.PI), 1f));
        Assert.All(one, pair => Assert.Equal(pair.Value, next[pair.Key], 0.01f));
        Assert.All(one, pair => Assert.Equal(pair.Value, before[pair.Key], 0.01f));
    }

    [Fact]
    public void The_elbows_bend_backward_and_the_knees_forward_all_through_the_stride_as_in_the_resting_pose()
    {
        // Issue #1293, the judgement of 2026-12-20: "the elbows bend the wrong way". Of the two solutions of a joint the one of
        // the resting pose is kept - at every step of the cycle and while the crawling comes in.
        var model = ModelOfGhoul();
        var restElbow = BendOfArm(model, new GhoulMotion(0f, 0f, 0f, 0f), 0);
        var restKnee = BendOfLeg(model, new GhoulMotion(0f, 0f, 0f, 0f), 0);
        var minElbow = float.MaxValue;
        var minKnee = float.MaxValue;

        foreach (var crawl in new[] { 0.2f, 0.5f, 0.8f, 1f })
        {
            for (var step = 0; step < 144; step++)
            {
                var motion = new GhoulMotion(0f, 0f, step * MathF.PI / 72f, crawl);
                for (var side = 0; side < 2; side++)
                {
                    var elbow = BendOfArm(model, motion, side) * MathF.Sign(restElbow);
                    var knee = BendOfLeg(model, motion, side) * MathF.Sign(restKnee);
                    Assert.True(elbow > 0f, $"Elbow {side} bends the wrong way ({elbow:0.0} deg) at step {step}, crawl {crawl}.");
                    Assert.True(knee > 0f, $"Knee {side} bends the wrong way ({knee:0.0} deg) at step {step}, crawl {crawl}.");
                    if (crawl == 1f)
                    {
                        minElbow = MathF.Min(minElbow, elbow);
                        minKnee = MathF.Min(minKnee, knee);
                    }
                }
            }
        }

        // Nearly straight support arms look stiff: not less than a few degrees (the design probe: 8 degrees at the least).
        Assert.True(minElbow >= 5f, $"The support arm is nearly straight ({minElbow:0.0} deg).");
        Assert.True(minKnee >= 5f, $"The knee is nearly straight ({minKnee:0.0} deg).");

        // The lower leg runs backward from the knee to the toe, so the angle above cannot tell the two solutions of the knee
        // apart; the turn of the shin against the thigh can: in the resting pose it is 0, in the crawl it only ever goes one way.
        for (var step = 0; step < 144; step++)
        {
            var angles = AnglesOf(new GhoulMotion(0f, 0f, step * MathF.PI / 72f, 1f));
            Assert.True(angles[GhoulPose.ShinLeft] > 0f, $"The left knee turns the wrong way ({angles[GhoulPose.ShinLeft]:0.0} deg) at step {step}.");
            Assert.True(angles[GhoulPose.ShinRight] > 0f, $"The right knee turns the wrong way ({angles[GhoulPose.ShinRight]:0.0} deg) at step {step}.");
        }
    }

    [Fact]
    public void Hands_and_toes_stay_on_the_ground_and_hardly_slide_while_they_carry()
    {
        // The figure moves one stride per cycle; a point on the ground stands still in the world: its place in the figure
        // runs backward by the distance covered. Contacts are the lowest points of hand and toe (GhoulCrawlTable).
        var model = ModelOfGhoul();
        const int steps = 360;
        for (var limb = 0; limb < 4; limb++)
        {
            // Two cycles, so that a stance which spans the seam of the cycle is one run.
            var lowest = float.MaxValue;
            var onGroundSteps = 0;
            var worstSlide = 0f;
            var runStart = float.NaN;
            var runLow = 0f;
            var runHigh = 0f;
            for (var step = 0; step < steps * 2; step++)
            {
                var point = ContactInWorld(model, new GhoulMotion(0f, 0f, step * 2f * MathF.PI / steps, 1f), limb);
                lowest = MathF.Min(lowest, point.Y);
                Assert.True(point.Y > -0.03f, $"Contact {limb} sinks into the ground ({point.Y:0.000} m).");
                if (point.Y < 0.025f)
                {
                    var place = point.Z + (step * GhoulCrawlTable.StrideMetres / steps);
                    runLow = float.IsNaN(runStart) ? place : MathF.Min(runLow, place);
                    runHigh = float.IsNaN(runStart) ? place : MathF.Max(runHigh, place);
                    runStart = 0f;
                    onGroundSteps++;
                    worstSlide = MathF.Max(worstSlide, runHigh - runLow);
                }
                else
                {
                    runStart = float.NaN;
                }
            }

            Assert.True(onGroundSteps > steps / 2, $"Contact {limb} hardly touches the ground (lowest {lowest:0.000} m).");
            Assert.True(worstSlide < (limb < 2 ? 0.1f : 0.8f), $"Contact {limb} slides {worstSlide:0.00} m while it carries.");
        }
    }

    [Fact]
    public void Coming_into_the_gait_and_out_into_the_wind_up_the_pose_never_jumps()
    {
        // The real run, with the speed and the wind-up time of the balance: 30 ticks standing, 90 ticks crawling, then it stops and
        // winds up while the gait fades out (GhoulGait, as the drawing advances it): from tick to tick no part turns by more than
        // the swing of the stride.
        var speed = Balance.Default.Ghoul.Speed;
        var windUpTicks = Balance.Default.Ghoul.WindUpTime * 60f;
        var previous = AnglesOf(new GhoulMotion(0f, 0f, 0f, 0f));
        var worst = 0f;
        var phase = 0f;
        var crawl = 0f;
        for (var tick = 1; tick <= 160; tick++)
        {
            (phase, crawl) = GhoulGait.Advance(phase, crawl, tick is > 30 and <= 120 ? speed : 0f, 1f / 60f);
            var windUp = Math.Clamp((tick - 120) / windUpTicks, 0f, 1f);
            var now = AnglesOf(new GhoulMotion(windUp, 0f, phase, crawl));
            foreach (var pair in now)
            {
                worst = MathF.Max(worst, MathF.Abs(pair.Value - previous[pair.Key]));
            }

            previous = now;
        }

        Assert.True(worst < 50f, $"A part turns by {worst:0.0} degrees in a tick.");
    }

    [Fact]
    public void While_winding_up_the_figure_does_not_sway_and_the_turns_are_the_lifts()
    {
        var motion = new GhoulMotion(1f, 0f, 2f, 0f);
        Assert.Equal(new GhoulSway(0f, 0f, 0f, 0f, 0f, 0f), GhoulPose.Sway(motion));

        var turns = new Matrix4x4[GhoulPose.Parts.Count];
        GhoulPose.Turns(motion, turns);
        var degrees = AnglesOf(motion);
        for (var i = 0; i < turns.Length; i++)
        {
            Assert.Equal(Rig.Lift(degrees[GhoulPose.Parts[i].Name]), turns[i]);
        }
    }

    [Fact]
    public void Crawling_and_winding_up_at_once_the_figure_does_not_sway()
    {
        // The wind-up wins: with the gait still in (a ghoul knocked back while it winds up) the shoulders and head do not turn or roll.
        for (var phase = 0f; phase < 2f * MathF.PI; phase += 0.3f)
        {
            var sway = GhoulPose.Sway(new GhoulMotion(1f, 0f, phase, 1f));
            Assert.Equal(0f, sway.TorsoYaw, Tolerance);
            Assert.Equal(0f, sway.TorsoRoll, Tolerance);
            Assert.Equal(0f, sway.HeadYaw, Tolerance);
            Assert.Equal(0f, sway.HeadRoll, Tolerance);
        }
    }

    [Fact]
    public void Knocked_back_while_it_winds_up_with_the_gait_still_in_the_figure_does_not_rise_or_turn()
    {
        for (var phase = 0f; phase < 2f * MathF.PI; phase += 0.3f)
        {
            var sway = GhoulPose.Sway(new GhoulMotion(1f, 0f, phase, 1f));
            Assert.Equal(0f, sway.RootLift, Tolerance);
            Assert.Equal(0f, sway.RootYaw, Tolerance);
        }
    }

    [Fact]
    public void The_gait_comes_in_over_ten_ticks_and_goes_out_over_twelve_and_the_phase_follows_the_stride()
    {
        var (phase, crawl) = (0f, 0f);
        for (var tick = 1; tick <= 10; tick++)
        {
            (phase, crawl) = GhoulGait.Advance(phase, crawl, Balance.Default.Ghoul.Speed, 1f / 60f);
        }

        Assert.Equal(1f, crawl, Tolerance);
        Assert.Equal(10f / 60f * Balance.Default.Ghoul.Speed / GhoulCrawlTable.StrideMetres * 2f * MathF.PI, phase, Tolerance);

        for (var tick = 1; tick <= 11; tick++)
        {
            (_, crawl) = GhoulGait.Advance(phase, crawl, 0f, 1f / 60f);
        }

        Assert.True(crawl > 0f);
    }

    [Fact]
    public void The_frost_and_the_flames_of_a_crawling_ghoul_sit_on_the_body_as_it_is_posed()
    {
        // The rods of Grave Chill lie in the torso; where the picture carries the same point of the torso (the pose of the part, the
        // sway of the figure), the rod ends must be - from every phase of the cycle. With the crawling left out (as it was) they hang
        // up to 14 cm beside the body.
        var model = ModelOfGhoul();
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\n.\nG"));
        var ghoul = world.Ghouls[0];
        var forward = Vector3.Normalize(ghoul.Facing with { Y = 0f });
        var rest = FrostCore.Of(ghoul)[0];
        Vector3 Own(Vector3 world) => new(0f, world.Y - ghoul.ShownPosition.Y, Vector3.Dot(world - ghoul.ShownPosition, forward));

        var worst = 0f;
        for (var step = 0; step < 72; step++)
        {
            var motion = new GhoulMotion(0f, 0f, step * 2f * MathF.PI / 72f, 1f);
            var frame = FramesOf(model, motion)[Part(GhoulPose.Torso)];
            var rod = FrostCore.Of(ghoul, motion)[0];
            foreach (var (restEnd, end) in new[] { (rest.From, rod.From), (rest.To, rod.To) })
            {
                var carried = Vector3.Transform(Own(restEnd) - model.Pivots[Part(GhoulPose.Torso)], frame);
                worst = MathF.Max(worst, Vector3.Distance(Own(end), carried with { X = 0f }));
            }
        }

        Assert.True(worst < 0.05f, $"A rod end lies {worst:0.000} m from where the torso carries it.");

        // The flames on the legs and arms rise with the hips (the flames on the torso also pitch with it, so only the highest shift is
        // the lift itself); all of them move with the figure.
        var crawling = new GhoulMotion(0f, 0f, 1f, 1f);
        var shifts = FlamePlacement.Of(ghoul, crawling).Zip(FlamePlacement.Of(ghoul), (a, b) => a.Foot.Y - b.Foot.Y).ToList();
        Assert.True(shifts.Max() >= GhoulPose.Sway(crawling).RootLift - 0.01f, "The flames on the legs and arms rise with the hips.");
    }

    // The part that carries each of the sixteen flames of a ghoul, in the order of its table: head, torso, upper arms, forearms (the
    // hands are the ends of the forearms).
    private static readonly string[] FlameParts =
    [
        GhoulPose.Head, GhoulPose.Torso, GhoulPose.Torso, GhoulPose.UpperArmLeft, GhoulPose.UpperArmRight, GhoulPose.Torso,
        GhoulPose.UpperArmLeft, GhoulPose.UpperArmRight, GhoulPose.ForearmLeft, GhoulPose.ForearmRight,
        GhoulPose.ForearmLeft, GhoulPose.ForearmRight, GhoulPose.ForearmLeft, GhoulPose.ForearmRight,
        GhoulPose.Torso, GhoulPose.Torso,
    ];

    [Fact]
    public void Every_flame_and_the_rod_of_the_head_of_a_ghoul_sit_where_their_part_carries_them_in_every_phase()
    {
        // Each flame and each rod of the frost is carried by one part of the body as the picture poses it - side, height and
        // forward - from the same figure the drawing uses. Before, the flames on the arms hung up to 35 cm beside the crawling hands.
        var model = ModelOfGhoul();
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\n.\nG"));
        var ghoul = world.Ghouls[0];
        var forward = Vector3.Normalize(ghoul.Facing with { Y = 0f });
        var right = Vector3.Cross(Vector3.UnitY, forward);
        Vector3 Own(Vector3 point) => new(Vector3.Dot(point - ghoul.ShownPosition, right), point.Y - ghoul.ShownPosition.Y, Vector3.Dot(point - ghoul.ShownPosition, forward));

        var restFlames = FlamePlacement.Of(ghoul).Select(spot => Own(spot.Foot)).ToArray();
        var restRods = FrostCore.Of(ghoul);
        Assert.Equal(FlameParts.Length, restFlames.Length);
        var worst = 0f;
        foreach (var crawl in new[] { 1f, 0.5f })
        {
            for (var step = 0; step < 24; step++)
            {
                var motion = new GhoulMotion(0f, 0f, step * 2f * MathF.PI / 24f, crawl);
                var frames = FramesOf(model, motion);
                var flames = FlamePlacement.Of(ghoul, motion);
                for (var i = 0; i < flames.Count; i++)
                {
                    var part = Part(FlameParts[i]);
                    var carried = Vector3.Transform(restFlames[i] - model.Pivots[part], frames[part]);
                    worst = MathF.Max(worst, Vector3.Distance(Own(flames[i].Foot), carried));
                }

                var rods = FrostCore.Of(ghoul, motion);
                foreach (var (index, name) in new[] { (0, GhoulPose.Torso), (1, GhoulPose.Head) })
                {
                    var part = Part(name);
                    foreach (var (restEnd, end) in new[] { (restRods[index].From, rods[index].From), (restRods[index].To, rods[index].To) })
                    {
                        worst = MathF.Max(worst, Vector3.Distance(Own(end), Vector3.Transform(Own(restEnd) - model.Pivots[part], frames[part])));
                    }
                }
            }
        }

        Assert.True(worst < 0.01f, $"A flame or rod lies {worst:0.000} m from where its part carries it.");
    }

    [Fact]
    public void The_pivots_the_flames_are_carried_around_are_those_of_the_model_file_and_the_parts_have_their_places()
    {
        var model = ModelOfGhoul();

        for (var i = 0; i < GhoulPose.Parts.Count; i++)
        {
            Assert.True(Vector3.Distance(model.Pivots[i], GhoulBody.RestPivots[i]) < 0.005f, $"{GhoulPose.Parts[i].Name}: {model.Pivots[i]} in the file, {GhoulBody.RestPivots[i]} in the code");
        }

        Assert.Equal(GhoulPose.Torso, GhoulPose.Parts[GhoulBody.Torso].Name);
        Assert.Equal(GhoulPose.Head, GhoulPose.Parts[GhoulBody.Head].Name);
        Assert.Equal(GhoulPose.UpperArmLeft, GhoulPose.Parts[GhoulBody.UpperArmLeft].Name);
        Assert.Equal(GhoulPose.ForearmLeft, GhoulPose.Parts[GhoulBody.ForearmLeft].Name);
        Assert.Equal(GhoulPose.UpperArmRight, GhoulPose.Parts[GhoulBody.UpperArmRight].Name);
        Assert.Equal(GhoulPose.ForearmRight, GhoulPose.Parts[GhoulBody.ForearmRight].Name);
    }

    [Fact]
    public void Crawling_pairs_each_leg_with_the_opposite_arm()
    {
        // The diagonal gait: the left arm swings in step with the right leg, not with the left one (the other test only says that the
        // sides take turns). Compared over a whole cycle by how well the lifts of two parts follow each other.
        var samples = Enumerable.Range(0, 72).Select(i => AnglesOf(new GhoulMotion(0f, 0f, i * MathF.PI / 36f, 1f))).ToList();

        float Follow(string a, string b)
        {
            var x = samples.Select(s => s[a]).ToArray();
            var y = samples.Select(s => s[b]).ToArray();
            var mx = x.Average();
            var my = y.Average();
            return x.Zip(y, (p, q) => (p - mx) * (q - my)).Sum() / MathF.Sqrt(x.Sum(p => (p - mx) * (p - mx)) * y.Sum(q => (q - my) * (q - my)));
        }

        Assert.True(Follow(GhoulPose.UpperArmLeft, GhoulPose.ThighRight) > Follow(GhoulPose.UpperArmLeft, GhoulPose.ThighLeft) + 0.5f, "The left arm goes with the right leg.");
        Assert.True(Follow(GhoulPose.UpperArmRight, GhoulPose.ThighLeft) > Follow(GhoulPose.UpperArmRight, GhoulPose.ThighRight) + 0.5f, "The right arm goes with the left leg.");
    }

    [Fact]
    public void The_stronger_ghoul_has_the_pivots_of_the_limbs_the_cycle_was_made_for()
    {
        var ordinary = ModelOfGhoul();
        var strong = RigOfFile("assets/models/ghoul_strong.glb");

        // This test is new in this PR (it has no older version): the first measurement was 0.052 m for the forearm (the stronger
        // ghoul's arms are 5 cm wider apart), i.e. the hands of the stronger one rest a few millimetres to the side of the contact
        // point of the table, not in front of or behind it. Anything above 6 cm would put the hand off the ground.
        foreach (var name in new[] { GhoulPose.ThighLeft, GhoulPose.ShinLeft, GhoulPose.ForearmLeft, GhoulPose.UpperArmRight, GhoulPose.ForearmRight })
        {
            Assert.True(Vector3.Distance(ordinary.Pivots[Part(name)], strong.Pivots[Part(name)]) < 0.06f, $"{name}: {ordinary.Pivots[Part(name)]} against {strong.Pivots[Part(name)]}");
        }
    }

    [Fact]
    public void Standing_still_there_is_no_crawling_swing()
    {
        var still = AnglesOf(new GhoulMotion(0f, 0f, 1.3f, 0f));
        var rest = AnglesOf(new GhoulMotion(0f, 0f, 0f, 0f));

        Assert.All(still, pair => Assert.Equal(rest[pair.Key], pair.Value, Tolerance));
    }

    [Fact]
    public void Values_out_of_range_are_held_at_the_ends()
    {
        var beyond = AnglesOf(new GhoulMotion(3f, 0f, 0f, 0f));
        var full = AnglesOf(new GhoulMotion(1f, 0f, 0f, 0f));

        Assert.All(beyond, pair => Assert.Equal(full[pair.Key], pair.Value, Tolerance));
    }

    [Fact]
    public void Every_part_has_a_parent_that_comes_before_it()
    {
        // The rig checks the order - it must not throw with the ghoul's parts.
        var rig = new Rig(GhoulPose.Parts, [.. GhoulPose.Parts.Select(_ => Vector3.Zero)]);

        Assert.Equal(GhoulPose.Parts.Count, rig.Count);
    }

    [Fact]
    public void The_model_file_has_every_part_the_pose_moves()
    {
        var parts = GlbScene.Read(File.ReadAllBytes(RepositoryFiles.Find("assets/models/ghoul.glb")));

        Assert.Equal(
            GhoulPose.Parts.Select(part => part.Name).Order(),
            parts.Select(part => part.Name).Order());
    }

    [Fact]
    public void Wound_up_the_head_is_higher_than_resting()
    {
        // The pose with the pivots of the model file: rearing up must bring the head up, not down.
        var file = GlbScene.Read(File.ReadAllBytes(RepositoryFiles.Find("assets/models/ghoul.glb")));
        var rig = new Rig(GhoulPose.Parts, [.. GhoulPose.Parts.Select(part => file.Single(p => p.Name == part.Name).Pivot)]);
        var head = GhoulPose.Parts.ToList().FindIndex(part => part.Name == GhoulPose.Head);

        Assert.True(HeadPosition(rig, head, 1f).Y > HeadPosition(rig, head, 0f).Y + 0.1f);
    }

    private static Rig ModelOfGhoul() => RigOfFile("assets/models/ghoul.glb");

    private static Rig RigOfFile(string path)
    {
        var file = GlbScene.Read(File.ReadAllBytes(RepositoryFiles.Find(path)));
        return new Rig(GhoulPose.Parts, [.. GhoulPose.Parts.Select(part => file.Single(p => p.Name == part.Name).Pivot)]);
    }

    private static int Part(string name) => GhoulPose.Parts.ToList().FindIndex(part => part.Name == name);

    private static Matrix4x4[] FramesOf(Rig model, GhoulMotion motion)
    {
        var turns = new Matrix4x4[GhoulPose.Parts.Count];
        GhoulPose.Turns(motion, turns);
        var frames = new Matrix4x4[GhoulPose.Parts.Count];
        var sway = GhoulPose.Sway(motion);
        var figure = Matrix4x4.CreateRotationY(sway.RootYaw * MathF.PI / 180f) * Matrix4x4.CreateTranslation(0f, sway.RootLift, 0f);
        model.Pose(turns, figure, frames);
        return frames;
    }

    /// <summary>The bend of the elbow in the side plane (y, z), degrees, signed: shoulder to elbow, then elbow to the hand's contact point.</summary>
    private static float BendOfArm(Rig model, GhoulMotion motion, int side)
    {
        var frames = FramesOf(model, motion);
        var upper = Part(side == 0 ? GhoulPose.UpperArmLeft : GhoulPose.UpperArmRight);
        var fore = Part(side == 0 ? GhoulPose.ForearmLeft : GhoulPose.ForearmRight);
        return Bend(Vector3.Transform(Vector3.Zero, frames[upper]), Vector3.Transform(Vector3.Zero, frames[fore]), Vector3.Transform(GhoulCrawlTable.HandContact[side], frames[fore]));
    }

    /// <summary>The bend of the knee: hip to knee, then knee to the toe's contact point.</summary>
    private static float BendOfLeg(Rig model, GhoulMotion motion, int side)
    {
        var frames = FramesOf(model, motion);
        var thigh = Part(side == 0 ? GhoulPose.ThighLeft : GhoulPose.ThighRight);
        var shin = Part(side == 0 ? GhoulPose.ShinLeft : GhoulPose.ShinRight);
        return Bend(Vector3.Transform(Vector3.Zero, frames[thigh]), Vector3.Transform(Vector3.Zero, frames[shin]), Vector3.Transform(GhoulCrawlTable.ToeContact[side], frames[shin]));
    }

    private static float Bend(Vector3 root, Vector3 joint, Vector3 end)
    {
        var upper = new Vector2(joint.Y - root.Y, joint.Z - root.Z);
        var lower = new Vector2(end.Y - joint.Y, end.Z - joint.Z);
        return MathF.Atan2((upper.X * lower.Y) - (upper.Y * lower.X), Vector2.Dot(upper, lower)) * 180f / MathF.PI;
    }

    /// <summary>Contact 0 and 1: left and right hand; 2 and 3: left and right toe.</summary>
    private static Vector3 ContactInWorld(Rig model, GhoulMotion motion, int contact)
    {
        var frames = FramesOf(model, motion);
        return contact < 2
            ? Vector3.Transform(GhoulCrawlTable.HandContact[contact], frames[Part(contact == 0 ? GhoulPose.ForearmLeft : GhoulPose.ForearmRight)])
            : Vector3.Transform(GhoulCrawlTable.ToeContact[contact - 2], frames[Part(contact == 2 ? GhoulPose.ShinLeft : GhoulPose.ShinRight)]);
    }

    private static Vector3 HeadPosition(Rig rig, int head, float windUp)
    {
        var degrees = new float[rig.Count];
        GhoulPose.Angles(new GhoulMotion(windUp, 0f, 0f, 0f), degrees);
        var turns = degrees.Select(Rig.Lift).ToArray();
        var frames = new Matrix4x4[rig.Count];
        rig.Pose(turns, Matrix4x4.Identity, frames);
        return Vector3.Transform(Vector3.Zero, frames[head]);
    }

    private static Dictionary<string, float> AnglesOf(GhoulMotion motion)
    {
        var degrees = new float[GhoulPose.Parts.Count];
        GhoulPose.Angles(motion, degrees);
        return GhoulPose.Parts.Select((part, i) => (part.Name, degrees[i])).ToDictionary(pair => pair.Name, pair => pair.Item2);
    }
}
