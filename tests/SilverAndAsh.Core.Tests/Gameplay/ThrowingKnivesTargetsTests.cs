using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #816: the throwing knives against the two enemies that had no test of their own (ghoul and Gorm), with
/// consecrated ammunition, and the throw's length against the weapon's cooldown. The world is driven tick by tick with
/// the game's own values.
/// </summary>
public class ThrowingKnivesTargetsTests
{
    private static readonly RangedBalance Knives = Balance.Default.ThrowingKnives;
    private static readonly int CooldownTicks = SimulationClock.SecondsToTicks(Knives.Cooldown);

    /// <summary>A ghoul that survives a knife, so every hit can be counted in its health.</summary>
    private static readonly Balance SturdyGhoul = Balance.Default with { Ghoul = Balance.Default.Ghoul with { MaxHealth = 100_000 } };

    private static void Equip(GameWorld world) => world.Player.Equip(0, WeaponKind.ThrowingKnives);

    /// <summary>The world with the knives in the player's hand, loaded with consecrated ammunition if asked.</summary>
    private static GameWorld WithKnives(GameWorld world, bool consecrated = false)
    {
        Equip(world);
        if (consecrated)
        {
            world.Player.Consecrate(Balance.Default.ConsecratedAmmo.Duration);
        }

        return world;
    }

    private static void AimAt(GameWorld world, Vector3 point)
    {
        var player = world.Player;
        var direction = Vector3.Normalize(point - player.EyePosition);
        var pixels = new Vector2(
            -(MathF.Atan2(direction.X, direction.Z) - player.View.YawRadians) / ControlSettings.MouseSensitivity,
            -(MathF.Asin(direction.Y) - player.View.PitchRadians) / ControlSettings.MouseSensitivity);
        player.Look(PlayerInput.None with { Look = pixels });
    }

    /// <summary>Throws once and lets the knife fly until it sticks (at most <paramref name="maxTicks"/>); returns every event.</summary>
    private static List<GameEvent> ThrowAndWatch(GameWorld world, int maxTicks = 240)
    {
        world.Tick(PlayerInput.None with { Shoot = true });
        var events = world.Events.ToList();
        for (var tick = 1; tick < maxTicks && !events.Any(e => e is KnifeStuck); tick++)
        {
            world.Tick(PlayerInput.None);
            events.AddRange(world.Events);
        }

        Assert.Single(events.OfType<KnifeStuck>());
        return events;
    }

    // ---- Ghoul ---------------------------------------------------------------------------------------------------

    [Fact]
    public void A_knife_in_a_ghoul_takes_the_knives_damage_and_sticks_in_it()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\nG\n."), 1, SturdyGhoul);
        Equip(world);
        var ghoul = world.Ghouls[0];
        var body = ghoul.Position with { Y = ghoul.Position.Y + ((BodySizes.Ghoul.HeadTop - BodySizes.Ghoul.HeadHeight) / 2f) };
        AimAt(world, body);

        var events = ThrowAndWatch(world);

