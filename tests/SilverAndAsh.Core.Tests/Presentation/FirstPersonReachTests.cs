using System.Globalization;
using System.Numerics;
using System.Runtime.ExceptionServices;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using Xunit.Abstractions;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Every weapon of the first-person view in the real flow of play (issue #881): a real world is driven tick by tick through
/// the courses of <see cref="RealCourses"/>, the hands follow it as in the game (<see cref="HandsMotion"/>: the events of each
/// tick, then one step), and after every tick the weapon and its sleeve are posed as the game draws them
/// (<see cref="DrawnHands"/>). Guns are fired - not at all, again and again (the trigger pulled every other tick: shot after shot, and the reload when empty), and a
/// single shot at every tick of the course in a run of its own -, melee weapons swung - not at all, a quick swing at every
/// tick, and a charged swing. The farthest drawn point must stay at least a millimetre below <see cref="WeaponPose.Reach"/> of the eyes; the worst
/// case is printed, also when green.
/// </summary>
public class FirstPersonReachTests(ITestOutputHelper output)
{
    // How long a shot or a swing is followed after it: the longest kick (the blunderbuss with its settling, half a second)
    // and the longest swing (the hunter's axe, a share of its cooldown) are over well within it.
    private const int Follow = 90;

    // How far every weapon stays below the reach in the worst case found: real room, not a hair's breadth - a case the
    // search has not hit may lie a little further out (review of PR 883).
    private const float Clearance = 0.001f;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    public static TheoryData<WeaponKind> RangedWeapons =>
        new(WeaponKind.Pistol, WeaponKind.StakeCrossbow, WeaponKind.ThrowingKnives, WeaponKind.Rifle, WeaponKind.Blunderbuss);

    public static TheoryData<WeaponKind> MeleeWeapons =>
        new(WeaponKind.SilverBlade, WeaponKind.Club, WeaponKind.HuntersAxe, WeaponKind.Whip);

    private readonly record struct Worst(float Value, string Where)
    {
        public static Worst None { get; } = new(0f, "nowhere");

        public Worst Max(Worst other) => other.Value > Value ? other : this;
    }

    // The 18 cases share nothing (each drives its own worlds; Templates is only read) and each takes 12 to 25 s in Debug
    // (issue #1161): they all start with the first case that asks and run side by side (SharedRuns). A run collects what the
    // case prints; the case prints it when its run is done, and a failure of the run is thrown again there.
    private enum Case
    {
        Ranged,
        Melee,
        Jerk,
    }

    private sealed class Log
    {
        public List<string> Lines { get; } = [];

        public void WriteLine(string line) => Lines.Add(line);
    }

    private sealed record Finished(IReadOnlyList<string> Lines, ExceptionDispatchInfo? Failure);

    private static readonly SharedRuns<(Case, WeaponKind), Finished> Runs = new(
        Cases(Case.Ranged, RangedWeapons).Concat(Cases(Case.Melee, MeleeWeapons)).Concat(Cases(Case.Jerk, AllWeapons)),
        Run);

    private static IEnumerable<(Case, WeaponKind)> Cases(Case which, TheoryData<WeaponKind> weapons)
    {
        foreach (var row in weapons)
        {
            yield return (which, row);
        }
    }

    private static Finished Run((Case Case, WeaponKind Kind) key)
    {
        var log = new Log();
        try
        {
            switch (key.Case)
            {
                case Case.Ranged:
                    RangedWeaponStaysWithinReach(key.Kind, log);
                    break;
                case Case.Melee:
                    MeleeWeaponStaysWithinReach(key.Kind, log);
                    break;
                default:
                    WeaponStaysWithinReachThroughAJerk(key.Kind, log);
                    break;
            }

            return new(log.Lines, null);
        }
        catch (Exception exception)
        {
            return new(log.Lines, ExceptionDispatchInfo.Capture(exception));
        }
    }

    private void Replay(Finished finished)
    {
        foreach (var line in finished.Lines)
        {
            output.WriteLine(line);
        }

        finished.Failure?.Throw();
    }

    [Theory]
    [MemberData(nameof(RangedWeapons))]
    public void Every_drawn_point_of_a_ranged_weapon_stays_within_reach_in_every_course_of_play(WeaponKind kind) =>
        Replay(Runs.Get((Case.Ranged, kind)));

    private static void RangedWeaponStaysWithinReach(WeaponKind kind, Log output)
    {
        var drawn = new DrawnHands();
        var worst = Worst.None;
        foreach (var course in RealCourses.All())
        {
            var sway = new Sway();
            var none = Drive(kind, course, "no shot", _ => false, 0, course.Length, drawn, sway, out var shots);
            Assert.True(shots == 0, $"{kind}, {course.Name}: {shots} shots without pulling the trigger.");

            // On past the course until the slowest reload (the crossbow's) has brought the next shot.
            var again = Drive(kind, course, "firing again and again", tick => tick % 2 == 0, 0, course.Length + Follow + Follow, drawn, sway, out shots);
            Assert.True(shots > 1, $"{kind}, {course.Name}: only {shots} shot(s) pulling the trigger again and again.");

            var single = Worst.None;
            for (var shotTick = 0; shotTick < course.Length; shotTick++)
            {
                var at = shotTick;
                single = single.Max(Drive(kind, course, $"shot at {at}", tick => tick == at, at, at + Follow, drawn, sway, out shots));
                Assert.True(shots == 1, $"{kind}, {course.Name}, shot at {at}: {shots} shots, expected 1.");
            }

            worst = worst.Max(Course(output, kind, course, sway, none, again, single));
        }

        Report(output, kind, worst);
    }

    [Theory]
    [MemberData(nameof(MeleeWeapons))]
    public void Every_drawn_point_of_a_melee_weapon_stays_within_reach_in_every_course_of_play(WeaponKind kind) =>
        Replay(Runs.Get((Case.Melee, kind)));

    private static void MeleeWeaponStaysWithinReach(WeaponKind kind, Log output)
    {
        var drawn = new DrawnHands();
        var worst = Worst.None;
        var charge = WorldWith(kind).Player.MeleeCharge.FullTicks;
        foreach (var course in RealCourses.All())
        {
            var sway = new Sway();
            var none = Drive(kind, course, "no swing", _ => false, 0, course.Length, drawn, sway, out var swings);
            Assert.True(swings == 0, $"{kind}, {course.Name}: {swings} swings without pressing.");

            // Held from tick 5 until a little after it is fully charged, then let go.
            var release = 5 + charge + 20;
            var charged = Drive(kind, course, "charged", tick => tick >= 5 && tick < release, 0, release + Follow, drawn, sway, out swings);
            Assert.True(swings == 1, $"{kind}, {course.Name}, charged: {swings} swings, expected 1.");

            var quick = Worst.None;
            for (var swingTick = 0; swingTick < course.Length; swingTick++)
            {
                var at = swingTick;
                quick = quick.Max(Drive(kind, course, $"quick swing at {at}", tick => tick == at, at, at + Follow, drawn, sway, out swings));
                Assert.True(swings == 1, $"{kind}, {course.Name}, quick swing at {at}: {swings} swings, expected 1.");
            }

            worst = worst.Max(Course(output, kind, course, sway, none, charged, quick));
        }

        Report(output, kind, worst);
    }

    // The jerk at several moments and pitches, and at every frame rate (review of PR 883): the game draws as many frames as
    // the screen allows, the view turns in each of them and the hands step by the frame's time. The jerk starts at several
    // ticks against the jump (tick 5) and the dash (tick 15), with several pitches of the view and in sixteen directions; the
    // button (a shot or a quick swing) is pressed at every tick of the window before and into the jerk, where its kick or
    // swing meets the hands at their cap, and not at all. All of it runs at one frame per tick (60 frames per second); the
    // worst ways through it run again at 4 and at 16 frames per tick (240 and 960 frames per second) - running all of it
    // that often would take minutes.
    public static TheoryData<WeaponKind> AllWeapons =>
        new(WeaponKind.Pistol, WeaponKind.StakeCrossbow, WeaponKind.ThrowingKnives, WeaponKind.Rifle, WeaponKind.Blunderbuss,
            WeaponKind.SilverBlade, WeaponKind.Club, WeaponKind.HuntersAxe, WeaponKind.Whip);

    private static readonly float[] JerkPitches = [0.2f, 0.4f, 0.7f];
    private static readonly int[] JerkStarts = [20, 23, 26, 29];
    private static readonly int[] FasterFrames = [4, 16];
    private const int PressBefore = 14;
    private const int PressInto = 3;
    private const int WorstWaysAgain = 24;

    [Theory]
    [MemberData(nameof(AllWeapons))]
    public void Every_drawn_point_stays_within_reach_through_a_jerk_at_any_moment_and_any_frame_rate(WeaponKind kind) =>
        Replay(Runs.Get((Case.Jerk, kind)));

    private static void WeaponStaysWithinReachThroughAJerk(WeaponKind kind, Log output)
    {
        var drawn = new DrawnHands();
        var press = Weapons.Info(kind).Hand == WeaponHand.Melee ? "quick swing" : "shot";
        var ways = new List<(RealCourses.Course Course, int? At, Worst Worst)>();
        foreach (var pitch in JerkPitches)
        {
            foreach (var from in JerkStarts)
            {
                foreach (var course in RealCourses.Jerks(pitch, from))
                {
                    var sway = new Sway();
                    ways.Add((course, null, Way(kind, course, null, press, drawn, sway, 1)));
                    for (var at = from - PressBefore; at <= from + PressInto; at++)
                    {
                        ways.Add((course, at, Way(kind, course, at, press, drawn, sway, 1)));
                    }

                    AssertReachedCap(kind, course, sway);
                }
            }
        }

        var worst = ways.Aggregate(Worst.None, (a, way) => a.Max(way.Worst));
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{kind} at 1 frame per tick: farthest drawn point {worst.Value:0.0000} m ({worst.Where})"));
        foreach (var frames in FasterFrames)
        {
            var faster = Worst.None;
            foreach (var (course, at, _) in ways.OrderByDescending(way => way.Worst.Value).Take(WorstWaysAgain))
            {
                var sway = new Sway();
                faster = faster.Max(Way(kind, course, at, press, drawn, sway, frames));
                AssertReachedCap(kind, course, sway);
            }

            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{kind} at {frames} frames per tick: farthest drawn point {faster.Value:0.0000} m ({faster.Where})"));
            worst = worst.Max(faster);
        }

        Report(output, kind, worst);
    }

    // One way through a jerk course: the button pressed at tick at, or not at all, at frames frames per tick.
    private static Worst Way(WeaponKind kind, RealCourses.Course course, int? at, string press, DrawnHands drawn, Sway sway, int frames)
    {
        if (at is not { } tick)
        {
            var none = Drive(kind, course, $"no {press}", _ => false, 0, course.Length, drawn, sway, out var count, frames);
            Assert.True(count == 0, $"{kind}, {course.Name}: {count} without pressing.");
            return none with { Where = $"{course.Name}, {none.Where}" };
        }

        var pressed = Drive(kind, course, $"{press} at {tick}", t => t == tick, tick, Math.Max(course.Length, tick + 40), drawn, sway, out var once, frames);
        Assert.True(once == 1, $"{kind}, {course.Name}, {press} at {tick}: {once}, expected 1.");
        return pressed with { Where = $"{course.Name}, {pressed.Where}" };
    }

    // A course that must reach the cap of the trailing (the jerk) has to - not only in the arithmetic, also in what is drawn.
    private static void AssertReachedCap(WeaponKind kind, RealCourses.Course course, Sway sway) =>
        Assert.True(
            !course.ReachesCap || (sway.CappedTicks > 0 && sway.Most >= HandsMotion.MaxTurnSway - 1e-6f),
            string.Create(CultureInfo.InvariantCulture, $"{kind}, {course.Name}: the drawn hands never reached the cap of their trailing ({HandsMotion.MaxTurnSway} m), only {sway.Most:0.000000} m, capped in {sway.CappedTicks} frames."));

    // Prints the worst case of each way through one course and how far the hands trailed behind the turning view, and gives
    // the worst of them, named with the course. A course that must reach the cap of the trailing (the jerk) has to.
    private static Worst Course(Log output, WeaponKind kind, RealCourses.Course course, Sway sway, params Worst[] ways)
    {
        var each = ways.Select(way => string.Create(CultureInfo.InvariantCulture, $"{way.Value:0.0000} m ({way.Where})"));
        output.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{kind} - {course.Name}: {string.Join("; ", each)}; trailing up to {sway.Most:0.0000} m, at the cap of {HandsMotion.MaxTurnSway} m in {sway.CappedTicks} ticks"));
        AssertReachedCap(kind, course, sway);
        var worst = ways.Aggregate(Worst.None, (a, b) => a.Max(b));
        return worst with { Where = $"{course.Name}, {worst.Where}" };
    }

    private static void Report(Log output, WeaponKind kind, Worst worst)
    {
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{kind}: farthest drawn point {worst.Value:0.0000} m ({worst.Where}), reach {WeaponPose.Reach} m"));
        Assert.True(
            worst.Value <= WeaponPose.Reach - Clearance,
            string.Create(CultureInfo.InvariantCulture, $"{kind}: a drawn point lies {worst.Value:0.0000} m from the eyes ({worst.Where}), not {Clearance * 1000f:0} mm below {WeaponPose.Reach} m."));
    }

    // A world with the weapon in the hand: a ranged weapon in the slot after the pistol (as in the clips), a melee weapon
    // in the left hand.
    private static GameWorld WorldWith(WeaponKind kind)
    {
        var world = new PhotoStudio(Templates, Balance.Default).Arena('D', 10);
        if (Weapons.Info(kind).Hand == WeaponHand.Melee)
        {
            world.Player.EquipMelee(kind);
        }
        else if (kind != WeaponKind.Pistol)
        {
            world.Player.Equip(1, kind);
            world.Tick(PlayerInput.None with { SelectSlot = 1 });
        }

        return world;
    }

    // Drives one course with the weapon's button pressed at the ticks pressed says (the trigger of a ranged weapon, the
    // button of a melee weapon), as the game does it with frames frames per tick (1 = 60 frames per second): in each frame
    // the view turns by its share of the tick's turning; in the first frame of a tick the world ticks and the hands get the
    // tick's events; then the hands step by the frame's time. Measures every frame from tick measureFrom on (before it the
    // run is the same as without the button) and counts the shots or swings.
    private static Worst Drive(WeaponKind kind, RealCourses.Course course, string name, Func<int, bool> pressed, int measureFrom, int ticks, DrawnHands drawn, Sway sway, out int count, int frames = 1)
    {
        var world = WorldWith(kind);
        var melee = Weapons.Info(kind).Hand == WeaponHand.Melee;
        var hands = new HandsMotion(world.Player.Id);
        var worst = new DrawnHands.Reach(0f, 0f);
        var worstTick = -1;
        count = 0;
        for (var tick = 0; tick < ticks; tick++)
        {
            var playing = tick < course.Length;
            var look = playing ? course.Look(tick) / frames : Vector2.Zero;
            for (var frame = 0; frame < frames; frame++)
            {
                if (look != Vector2.Zero)
                {
                    world.Player.Look(PlayerInput.None with { Look = look });
                }

                if (frame == 0)
                {
                    var walk = playing ? course.Input(tick) : PlayerInput.None;
                    world.Tick(melee ? walk with { Melee = pressed(tick) } : walk with { Shoot = pressed(tick) });
                    foreach (var gameEvent in world.Events)
                    {
                        hands.OnEvent(gameEvent);
                        count += gameEvent switch
                        {
                            MeleeSwung when melee => 1,
                            ShotFired when !melee => 1,
                            _ => 0,
                        };
                    }
                }

                hands.Step(SimulationClock.SecondsPerTick / frames, world.Player);
                sway.Saw(hands);
                if (tick >= measureFrom)
                {
                    var reach = melee ? drawn.Melee(hands) : drawn.Ranged(hands);
                    if (reach.Farthest > worst.Farthest)
                    {
                        worst = reach;
                        worstTick = tick;
                    }
                }
            }
        }

        var part = worst.Weapon >= worst.Sleeve ? "weapon" : "sleeve";
        var at = frames == 1 ? "" : string.Create(CultureInfo.InvariantCulture, $", {frames} frames per tick");
        return new(worst.Farthest, string.Create(CultureInfo.InvariantCulture, $"{name}, tick {worstTick}, {part}{at}"));
    }

    // How far the hands trailed behind the turning view in the runs of one course, and in how many ticks the trailing hit
    // its cap (HandsMotion.TurnSwayCapped).
    private sealed class Sway
    {
        public float Most { get; private set; }

        public int CappedTicks { get; private set; }

        public void Saw(HandsMotion hands)
        {
            Most = MathF.Max(Most, hands.TurnSway);
            CappedTicks += hands.TurnSwayCapped ? 1 : 0;
        }
    }
}
