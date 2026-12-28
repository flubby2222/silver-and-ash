using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The motion of the hand between two shots (<see cref="ShotGapMotion"/>, issue #1146): the tables are the approved probe's
/// (the numbers below come from its table script), and the motion follows the real wait of the weapon in the hand tick by tick.
/// </summary>
public class ShotGapMotionTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private const float Frame = SimulationClock.SecondsPerTick;

    private static LongReloadPose Rifle(int tick) => ShotGapMotion.OnTop(default, WeaponKind.Rifle, tick / (float)ShotGapMotion.RifleTicks, 1f);

    private static KnifeHandRow Knives(int tick) => Knives(tick / KnifeHandMotion.WaitTicks);

    private static KnifeHandRow Knives(float progress) => KnifeHandMotion.Posture(2, KnifeHandMotion.TickOf(progress, thrown: true), 0f, 0f);

    // The probe's rows (x, y, z, lift, roll, hammer) at some ticks of the 84.
    [Theory]
    [InlineData(0, 0.0, 0.0, 0.0, 0.0, 0.0)]
    [InlineData(14, -0.00787, -0.00866, -1.57434, 1.96793, 0.0)]
    [InlineData(22, -0.02, -0.022, -4.0, 5.0, 0.0)]
    [InlineData(40, -0.00397, -0.00686, -0.40238, 0.5225, 0.0)]
    [InlineData(44, 0.0, -0.0135, 2.10938, -2.53125, 15.0)]
    [InlineData(48, 0.0, -0.016, 2.5, -3.0, 30.0)]
    [InlineData(52, 0.0, -0.01037, 1.62, -1.944, 30.0)]
    [InlineData(66, 0.0, 0.0, 0.0, 0.0, 30.0)]
    [InlineData(73, 0.0, 0.0, 0.0, 0.0, 15.0)]
    [InlineData(84, 0.0, 0.0, 0.0, 0.0, 0.0)]
    public void The_rifle_table_has_the_probes_numbers(int tick, double y, double z, double lift, double roll, double hammer)
    {
        var pose = Rifle(tick);

        Assert.Equal(0.0, pose.Shift.X, 0.00001);
        Assert.Equal(y, pose.Shift.Y, 0.0001);
        Assert.Equal(z, pose.Shift.Z, 0.0001);
        Assert.Equal(lift, pose.LiftDegrees, 0.001);
        Assert.Equal(roll, pose.RollDegrees, 0.001);
        Assert.Equal(hammer, pose.HammerDegrees, 0.001);
    }

    // The rows of probe B (issue #1452, KnifeThrowProbe.cs in commit 3e2f823d; x, y, z, forward, left, roll, fingers) at some
    // ticks of the 60: the throw and the way to the next knife are one table since issue #1459. Three of them differ from the
    // probe: 19 and 27 go lower and less far back, so no knife changes in sight or comes near the eye's plane (probe: y, z
    // -0.056, -0.018 and -0.096, -0.088), and 38 comes up without tipping back, so the spare knife keeps the 24 pixels to
    // the crosshair (probe: y 0.007, forward -9).
    [Theory]
    [InlineData(0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0)]
    [InlineData(2, -0.010, 0.008, 0.014, 18.0, 8.0, -4.0, 1.0)]
    [InlineData(7, -0.032, -0.006, 0.032, 40.0, 26.0, -16.0, 2.0)]
    [InlineData(19, -0.014, -0.066, -0.012, 32.0, 18.0, -12.0, 1.2)]
    [InlineData(27, 0.008, -0.137, -0.054, 8.0, 0.0, 4.0, 0.0)]
    [InlineData(38, 0.004, -0.003, 0.0, -1.0, 0.0, 3.0, 0.0)]
    [InlineData(60, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0)]
    public void The_knife_table_has_the_probes_numbers(int tick, double x, double y, double z, double forward, double left, double roll, double open)
    {
        var move = Knives(tick);

        Assert.Equal(x, move.Shift.X, 0.0001);
        Assert.Equal(y, move.Shift.Y, 0.0001);
        Assert.Equal(z, move.Shift.Z, 0.0001);
        Assert.Equal(forward, move.ForwardDegrees, 0.001);
        Assert.Equal(left, move.LeftDegrees, 0.001);
        Assert.Equal(roll, move.RollDegrees, 0.001);
        Assert.Equal(open, move.Open, 0.001);
    }

    [Fact]
    public void The_motion_starts_and_ends_at_rest_and_is_shown_to_the_degree_of_its_weight()
    {
        var pose = Rifle(48);
        var half = ShotGapMotion.OnTop(default, WeaponKind.Rifle, 48 / (float)ShotGapMotion.RifleTicks, 0.5f);
        var none = ShotGapMotion.OnTop(default, WeaponKind.Rifle, 48 / (float)ShotGapMotion.RifleTicks, 0f);

        Assert.Equal((default(LongReloadPose), default(LongReloadPose)), (Rifle(0), Rifle(ShotGapMotion.RifleTicks)));
        Assert.Equal(pose.HammerDegrees * 0.5f, half.HammerDegrees, 0.0001);
        Assert.Equal(default, none);
    }

    [Fact]
    public void Weapons_without_a_motion_between_shots_stay_as_they_are()
    {
        var reload = new LongReloadPose(new Vector3(0.01f, 0.02f, 0.03f), 1f, 2f, 3f);

        foreach (var kind in new[] { WeaponKind.Blunderbuss, WeaponKind.StakeCrossbow })
        {
            Assert.False(ShotGapMotion.Has(kind));
            Assert.Equal(reload, ShotGapMotion.OnTop(reload, kind, 0.55f, 1f));
        }

        // The pistol has its own motion (PistolShotGapTests), not one of the long weapons' hold.
        Assert.Equal(reload, ShotGapMotion.OnTop(reload, WeaponKind.Pistol, 0.55f, 1f));
        Assert.True(ShotGapMotion.Has(WeaponKind.Pistol));

        Assert.True(ShotGapMotion.Has(WeaponKind.Rifle));
        Assert.True(ShotGapMotion.Has(WeaponKind.ThrowingKnives));
    }

    // A world with the weapon in slot 1 (the pistol stays in slot 0), drawn, and hands that follow it.
    private static (GameWorld World, HandsMotion Hands) InHand(WeaponKind kind)
    {
        var world = new PhotoStudio(Templates, Balance.Default).Arena('D', 10);
        world.Player.Equip(1, kind);
        world.Tick(PlayerInput.None with { SelectSlot = 1 });
        var hands = new HandsMotion(world.Player.Id);
        hands.Step(Frame, world.Player);
        return (world, hands);
    }

    private static void Advance(GameWorld world, HandsMotion hands, PlayerInput input)
    {
        world.Tick(input);
        foreach (var gameEvent in world.Events)
        {
            hands.OnEvent(gameEvent);
        }

        hands.Step(Frame, world.Player);
    }

    [Theory]
    [InlineData(WeaponKind.Rifle)]
    [InlineData(WeaponKind.ThrowingKnives)]
    public void The_wait_after_a_shot_runs_the_whole_table_and_ends_at_rest(WeaponKind kind)
    {
        var (world, hands) = InHand(kind);
        Assert.Equal(1f, hands.WaitProgress);
        var ticks = world.Player.Ranged.Cooldown.DurationTicks;

        Advance(world, hands, PlayerInput.None with { Shoot = true });
        var seen = new List<float> { hands.WaitProgress };
        for (var tick = 1; tick < ticks; tick++)
        {
            Advance(world, hands, PlayerInput.None);
            seen.Add(hands.WaitProgress);
        }

        Advance(world, hands, PlayerInput.None);

        // Rising from just after the shot to ready, a tick at a time.
        Assert.True(seen[0] < 0.05f, $"progress after the shot {seen[0]}");
        Assert.Equal(seen.OrderBy(p => p), seen);
        Assert.Equal(1f, hands.WaitProgress);
        // The motion is really there in the middle (a hand that is moved) and gone at the end.
        var moved = seen.Max(p => kind == WeaponKind.Rifle ? Math.Abs(ShotGapMotion.OnTop(default, kind, p, 1f).Shift.Z) : Math.Abs(Knives(p).Shift.Y));
        Assert.True(moved > 0.01f, $"largest shift {moved}");
        Assert.Equal(default, ShotGapMotion.OnTop(default, kind, hands.WaitProgress, 1f - hands.ReloadWeight));
        Assert.Equal(KnifeHandMotion.Rest, Knives(hands.WaitProgress));
    }

    [Fact]
    public void The_rifles_hammer_is_cocked_during_the_real_wait_and_eased_off_at_its_end()
    {
        var (world, hands) = InHand(WeaponKind.Rifle);
        Advance(world, hands, PlayerInput.None with { Shoot = true });
        var hammer = new List<float>();
        for (var tick = 1; tick < world.Player.Ranged.Cooldown.DurationTicks; tick++)
        {
            Advance(world, hands, PlayerInput.None);
            hammer.Add(ShotGapMotion.OnTop(default, WeaponKind.Rifle, hands.WaitProgress, 1f).HammerDegrees);
        }

        Assert.InRange(hammer.Max(), 29.9f, 30.1f);
        Assert.True(hammer[^1] < 1f, $"hammer at the end {hammer[^1]}");
    }

    [Fact]
    public void A_wait_broken_off_by_a_weapon_switch_starts_again_when_the_weapon_is_drawn()
    {
        var (world, hands) = InHand(WeaponKind.Rifle);
        Advance(world, hands, PlayerInput.None with { Shoot = true });
        for (var tick = 0; tick < 20; tick++)
        {
            Advance(world, hands, PlayerInput.None);
        }

        Assert.True(hands.WaitProgress > 0.1f);
        Advance(world, hands, PlayerInput.None with { SelectSlot = 0 });
        Advance(world, hands, PlayerInput.None with { SelectSlot = 1 });

        Assert.True(hands.WaitProgress < 0.02f, $"progress after drawing again {hands.WaitProgress}");
    }

    [Fact]
    public void A_weapon_put_away_in_the_buffer_is_at_rest_when_drawn_again()
    {
        var (world, hands) = InHand(WeaponKind.Rifle);
        var ticks = world.Player.Ranged.Cooldown.DurationTicks;
        Advance(world, hands, PlayerInput.None with { Shoot = true });
        for (var tick = 0; tick < ticks - 6; tick++)
        {
            Advance(world, hands, PlayerInput.None);
        }

        Advance(world, hands, PlayerInput.None with { SelectSlot = 0 });
        Advance(world, hands, PlayerInput.None with { SelectSlot = 1 });

        Assert.Equal(1f, hands.WaitProgress);
        Assert.Equal(default, ShotGapMotion.OnTop(default, WeaponKind.Rifle, hands.WaitProgress, 1f));
    }
}
