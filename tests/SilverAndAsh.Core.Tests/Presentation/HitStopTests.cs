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
}
