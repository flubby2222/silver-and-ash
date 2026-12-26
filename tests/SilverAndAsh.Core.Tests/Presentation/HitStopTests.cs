using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The hit-stop of the picture (issue #1019): only the picture holds, never the simulation.</summary>
public class HitStopTests
{
    private const float Frame = SimulationClock.SecondsPerTick;
    private const float Tolerance = 0.0001f;
    private static readonly HitStopSettings Settings = HitStopSettings.Default;
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };

    private static TargetHitBy Hit(Weapon weapon = Weapon.Blade, float charge = 0f, int target = 7, int player = 0) =>
        new(target, player, weapon) { Charge = charge };

    private static GameWorld World(WeaponKind weapon)
    {
        var world = new GameWorld(LevelParser.Parse("P\nG"), 1, Balance.Default with { Ghoul = Balance.Default.Ghoul with { MaxHealth = 100_000 } });
        world.Player.EquipMelee(weapon);
        return world;
    }

    /// <summary>Frames of <see cref="Frame"/> seconds until the weapon's clock runs again, counted from the frame of the hit.</summary>
    private static int FramesHeld(HitStop hold)
    {
        var frames = 0;
        do
        {
            hold.Step(Frame);
            frames++;
        }
        while (hold.WeaponSeconds <= 0f && frames < 100);
        return frames;
    }

    private static HitStop HoldAfter(Weapon weapon, float charge = 0f)
    {
        var hold = new HitStop(0, Settings);
        hold.OnEvent(Hit(weapon, charge));
        return hold;
    }

    [Fact]
    public void The_hold_begins_in_the_frame_of_the_hit()
    {
        var hold = new HitStop(0, Settings);
        hold.Step(Frame);
        Assert.Equal(Frame, hold.WeaponSeconds, Tolerance);

        hold.OnEvent(Hit());
        hold.Step(Frame);

        Assert.Equal(0f, hold.WeaponSeconds, Tolerance);
        Assert.Equal(0f, hold.SecondsFor(7), Tolerance);
        Assert.True(hold.IsHolding);
    }

    [Fact]
    public void A_light_hit_ends_after_its_duration_and_a_heavy_one_after_its_own()
    {
        Assert.Equal((int)MathF.Ceiling(Settings.LightSeconds / Frame), FramesHeld(HoldAfter(Weapon.Blade)));
        Assert.Equal((int)MathF.Ceiling(Settings.HeavySeconds / Frame), FramesHeld(HoldAfter(Weapon.Blade, charge: 1f)));
        Assert.Equal((int)MathF.Ceiling(Settings.HeavySeconds / Frame), FramesHeld(HoldAfter(Weapon.Club)));
        Assert.Equal((int)MathF.Ceiling(Settings.HeavySeconds / Frame), FramesHeld(HoldAfter(Weapon.HuntersAxe)));
        Assert.True(Settings.HeavySeconds > Settings.LightSeconds);
    }

    [Fact]
    public void The_frame_in_which_the_hold_ends_lets_the_rest_of_its_time_pass()
    {
        var hold = new HitStop(0, Settings with { LightSeconds = 0.025f });
        hold.OnEvent(Hit());

        hold.Step(0.01f);
        hold.Step(0.02f);

        Assert.Equal(0.005f, hold.WeaponSeconds, Tolerance);
    }

    [Fact]
    public void A_second_hit_during_the_first_extends_it_at_most_to_its_own_duration()
    {
        var hold = new HitStop(0, Settings);
        hold.OnEvent(Hit(Weapon.Club));
        hold.Step(0.05f);

        // A light hit (0.06 s) would run to 0.11 s - the heavy hold already ends at 0.115 s, which stays.
        hold.OnEvent(Hit(Weapon.Blade, target: 8));
        hold.Step(0.06f);
        Assert.Equal(0f, hold.WeaponSeconds, Tolerance);

        hold.Step(0.01f);
        Assert.Equal(0.005f, hold.WeaponSeconds, Tolerance);
    }

    [Fact]
    public void A_second_hit_just_before_the_end_holds_for_its_own_duration_but_no_longer()
    {
        var hold = new HitStop(0, Settings);
        hold.OnEvent(Hit(Weapon.Blade));
        hold.Step(0.055f);

        hold.OnEvent(Hit(Weapon.Blade));
        hold.Step(Settings.LightSeconds - 0.001f);
        Assert.Equal(0f, hold.WeaponSeconds, Tolerance);

        hold.Step(0.002f);
        Assert.Equal(0.001f, hold.WeaponSeconds, Tolerance);
    }

    [Fact]
    public void A_target_hit_twice_is_held_at_most_for_its_own_duration()
    {
        var hold = new HitStop(0, Settings);
        hold.OnEvent(Hit(Weapon.Blade));
        hold.Step(0.05f);

        hold.OnEvent(Hit(Weapon.Blade));
        hold.Step(Settings.LightSeconds + 0.01f);

        Assert.Equal(0.01f, hold.SecondsFor(7), Tolerance);
    }

    [Fact]
    public void A_duration_of_0_has_no_effect()
    {
        var hold = new HitStop(0, new HitStopSettings(0f, 0f));
        hold.OnEvent(Hit(Weapon.Blade));
        hold.OnEvent(Hit(Weapon.Club));
        hold.Step(Frame);

        Assert.Equal(Frame, hold.WeaponSeconds, Tolerance);
        Assert.Equal(Frame, hold.SecondsFor(7), Tolerance);
        Assert.False(hold.IsHolding);
        Assert.Equal(new Vector3(1f, 2f, 3f), hold.Shown(7, new Vector3(1f, 2f, 3f)));
    }

    [Theory]
    [InlineData(Weapon.Pistol)]
    [InlineData(Weapon.Rifle)]
    [InlineData(Weapon.Blunderbuss)]
    [InlineData(Weapon.StakeCrossbow)]
    [InlineData(Weapon.ThrowingKnives)]
    [InlineData(Weapon.CleansingFlame)]
    public void Only_melee_hits_hold(Weapon weapon)
    {
        var hold = HoldAfter(weapon);
        hold.Step(Frame);

        Assert.Equal(Frame, hold.WeaponSeconds, Tolerance);
        Assert.False(hold.IsHolding);
    }

    [Fact]
    public void A_hit_by_another_player_does_not_hold_this_players_picture()
    {
        var hold = new HitStop(0, Settings);
        hold.OnEvent(Hit(player: 1));
        hold.Step(Frame);

        Assert.Equal(Frame, hold.WeaponSeconds, Tolerance);
        Assert.Equal(Frame, hold.SecondsFor(7), Tolerance);
    }

    [Fact]
    public void Only_the_target_that_was_hit_holds_the_others_go_on()
    {
        var hold = new HitStop(0, Settings);
        hold.OnEvent(Hit(target: 7));
        hold.Step(Frame);

        Assert.Equal(0f, hold.SecondsFor(7), Tolerance);
        Assert.Equal(Frame, hold.SecondsFor(8), Tolerance);
    }

    [Fact]
    public void The_target_stands_where_it_was_drawn_and_then_eases_back_to_where_it_is_without_a_jump()
    {
        var hold = new HitStop(0, Settings);
        var from = new Vector3(0f, 0f, 5f);
        Assert.Equal(from, hold.Shown(7, from));

        // The hit tick pushes it back; the picture still shows the old place for the whole hold.
        var pushed = new Vector3(0f, 0f, 5.5f);
        hold.OnEvent(Hit());
        hold.Step(Frame);
        Assert.Equal(from, hold.Shown(7, pushed));
        hold.Step(Frame);
        Assert.Equal(from, hold.Shown(7, pushed));

        // Afterwards it moves on in small steps, every one forwards, and ends at the real place.
        var previous = from.Z;
        var shown = new List<float>();
        for (var i = 0; i < 30; i++)
        {
            hold.Step(Frame);
            var z = hold.Shown(7, pushed).Z;
            shown.Add(z);
            Assert.InRange(z, previous, pushed.Z);
            Assert.True(z - previous < 0.3f, "no jump");
            previous = z;
        }

        Assert.Equal(pushed.Z, shown[^1], Tolerance);
        Assert.Contains(shown, z => z > from.Z + Tolerance && z < pushed.Z - Tolerance);
        Assert.False(hold.IsHolding);
    }

    [Fact]
    public void A_melee_hit_in_a_real_world_carries_its_charge_into_a_longer_hold()
    {
        var chargeTicks = SimulationClock.SecondsToTicks(Balance.Default.Melee(WeaponKind.SilverBlade).ChargeTime) + 2;
        var world = World(WeaponKind.SilverBlade);
        var hits = new List<TargetHitBy>();
        for (var i = 0; i < chargeTicks; i++)
        {
            hits.AddRange(Run(world, Melee, 1).OfType<TargetHitBy>());
        }

        hits.AddRange(Run(world, PlayerInput.None, 3).OfType<TargetHitBy>());

        var hit = Assert.Single(hits);
        Assert.Equal(1f, hit.Charge);
        var hold = new HitStop(world.Player.Id, Settings);
        hold.OnEvent(hit);
        Assert.Equal((int)MathF.Ceiling(Settings.HeavySeconds / Frame), FramesHeld(hold));
    }

    [Fact]
    public void The_simulation_is_the_same_with_and_without_a_hold()
    {
        var plain = World(WeaponKind.Club);
        var held = World(WeaponKind.Club);
        var hold = new HitStop(held.Player.Id, Settings);
        var holds = 0;
        for (var tick = 0; tick < 120; tick++)
        {
            var input = tick % 20 == 0 ? Melee : PlayerInput.None;
            Run(plain, input, 1);
            foreach (var gameEvent in Run(held, input, 1))
            {
                hold.OnEvent(gameEvent);
            }

            hold.Step(Frame);
            holds += hold.IsHolding ? 1 : 0;
        }

        Assert.True(holds > 0, "the run must hit something");
        Assert.Equal(plain.Ticks, held.Ticks);
        Assert.Equal(120, held.Ticks);
        Assert.Equal(plain.Ghouls.Select(g => (g.Position, g.Health)), held.Ghouls.Select(g => (g.Position, g.Health)));
        Assert.Equal(plain.Player.Position, held.Player.Position);
    }

    // ---- The hold begins at the impact of the swing (issue #1019, rework after the tester's finding) ----

    private const float RunUp = 0.07f;

    private static HitStop HitWithRunUp(HitStopSettings? settings = null)
    {
        var hold = new HitStop(0, settings ?? Settings);
        hold.OnEvent(Hit(), RunUp);
        return hold;
    }

    [Fact]
    public void From_the_hit_to_the_impact_the_weapons_clock_runs_as_without_a_hold()
    {
        var hold = HitWithRunUp();
        var run = 0f;
        var frames = 0;
        while (run + Frame < RunUp - Tolerance)
        {
            hold.Step(Frame);
            run += Frame;
            frames++;
            Assert.Equal(Frame, hold.WeaponSeconds, Tolerance);
            Assert.Equal(Frame, hold.SecondsFor(7), Tolerance);
            Assert.False(hold.IsHolding);
        }

        Assert.True(frames >= 3, "the run-up is several frames long");
    }

    [Fact]
    public void The_hold_begins_at_the_impact_and_lasts_the_set_duration()
    {
        var hold = HitWithRunUp();
        var clock = 0f;       // what the weapon's clock was given
        var real = 0f;
        var firstHeld = -1f;
        for (var i = 0; i < 100 && (firstHeld < 0f || hold.IsHolding); i++)
        {
            hold.Step(Frame);
            real += Frame;
            clock += hold.WeaponSeconds;
            if (firstHeld < 0f && hold.WeaponSeconds < Frame - Tolerance)
            {
                firstHeld = real;
            }
        }

        // The clock stood still for exactly the duration: real time = clock + hold; and it stood still from the impact on.
        Assert.Equal(real - Settings.LightSeconds, clock, Tolerance);
        Assert.InRange(firstHeld, RunUp - Tolerance, RunUp + Frame + Tolerance);
    }

    [Fact]
    public void The_target_holds_in_the_same_frame_as_the_weapon_and_stands_where_it_was_drawn()
    {
        var hold = HitWithRunUp();
        var from = new Vector3(0f, 0f, 5f);
        hold.Shown(7, from);
        // As in the game the target is knocked back in the run-up: it is in another place every frame, so a hold that
        // began a frame too early would show a place that is not the one drawn in the frame before the impact.
        static Vector3 Really(int frame) => new(0f, 0f, 5f + (0.1f * (frame + 1)));
        var frames = 0;
        for (; frames < 100; frames++)
        {
            hold.Step(Frame);
            var shown = hold.Shown(7, Really(frames));
            Assert.Equal(hold.WeaponSeconds < Frame - Tolerance, hold.SecondsFor(7) < Frame - Tolerance);
            if (hold.WeaponSeconds < Frame - Tolerance)
            {
                Assert.Equal(Really(frames - 1), shown);   // the first held picture shows the place drawn one frame before
                break;
            }

            Assert.Equal(Really(frames), shown);   // in the run-up it is shown where it really is
        }

        Assert.InRange(frames, 3, 10);
        var drawn = Really(frames - 1);
        hold.Step(Frame);
        Assert.Equal(0f, hold.WeaponSeconds, Tolerance);
        Assert.Equal(0f, hold.SecondsFor(7), Tolerance);
        Assert.True(hold.IsHolding);
        Assert.Equal(drawn, hold.Shown(7, Really(frames + 1)));   // from the held picture on it stays where it was drawn, however far it really is
    }

    [Fact]
    public void A_duration_of_0_has_no_effect_with_a_run_up_either()
    {
        var hold = HitWithRunUp(new HitStopSettings(0f, 0f, 0.08f));
        for (var i = 0; i < 12; i++)
        {
            hold.Step(Frame);
            Assert.Equal(Frame, hold.WeaponSeconds, Tolerance);
            Assert.Equal(Frame, hold.SecondsFor(7), Tolerance);
            Assert.False(hold.IsHolding);
            Assert.Equal(new Vector3(1f, 2f, 3f), hold.Shown(7, new Vector3(1f, 2f, 3f)));
        }
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.HuntersAxe)]
    [InlineData(WeaponKind.Whip)]
    public void With_the_real_swing_the_hold_begins_when_the_weapon_has_reached_its_impact(WeaponKind weapon)
    {
        var impact = HitStop.ImpactShare(weapon);
        var world = World(weapon);
        var hands = new HandsMotion(world.Player.Id);
        var hold = new HitStop(world.Player.Id, Settings);
        var cooldownSeconds = world.Player.MeleeCooldown.DurationTicks * Frame;
        var swingPerFrame = Frame / WeaponPose.SwingSeconds(weapon, cooldownSeconds);
        var swingAtHold = -1f;
        var hit = false;
        for (var tick = 0; tick < 60 && swingAtHold < 0f; tick++)
        {
            foreach (var gameEvent in Run(world, tick == 0 ? Melee : PlayerInput.None, 1))
            {
                hands.OnEvent(gameEvent);
                hold.OnEvent(gameEvent, HitStop.SecondsToImpact(weapon, cooldownSeconds));
                hit |= gameEvent is TargetHitBy;
            }

            hold.Step(Frame);
            hands.Step(hold.WeaponSeconds, world.Player);
            if (hit && hold.IsHolding)
            {
                swingAtHold = hands.Swing;
            }
        }

        Assert.True(hit, "the swing must hit the ghoul");
        // At the first held picture the swing has come to the end of its strike - not still at rest (0), not past it.
        Assert.InRange(swingAtHold, impact - (swingPerFrame * 1.5f), impact + (swingPerFrame * 1.5f));
        if (weapon == WeaponKind.SilverBlade)
        {
            // The first held picture shows the blade forward (not drawn back, as 4.6 ticks after the swing; issue #1583): its grip is as
            // far forward as at the thrust's forward point, and well ahead of the pull-back.
            static float GripDepth(Matrix4x4 pose) => Vector3.Transform(new Vector3(0f, 0f, -0.042f), pose).Z;
            static float DepthAt(float progress)
            {
                var thrust = new BladeThrust();
                thrust.Begin(0f);
                thrust.Step(progress, 0f);
                return GripDepth(thrust.Pose);
            }

            Assert.True(GripDepth(hands.Thrust) > DepthAt(4.6f * Frame / BladeThrust.Seconds) + 0.1f, "The blade is held drawn back, not forward.");
            Assert.True(GripDepth(hands.Thrust) > DepthAt(BladeThrust.ImpactProgress) - 0.02f, "The blade is held short of its forward point.");
        }

        if (weapon == WeaponKind.Whip)
        {
            // The whip meets its target with the lash, and that lies straight only from HoldEnd: the first held picture
            // must show it straight (every joint of the lash within a frame of being straight), not still rolling out.
            Assert.InRange(swingAtHold, WeaponPose.HoldEnd - (swingPerFrame * 1.5f), WeaponPose.HoldEnd + (swingPerFrame * 1.5f));
            Assert.True(swingAtHold > WeaponPose.StrikeEnd + 0.1f, "the whip does not hold at the end of the swing curve");
        }
    }

    [Fact]
    public void The_whip_meets_its_target_when_the_lash_lies_straight_the_others_at_the_end_of_the_strike()
    {
        const float cooldown = 0.7f;
        Assert.Equal(WeaponPose.HoldEnd * WeaponPose.SwingSeconds(WeaponKind.Whip, cooldown), HitStop.SecondsToImpact(WeaponKind.Whip, cooldown), Tolerance);
        foreach (var weapon in new[] { WeaponKind.Club, WeaponKind.HuntersAxe })
        {
            Assert.Equal(WeaponPose.StrikeEnd * WeaponPose.SwingSeconds(weapon, cooldown), HitStop.SecondsToImpact(weapon, cooldown), Tolerance);
        }

        // The blade's picture is the thrust's table (issue #977), not the swing curve: its impact is where the thrust is forward.
        Assert.Equal(BladeThrust.ImpactProgress * BladeThrust.Seconds, HitStop.SecondsToImpact(WeaponKind.SilverBlade, cooldown), Tolerance);

        // At the whip's impact the lash is straight (no joint turned), a little before it is still rolled up.
        var turns = new Matrix4x4[WhipPose.Parts.Count];
        var before = new Matrix4x4[turns.Length];
        WhipPose.LashTurns(WeaponPose.HoldEnd, default, turns);
        WhipPose.LashTurns(WeaponPose.StrikeEnd, default, before);
        Assert.NotEqual(turns, before);
        for (var link = 2; link < turns.Length; link++)
        {
            Assert.Equal(turns[2], turns[link]);   // all joints turned alike = straight lash
        }
    }

    [Fact]
    public void A_second_hit_on_the_same_target_while_it_eases_back_does_not_make_it_jump_back()
    {
        var hold = new HitStop(0, Settings);
        var from = new Vector3(0f, 0f, 5f);
        var pushed = new Vector3(0f, 0f, 6f);
        hold.Shown(7, from);
        hold.OnEvent(Hit());
        do
        {
            hold.Step(Frame);
            hold.Shown(7, pushed);
        }
        while (hold.IsHolding);

        hold.Step(Frame);
        hold.Step(Frame);
        var shownBefore = hold.Shown(7, pushed).Z;
        Assert.InRange(shownBefore, from.Z + Tolerance, pushed.Z - Tolerance);   // in the middle of the easing back

        hold.OnEvent(Hit());
        hold.Step(Frame);
        var shownAfter = hold.Shown(7, pushed).Z;

        Assert.True(shownAfter >= shownBefore - Tolerance, $"was {shownBefore}, jumped back to {shownAfter}");
    }

    [Fact]
    public void The_last_place_of_a_figure_that_is_gone_is_forgotten()
    {
        var hold = new HitStop(0, Settings);
        hold.Shown(7, new Vector3(0f, 0f, 5f));
        hold.Step(Frame);
        hold.Step(Frame);
        hold.Step(Frame);   // frames without the figure being drawn: it is gone

        // Another figure gets the same id and is hit before it was ever drawn: it holds where it stands, not at the old place.
        hold.OnEvent(Hit());
        hold.Step(Frame);
        Assert.Equal(new Vector3(9f, 0f, 9f), hold.Shown(7, new Vector3(9f, 0f, 9f)));
    }
}
