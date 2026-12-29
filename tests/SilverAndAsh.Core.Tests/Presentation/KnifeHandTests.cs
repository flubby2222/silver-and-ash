using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The hand that throws the knives (issue #1459), driven by the game tick by tick: three throws, the empty hand, the
/// reload, a weapon switch in the middle of a throw. What the hand shows is always what the HUD says, knives change only
/// where nobody sees it, nothing covers the crosshair, no knife runs through the hand and nothing reaches into a wall.
/// </summary>
public class KnifeHandTests
{
    private static readonly RangedBalance Knives = Balance.Default.ThrowingKnives;
    private static readonly int WaitTicks = SimulationClock.SecondsToTicks(Knives.Cooldown);
    private static readonly int ReloadTicks = SimulationClock.SecondsToTicks(Knives.ReloadTime);

    // Ticks after a dodge in which the hand is back at rest.
    private const int AfterDodge = 40;

    // The farthest the hand goes in one tick (metres), going over into a throw pressed on its way.
    private const float FarthestHandStep = 0.065f;

    internal static readonly (string Name, Vector3 Pivot, Vector3[] Corners, int[] Triangles)[] HandFile =
        [.. KnifeHandPose.Parts.Select(part => WeaponPoseTests.Triangles(KnifeHandPose.HandFile).Single(read => read.Name == part.Name))];

    internal static readonly Rig HandRig = new(KnifeHandPose.Parts, [.. HandFile.Select(part => part.Pivot)]);

    internal static readonly (string Name, Vector3 Pivot, Vector3[] Corners, int[] Triangles) Knife =
        Assert.Single(WeaponPoseTests.Triangles(ThrowingKnivesPose.KnifeFile));

    // ---- the files -------------------------------------------------------------------------------------------------

    [Fact]
    public void The_weapon_in_the_picture_keeps_to_1500_triangles()
    {
        // One posture of thumb and forefinger is drawn at a time, with all three knives (art bible, W1).
        var hand = HandFile.Where((_, index) => index is not (KnifeHandPose.GripIndex + 1 or KnifeHandPose.GripIndex + 2)).Sum(part => part.Triangles.Length / 3);
        var drawn = hand + (ThrowingKnivesPose.Count * Knife.Triangles.Length / 3);

        Assert.True(drawn <= 1500, $"{drawn} triangles in the picture");
    }

    [Fact]
    public void Thumb_and_forefinger_have_the_same_corners_in_the_same_order_in_every_posture()
    {
        var first = HandFile[KnifeHandPose.GripIndex];
        for (var posture = 1; posture < KnifeHandPose.GripCount; posture++)
        {
            var other = HandFile[KnifeHandPose.GripIndex + posture];
            Assert.Equal(first.Triangles, other.Triangles);
            Assert.Equal(first.Corners.Length, other.Corners.Length);
            Assert.Equal(first.Pivot, other.Pivot);
        }
    }

    // ---- the knives in the hand and the number of the HUD ----------------------------------------------------------

    [Fact]
    public void Hand_and_HUD_show_the_same_number_of_knives_in_every_tick_of_three_throws_and_the_reload()
    {
        var frames = Play(World(), ThrowsAndReload).ToList();

        Assert.All(frames, frame => Assert.True(frame.Picture.Stock.Count == frame.Hud, $"{frame}: the hand shows {frame.Picture.Stock}"));
        Assert.Equal([3, 2, 1, 0, 3], Changes(frames.Select(frame => frame.Hud)));
        Assert.Equal(ReloadTicks, frames.Count(frame => frame.Reloading));
    }

    [Fact]
    public void Hand_and_HUD_agree_when_a_reload_is_broken_off_by_another_weapon()
    {
        // Two knives thrown, the reload well past the point where the new knives are in the hand, then the pistol and back.
        var reload = 2 * WaitTicks;
        var away = reload + (int)(ReloadTicks * 0.6f);
        var frames = Play(World(), tick => PlayerInput.None with
        {
            Shoot = tick == 0 || tick == WaitTicks,
            Reload = tick == reload,
            SelectSlot = tick == away ? 1 : tick == away + 20 ? 0 : null,
        }, away + 60).ToList();

        Assert.All(frames.Where(frame => frame.Drawn), frame => Assert.True(frame.Picture.Stock.Count == frame.Hud, $"{frame}: the hand shows {frame.Picture.Stock}"));
        Assert.Contains(frames, frame => frame.Hud == 3 && frame.Reloading);
        Assert.Equal(1, frames[^1].Hud);
        Assert.Equal(1, frames[^1].Picture.Stock.Count);
    }

    [Theory]
    [InlineData(3, true, 2)]
    [InlineData(2, true, 1)]
    [InlineData(1, true, 0)]
    [InlineData(0, false, 0)]
    public void At_rest_one_knife_is_held_and_the_others_stand_between_the_fingers(int rounds, bool holds, int spare)
    {
        var magazine = new Magazine(3, 1f);
        while (magazine.Rounds > rounds)
        {
            magazine.TryTake();
        }

        var stock = KnifeHandMotion.Stock(magazine, KnifeHandMotion.WaitTicks);

        Assert.Equal(new KnifeStock(holds, spare), stock);
        Assert.Equal(rounds, Enumerable.Range(0, ThrowingKnivesPose.Count).Count(stock.Shows));
    }

    [Fact]
    public void Knives_come_and_change_their_place_only_below_the_picture()
    {
        var frames = Play(World(), ThrowsAndReload).ToList();
        var changes = 0;
        foreach (var (before, now) in frames.Zip(frames.Skip(1)))
        {
            // Out of the hand a knife goes in sight: that is the throw.
            if (now.Picture.Stock == before.Picture.Stock || now.Fired)
            {
                continue;
            }

            changes++;
            for (var index = 0; index < ThrowingKnivesPose.Count; index++)
            {
                if (now.Picture.Stock.Shows(index) != before.Picture.Stock.Shows(index))
                {
                    Assert.All(Corners(Knife, now.Picture.Knife(index)), corner => Assert.True(
                        corner.Y < -corner.Z * WeaponPoseTests.HalfHeight, $"{now}: knife {index} changes in the picture, at {corner}"));
                }
            }
        }

        // The next knife after the first and the second throw, and the reload.
        Assert.Equal(3, changes);
    }

    // ---- R, another weapon, a blow or a dash in any tick after a throw (review of PR 1739) -----------------------------

    /// <summary>The usual wait and reload, with consecrated ammunition (a shorter wait) and with the Quickdraw Holster (a shorter reload).</summary>
    public static TheoryData<int, bool, bool> Throws
    {
        get
        {
            var data = new TheoryData<int, bool, bool>();
            for (var thrown = 1; thrown <= ThrowingKnivesPose.Count; thrown++)
            {
                data.Add(thrown, false, false);
                data.Add(thrown, true, false);
                data.Add(thrown, false, true);
                data.Add(thrown, true, true);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Throws))]
    public void R_in_any_tick_after_a_throw_lets_no_knife_appear_vanish_or_jump_in_the_picture(int thrown, bool consecrated, bool holster)
    {
        var fastest = FastestStep(consecrated);
        for (var wait = 1; wait <= WaitTicks + 1; wait++)
        {
            var (frames, last) = AfterThrows(thrown, consecrated, holster, (tick, world) => PlayerInput.None with { Reload = tick == wait }, wait + ReloadTicks + 5);
            var when = $"R {wait} ticks after throw {thrown}";

            AssertKnivesChangeOutOfSight(frames, fastest, when);
            Assert.All(frames, frame => Assert.True(frame.Picture.Stock.Count == frame.Hud, $"{when}, {frame}: the hand shows {frame.Picture.Stock}"));
            Assert.Contains(frames.Skip(last), frame => frame.Reloading);
            Assert.Equal(new KnifeStock(true, 2), frames[^1].Picture.Stock);
            Assert.Equal(KnifeHandMotion.Rest, frames[^1].Row);
        }
    }

    [Theory]
    [MemberData(nameof(Throws))]
    public void Another_weapon_in_any_tick_after_a_throw_lets_no_knife_appear_vanish_or_jump_in_the_picture(int thrown, bool consecrated, bool holster)
    {
        var fastest = FastestStep(consecrated);

        // Away in every tick of the wait and back, at once or later, with and without R as soon as the knives are drawn.
        for (var away = 1; away <= WaitTicks + 1; away++)
        {
            foreach (var (back, reload) in new[] { (1, false), (1, true), (17, false), (17, true) })
            {
                var (frames, _) = AfterThrows(thrown, consecrated, holster, (tick, world) => PlayerInput.None with
                {
                    SelectSlot = tick == away ? 1 : tick == away + back ? 0 : null,
                    Reload = reload && tick == away + back + 1,
                }, away + back + WaitTicks + 5);

                AssertKnivesChangeOutOfSight(frames, fastest, $"away {away} ticks after throw {thrown}, back {back} later{(reload ? ", R" : "")}");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Throws))]
    public void A_blow_of_the_other_hand_in_any_tick_after_a_throw_changes_nothing_of_the_knives(int thrown, bool consecrated, bool holster)
    {
        var (without, _) = AfterThrows(thrown, consecrated, holster, (tick, world) => PlayerInput.None, WaitTicks + 30);
        AssertKnivesChangeOutOfSight(without, FastestStep(consecrated), $"after throw {thrown}");
        for (var blow = 1; blow <= WaitTicks + 1; blow++)
        {
            var swung = false;
            var (frames, _) = AfterThrows(thrown, consecrated, holster, (tick, world) =>
            {
                swung |= world.Events.OfType<MeleeSwung>().Any();
                return PlayerInput.None with { Melee = tick == blow };
            }, WaitTicks + 30);

            Assert.True(swung, $"The test needs a blow at tick {blow}.");
            Assert.Equal(without.Select(frame => (frame.Row, frame.Picture)), frames.Select(frame => (frame.Row, frame.Picture)));
        }
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void A_dodge_that_breaks_off_an_early_reload_before_the_new_knives_come_lets_the_hand_come_up_without_a_jump(int thrown, bool holster)
    {
        // Coming up it catches up with the wait: at most as fast as with consecrated ammunition.
        var fastest = FastestStep(consecrated: true);
        var before = ReloadTicks * KnifeHandMotion.RefilledAt * (holster ? 1f - Balance.Default.Items.QuickdrawHolsterReload : 1f);
        var broken = 0;
        for (var wait = 1; wait <= WaitTicks; wait += 3)
        {
            for (var dodge = 1; dodge < before; dodge += 3)
            {
                var (frames, last) = AfterThrows(thrown, false, holster, (tick, world) => PlayerInput.None with
                {
                    Reload = tick == wait,
                    Dash = tick == wait + dodge,
                }, wait + dodge + WaitTicks + 10);

                broken += frames[last + wait].Reloading && !frames[last + wait + dodge].Reloading ? 1 : 0;
                AssertKnivesChangeOutOfSight(frames, fastest, $"R {wait} ticks after throw {thrown}, dodge {dodge} later");
                Assert.Equal(KnifeHandMotion.Rest, frames[^1].Row);
                Assert.Equal(ThrowingKnivesPose.Count - thrown, frames[^1].Picture.Stock.Count);
            }
        }

        Assert.True(broken > 100, $"The test needs the dodge to break the reload off: {broken}");
    }

    // ---- a reload broken off by a dodge after the new knives came (issue #1751) -------------------------------------------

    [Theory]
    [MemberData(nameof(Throws))]
    public void A_dodge_in_any_tick_of_a_reload_lets_no_knife_appear_vanish_or_jump_in_the_picture(int thrown, bool consecrated, bool holster)
    {
        // The hand goes down and comes up at most as fast as with consecrated ammunition.
        var fastest = FastestStep(consecrated: true);
        var (late, left) = (0, ThrowingKnivesPose.Count - thrown);
        var length = (int)(ReloadTicks * (holster ? 1f - Balance.Default.Items.QuickdrawHolsterReload : 1f));
        for (var dodge = 1; dodge < length; dodge++)
        {
            var (frames, last) = AfterThrows(thrown, consecrated, holster, (tick, world) => PlayerInput.None with
            {
                Reload = tick == WaitTicks + 2,
                Dash = tick == WaitTicks + 2 + dodge,
            }, WaitTicks + 2 + dodge + AfterDodge);
            var broken = last + WaitTicks + 2 + dodge;
            if (!frames[broken - 1].Reloading || frames[broken].Reloading)
            {
                continue;   // so late in the reload the dodge waits for its end
            }

            var when = $"dodge {dodge} ticks after R, {thrown} thrown";
            AssertKnivesChangeOutOfSight(frames, fastest, when);
            Assert.All(frames.Skip(broken), frame => Assert.True(frame.Hud == left, $"{when}, {frame}: the magazine has {left}"));
            Assert.Equal(left, frames[^1].Picture.Stock.Count);
            Assert.Equal(left == 0 ? KnifeHandMotion.Empty : KnifeHandMotion.Rest, frames[^1].Row);
            late += frames[broken - 1].Hud > left ? 1 : 0;
        }

        Assert.True(late > 15, $"The test needs dodges after the new knives came: {late}");
    }

    [Theory]
    [MemberData(nameof(Throws))]
    public void R_soon_after_the_dodge_that_broke_a_reload_off_moves_the_hand_without_a_jump(int thrown, bool consecrated, bool holster)
    {
        var fastest = FastestStep(consecrated: true);
        var again = 0;
        for (var dodge = 1; dodge < ReloadTicks; dodge += 3)
        {
            foreach (var pause in new[] { 1, 2, 3, 6, 10, 15, 21 })
            {
                var second = WaitTicks + 2 + dodge + pause;
                var (frames, last) = AfterThrows(thrown, consecrated, holster, (tick, world) => PlayerInput.None with
                {
                    Reload = tick == WaitTicks + 2 || tick == second,
                    Dash = tick == second - pause,
                }, second + ReloadTicks + 5);
                if (frames[last + second - pause].Reloading || !frames[last + second].Reloading)
                {
                    continue;
                }

                again++;
                var when = $"dodge {dodge} ticks after R, R again {pause} later, {thrown} thrown";
                AssertKnivesChangeOutOfSight(frames, fastest, when);

                // It turns round where it is: no more coming up before it goes down for the new knives.
                var down = frames.Skip(last + second - 1).TakeWhile((frame, index) => index == 0 || frame.Progress < KnifeHandMotion.RefilledAt).ToList();
                Assert.All(down.Zip(down.Skip(1)), pair => Assert.True(
                    pair.Second.Row.Shift.Y < pair.First.Row.Shift.Y + 0.005f, $"{when}, {pair.Second}: the hand comes up from {pair.First.Row} to {pair.Second.Row}"));
                Assert.Equal(new KnifeStock(true, 2), frames[^1].Picture.Stock);
                Assert.Equal(KnifeHandMotion.Rest, frames[^1].Row);
            }
        }

        // With the holster only the first 39 ticks of a reload can be broken off: 13 dodges, 7 pauses each.
        Assert.True(again > 80, $"The test needs a second reload: {again}");
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void A_throw_soon_after_the_dodge_lets_only_the_thrown_knife_go_in_the_picture(int thrown, bool consecrated)
    {
        // The hand still carries knives the magazine does not have: after the throw they go below the picture, not in it.
        var fastest = FastestStep(consecrated: true);
        var (wait, left) = (WaitTicks + 2, ThrowingKnivesPose.Count - thrown - 1);
        for (var pause = 1; pause <= 30; pause++)
        {
            foreach (var (dodge, reload) in new[] { (40, 0), (60, 0), (60, 1), (60, 10), (60, 22), (60, 30) })
            {
                var shot = wait + dodge + pause;
                var (frames, last) = AfterThrows(thrown, consecrated, false, (tick, world) => PlayerInput.None with
                {
                    Reload = tick == wait || (reload > 0 && tick == shot + reload),
                    Dash = tick == wait + dodge,
                    Shoot = tick == shot,
                }, shot + reload + ReloadTicks + 5);
                var when = $"dodge {dodge} ticks after R, throw {pause} later{(reload > 0 ? $", R {reload} later" : "")}, {thrown} thrown";

                Assert.True(frames[last + shot].Fired, when);
                Assert.False(frames[last + shot].Picture.Stock.Holds, when);

                // The knives between the other fingers stay in this tick, unless they are below the picture already.
                var before = frames[last + shot - 1].Picture;
                Assert.True(frames[last + shot].Picture.Stock.Spare >= before.Stock.Spare
                    || Enumerable.Range(1, before.Stock.Spare).All(index => PixelsAboveTheEdge(before.Knife(index)) < 0f), when);

                // The hand goes over into the throw faster than any other way: only what comes after it is measured here.
                AssertKnivesChangeOutOfSight(frames.Skip(last + shot).ToList(), float.MaxValue, when);
                AssertKnivesChangeOutOfSight(frames.Skip(last + shot + 6).ToList(), fastest, when);
                Assert.Equal(reload > 0 ? 3 : left, frames[^1].Picture.Stock.Count);
                Assert.Equal(reload == 0 && left == 0 ? KnifeHandMotion.Empty : KnifeHandMotion.Rest, frames[^1].Row);
            }
        }
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void A_throw_in_any_tick_after_the_dodge_never_brings_the_hand_back_with_more_knives_than_there_are(int thrown, bool consecrated)
    {
        // Every tick in which a dodge breaks the reload off with the new knives in the hand, and every tick of the way down and up after it.
        var wait = WaitTicks + 2;
        var (carrying, alreadyBelow, highest) = (0, 0, 0f);
        for (var dodge = (int)(ReloadTicks * KnifeHandMotion.RefilledAt) + 1; dodge < ReloadTicks; dodge++)
        {
            for (var pause = 1; pause <= 26; pause++)
            {
                var shot = wait + dodge + pause;
                var (frames, last) = AfterThrows(thrown, consecrated, false, (tick, world) => PlayerInput.None with
                {
                    Reload = tick == wait,
                    Dash = tick == wait + dodge,
                    Shoot = tick == shot,
                }, shot + AfterDodge);
                if (frames[last + wait + dodge].Reloading)
                {
                    continue;   // so late in the reload the dodge waits for its end
                }

                Assert.True(frames[last + shot].Fired, $"dodge {dodge}, throw {pause} later");
                var after = frames.Skip(last + shot - 1).Select(frame => (Frame: frame, Above: Above(frame))).ToList();
                carrying += after[0].Frame.Picture.Stock.Count > after[0].Frame.Hud ? 1 : 0;
                alreadyBelow += after[0].Frame.Picture.Stock.Count > after[0].Frame.Hud && after[0].Above.All(above => above < 0f) ? 1 : 0;

                // Also from below the picture the hand comes up into the throw, before it goes down for the next knife.
                Assert.True(consecrated || after.Skip(1).Take(20).Max(frame => frame.Frame.Row.Shift.Y) > -0.04f, $"dodge {dodge}, throw {pause} later: the throw is not to be seen");
                var gone = false;
                foreach (var (before, now) in after.Zip(after.Skip(1)))
                {
                    string When() => $"dodge {dodge} ticks after R, throw {pause} later, {thrown} thrown, {now.Frame}";
                    var tooMany = now.Frame.Picture.Stock.Count > now.Frame.Hud && Enumerable.Range(0, ThrowingKnivesPose.Count).Any(index => now.Frame.Picture.Stock.Shows(index) && now.Above[index] > 0f);
                    gone |= before.Above.All(above => above < 0f);
                    if (tooMany && gone)
                    {
                        Assert.Fail($"{When()}: the hand was below the picture and comes back with {now.Frame.Picture.Stock}");
                    }

                    if (tooMany && before.Frame.Row.Shift.Y < KnifeHandMotion.Down.Shift.Y / 2f && now.Frame.Row.Shift.Y > before.Frame.Row.Shift.Y)
                    {
                        Assert.Fail($"{When()}: the hand comes up again with {now.Frame.Picture.Stock}");
                    }

                    // The knife it held is thrown; the others change below the picture.
                    for (var index = now.Frame.Fired ? 1 : 0; index < ThrowingKnivesPose.Count; index++)
                    {
                        var stood = before.Frame.Picture.Stock.Shows(index);
                        if (stood != now.Frame.Picture.Stock.Shows(index) && (stood ? before : now).Above[index] >= 0f)
                        {
                            Assert.Fail($"{When()}: knife {index} changes in the picture");
                        }
                    }

                    var step = (now.Frame.Row.Shift - before.Frame.Row.Shift).Length();
                    highest = MathF.Max(highest, step);
                    if (step > FarthestHandStep)
                    {
                        Assert.Fail($"{When()}: the hand jumps {step * 100f:0.0} cm");
                    }
                }
            }
        }

        Assert.True(carrying > 200 && alreadyBelow > 40, $"The test needs throws with knives left over: {carrying}, below the picture {alreadyBelow}, farthest step {highest * 100f:0.0} cm");

        static float[] Above(Frame frame) => [.. Enumerable.Range(0, ThrowingKnivesPose.Count).Select(index => PixelsAboveTheEdge(frame.Picture.Knife(index)))];
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void What_follows_the_dodge_within_the_same_frame_is_seen_all_the_same(bool reload)
    {
        // Thirty pictures a second: two ticks for each, and the dodge and the next key fall into the same one.
        var world = World();
        var hands = new HandsMotion(world.Player.Id);
        var (first, dodge) = (WaitTicks + 4, WaitTicks + 4 + 60);
        var stocks = new List<(int Tick, KnifeStock Stock, bool Below)>();
        for (var tick = 0; tick < dodge + 60; tick++)
        {
            world.Tick(PlayerInput.None with
            {
                Shoot = tick == 1 || (!reload && tick == dodge + 1),
                Reload = tick == first || (reload && tick == dodge + 1),
                Dash = tick == dodge,
            });
            foreach (var gameEvent in world.Events)
            {
                hands.OnEvent(gameEvent);
            }

            if (tick % 2 == 1)
            {
                hands.Step(2 * SimulationClock.SecondsPerTick, world.Player);
                var picture = hands.Knives(HandRig);
                stocks.Add((tick, picture.Stock, Enumerable.Range(0, ThrowingKnivesPose.Count).All(index => PixelsAboveTheEdge(picture.Knife(index)) < 0f)));
            }
        }

        Assert.Equal(new KnifeStock(true, 2), stocks.Single(frame => frame.Tick == dodge - 1).Stock);
        Assert.Equal(new KnifeStock(reload, 2), stocks.Single(frame => frame.Tick == dodge + 1).Stock);

        // From there on the knives change only below the picture.
        var after = stocks.Where(frame => frame.Tick > dodge).ToList();
        var changes = after.Zip(after.Skip(1)).Where(pair => pair.First.Stock != pair.Second.Stock).ToList();
        Assert.NotEmpty(changes);
        Assert.All(changes, pair => Assert.True(pair.Second.Below, $"{pair}"));
        Assert.Equal(reload ? 3 : 1, after[^1].Stock.Count);
    }

    [Fact]
    public void Dodge_and_throw_within_the_same_frame_leave_the_knives_below_the_picture_there()
    {
        // Thirty pictures a second, the new knives just taken and the hand still down: dodge and throw fall into one picture.
        var world = World();
        var hands = new HandsMotion(world.Player.Id);
        var (first, dodge) = (WaitTicks + 4, WaitTicks + 4 + 34);
        var frames = new List<(int Tick, KnifeHandPicture Picture, float Height)>();
        for (var tick = 0; tick < dodge + 40; tick++)
        {
            world.Tick(PlayerInput.None with { Shoot = tick == 1 || tick == dodge + 1, Reload = tick == first, Dash = tick == dodge });
            foreach (var gameEvent in world.Events)
            {
                hands.OnEvent(gameEvent);
            }

            if (tick % 2 == 1)
            {
                hands.Step(2 * SimulationClock.SecondsPerTick, world.Player);
                frames.Add((tick, hands.Knives(HandRig), hands.KnifeRow.Shift.Y));
            }
        }

        Assert.Equal(1, world.Player.Ranged.Magazine.Rounds);
        Assert.Equal(new KnifeStock(true, 2), frames.Single(frame => frame.Tick == dodge - 1).Picture.Stock);
        Assert.All(frames.Where(frame => frame.Tick > dodge && frame.Picture.Stock.Count > 1), frame => Assert.All(
            Enumerable.Range(0, ThrowingKnivesPose.Count).Where(frame.Picture.Stock.Shows),
            index => Assert.True(PixelsAboveTheEdge(frame.Picture.Knife(index)) < 0f, $"tick {frame.Tick}: knife {index} is back in the picture")));
        Assert.Contains(frames, frame => frame.Tick > dodge && frame.Height > -0.04f);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void In_the_wait_the_next_knife_is_taken_while_every_place_for_a_knife_is_below_the_picture(int thrown, bool consecrated)
    {
        // Also with the two ticks a step has in the shorter wait of consecrated ammunition.
        var (frames, last) = AfterThrows(thrown, consecrated, false, (tick, world) => PlayerInput.None, WaitTicks + 5);
        var taken = frames.Zip(frames.Skip(1)).Skip(last).Single(pair => pair.First.Picture.Stock != pair.Second.Picture.Stock);

        Assert.All(new[] { taken.First, taken.Second }, frame => Assert.All(
            Enumerable.Range(0, ThrowingKnivesPose.Count),
            index => Assert.True(PixelsAboveTheEdge(frame.Picture.Knife(index)) < 0f, $"{frame}: place {index} is {PixelsAboveTheEdge(frame.Picture.Knife(index)):0} px above the picture's edge")));
    }

    // The knives thrown one after the other as soon as they are ready; ticks counted from the last throw go to `then`.
    private static (List<Frame> Frames, int Last) AfterThrows(int thrown, bool consecrated, bool holster, Func<int, GameWorld, PlayerInput> then, int ticks)
    {
        var world = World(consecrated: consecrated);
        if (holster)
        {
            world.Player.Take(ItemKind.QuickdrawHolster);
        }

        var wait = consecrated ? (int)MathF.Round(WaitTicks / Balance.Default.ConsecratedAmmo.FireRateMultiplier) : WaitTicks;
        var last = 1 + ((thrown - 1) * (wait + 1));
        var frames = Play(world, tick => tick > last ? then(tick - last, world) : PlayerInput.None with { Shoot = (tick - 1) % (wait + 1) == 0 && tick > 0 }, last + ticks).ToList();
        Assert.Equal(thrown, frames.Take(last + 1).Count(frame => frame.Fired));
        return (frames, last);
    }

    // The farthest a corner of a knife in the picture goes from one tick to the next in a throw and the wait after it, in
    // pixels of a 480 pixel high picture: as the hand comes up with the next knife. Nothing else may be faster.
    private static float FastestStep(bool consecrated)
    {
        var (frames, _) = AfterThrows(1, consecrated, false, (tick, world) => PlayerInput.None, WaitTicks + 5);
        return frames.Zip(frames.Skip(1)).Where(pair => !pair.Second.Fired).Max(pair => Enumerable.Range(0, ThrowingKnivesPose.Count).Max(index => Step(pair.First, pair.Second, index)));
    }

    // 0 for a knife that is not in the picture in both ticks.
    private static float Step(Frame before, Frame now, int index) =>
        before.Picture.Stock.Shows(index) && now.Picture.Stock.Shows(index)
            && MathF.Max(PixelsAboveTheEdge(before.Picture.Knife(index)), PixelsAboveTheEdge(now.Picture.Knife(index))) > 0f
            ? Knife.Corners.Max(corner => (Pixel(corner, now.Picture.Knife(index)) - Pixel(corner, before.Picture.Knife(index))).Length())
            : 0f;

    // A knife that appears lies under the picture's edge in its first tick, one that vanishes in its last, and none jumps.
    private static void AssertKnivesChangeOutOfSight(IReadOnlyList<Frame> frames, float fastest, string when)
    {
        foreach (var (before, now) in frames.Zip(frames.Skip(1)))
        {
            // Out of the hand a knife goes in sight: that is the throw. Another weapon takes all of them away.
            if (now.Fired || !now.Drawn || !before.Drawn)
            {
                continue;
            }

            for (var index = 0; index < ThrowingKnivesPose.Count; index++)
            {
                var (was, stands) = (before.Picture.Stock.Shows(index), now.Picture.Stock.Shows(index));
                if (was != stands)
                {
                    var above = PixelsAboveTheEdge((stands ? now : before).Picture.Knife(index));
                    Assert.True(above < 0f, $"{when}, {now}: knife {index} {(stands ? "appears" : "vanishes")} {above:0} px above the picture's edge");
                }

                var step = Step(before, now, index);
                Assert.True(step <= fastest + 0.5f, $"{when}, {now}: knife {index} jumps {step:0} px, the throw itself {fastest:0}");
            }
        }
    }

    private static float PixelsAboveTheEdge(Matrix4x4 knife) => Knife.Corners.Max(corner => Pixel(corner, knife).Y) + 240f;

    // From the middle of the picture, y up.
    private static Vector2 Pixel(Vector3 corner, Matrix4x4 pose)
    {
        var seen = Vector3.Transform(corner, pose);
        return new Vector2(seen.X, seen.Y) / seen.Z * (240f / WeaponPoseTests.HalfHeight);
    }

    // ---- the throw follows the wait --------------------------------------------------------------------------------

    [Fact]
    public void The_throw_runs_through_its_table_in_the_wait_and_ends_at_rest_when_the_next_knife_can_be_thrown()
    {
        var frames = Play(World(), tick => PlayerInput.None with { Shoot = tick == 0 }, WaitTicks + 1).ToList();

        Assert.Equal(0f, frames[0].Tick, 3);
        Assert.All(frames.Zip(frames.Skip(1)), pair => Assert.Equal(KnifeHandMotion.WaitTicks / WaitTicks, pair.Second.Tick - pair.First.Tick, 3));
        Assert.Equal(KnifeHandMotion.WaitTicks, frames[^1].Tick);
        Assert.Equal(KnifeHandMotion.Rest, KnifeHandMotion.Posture(2, frames[^1].Tick, 0f, 0f));

        // Out of the wrist: forward and open in the follow-through, then down.
        Assert.True(frames[7].Row.ForwardDegrees > 35f && frames[7].Row.Open > 1.9f, $"{frames[7].Row}");
        Assert.True(frames[27].Row.Shift.Y < -0.09f, $"{frames[27].Row}");
    }

    [Fact]
    public void After_the_last_knife_the_hand_sinks_and_stays_open_and_empty()
    {
        var (frames, last) = AfterThrows(ThrowingKnivesPose.Count, false, false, (tick, world) => PlayerInput.None, WaitTicks + 10);
        var empty = frames[^1];

        Assert.Equal(new KnifeStock(false, 0), empty.Picture.Stock);
        Assert.True(empty.Row.Shift.Y < KnifeHandMotion.Rest.Shift.Y, $"{empty.Row}");
        Assert.True(empty.Row.Open > 0.9f, $"{empty.Row}");
        Assert.All(frames.Skip(last + (WaitTicks / 2) + 2), frame => Assert.Equal(empty.Row.Open, frame.Row.Open, 2));
        Assert.Equal(KnifeHandMotion.Empty, empty.Row);
    }

    [Fact]
    public void A_shorter_wait_is_a_faster_throw()
    {
        // Consecrated ammunition shortens the wait: the hand is back in time.
        var world = World(consecrated: true);
        var frames = Play(world, tick => PlayerInput.None with { Shoot = tick == 0 }, WaitTicks).ToList();
        var ready = frames.FindIndex(1, frame => frame.Ready);

        Assert.InRange(ready, 1, WaitTicks - 5);
        Assert.Equal(KnifeHandMotion.WaitTicks, frames[ready].Tick);
        Assert.True(frames.Take(ready).Max(frame => frame.Row.ForwardDegrees) > 35f);
    }

    [Fact]
    public void Put_away_in_the_middle_of_a_throw_and_drawn_again_the_hand_comes_up_with_the_next_knife_and_does_not_throw_again()
    {
        const int away = 6;
        const int back = 16;
        var frames = Play(World(), tick => PlayerInput.None with
        {
            Shoot = tick == 0,
            SelectSlot = tick == away ? 1 : tick == back ? 0 : null,
        }, back + WaitTicks + 5).ToList();

        Assert.True(frames[away - 1].Row.Open > 1f, "The test needs the switch in the middle of the throw.");
        Assert.All(frames.Skip(away).Take(back - away), frame => Assert.False(frame.Drawn));
        var again = frames.Skip(back).ToList();
        Assert.All(again, frame =>
        {
            Assert.True(frame.Drawn);
            Assert.Equal(new KnifeStock(true, 1), frame.Picture.Stock);
            Assert.True(frame.Row.Open < 0.01f && frame.Row.ForwardDegrees < 10f, $"{frame}: {frame.Row}");
        });

        // It starts below the picture and is at rest when the knives are ready.
        Assert.True(again[0].Row.Shift.Y < -0.09f, $"{again[0].Row}");
        Assert.Equal(KnifeHandMotion.Rest, again.First(frame => frame.Ready).Row);
    }

    [Fact]
    public void A_shot_of_another_weapon_is_no_throw_of_the_knives()
    {
        // The pistol is fired and put away in its wait: the knives come up at rest and ready.
        var frames = Play(World(), tick => PlayerInput.None with
        {
            Shoot = tick == 3,
            SelectSlot = tick == 0 ? 1 : tick == 6 ? 0 : null,
        }, 30).ToList();

        Assert.Contains(frames.Take(6), frame => frame.Fired);
        Assert.All(frames.Skip(6), frame =>
        {
            Assert.True(frame.Drawn);
            Assert.Equal(KnifeHandMotion.Rest, frame.Row);
        });
    }

    [Fact]
    public void The_hand_never_jumps_from_one_tick_to_the_next()
    {
        foreach (var (before, now) in Pairs(Play(World(), ThrowsAndReload)).Concat(Pairs(Play(World(), EarlyReload))))
        {
            var moved = (now.Row.Shift - before.Row.Shift).Length();
            Assert.True(moved < 0.045f, $"{now}: the hand moves {moved} m in a tick");
            var turned = MathF.Abs(now.Row.ForwardDegrees - before.Row.ForwardDegrees);
            Assert.True(turned < 12f, $"{now}: the hand turns {turned} degrees in a tick");
        }

        static IEnumerable<(Frame, Frame)> Pairs(IEnumerable<Frame> frames)
        {
            var list = frames.ToList();
            return list.Zip(list.Skip(1));
        }
    }

    // ---- nothing in the way, nothing through anything ---------------------------------------------------------------

    /// <summary>No part of the hand or of a knife in it comes nearer to the middle of the picture than this (pixels of a 480 pixel high picture, issue #849).</summary>
    private const float CrosshairClearPixels = 24f;

    [Fact]
    public void Neither_hand_nor_knife_comes_near_the_crosshair_at_rest_in_the_throw_and_in_the_reload()
    {
        var nearest = (Pixels: float.MaxValue, Where: "");
        foreach (var frame in Play(World(), ThrowsAndReload).Concat(Play(World(), EarlyReload)))
        {
            foreach (var (name, triangles) in Drawn(frame.Picture))
            {
                var near = NearestToMiddle(triangles);
                nearest = near < nearest.Pixels ? (near, $"{frame}, {name}") : nearest;
            }
        }

        Assert.True(nearest.Pixels >= CrosshairClearPixels, $"{nearest.Where}: {nearest.Pixels:0.0} px from the middle (at least {CrosshairClearPixels} wanted)");
    }

    [Fact]
    public void In_a_reload_right_after_a_throw_no_knife_runs_through_the_hand_the_sleeve_or_another_knife()
    {
        // The other frames - throws, rest and the reload from rest - are ThrowingKnivesPoseTests'.
        foreach (var frame in Play(World(), EarlyReload, 8 + ReloadTicks + 10))
        {
            AssertNoKnifeRunsThroughAnything(frame.Picture, frame.ToString());
        }
    }

    // No drawn knife cuts the hand, the sleeve or a knife before it.
    internal static void AssertNoKnifeRunsThroughAnything(KnifeHandPicture picture, string when)
    {
        var parts = Drawn(picture);
        foreach (var (name, knife) in parts.Where(part => part.Name.StartsWith("knife", StringComparison.Ordinal)))
        {
            foreach (var (other, triangles) in parts.Where(part => string.CompareOrdinal(part.Name, name) < 0))
            {
                var pairs = Cutting(knife, triangles);
                Assert.True(pairs == 0, $"{when}: {name} runs through {other} in {pairs} pairs of triangles");
            }
        }
    }

    [Fact]
    public void The_check_for_cuts_finds_two_knives_in_nearly_the_same_place()
    {
        var picture = Play(World(), ThrowsAndReload).First().Picture;
        var beside = Triangles(Knife, KnifeHandPose.Seat(1) * Matrix4x4.CreateTranslation(0.002f, 0.002f, 0.002f) * picture.Hand);

        Assert.True(Cutting(beside, Triangles(Knife, picture.Knife(1))) > 0);
    }

    [Fact]
    public void Straight_in_front_of_a_wall_nothing_drawn_of_hand_and_knives_reaches_it()
    {
        // As near to the wall as the player gets, looking straight at it.
        var world = World("P\n.\n#");
        for (var tick = 0; tick < 240; tick++)
        {
            world.Tick(PlayerInput.None with { Move = new Vector2(0f, 1f) });
        }

        var player = world.Player;
        var ahead = player.View.Forward;
        var wall = Raycast.AgainstLevel(world.Level, player.EyePosition, ahead, 10f)!.Value.Distance;
        Assert.InRange(wall, 0.3f, 0.4f);

        foreach (var frame in Play(world, ThrowsAndReload))
        {
            foreach (var (name, triangles) in Drawn(frame.Picture))
            {
                // The sleeve runs out of the picture behind the eyes; what counts is how far ahead anything comes.
                var farthest = triangles.Max(corner => (corner * WeaponPose.ShrinkTowardsEye).Z);
                Assert.True(farthest < wall - 0.05f, $"{frame}: {name} comes {farthest} m ahead, the wall is at {wall} m");
            }
        }
    }

    [Fact]
    public void Nothing_drawn_in_the_picture_comes_near_the_near_plane()
    {
        foreach (var frame in Play(World(), ThrowsAndReload))
        {
            foreach (var (name, triangles) in Drawn(frame.Picture).Where(part => part.Name is not (WeaponPose.Forearm or WeaponPose.Cuff)))
            {
                var nearest = triangles.Min(corner => (corner * WeaponPose.ShrinkTowardsEye).Z);
                Assert.True(nearest > WeaponPose.NearPlane, $"{frame}: {name} comes as near as {nearest} m to the eye's plane");
            }
        }
    }

    // ---- the thrown knife begins in the hand -----------------------------------------------------------------------

    [Fact]
    public void A_thrown_knife_is_first_drawn_in_the_picture_exactly_where_the_hand_held_it()
    {
        var (world, trails, knives, held, eye) = Thrown("P\n.\n.\n.\n.\n.\n.\n.\n.\n.\n.");
        var knife = Assert.Single(world.FlyingKnives);
        var head = trails.Head(knife.Id, 0f) ?? new TrailHead(knife.Position, knife.Direction, 0f, 1f);
        var drawn = knives.Place(knife, head, held, eye);

        foreach (var corner in Knife.Corners)
        {
            var (inHand, flying) = (Slope(Vector3.Transform(corner, held)), Slope(Vector3.Transform(corner, drawn)));
            Assert.True((inHand - flying).Length() < 0.01f, $"{corner}: in the hand at {inHand}, flying at {flying}");
        }

        Vector2 Slope(Vector3 point)
        {
            var seen = point - eye;
            var forward = Vector3.Dot(seen, world.Player.View.Forward);
            return new Vector2(Vector3.Dot(seen, world.Player.View.FlatRight), seen.Y) / forward;
        }
    }

    [Theory]
    [InlineData("P\n.\n.\n.\n.\n.\n.\n.\n.\n.\n.")]
    [InlineData("P\n.\n#")]
    public void It_goes_over_into_its_flight_and_is_there_before_it_hits(string map)
    {
        var (world, trails, knives, held, eye) = Thrown(map);
        var shares = new List<float>();
        while (world.FlyingKnives.Count > 0 && shares.Count < 40)
        {
            var knife = world.FlyingKnives[0];
            var head = trails.Head(knife.Id, 1f) ?? new TrailHead(knife.Position, knife.Direction, 0f, 1f);
            var drawn = knives.Place(knife, head, held, eye);
            var flight = ThrowingKnivesPose.Flying(head.Point, head.Direction, knife.RangeLeft + head.StillToFly);
            shares.Add(KnivesFromHand.HandShare(head.Beside, KnivesFromHand.TurnMetres));
            Assert.Equal(shares[^1] > 0f, drawn != flight);

            // On its line, the one of the trail, as soon as the trail can be seen.
            Assert.Equal(KnivesFromHand.HandShare(head.Beside, KnivesFromHand.AsideMetres) > 0f, (drawn.Translation - flight.Translation).Length() > 1e-4f);

            world.Tick(PlayerInput.None);
            foreach (var gameEvent in world.Events)
            {
                trails.OnEvent(gameEvent);
            }

            trails.Step(world.FlyingKnives, world.Level, world.Targets);
        }

        Assert.Equal(shares.OrderByDescending(share => share), shares);
        Assert.True(shares[0] > 0.5f, string.Join(" ", shares));
        Assert.Equal(0f, shares[^1]);
    }

    [Fact]
    public void The_trail_begins_in_the_picture_where_the_hand_holds_the_knife()
    {
        // Seen from the eyes the held knife covers one place whatever its size. The line of the trail crosses that line of
        // sight ahead of the knife's near end and before the trail is drawn at all: it comes out of the hand.
        var held = KnifeHandPose.HeldAtRest(HandRig);
        var larger = ThrowingKnivesPose.ThrownScale / ThrowingKnivesPose.FileScale / new Vector3(held.M11, held.M12, held.M13).Length();
        var sight = held.Translation / held.Translation.Z;
        var hand = FlightTrail.Knife.Hand;
        var depth = hand.X / (sight.X + (hand.X / FlightTrail.Knife.Converge));
        var line = hand * (1f - (depth / FlightTrail.Knife.Converge));

        Assert.Equal(sight.X * depth, line.X, 0.001f);
        Assert.Equal(sight.Y * depth, -line.Y, 0.001f);
        var knife = Corners(Knife, held * Matrix4x4.CreateScale(larger)).Select(corner => corner.Z).ToList();
        Assert.InRange(depth, knife.Min(), FlightTrail.Knife.Clear);
    }

    [Fact]
    public void A_knife_of_a_player_whose_hand_is_not_in_the_picture_just_flies()
    {
        var (world, trails, knives, _, eye) = Thrown("P\n.\n.\n.\n.\n.\n.");
        var knife = Assert.Single(world.FlyingKnives);
        var head = trails.Head(knife.Id, 1f) ?? new TrailHead(knife.Position, knife.Direction, 0f, 1f);

        Assert.Equal(
            ThrowingKnivesPose.Flying(head.Point, head.Direction, knife.RangeLeft + head.StillToFly),
            knives.Place(knife, head, null, eye));
    }

    // ---- helpers ---------------------------------------------------------------------------------------------------

    /// <summary>The hand after one tick, as the game draws it, and what the HUD says.</summary>
    internal readonly record struct Frame(int TickOfPlay, bool Drawn, bool Fired, bool Ready, bool Reloading, float Progress, float Tick, KnifeHandRow Row, KnifeHandPicture Picture, int? Hud)
    {
        public override string ToString() => $"tick {TickOfPlay} (table {Tick:0.0}{(Reloading ? ", reload" : "")}, HUD {Hud})";
    }

    private static readonly Func<int, PlayerInput> ThrowsAndReload = tick => PlayerInput.None with
    {
        Shoot = tick is > 0 && tick <= 3 * WaitTicks && tick % WaitTicks == 1,
        Reload = tick == (3 * WaitTicks) + 10,
    };

    // One knife thrown and R at once: the reload begins in the follow-through.
    private static readonly Func<int, PlayerInput> EarlyReload = tick => PlayerInput.None with { Shoot = tick == 1, Reload = tick == 8 };

    private static GameWorld World(string map = "P\n.\n.\n.\n.\n.\n.\n.\n.", bool consecrated = false)
    {
        var world = new GameWorld(LevelParser.Parse(map), 1, Balance.Default);
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        world.Player.Equip(1, WeaponKind.Pistol);
        if (consecrated)
        {
            world.Player.Consecrate(Balance.Default.ConsecratedAmmo.Duration);
        }

        return world;
    }

    internal static IEnumerable<Frame> Play(GameWorld world, Func<int, PlayerInput> input, int? ticks = null)
    {
        var hands = new HandsMotion(world.Player.Id);
        for (var tick = 0; tick < (ticks ?? (3 * WaitTicks) + ReloadTicks + 30); tick++)
        {
            world.Tick(input(tick));
            foreach (var gameEvent in world.Events)
            {
                hands.OnEvent(gameEvent);
            }

            hands.Step(SimulationClock.SecondsPerTick, world.Player);
            var row = hands.KnifeRow;
            var hud = HudReadout.Of(world, world.Player).Weapons.Single(weapon => weapon.Kind == WeaponKind.ThrowingKnives);
            yield return new Frame(
                tick, hands.Ranged == WeaponKind.ThrowingKnives, world.Events.OfType<ShotFired>().Any(), world.Player.Ranged.Cooldown.IsReady,
                world.Player.Ranged.Magazine.IsReloading, world.Player.Ranged.Magazine.ReloadProgress, hands.KnifeTick, row, hands.Knives(HandRig), hud.Rounds);
        }
    }

    // One knife thrown with the hand as it stands at rest, and everything that draws it after that tick.
    private static (GameWorld World, FlightTrails Trails, KnivesFromHand Knives, Matrix4x4 Held, Vector3 Eye) Thrown(string map)
    {
        var world = World(map);
        var player = world.Player;
        world.Tick(PlayerInput.None);
        var camera = new Matrix4x4(
            player.View.FlatRight.X, player.View.FlatRight.Y, player.View.FlatRight.Z, 0f,
            0f, 1f, 0f, 0f,
            player.View.Forward.X, player.View.Forward.Y, player.View.Forward.Z, 0f,
            player.EyePosition.X, player.EyePosition.Y, player.EyePosition.Z, 1f);
        var trails = new FlightTrails(FlightTrail.Knife, FlightTrail.OfKnife);
        world.Tick(PlayerInput.None with { Shoot = true });
        foreach (var gameEvent in world.Events)
        {
            trails.OnEvent(gameEvent);
        }

        trails.Step(world.FlyingKnives, world.Level, world.Targets);
        return (world, trails, new KnivesFromHand(), KnifeHandPose.HeldAtRest(HandRig) * Matrix4x4.CreateScale(WeaponPose.ShrinkTowardsEye) * camera, player.EyePosition);
    }

    private static List<T> Changes<T>(IEnumerable<T> values)
    {
        var changes = new List<T>();
        foreach (var value in values)
        {
            if (changes.Count == 0 || !Equals(changes[^1], value))
            {
                changes.Add(value);
            }
        }

        return changes;
    }

    // Every part as it is drawn, three corners per triangle, in camera space without the shrinking.
    internal static List<(string Name, Vector3[] Triangles)> Drawn(KnifeHandPicture picture)
    {
        var (from, share, _) = picture.Grip;
        var (one, other) = (HandFile[KnifeHandPose.GripIndex + from], HandFile[KnifeHandPose.GripIndex + from + 1]);
        var grip = one with { Corners = [.. one.Corners.Zip(other.Corners, (a, b) => Vector3.Lerp(a, b, share))] };
        var parts = new List<(string, Vector3[])>
        {
            (WeaponPose.Cuff, Triangles(HandFile[KnifeHandPose.CuffIndex], picture.Cuff)),
            (WeaponPose.Forearm, Triangles(HandFile[KnifeHandPose.ForearmIndex], picture.Forearm)),
            ("hand", Triangles(HandFile[KnifeHandPose.PalmIndex], picture.Hand)),
            ("grip", Triangles(grip, picture.Hand)),
        };
        for (var index = 0; index < ThrowingKnivesPose.Count; index++)
        {
            if (picture.Stock.Shows(index))
            {
                parts.Add(($"knife {index}", Triangles(Knife, picture.Knife(index))));
            }
        }

        return parts;
    }

    internal static IEnumerable<Vector3> Corners((string Name, Vector3 Pivot, Vector3[] Corners, int[] Triangles) part, Matrix4x4 pose) =>
        part.Corners.Select(corner => Vector3.Transform(corner, pose));

    internal static Vector3[] Triangles((string Name, Vector3 Pivot, Vector3[] Corners, int[] Triangles) part, Matrix4x4 pose)
    {
        var placed = Corners(part, pose).ToArray();
        return [.. part.Triangles.Select(index => placed[index])];
    }

    // The nearest the triangles come to the middle of the picture, in pixels of a 480 pixel high picture: 0 if the middle
    // lies inside one. What lies behind the eyes' plane is not in the picture.
    internal static float NearestToMiddle(Vector3[] corners)
    {
        var best = float.MaxValue;
        for (var first = 0; first < corners.Length; first += 3)
        {
            var clipped = WeaponPoseTests.Clip([corners[first], corners[first + 1], corners[first + 2]], point => point.Z - WeaponPose.NearPlane);
            var p = clipped.Select(corner => new Vector2(corner.X / corner.Z, corner.Y / corner.Z) * (240f / WeaponPoseTests.HalfHeight)).ToArray();
            if (p.Length < 3)
            {
                continue;
            }

            var inside = p.Select((from, i) => Cross(p[(i + 1) % p.Length] - from, -from)).ToArray();
            if (inside.All(side => side > 0f) || inside.All(side => side < 0f))
            {
                return 0f;
            }

            for (var i = 0; i < p.Length; i++)
            {
                var (from, along) = (p[i], p[(i + 1) % p.Length] - p[i]);
                var u = along.LengthSquared() < 1e-9f ? 0f : Math.Clamp(Vector2.Dot(-from, along) / along.LengthSquared(), 0f, 1f);
                best = MathF.Min(best, (from + (along * u)).Length());
            }
        }

        return best;

        static float Cross(Vector2 a, Vector2 b) => (a.X * b.Y) - (a.Y * b.X);
    }

    // How many pairs of triangles cut each other: an edge of the one goes through the other.
    internal static int Cutting(Vector3[] first, Vector3[] second)
    {
        var pairs = 0;
        var boxes = Enumerable.Range(0, second.Length / 3).Select(b => Box(second.AsSpan(3 * b, 3))).ToArray();
        var all = Box(second);
        for (var a = 0; a < first.Length; a += 3)
        {
            var box = Box(first.AsSpan(a, 3));
            if (Apart(box, all))
            {
                continue;
            }

            Vector3[] one = [first[a], first[a + 1], first[a + 2]];
            for (var b = 0; b < boxes.Length; b++)
            {
                if (Apart(box, boxes[b]))
                {
                    continue;
                }

                Vector3[] other = [second[3 * b], second[(3 * b) + 1], second[(3 * b) + 2]];
                if (Cuts(one, other) || Cuts(other, one))
                {
                    pairs++;
                }
            }
        }

        return pairs;

        static (Vector3 Low, Vector3 High) Box(ReadOnlySpan<Vector3> corners)
        {
            var (low, high) = (corners[0], corners[0]);
            foreach (var corner in corners)
            {
                (low, high) = (Vector3.Min(low, corner), Vector3.Max(high, corner));
            }

            return (low, high);
        }

        static bool Apart((Vector3 Low, Vector3 High) a, (Vector3 Low, Vector3 High) b) =>
            a.Low.X > b.High.X || a.Low.Y > b.High.Y || a.Low.Z > b.High.Z || a.High.X < b.Low.X || a.High.Y < b.Low.Y || a.High.Z < b.Low.Z;

        static bool Cuts(Vector3[] edges, Vector3[] triangle) => Enumerable.Range(0, 3).Any(i =>
            ClubBendTests.Hit(edges[i], edges[(i + 1) % 3] - edges[i], triangle) is > 1e-4f and < 1f - 1e-4f);
    }
}
