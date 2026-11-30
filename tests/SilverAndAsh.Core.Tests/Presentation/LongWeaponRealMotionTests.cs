using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using Xunit.Abstractions;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The rifle and the blunderbuss in a real course of play (issue #859, the finding of the review of PR 880): a real world is
/// driven tick by tick (rest, the two clips, a dash with turning, a jump and landing looking up and down, jump, dash and
/// turning), and after every tick the hands are moved as the game moves them - bob, the trailing when turning, the trailing
/// when walking or dashing, the landing dip - and the farthest corner of the weapon and of the sleeve must stay below
/// <see cref="WeaponPose.Reach"/> of the eyes.
/// </summary>
public class LongWeaponRealMotionTests(ITestOutputHelper output)
{
    private const int Ticks = 150;
    private const float QuarterTurnPixels = MathF.PI / 2f / ControlSettings.MouseSensitivity;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    public static TheoryData<WeaponKind> Weapons => new(LongWeaponPose.Kinds);

    private static PhotoStudio Studio() => new(Templates, Balance.Default);

    // A world with the weapon chosen: the slot after the pistol, as in the clips.
    private static GameWorld WorldWith(WeaponKind kind)
    {
        var world = Studio().Arena('D', 10);
        var slot = kind == WeaponKind.Rifle ? 1 : 2;
        world.Player.Equip(slot, kind);
        world.Tick(PlayerInput.None with { SelectSlot = slot });
        return world;
    }

    private sealed record Course(string Name, Func<GameWorld, Func<int, PlayerInput>> Input, int Ticks = LongWeaponRealMotionTests.Ticks);

    // The course of play: what the player does at each tick. The view turns as in the game, once a frame, outside the tick
    // (Player.Look) - here once per tick, the most the game has to follow.
    private static IEnumerable<Course> Courses()
    {
        yield return new("rest", _ => _ => PlayerInput.None);
        yield return new("dash and turn", world => tick =>
        {
            Turn(world, tick, from: 10, to: 50, pitch: 0f);
            return PlayerInput.None with { Move = tick is >= 10 and < 50 ? Vector2.UnitX : Vector2.Zero, Dash = tick == 10 };
        });
        foreach (var up in (bool[])[true, false])
        {
            yield return new($"jump and landing, looking {(up ? "up" : "down")}", world => tick =>
            {
                Turn(world, tick, from: 0, to: 30, pitch: up ? -1.2f : 1.2f);
                return PlayerInput.None with { Jump = tick == 5 };
            });
            foreach (var (direction, label) in new[] { (Vector2.UnitY, "forwards"), (Vector2.UnitX, "sideways") })
            {
                yield return new($"jump, dash {label} and turn, looking {(up ? "up" : "down")}", world => tick =>
                {
                    Turn(world, tick, from: 0, to: 50, pitch: up ? -1.2f : 1.2f);
                    return PlayerInput.None with
                    {
                        Jump = tick == 5,
                        Dash = tick == 15,
                        Move = tick is >= 5 and < 60 ? direction : Vector2.Zero,
                    };
                });
            }
        }
    }

    private static void Turn(GameWorld world, int tick, int from, int to, float pitch)
    {
        if (tick >= from && tick < to)
        {
            var steps = to - from;
            world.Player.Look(PlayerInput.None with { Look = new Vector2(QuarterTurnPixels / steps, pitch / steps / ControlSettings.MouseSensitivity) });
        }
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void The_farthest_point_stays_below_the_reach_in_every_course_of_play(WeaponKind kind)
    {
        var tooFar = new List<string>();
        foreach (var course in Courses())
        {
            var world = WorldWith(kind);
            var worst = Drive(kind, course.Name, world, course.Input(world), course.Ticks);
            if (worst >= WeaponPose.Reach)
            {
                tooFar.Add($"{course.Name}: {worst:0.0000} m");
            }
        }

        Assert.True(tooFar.Count == 0, $"{kind}: not below {WeaponPose.Reach} m from the eyes in: {string.Join("; ", tooFar)}");
    }

    // The shots of issue #878: in every course a shot at several moments (standing, in the jump, in the dash), the kick as
    // the game's clock runs it, on top of the soft movements. The kick pushes the hand back, so the farthest point must still
    // stay below the reach, and a shot must really have been fired (else the test would check nothing).
    [Theory]
    [MemberData(nameof(Weapons))]
    public void The_farthest_point_stays_below_the_reach_when_a_shot_kicks_in_every_course_of_play(WeaponKind kind)
    {
        var tooFar = new List<string>();
        foreach (var course in Courses())
        {
            foreach (var shotTick in (int[])[12, 20, 35])
            {
                var world = WorldWith(kind);
                var walk = course.Input(world);
                var shots = 0;
                var worst = Drive(kind, $"{course.Name}, shot at {shotTick}", world, tick => walk(tick) with { Shoot = tick == shotTick }, course.Ticks, () => shots++);
                Assert.True(shots == 1, $"{kind}, {course.Name}, shot at {shotTick}: {shots} shots were fired, expected 1.");
                if (worst >= WeaponPose.Reach)
                {
                    tooFar.Add($"{course.Name}, shot at {shotTick}: {worst:0.0000} m");
                }
            }
        }

        Assert.True(tooFar.Count == 0, $"{kind}: not below {WeaponPose.Reach} m from the eyes in: {string.Join("; ", tooFar)}");
    }

    [Theory]
    [MemberData(nameof(Weapons))]
    public void The_farthest_point_stays_below_the_reach_in_the_clips(WeaponKind kind)
    {
        var name = kind == WeaponKind.Rifle ? "rifle-rest-walk" : "blunderbuss-rest-walk";
        var setup = MotionScenes.Find(name)!.Build(Studio());
        var worst = Drive(kind, name, setup.World, setup.Input!, setup.Ticks);
        Assert.True(worst < WeaponPose.Reach, $"{kind}, {name}: the farthest point lies {worst:0.0000} m from the eyes, not below {WeaponPose.Reach} m.");
    }

    private float Drive(WeaponKind kind, string name, GameWorld world, Func<int, PlayerInput> input, int ticks, Action? onShot = null)
    {
        var hands = new SoftHands();
        var recoil = new LongWeaponRecoilClock();
        var worst = 0f;
        var worstTick = 0;
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Tick(input(tick));
            foreach (var shot in world.Events.OfType<ShotFired>())
            {
                recoil.Fire(shot.Weapon);
                onShot?.Invoke();
            }

            // As the game does it: the frame of the shot does not advance the kick, the later ones do.
            recoil.Step(SimulationClock.SecondsPerTick);
            hands.Step(world.Player, SimulationClock.SecondsPerTick);
            var reach = Reach(kind, hands.Soft(), recoil.Amount(kind));
            if (reach > worst)
            {
                worst = reach;
                worstTick = tick;
            }
        }

        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{kind} - {name}: farthest point {worst:0.0000} m at tick {worstTick}"));
        return worst;
    }

    // The farthest corner of the weapon, shrunk towards the eyes as drawn. The sleeve reaches back behind the eyes, so it is
    // checked as drawn in the picture (clipped to it), as in the other tests of the hands.
    private static float Reach(WeaponKind kind, Matrix4x4 soft, float kick = 0f)
    {
        var shrink = Matrix4x4.CreateScale(WeaponPose.ShrinkTowardsEye);
        var worst = 0f;
        foreach (var part in WeaponPoseTests.Triangles(LongWeaponPose.Hold(kind)!.File))
        {
            var frame = Matrix4x4.CreateTranslation(part.Pivot) * LongWeaponPose.Weapon(kind, kick) * soft * shrink;
            worst = Math.Max(worst, part.Corners.Max(corner => Vector3.Transform(corner, frame).Length()));
        }

        WeaponPoseTests.AssertWithinReach("pistol_hand.glb", LongWeaponPose.Hand(kind, kick) * soft, _ => Matrix4x4.Identity);
        return worst;
    }

    /// <summary>
    /// The soft movements of the hands as the game computes them (WeaponView in Game, internal): the constants are copies of
    /// its private ones - the step per frame is kept to the same rules, one frame per tick. Moving them to Core is the work of
    /// a later issue.
    /// </summary>
    private sealed class SoftHands
    {
        private const float BobAmount = 0.004f;
        private const float BobCyclesPerMetre = 0.3f;
        private const float TurnSwayPerRadian = 0.05f;
        private const float MaxTurnSway = 0.025f;
        private const float WalkSwayPerSpeed = 0.0016f;
        private const float DipFollow = 0.35f;
        private const float DipTiltDegreesPerMetre = 60f;

        private float _bobPhase;
        private float _bobStrength;
        private Vector2 _turnSway;
        private Vector2 _walkSway;
        private float _dip;
        private float? _lastYaw;
        private float? _lastPitch;

        public void Step(Player player, float frameSeconds)
        {
            var walking = player.IsGrounded ? Math.Clamp(player.HorizontalSpeed / player.WalkSpeed, 0f, 1f) : 0f;
            _bobStrength += (walking - _bobStrength) * MathF.Min(1f, frameSeconds * 8f);
            _bobPhase += player.HorizontalSpeed * frameSeconds * BobCyclesPerMetre * 2f * MathF.PI;
            var catchUp = 1f - MathF.Exp(-WeaponPose.WindUpCatchUp * frameSeconds);

            var yaw = player.View.YawRadians;
            var pitch = player.View.PitchRadians;
            if (_lastYaw is { } lastYaw && _lastPitch is { } lastPitch)
            {
                var turned = new Vector2(MathF.IEEERemainder(yaw - lastYaw, 2f * MathF.PI), pitch - lastPitch);
                _turnSway -= turned * TurnSwayPerRadian;
                if (_turnSway.Length() > MaxTurnSway)
                {
                    _turnSway = Vector2.Normalize(_turnSway) * MaxTurnSway;
                }
            }

            _lastYaw = yaw;
            _lastPitch = pitch;
            _turnSway -= _turnSway * catchUp;

            var sideways = Vector3.Dot(player.Velocity, player.View.FlatRight);
            var forwards = Vector3.Dot(player.Velocity, player.View.FlatForward);
            var walkTarget = new Vector2(-sideways, -forwards * 0.3f) * WalkSwayPerSpeed;
            _walkSway += (walkTarget - _walkSway) * catchUp;

            _dip += (player.LandingDip.Depth - _dip) * MathF.Min(1f, catchUp * 2f);
        }

        public Matrix4x4 Soft()
        {
            var bob = new Vector3(MathF.Sin(_bobPhase) * BobAmount, -MathF.Abs(MathF.Cos(_bobPhase)) * BobAmount, 0f) * _bobStrength;
            var sway = new Vector3(_turnSway.X + _walkSway.X, _turnSway.Y + _walkSway.Y - (_dip * DipFollow), 0f);
            return Matrix4x4.CreateRotationX(_dip * DipTiltDegreesPerMetre * MathF.PI / 180f) * Matrix4x4.CreateTranslation(bob + sway);
        }
    }
}
