using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using Xunit.Abstractions;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The pistol between two shots (issue #1146, the approved probe's variant A "Daumenspann"): the numbers of the probe's table
/// script, and the real flow of play tick by tick - shot, motion, next shot; a weapon switch; the last shot and the reload;
/// walking and turning -, posed as the game draws it (<see cref="ShotGapMotion.PistolInHand"/>).
/// </summary>
public class PistolShotGapTests(ITestOutputHelper output)
{
    private const float Frame = SimulationClock.SecondsPerTick;

    // The 3D picture: 480 lines and a vertical field of view of 70 degrees; its width follows the window (CameraFrame).
    private static readonly float PixelsPerUnit = 240f / WeaponPoseTests.HalfHeight;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private const float Cocked = 0f;
    private static readonly float Half = WeaponPose.CockFallDegrees * 0.5f;
    private static readonly float Fallen = WeaponPose.CockFallDegrees;

    private static int Cooldown => SimulationClock.SecondsToTicks(Balance.Default.Pistol.Cooldown);

    private static Vector3 Pivot => WeaponPoseTests.Triangles("pistol_hand.glb").Single(part => part.Name == WeaponPose.Forearm).Pivot;

    // ---- the table -----------------------------------------------------------------------------------------------

    // The probe's rows (twist, pitch, pull, rise, side, hammer) at some ticks of the 42.
    [Theory]
    [InlineData(0, 0.0, 0.0, 0.0, 0.0, 0.0, 1.0)]
    [InlineData(9, 1.13298, 0.0, 0.00035, -0.00009, -0.00026, 1.0)]
    [InlineData(12, 5.61608, 0.0, 0.00173, -0.00043, -0.0013, 1.0)]
    [InlineData(18, 13.0, 0.0, 0.004, -0.001, -0.003, 0.89118)]
    [InlineData(21, 13.0, 1.5, 0.007, -0.001, -0.003, 0.5)]
    [InlineData(27, 13.0, 0.0, 0.004, -0.001, -0.003, 0.23448)]
    [InlineData(30, 12.69722, 2.53125, 0.00897, -0.00098, -0.00293, 0.0)]
    [InlineData(36, 3.10684, 0.0, 0.0012, -0.0003, -0.0009, 0.0)]
    [InlineData(39, -1.04722, 0.0, 0.00009, -0.00002, -0.00007, 0.0)]
    [InlineData(42, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0)]
    public void The_pistol_table_has_the_probes_numbers(int tick, double twist, double pitch, double pull, double rise, double side, double hammer)
    {
        var gap = ShotGapMotion.Pistol(tick / (float)ShotGapMotion.PistolTicks);

        Assert.Equal(twist, gap.TwistDegrees, 0.001);
        Assert.Equal(pitch, gap.PitchDegrees, 0.001);
        Assert.Equal(pull, gap.Pull, 0.00001);
        Assert.Equal(rise, gap.Rise, 0.00001);
        Assert.Equal(side, gap.Side, 0.00001);
        Assert.Equal(hammer, gap.Hammer, 0.0001);
    }

    [Fact]
    public void The_table_is_as_long_as_the_pistols_wait_and_rest_and_weight_zero_leave_the_pose_alone()
    {
        Assert.Equal(ShotGapMotion.PistolTicks, Cooldown);
        Assert.True(ShotGapMotion.Has(WeaponKind.Pistol));

        var rest = WeaponPose.Pistol(0f);
        Assert.Equal(rest, ShotGapMotion.OnTop(rest, 0f, 1f, Pivot));
        Assert.Equal(rest, ShotGapMotion.OnTop(rest, 1f, 1f, Pivot));
        Assert.Equal(rest, ShotGapMotion.OnTop(rest, 0.5f, 0f, Pivot));
        Assert.NotEqual(rest, ShotGapMotion.OnTop(rest, 0.5f, 1f, Pivot));
    }

    [Fact]
    public void The_hand_turns_the_top_of_the_pistol_towards_the_middle_and_the_notches_lift_the_muzzle()
    {
        var rest = WeaponPose.Pistol(0f);
        var turned = ShotGapMotion.OnTop(rest, 24 / (float)Cooldown, 1f, Pivot);
        var lifted = ShotGapMotion.OnTop(rest, 29 / (float)Cooldown, 1f, Pivot);
        var top = new Vector3(0f, 0.05f, 0f);
        var muzzle = new Vector3(0f, 0.0126f, 0.2855f);

        // "Towards the middle" is to the left (-x), a muzzle flicked up is higher than the turn alone leaves it.
        Assert.True(Vector3.Transform(top, turned).X < Vector3.Transform(top, rest).X - 0.005f);
        Assert.True(Vector3.Transform(muzzle, lifted).Y > Vector3.Transform(muzzle, turned).Y + 0.005f);
    }

    // ---- the real flow -------------------------------------------------------------------------------------------

    // The pistol in slot 0 (drawn), the rifle in slot 1, and hands that follow as in the game.
    private sealed class Play
    {
        public Play()
        {
            World = new PhotoStudio(Templates, Balance.Default).Arena('D', 10);
            World.Player.Equip(0, WeaponKind.Pistol);
            World.Player.Equip(1, WeaponKind.Rifle);
            Hands = new HandsMotion(World.Player.Id);
            Hands.Step(Frame, World.Player);
        }

        public GameWorld World { get; }

        public HandsMotion Hands { get; }

        public int Shots { get; private set; }

        public void Tick(PlayerInput input, Vector2 look = default)
        {
            if (look != Vector2.Zero)
            {
                World.Player.Look(PlayerInput.None with { Look = look });
            }

            World.Tick(input);
            foreach (var gameEvent in World.Events)
            {
                Hands.OnEvent(gameEvent);
                Shots += gameEvent is ShotFired ? 1 : 0;
            }

            Hands.Step(Frame, World.Player);
        }

        public void Shoot() => Tick(PlayerInput.None with { Shoot = true });

        public void Wait(int ticks)
        {
            for (var tick = 0; tick < ticks; tick++)
            {
                Tick(PlayerInput.None);
            }
        }

        public PistolPicture Picture() => ShotGapMotion.PistolInHand(Hands.Kick, Hands.ReloadProgress, Hands.ReloadWeight, Hands.WaitProgress, Pivot);
    }

    // The hammer after the shot's tick and after each following tick of the wait.
    private static List<float> HammerThroughTheWait(Play play)
    {
        var hammer = new List<float> { play.Picture().CockDegrees };
        for (var tick = 1; tick <= Cooldown; tick++)
        {
            play.Tick(PlayerInput.None);
            hammer.Add(play.Picture().CockDegrees);
        }

        return hammer;
    }

    [Fact]
    public void Shot_motion_and_next_shot_the_thumb_cocks_the_hammer_in_two_notches_and_the_pistol_ends_at_rest()
    {
        var play = new Play();
        Assert.Equal(Cocked, play.Picture().CockDegrees);
        for (var shot = 1; shot <= 2; shot++)
        {
            play.Shoot();
            Assert.Equal(shot, play.Shots);
            var hammer = HammerThroughTheWait(play);

            // Fallen well after the recoil is over (kick 0 after 11 ticks): the hammer follows the table, not the kick.
            Assert.All(hammer.Take(14), degrees => Assert.Equal(Fallen, degrees, 0.01f));
            Assert.Equal(0f, play.Hands.Kick);
            // Half cock holds, then full cock holds to the end; it never falls back on the way.
            Assert.All(hammer.Skip(20).Take(4), degrees => Assert.Equal(Half, degrees, 0.2f));
            Assert.All(hammer.Skip(28), degrees => Assert.Equal(Cocked, degrees, 0.01f));
            Assert.Equal(hammer.OrderBy(degrees => degrees), hammer);
            // At rest, exactly, when the weapon is ready again.
            Assert.True(play.World.Player.Ranged.Cooldown.IsReady);
            Assert.Equal(WeaponPose.Pistol(0f), play.Picture().Pose);
        }
    }

    [Fact]
    public void In_the_middle_of_the_wait_the_hand_is_turned_and_a_tick_early_there_is_no_second_shot()
    {
        var play = new Play();
        play.Shoot();
        play.Wait(24);

        Assert.NotEqual(WeaponPose.Pistol(play.Hands.Kick), play.Picture().Pose);
        play.Wait(Cooldown - 26);
        play.Shoot();
        Assert.Equal(1, play.Shots);
        play.Wait(1);
        play.Shoot();
        Assert.Equal(2, play.Shots);
    }

    [Fact]
    public void Broken_off_by_a_weapon_switch_the_whole_motion_runs_again_after_drawing()
    {
        var play = new Play();
        play.Shoot();
        var first = HammerThroughTheWait(play);
        play.Shoot();
        play.Wait(18);
        play.Tick(PlayerInput.None with { SelectSlot = 1 });
        play.Wait(30);
        play.Tick(PlayerInput.None with { SelectSlot = 0 });

        Assert.True(play.Hands.WaitProgress < 0.03f, $"progress after drawing again {play.Hands.WaitProgress}");
        var again = HammerThroughTheWait(play);
        // The same course of the hammer as after the shot: down again at the draw, two notches, cocked.
        Assert.Equal(Fallen, again[0], 0.01f);
        Assert.Equal(first.Count(degrees => degrees < Half - 1f), again.Count(degrees => degrees < Half - 1f), 1.0);
        Assert.Equal(Cocked, again[^1]);
        Assert.Equal(WeaponPose.Pistol(0f), play.Picture().Pose);
    }

    [Fact]
    public void Put_away_in_the_buffer_the_pistol_comes_back_cocked_and_at_rest()
    {
        var play = new Play();
        play.Shoot();
        play.Wait(Cooldown - 7);
        play.Tick(PlayerInput.None with { SelectSlot = 1 });
        play.Wait(20);
        play.Tick(PlayerInput.None with { SelectSlot = 0 });

        Assert.Equal(1f, play.Hands.WaitProgress);
        Assert.Equal(Cocked, play.Picture().CockDegrees);
        Assert.Equal(WeaponPose.Pistol(0f), play.Picture().Pose);
    }

    // ---- into the reload -----------------------------------------------------------------------------------------

    // The reload is pressed at different moments of the wait after the last shot: while the hand turns, between the notches,
    // while it turns back, and after the wait.
    [Theory]
    [InlineData(4, "reload")]
    [InlineData(20, "shot")]
    [InlineData(24, "reload")]
    [InlineData(34, "shot")]
    [InlineData(50, "reload")]
    public void The_last_shot_goes_into_the_reload_without_a_jump(int pressAt, string key)
    {
        var play = new Play();
        for (var shot = 1; shot < Balance.Default.Pistol.MagazineSize; shot++)
        {
            play.Shoot();
            play.Wait(Cooldown);
        }

        play.Shoot();
        Assert.Equal(0, play.World.Player.Ranged.Magazine.Rounds);
        play.Wait(pressAt - 1);
        var last = play.Picture();
        var lastAlone = WeaponPose.Pistol(play.Hands.Kick);
        var (hammerStep, muzzleStep, turnStep, muzzleAlone, turnAlone) = (0f, 0f, 0f, 0f, 0f);
        var ticks = SimulationClock.SecondsToTicks(Balance.Default.Pistol.ReloadTime) + 10;
        for (var tick = 0; tick < ticks; tick++)
        {
            play.Tick(tick == 0 ? PlayerInput.None with { Reload = key == "reload", Shoot = key == "shot" } : PlayerInput.None);
            var now = play.Picture();
            // The reload's own click at 92 % cocks the hammer at once, as before.
            if (play.Hands.ReloadProgress is < 0.92f or >= 0.95f)
            {
                hammerStep = MathF.Max(hammerStep, MathF.Abs(now.CockDegrees - last.CockDegrees));
            }

            muzzleStep = MathF.Max(muzzleStep, Vector2.Distance(Muzzle(now.Pose), Muzzle(last.Pose)));
            turnStep = MathF.Max(turnStep, Angle(now.Pose, last.Pose));
            // The same ticks with kick and reload alone, as drawn before issue #1146.
            var alone = WeaponPose.Pistol(play.Hands.Kick, play.Hands.ReloadProgress, play.Hands.ReloadWeight);
            muzzleAlone = MathF.Max(muzzleAlone, Vector2.Distance(Muzzle(alone), Muzzle(lastAlone)));
            turnAlone = MathF.Max(turnAlone, Angle(alone, lastAlone));
            lastAlone = alone;
            // Once the reload motion is all there, nothing of the motion between two shots is left.
            if (play.Hands.ReloadWeight >= 1f)
            {
                Assert.Equal(WeaponPose.Pistol(play.Hands.Kick, play.Hands.ReloadProgress, 1f), now.Pose);
            }

            last = now;
        }

        output.WriteLine($"reload pressed {pressAt} ticks after the last shot: muzzle {muzzleStep:0.0} px (reload alone {muzzleAlone:0.0}), turn {turnStep:0.00} degrees (alone {turnAlone:0.00}), hammer {hammerStep:0.0} degrees per tick at most");
        Assert.Equal(Balance.Default.Pistol.MagazineSize, play.World.Player.Ranged.Magazine.Rounds);
        Assert.Equal(WeaponPose.Pistol(0f), last.Pose);
        Assert.Equal(Cocked, last.CockDegrees);
        // No faster than the reload alone moves and turns the pistol, and the hammer no faster than it snaps into a notch.
        Assert.True(muzzleStep <= muzzleAlone + 1f, $"muzzle {muzzleStep} px in a tick, reload alone {muzzleAlone}");
        Assert.True(turnStep <= turnAlone + 0.2f, $"turn {turnStep} degrees in a tick, reload alone {turnAlone}");
        Assert.InRange(hammerStep, 0f, 9.5f);
    }

    private static Vector2 Muzzle(Matrix4x4 pose)
    {
        var point = Vector3.Transform(new Vector3(0f, 0.0126f, 0.2855f), pose);
        return new Vector2(point.X / point.Z, point.Y / point.Z) * PixelsPerUnit;
    }

    // The angle between the turns of two poses (degrees).
    private static float Angle(Matrix4x4 a, Matrix4x4 b)
    {
        Assert.True(Matrix4x4.Invert(a, out var inverse));
        var turn = inverse * b;
        return MathF.Acos(Math.Clamp((turn.M11 + turn.M22 + turn.M33 - 1f) / 2f, -1f, 1f)) * 180f / MathF.PI;
    }

    // ---- walking, the crosshair and the pictures of other shapes -------------------------------------------------

    // The window's shapes as width over height of the 3D picture: 4:3, 16:9, 21:9 and a wide, low window (1600 x 600).
    private static readonly float[] Aspects = [4f / 3f, 16f / 9f, 21f / 9f, 1600f / 600f];

    private sealed record Seen(float Crosshair, float Opening, float Step, float GapStep, float Bend);

    // Three shots one after the other while standing or walking and turning, every tick posed as drawn. With motion off, the
    // same ticks with the pose of kick and reload alone - what the game drew before issue #1146.
    private static Seen Watch(Vector2 walk, Vector2 look, bool motion)
    {
        var sleeve = WeaponPoseTests.Triangles("pistol_hand.glb").ToDictionary(part => part.Name);
        var pistol = WeaponPoseTests.Triangles("pistol.glb").Where(part => part.Name != "flash").ToArray();
        var pivot = sleeve[WeaponPose.Forearm].Pivot;
        var play = new Play();
        var (crosshair, opening, step, gapStep, bend) = (float.MaxValue, float.MaxValue, 0f, 0f, 0f);
        Vector2[]? before = null;
        for (var tick = 0; tick < 3 * (Cooldown + 1); tick++)
        {
            var shoot = tick % (Cooldown + 1) == 0;
            play.Tick(PlayerInput.None with { Shoot = shoot, Move = walk }, look);
            var hands = play.Hands;
            var picture = motion
                ? play.Picture()
                : new PistolPicture(WeaponPose.Pistol(hands.Kick), WeaponPose.PistolForearm(hands.Kick, pivot), WeaponPose.CockDegrees(hands.Kick));
            var placed = picture.Pose * HandsMotion.ModelMotion(hands.Soft);

            var drawn = new List<Vector3[]>();
            var arm = new List<Vector3[]>();
            var screen = new List<Vector2>();
            foreach (var (name, at, corners, triangles) in pistol)
            {
                // The pistol's parts hang on the stock: each about its own pivot, the hammer turned.
                var turn = name == WeaponPose.Cock ? Rig.Lift(picture.CockDegrees) : Matrix4x4.Identity;
                var points = corners.Select(corner => Vector3.Transform(corner, turn * Matrix4x4.CreateTranslation(at) * placed)).ToArray();
                if (name != WeaponPose.Cock)
                {
                    screen.AddRange(points.Select(point => new Vector2(point.X / point.Z, point.Y / point.Z) * PixelsPerUnit));
                }

                drawn.AddRange(triangles.Chunk(3).Select(corner => corner.Select(index => points[index]).ToArray()));
            }

            foreach (var (name, (_, at, corners, triangles)) in sleeve)
            {
                var turn = name == WeaponPose.Forearm ? picture.Forearm : Matrix4x4.Identity;
                var points = corners.Select(corner => Vector3.Transform(corner, turn * Matrix4x4.CreateTranslation(at) * placed)).ToArray();
                arm.AddRange(triangles.Chunk(3).Select(corner => corner.Select(index => points[index]).ToArray()));
            }

            foreach (var triangle in drawn.Concat(arm))
            {
                var front = WeaponPoseTests.Clip(triangle, point => point.Z - WeaponPose.NearPlane);
                crosshair = MathF.Min(crosshair, DistanceToMiddle([.. front.Select(point => new Vector2(point.X / point.Z, point.Y / point.Z))]) * PixelsPerUnit);
            }

            // Where the near plane cuts the sleeve open (one would look into the tube): how far outside the widest picture
            // that stays, sideways or below.
            foreach (var triangle in arm)
            {
                foreach (var (from, to) in triangle.Zip(triangle.Skip(1).Append(triangle[0])))
                {
                    if ((from.Z - WeaponPose.NearPlane) * (to.Z - WeaponPose.NearPlane) >= 0f)
                    {
                        continue;
                    }

                    var cut = Vector3.Lerp(from, to, (WeaponPose.NearPlane - from.Z) / (to.Z - from.Z));
                    foreach (var aspect in Aspects)
                    {
                        var outside = MathF.Max(
                            MathF.Abs(cut.X / cut.Z) - (WeaponPoseTests.HalfHeight * aspect),
                            MathF.Abs(cut.Y / cut.Z) - WeaponPoseTests.HalfHeight);
                        opening = MathF.Min(opening, outside * PixelsPerUnit);
                    }
                }
            }

            // The jump of the pistol in the picture from tick to tick, without the tick of the shot itself.
            if (before is not null && !shoot)
            {
                var jump = screen.Zip(before).Max(pair => Vector2.Distance(pair.First, pair.Second));
                step = MathF.Max(step, jump);
                // Outside the recoil's way back: what the motion between the shots moves by itself.
                if (hands.Kick == 0f)
                {
                    gapStep = MathF.Max(gapStep, jump);
                }
            }

            before = [.. screen];
            if (hands.Kick == 0f)
            {
                bend = MathF.Max(bend, Angle(Matrix4x4.Identity, picture.Forearm));
            }
        }

        Assert.Equal(3, play.Shots);
        return new Seen(crosshair, opening, step, gapStep, bend);
    }

    // The distance of the middle of the picture from a flat convex polygon; 0 if the polygon covers it.
    private static float DistanceToMiddle(Vector2[] polygon)
    {
        if (polygon.Length < 3)
        {
            return float.MaxValue;
        }

        var sides = polygon.Zip(polygon.Skip(1).Append(polygon[0])).ToArray();
        var turns = sides.Select(side => (side.Second.X - side.First.X) * -side.First.Y - (side.Second.Y - side.First.Y) * -side.First.X).ToArray();
        if (turns.All(turn => turn > 0f) || turns.All(turn => turn < 0f))
        {
            return 0f;
        }

        return sides.Min(side =>
        {
            var along = side.Second - side.First;
            var length = along.LengthSquared();
            var share = length > 0f ? Math.Clamp(Vector2.Dot(-side.First, along) / length, 0f, 1f) : 0f;
            return (side.First + along * share).Length();
        });
    }

    [Theory]
    [InlineData(0f, 0f, 0f)]
    [InlineData(0f, 1f, 0f)]
    [InlineData(1f, 0f, 6f)]
    [InlineData(-1f, -1f, -6f)]
    public void Standing_or_walking_the_motion_covers_no_crosshair_and_opens_the_arm_in_no_picture(float right, float forward, float turn)
    {
        var walk = new Vector2(right, forward);
        var look = new Vector2(turn, 0f);
        var with = Watch(walk, look, motion: true);
        var without = Watch(walk, look, motion: false);
        output.WriteLine($"walk {walk}, turn {turn}: with the motion {with}; without {without}");

        // The crosshair: nothing comes nearer to the middle than about what the resting pistol leaves free.
        Assert.True(with.Crosshair >= 60f, $"something comes {with.Crosshair} px from the middle");
        Assert.True(with.Crosshair >= without.Crosshair - 5f, $"nearer than before: {with.Crosshair} against {without.Crosshair} px");
        // The near plane cuts the sleeve open only outside 4:3, 16:9, 21:9 and 8:3.
        Assert.InRange(with.Opening, 1f, 10_000f);
        // No jump beyond what the recoil's way back already makes.
        Assert.True(with.Step <= without.Step + 3f, $"jump {with.Step} px against {without.Step} px");
        Assert.True(with.GapStep <= 12f, $"jump of the motion {with.GapStep} px");
        // Cuff and forearm stay nearly in line outside the recoil: no gap at the sleeve.
        Assert.True(with.Bend <= 5f, $"bend {with.Bend} degrees");
    }
}
