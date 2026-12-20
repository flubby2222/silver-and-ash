using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The camera shake by the class of a hit (issue #1021): picture only, per player, off at strength 0.</summary>
public class HitShakeTests
{
    private const float Frame = SimulationClock.SecondsPerTick;
    private static readonly HitShakeBalance Table = Balance.Default.HitShake;
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };

    private static GameWorld World(WeaponKind weapon)
    {
        var world = new GameWorld(LevelParser.Parse("P\nG"), 1, Balance.Default with { Ghoul = Balance.Default.Ghoul with { MaxHealth = 100_000 } });
        world.Player.EquipMelee(weapon);
        return world;
    }

    // The first hit the player lands with the weapon, found by really swinging it in a world with a ghoul.
    private static TargetHitBy LandedHit(WeaponKind weapon)
    {
        var world = World(weapon);
        for (var swing = 0; swing < 10; swing++)
        {
            var hit = Run(world, Melee, 1).OfType<TargetHitBy>().Concat(Run(world, PlayerInput.None, 40).OfType<TargetHitBy>()).FirstOrDefault();
            if (hit is not null)
            {
                return hit;
            }
        }

        throw new InvalidOperationException("the swings hit nothing");
    }

    // The first hit a ghoul lands on the player, found by letting it walk up and strike.
    private static PlayerHit TakenHit()
    {
        var world = new GameWorld(LevelParser.Parse("P\nG"), 1, Balance.Default);
        var hit = Run(world, PlayerInput.None, 1200, until: () => false).OfType<PlayerHit>().FirstOrDefault();
        return hit ?? throw new InvalidOperationException("the ghoul never struck");
    }

    /// <summary>The biggest turn over the frames of the shake; the shake is also checked to be over after its time in the table.</summary>
    private static float Peak(HitShake shake, float strength, float seconds, out float lastTurn)
    {
        var peak = 0f;
        lastTurn = 0f;
        for (var t = 0f; t < seconds + 0.2f; t += Frame)
        {
            shake.Step(Frame);
            lastTurn = shake.Offset(strength).Length();
            peak = MathF.Max(peak, lastTurn);
        }

        return peak;
    }

    private static HitShake After(GameEvent gameEvent, float secondsToImpact = 0f)
    {
        var shake = new HitShake(0, Table);
        shake.OnEvent(gameEvent, secondsToImpact);
        return shake;
    }

    [Fact]
    public void A_landed_hit_shakes_and_dies_down_within_the_time_of_its_class()
    {
        var hit = LandedHit(WeaponKind.SilverBlade);
        var shake = After(hit);
        var peak = Peak(shake, 1f, Table.Dealt.Light.Seconds, out var last);

        Assert.True(peak > 0f);
        Assert.True(peak <= Table.Dealt.Light.Radians * 1.01f, "never beyond the table's strength");
        Assert.Equal(0f, last);
        Assert.False(shake.IsActive);
    }

    [Fact]
    public void The_shake_is_still_there_before_the_end_of_its_time()
    {
        var shake = After(LandedHit(WeaponKind.SilverBlade));
        for (var t = 0f; t < Table.Dealt.Light.Seconds * 0.5f; t += Frame)
        {
            shake.Step(Frame);
        }

        Assert.True(shake.IsActive);
        Assert.NotEqual(Vector2.Zero, shake.Offset(1f));
    }

    [Fact]
    public void A_heavy_hit_shakes_harder_and_longer_than_a_light_one()
    {
        var light = LandedHit(WeaponKind.SilverBlade);
        var heavy = LandedHit(WeaponKind.Club);

        Assert.False(HitStopSettings.IsHeavy(light.Weapon, light.Charge));
        Assert.True(HitStopSettings.IsHeavy(heavy.Weapon, heavy.Charge));
        var lightPeak = Peak(After(light), 1f, Table.Dealt.Light.Seconds, out _);
        var heavyShake = After(heavy);
        var heavyPeak = Peak(heavyShake, 1f, Table.Dealt.Heavy.Seconds, out var heavyLast);
        Assert.True(heavyPeak > lightPeak);
        Assert.Equal(0f, heavyLast);
        Assert.True(Table.Dealt.Heavy.Seconds > Table.Dealt.Light.Seconds);
    }

    [Fact]
    public void A_hit_taken_shakes_less_than_a_hit_landed_of_the_same_class()
    {
        var taken = TakenHit();
        Assert.True(taken.Damage < Table.HeavyDamage, "the ghoul's blow is a light hit");
        var takenPeak = Peak(After(taken), 1f, Table.Taken.Light.Seconds, out _);
        var landedPeak = Peak(After(LandedHit(WeaponKind.SilverBlade)), 1f, Table.Dealt.Light.Seconds, out _);

        Assert.True(takenPeak > 0f, "it shakes");
        Assert.True(takenPeak < landedPeak);
        Assert.True(Table.Taken.Light.Radians < Table.Dealt.Light.Radians);
        Assert.True(Table.Taken.Heavy.Radians < Table.Dealt.Heavy.Radians);
    }

    [Fact]
    public void A_heavy_blow_taken_counts_as_heavy()
    {
        var light = Peak(After(new PlayerHit(0, Table.HeavyDamage - 1)), 1f, 1f, out _);
        var heavy = Peak(After(new PlayerHit(0, Table.HeavyDamage)), 1f, 1f, out _);

        Assert.True(heavy > light);
    }

    [Fact]
    public void At_strength_zero_the_camera_stands_still()
    {
        var shake = After(LandedHit(WeaponKind.Club));
        Assert.Equal(0f, Peak(shake, 0f, Table.Dealt.Heavy.Seconds, out _));
    }

    [Fact]
    public void The_strength_scales_the_shake()
    {
        var hit = LandedHit(WeaponKind.Club);
        var full = Peak(After(hit), 1f, Table.Dealt.Heavy.Seconds, out _);
        var half = Peak(After(hit), 0.5f, Table.Dealt.Heavy.Seconds, out _);

        Assert.Equal(full * 0.5f, half, 0.0001f);
    }

    [Fact]
    public void The_shake_of_a_swing_waits_for_its_impact()
    {
        var hit = LandedHit(WeaponKind.SilverBlade);
        var shake = After(hit, secondsToImpact: 0.1f);
        for (var t = 0f; t < 0.09f; t += Frame)
        {
            shake.Step(Frame);
            Assert.Equal(Vector2.Zero, shake.Offset(1f));
        }

        Assert.True(Peak(shake, 1f, Table.Dealt.Light.Seconds, out _) > 0f);
    }

    [Fact]
    public void A_shot_shakes_at_once_even_when_the_swing_would_take_longer()
    {
        var shake = After(new TargetHitBy(1, 0, Weapon.Pistol), secondsToImpact: 0.5f);
        shake.Step(Frame);

        Assert.NotEqual(Vector2.Zero, shake.Offset(1f));
    }

    [Fact]
    public void Another_players_hits_do_not_shake_this_picture()
    {
        var shake = new HitShake(0, Table);
        shake.OnEvent(new TargetHitBy(1, 1, Weapon.Club));
        shake.OnEvent(new PlayerHit(1, 50));
        shake.Step(Frame);

        Assert.False(shake.IsActive);
        Assert.Equal(Vector2.Zero, shake.Offset(1f));
    }

    [Fact]
    public void A_volley_does_not_add_up_and_a_weaker_hit_does_not_cut_a_stronger_shake()
    {
        var shake = new HitShake(0, Table);
        shake.OnEvent(new TargetHitBy(1, 0, Weapon.Club));
        shake.Step(Frame);
        var before = shake.Offset(1f);
        shake.OnEvent(new TargetHitBy(2, 0, Weapon.Pistol));
        shake.OnEvent(new PlayerHit(0, 1));

        Assert.Equal(before, shake.Offset(1f));
    }

    [Fact]
    public void A_table_with_zero_strength_or_time_gives_no_shake()
    {
        var off = new HitShakeBalance { Dealt = new HitShakeClasses { Light = new HitShakeStep { Radians = 0f, Seconds = 0.1f }, Heavy = new HitShakeStep { Radians = 0.02f, Seconds = 0f } } };
        var shake = new HitShake(0, off);
        shake.OnEvent(new TargetHitBy(1, 0, Weapon.Pistol));
        shake.OnEvent(new TargetHitBy(1, 0, Weapon.Club));
        shake.Step(Frame);

        Assert.False(shake.IsActive);
    }

    [Fact]
    public void The_shake_is_the_same_every_time()
    {
        var hit = LandedHit(WeaponKind.Club);
        var a = After(hit);
        var b = After(hit);
        for (var i = 0; i < 10; i++)
        {
            a.Step(Frame);
            b.Step(Frame);
            Assert.Equal(a.Offset(1f), b.Offset(1f));
        }
    }

    [Fact]
    public void The_shipped_table_is_the_default_table()
    {
        var loaded = BalanceFile.Load(RepositoryFiles.Find("assets/balance.json"));

        Assert.Empty(loaded.Warnings);
        Assert.Equal(Balance.Default.HitShake, loaded.Balance.HitShake);
    }
}
