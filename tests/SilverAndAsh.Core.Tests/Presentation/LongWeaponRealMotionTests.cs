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
/// driven tick by tick (the two clips and the courses of <see cref="RealCourses"/>), and after every tick the hands are moved
/// as the game moves them (<see cref="HandsMotion"/>, issue #881: bob, the trailing when turning, the trailing when walking
/// or dashing, the landing dip, the kick) - and the farthest corner of the weapon and of the sleeve must stay below
/// <see cref="WeaponPose.Reach"/> of the eyes.
/// </summary>
public class LongWeaponRealMotionTests(ITestOutputHelper output)
{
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

    [Theory]
    [MemberData(nameof(Weapons))]
    public void The_farthest_point_stays_below_the_reach_in_every_course_of_play(WeaponKind kind)
    {
        var tooFar = new List<string>();
        foreach (var course in RealCourses.All())
        {
            var world = WorldWith(kind);
            var worst = Drive(kind, course.Name, world, course.Played(world), course.Length);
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
        foreach (var course in RealCourses.All())
        {
            foreach (var shotTick in (int[])[12, 20, 35])
            {
                var world = WorldWith(kind);
                var walk = course.Played(world);
                var shots = 0;
                var worst = Drive(kind, $"{course.Name}, shot at {shotTick}", world, tick => walk(tick) with { Shoot = tick == shotTick }, course.Length, () => shots++);
                Assert.True(shots == 1, $"{kind}, {course.Name}, shot at {shotTick}: {shots} shots were fired, expected 1.");
                if (worst >= WeaponPose.Reach)
                {
                    tooFar.Add($"{course.Name}, shot at {shotTick}: {worst:0.0000} m");
                }
            }
        }

        Assert.True(tooFar.Count == 0, $"{kind}: not below {WeaponPose.Reach} m from the eyes in: {string.Join("; ", tooFar)}");
    }

    // Issue #926: the reload in every course of play - a shot first (so there is something to reload), then the reload at
    // several moments of the course, the hand moved by the table of LongWeaponReload on top of the soft movements. The whole
    // reload must have run (ReloadFinished), and the farthest point of the weapon and the sleeve stays below the reach.
    // Since issue #1025 a dash breaks off a reload that is running (in the courses with a dash at tick 15 the reload of tick
    // 10): as a player would, the course presses R again in the tick after - that reload, pressed in the middle of the dash,
    // runs to its end. Only a dash or dodge may break it off.
    [Theory]
    [MemberData(nameof(Weapons))]
    public void The_farthest_point_stays_below_the_reach_while_reloading_in_every_course_of_play(WeaponKind kind)
    {
        var tooFar = new List<string>();
        foreach (var course in RealCourses.All())
        {
            foreach (var reloadTick in (int[])[10, 30])
            {
                var world = WorldWith(kind);
                var walk = course.Played(world);
                var finished = 0;
                int? cancelledAt = null;
                var length = reloadTick + LongWeaponReload.Ticks(kind) + 20;
                var worst = Drive(kind, $"{course.Name}, reload at {reloadTick}", world,
                    tick => walk(tick) with { Shoot = tick == 2, Reload = tick == reloadTick || tick == cancelledAt + 1 }, length,
                    onFinished: () => finished++,
                    onCancelled: (tick, evaded) =>
                    {
                        Assert.True(evaded, $"{kind}, {course.Name}, reload at {reloadTick}: broken off in tick {tick} without a dash or dodge.");
                        Assert.True(cancelledAt is null, $"{kind}, {course.Name}, reload at {reloadTick}: broken off twice.");
                        cancelledAt = tick;
                    });
                Assert.True(finished == 1, $"{kind}, {course.Name}, reload at {reloadTick}: {finished} reloads finished, expected 1.");
                if (worst >= WeaponPose.Reach)
                {
                    tooFar.Add($"{course.Name}, reload at {reloadTick}: {worst:0.0000} m");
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

    private float Drive(
        WeaponKind kind, string name, GameWorld world, Func<int, PlayerInput> input, int ticks, Action? onShot = null, Action? onFinished = null,
        Action<int, bool>? onCancelled = null)
    {
        var hands = new HandsMotion(world.Player.Id);
        var worst = 0f;
        var worstTick = 0;
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Tick(input(tick));
            foreach (var gameEvent in world.Events)
            {
                hands.OnEvent(gameEvent);
                if (gameEvent is ShotFired)
                {
                    onShot?.Invoke();
                }

                if (gameEvent is ReloadFinished)
                {
                    onFinished?.Invoke();
                }

                if (gameEvent is ReloadCancelled)
                {
                    onCancelled?.Invoke(tick, world.Events.Any(e => e is PlayerDashed or PlayerDodged));
                }
            }

            // As the game does it: the events of the tick, then one step of the hands (the frame of the shot advances
            // the kick already, as the game's frame after the tick does).
            hands.Step(SimulationClock.SecondsPerTick, world.Player);
            var reach = Reach(kind, hands.Soft, hands.LongKick, LongWeaponReload.At(kind, hands.ReloadProgress, hands.ReloadWeight));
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
    private static float Reach(WeaponKind kind, Matrix4x4 soft, float kick, LongReloadPose reload)
    {
        var shrink = Matrix4x4.CreateScale(WeaponPose.ShrinkTowardsEye);
        var worst = 0f;
        var turns = new Matrix4x4[LongWeaponPose.Parts.Count];
        LongWeaponPose.Turns(reload, turns);
        for (var index = 0; index < 2; index++)
        {
            var part = WeaponPoseTests.Triangles(LongWeaponPose.Hold(kind)!.File).ToArray()[index];
            var frame = turns[part.Name == LongWeaponPose.Cock ? LongWeaponPose.CockIndex : 0] * Matrix4x4.CreateTranslation(part.Pivot) * LongWeaponPose.Weapon(kind, kick, reload) * soft * shrink;
            worst = Math.Max(worst, part.Corners.Max(corner => Vector3.Transform(corner, frame).Length()));
        }

        WeaponPoseTests.AssertWithinReach(WeaponPose.OldHandFile, LongWeaponPose.Hand(kind, kick, reload) * soft, _ => Matrix4x4.Identity);
        return worst;
    }
}