        Assert.Equal(Knives.Damage, SturdyGhoul.Ghoul.MaxHealth - ghoul.Health);
        Assert.Contains(new GhoulHit(ghoul.Id, Knives.Damage), events);
        Assert.Contains(events, e => e is TargetHitBy { Weapon: Weapon.ThrowingKnives } hit && hit.TargetId == ghoul.Id);
        Assert.Equal(ghoul.Id, Assert.Single(events.OfType<KnifeStuck>()).TargetId);
        Assert.Equal(ghoul.Id, Assert.Single(world.StuckKnives).TargetId);
    }

    // ---- Gorm ----------------------------------------------------------------------------------------------------

    [Fact]
    public void A_knife_in_Gorm_takes_the_knives_damage_and_sticks_in_him()
    {
        var balance = Tough with { Gorm = Tough.Gorm with { MaxHealth = 1_000_000 } };
        var world = GormHallWorld(balance: balance);
        Equip(world);
        EnterGormHall(world);
        var gorm = world.Gorm!;
        var health = gorm.Health;
        var body = gorm.Position with { Y = gorm.Position.Y + (BodySizes.Gorm.Height / 3f) };
        AimAt(world, body);

        var events = ThrowAndWatch(world);

        var hit = Assert.Single(events.OfType<GormHit>());
        Assert.Equal(Knives.Damage, hit.Damage);
        Assert.Equal(health - Knives.Damage, gorm.Health);
        Assert.Contains(events, e => e is TargetHitBy { Weapon: Weapon.ThrowingKnives } by && by.TargetId == gorm.Id);
        Assert.Equal(gorm.Id, Assert.Single(events.OfType<KnifeStuck>()).TargetId);
        Assert.Equal(gorm.Id, Assert.Single(world.StuckKnives).TargetId);
    }

    // ---- Consecrated ammunition ----------------------------------------------------------------------------------

    /// <summary>Ticks from a throw until the knives are ready for the next one - the cooldown as the player lives it.</summary>
    private static int TicksUntilReady(GameWorld world)
    {
        world.Tick(PlayerInput.None with { Shoot = true });
        Assert.Single(world.Events.OfType<ShotFired>());
        var ticks = 0;
        while (!world.Player.Ranged.Cooldown.IsReady && ticks < 2 * CooldownTicks)
        {
            world.Tick(PlayerInput.None);
            ticks++;
        }

        return ticks;
    }

    [Fact]
    public void Consecrated_ammunition_makes_the_knives_ready_sooner_but_not_stronger()
    {
        var ammo = Balance.Default.ConsecratedAmmo;
        var plain = new GameWorld(LevelParser.Parse("P\n.\n.\nD\n."), 1);
        Equip(plain);
        var consecrated = new GameWorld(LevelParser.Parse("P\n.\n.\nD\n."), 1);
        Equip(consecrated);
        consecrated.Player.Consecrate(ammo.Duration);

        Assert.Equal(CooldownTicks, TicksUntilReady(plain));
        Assert.Equal(Math.Max(1, (int)MathF.Round(CooldownTicks / ammo.FireRateMultiplier)), TicksUntilReady(consecrated));

        // The shot says so, and the knife hits as hard as any other.
        var thrownPlain = ThrowAndWatch(WithKnives(new GameWorld(LevelParser.Parse("P\n.\n.\nD\n."), 1)));
        var thrownConsecrated = ThrowAndWatch(WithKnives(new GameWorld(LevelParser.Parse("P\n.\n.\nD\n."), 1), consecrated: true));

        Assert.False(Assert.Single(thrownPlain.OfType<ShotFired>()).Consecrated);
        Assert.True(Assert.Single(thrownConsecrated.OfType<ShotFired>()).Consecrated);
        var damage = Assert.Single(thrownPlain.OfType<DummyHit>()).Damage;
        Assert.True(damage >= Knives.Damage);
        Assert.Equal(damage, Assert.Single(thrownConsecrated.OfType<DummyHit>()).Damage);
    }

    // ---- The throw and its cooldown ------------------------------------------------------------------------------

    [Fact]
    public void A_throw_is_over_before_the_knives_are_ready_again()
    {
        Assert.True(
            KnifeHandMotion.WaitTicks <= CooldownTicks,
            $"The throw takes {KnifeHandMotion.WaitTicks} ticks, the cooldown is {CooldownTicks}: the throw would be shown faster than it was made.");

        // The throw is read at the wait (issue #1459): ready again, the hand is at rest with the next knife.
        Assert.Equal(KnifeHandMotion.Rest, KnifeHandMotion.Posture(2, KnifeHandMotion.TickOf(1f, thrown: true), 0f, 0f));
    }

    [Fact]
    public void A_knife_in_a_ghouls_head_stays_in_it_while_it_walks()
    {
        var world = new GameWorld(LevelParser.Parse("P\n.\n.\n.\n.\n.\nG\n."), 1, SturdyGhoul);
        Equip(world);
        var ghoul = world.Ghouls[0];
        AimAt(world, ghoul.Position with { Y = ghoul.Position.Y + ((BodySizes.Ghoul.HeadTop - BodySizes.Ghoul.HeadHeight) / 2f) });
        ThrowAndWatch(world);
        Assert.False(ghoul.Body.Contains(Assert.Single(world.StuckKnives).Point, 0.01f), "The test needs the knife in its head, not in its torso.");

        for (var tick = 0; tick < 3 * SimulationClock.TicksPerSecond; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.All(world.StuckKnives, stuck => Assert.True(
                ghoul.ShotBodies.Any(body => body.Contains(stuck.Point, 0.01f)), $"The knife hangs outside the ghoul at {stuck.Point} (tick {tick})."));
        }

        Assert.Single(world.StuckKnives);
    }
}
