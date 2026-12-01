using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The reload of the rifle and the blunderbuss in the hand (issue #926, the approved motions of the probe of issue #860):
/// the calculation against the probe's measurements tick by tick, the rest at both ends, and a reload cut short by a change
/// of the weapon in a real course of play.
/// </summary>
public class LongWeaponReloadTests
{
    // The probe's measured values (design/proben/animation/nachladen-860, columns hahn_grad, versatz_x/y/z, heben, rollen),
    // one line per tick: the rifle of round 2 (151 lines for 150 ticks) and the blunderbuss of round 1 (109 lines).
    // Two things make a correct calculation differ a little from them, and the tolerances are set to just cover them:
    // the probe writes the values rounded to five decimals (half a step is 0.000005 per axis, so at most 0.0000087 m for
    // the length of a shift), and the progress that goes in is a float (the game's own), which is a tick off by up to
    // 0.00001 - and the steepest stretch of all, the hammer's cock, runs at 10 degrees per tick, so 0.0001 degree.
    // So 0.00002 m (two hundredths of a millimetre) and 0.0005 degree; both are far below what the eye sees.
    private const float ToleranceMetres = 0.00002f;
    private const float ToleranceDegrees = 0.0005f;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    public static TheoryData<WeaponKind, string> Probes => new()
    {
        { WeaponKind.Rifle, "rifle" },
        { WeaponKind.Blunderbuss, "blunderbuss" },
    };

    public static TheoryData<WeaponKind> Kinds => new(LongWeaponPose.Kinds);

    private static (int Tick, float Hammer, Vector3 Shift, float Lift, float Roll)[] Measured(string name) =>
        File.ReadAllLines(RepositoryFiles.Find($"tests/SilverAndAsh.Core.Tests/Presentation/Daten/nachladen-{name}.csv"))
            .Skip(1)
            .Select(line => line.Split(';').Select(cell => float.Parse(cell, CultureInfo.InvariantCulture)).ToArray())
            .Select(c => ((int)c[0], c[1], new Vector3(c[2], c[3], c[4]), c[5], c[6]))
            .ToArray();

    [Theory]
    [MemberData(nameof(Probes))]
    public void Every_tick_is_the_value_the_probe_measured(WeaponKind kind, string name)
    {
        var rows = Measured(name);
        Assert.Equal(LongWeaponReload.Ticks(kind) + 1, rows.Length);
        var worst = 0f;
        foreach (var (tick, hammer, shift, lift, roll) in rows)
        {
            var pose = LongWeaponReload.At(kind, tick / (float)LongWeaponReload.Ticks(kind));
            var degrees = Math.Max(Math.Abs(pose.HammerDegrees - hammer), Math.Max(Math.Abs(pose.LiftDegrees - lift), Math.Abs(pose.RollDegrees - roll)));
            var metres = (pose.Shift - shift).Length();
            worst = Math.Max(worst, Math.Max(degrees, metres));
            Assert.True(
                degrees <= ToleranceDegrees && metres <= ToleranceMetres,
                $"{kind} tick {tick}: hammer {pose.HammerDegrees}/{hammer}, lift {pose.LiftDegrees}/{lift}, roll {pose.RollDegrees}/{roll}, shift {pose.Shift}/{shift}.");
        }

        Assert.True(worst > 0f, "The comparison must see a difference at all (rounding), else it compared nothing.");
    }

    // The probe's ticks are the reload times of balance.json at 60 ticks per second: the motion follows the progress, so
    // it must have been made for the time the game really takes.
    [Fact]
    public void The_probes_lengths_are_the_reload_times_of_the_balance()
    {
        Assert.Equal(SimulationClock.SecondsToTicks(Balance.Default.Rifle.ReloadTime), LongWeaponReload.Ticks(WeaponKind.Rifle));
        Assert.Equal(SimulationClock.SecondsToTicks(Balance.Default.Blunderbuss.ReloadTime), LongWeaponReload.Ticks(WeaponKind.Blunderbuss));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void At_the_start_the_weapon_is_exactly_at_rest(WeaponKind kind)
    {
        Assert.Equal(default, LongWeaponReload.At(kind, 0f));
        Assert.Equal(LongWeaponPose.Hand(kind), LongWeaponPose.Hand(kind, 0f, LongWeaponReload.At(kind, 0f, 1f)));
    }

    // The rifle ends exactly at rest. The blunderbuss' hammer swings out after the cock and the probe's last tick still
    // carries a rest of that (0.5 mm, 0.1 degree, measured in the probe's file too); the end of the reload resets the
    // motion at once (ReloadFinished), so this remainder is never shown standing - the test holds it to that size.
    [Theory]
    [MemberData(nameof(Kinds))]
    public void At_the_end_the_weapon_is_at_rest_within_the_probes_remainder(WeaponKind kind)
    {
        var end = LongWeaponReload.At(kind, 1f);
        Assert.True(end.Shift.Length() < 0.0006f, $"{kind}: shift {end.Shift}");
        Assert.True(MathF.Abs(end.LiftDegrees) < 0.11f && MathF.Abs(end.RollDegrees) < 0.11f && MathF.Abs(end.HammerDegrees) < 0.001f, $"{kind}: {end}");
        Assert.Equal(end, LongWeaponReload.At(kind, 2f));
        Assert.Equal(LongWeaponReload.At(kind, 0f), LongWeaponReload.At(kind, -1f));
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void A_weight_of_zero_is_rest_and_of_one_the_whole_motion(WeaponKind kind)
    {
        Assert.Equal(default, LongWeaponReload.At(kind, 0.5f, 0f));
        Assert.Equal(LongWeaponReload.At(kind, 0.5f), LongWeaponReload.At(kind, 0.5f, 1f));
        Assert.NotEqual(default, LongWeaponReload.At(kind, 0.5f, 1f));
    }

    // The game's own course, tick by tick: a shot, the reload pressed, then every tick as the game steps the hands. The
    // hand must really leave the rest while the reload runs (the counter-test of this: a weapon missing in
    // ReloadMotion.HasMotion keeps the hand at rest and this goes red), and must reach the rest again once it is over.
    [Theory]
    [MemberData(nameof(Kinds))]
    public void In_a_real_reload_the_hand_leaves_the_rest_and_returns_to_it(WeaponKind kind)
    {
        var (world, hands) = Drawn(kind);
        var rest = LongWeaponPose.Hand(kind);
        var ticks = LongWeaponReload.Ticks(kind);
        var farthest = 0f;
        var finished = false;
        Step(world, hands, PlayerInput.None with { Shoot = true });
        for (var tick = 0; tick < 60; tick++)
        {
            Step(world, hands, PlayerInput.None);
        }

        // The kick of the shot is over (else it would be taken for a movement of the reload).
        Assert.Equal(0f, hands.LongKick);
        for (var tick = 0; tick < ticks + 30; tick++)
        {
            finished |= Step(world, hands, PlayerInput.None with { Reload = tick == 0 }).OfType<ReloadFinished>().Any();
            farthest = Math.Max(farthest, (Posed(kind, hands).Translation - rest.Translation).Length());
        }

        Assert.True(finished, $"{kind}: the reload did not finish.");
        Assert.True(farthest > 0.04f, $"{kind}: the hand moved only {farthest:0.0000} m from the rest during the reload.");
        Assert.Equal(rest, Posed(kind, hands));
    }

    // A weapon switch cuts the reload short (Player.SwitchRanged): no twisted posture may stay, neither on the pistol that is
    // drawn now nor on the weapon when it is drawn again.
    [Theory]
    [MemberData(nameof(Kinds))]
    public void A_reload_cut_short_by_a_change_of_weapon_leaves_no_twisted_pose(WeaponKind kind)
    {
        var (world, hands) = Drawn(kind);
        var rest = LongWeaponPose.Hand(kind);
        Step(world, hands, PlayerInput.None with { Shoot = true });
        for (var tick = 0; tick < 40; tick++)
        {
            Step(world, hands, PlayerInput.None);
        }

        Assert.Equal(0f, hands.LongKick);
        for (var tick = 0; tick < 60; tick++)
        {
            Step(world, hands, PlayerInput.None with { Reload = tick == 0 });
        }

        Assert.True(world.Player.Ranged.Magazine.IsReloading, $"{kind}: the reload should still run.");
        Assert.True(hands.ReloadWeight > 0.9f && hands.ReloadProgress > 0.2f, $"{kind}: the motion should be well under way ({hands.ReloadProgress}, {hands.ReloadWeight}).");
        Assert.True((Posed(kind, hands).Translation - rest.Translation).Length() > 0.03f, $"{kind}: the hand should be away from the rest.");

        var events = Step(world, hands, PlayerInput.None with { SelectSlot = 0 });
        Assert.Contains(events, e => e is ReloadCancelled);
        Assert.Equal(WeaponKind.Pistol, hands.Ranged);
        Assert.Equal((0f, 0f), (hands.ReloadProgress, hands.ReloadWeight));
        Assert.Equal(default, LongWeaponReload.At(kind, hands.ReloadProgress, hands.ReloadWeight));

        for (var tick = 0; tick < 10; tick++)
        {
            Step(world, hands, PlayerInput.None);
        }

        Step(world, hands, PlayerInput.None with { SelectSlot = kind == WeaponKind.Rifle ? 1 : 2 });
        Assert.Equal(kind, hands.Ranged);
        Assert.False(world.Player.Ranged.Magazine.IsReloading);
        Assert.Equal((0f, 0f), (hands.ReloadProgress, hands.ReloadWeight));
        Assert.Equal(rest, Posed(kind, hands));
    }

    // The hand as the game draws it, with the reload the hands now show.
    private static Matrix4x4 Posed(WeaponKind kind, HandsMotion hands) =>
        LongWeaponPose.Hand(kind, hands.LongKick, LongWeaponReload.At(kind, hands.ReloadProgress, hands.ReloadWeight));

    private static (GameWorld World, HandsMotion Hands) Drawn(WeaponKind kind)
    {
        var world = new PhotoStudio(Templates, Balance.Default).Arena('D', 10);
        var slot = kind == WeaponKind.Rifle ? 1 : 2;
        world.Player.Equip(slot, kind);
        world.Tick(PlayerInput.None with { SelectSlot = slot });
        var hands = new HandsMotion(world.Player.Id);
        for (var tick = 0; tick < SimulationClock.TicksPerSecond; tick++)
        {
            Step(world, hands, PlayerInput.None);
        }

        return (world, hands);
    }

    // One tick as the game plays it: the world, the events to the hands, one step of the hands.
    private static IReadOnlyList<GameEvent> Step(GameWorld world, HandsMotion hands, PlayerInput input)
    {
        world.Tick(input);
        var events = world.Events.ToArray();
        foreach (var gameEvent in events)
        {
            hands.OnEvent(gameEvent);
        }

        hands.Step(SimulationClock.SecondsPerTick, world.Player);
        return events;
    }
}
