using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1584: while Gorm roars into phase 2 nothing gets through to him - no damage, no effect; shots and knives bounce
/// off his body. Real ticks with <see cref="Balance.Default"/>, only his attacks and his charge switched off.
/// </summary>
public class GormDeflectTests
{
    private static readonly Balance NoAttacks = Balance.Default with
    {
        Gorm = Balance.Default.Gorm with { NearRange = 0f, FarRange = 0f, ChargeRange = 0f },
    };

    private static readonly int RoarTicks = SimulationClock.SecondsToTicks(Balance.Default.Gorm.RoarTime);

    private static (GameWorld World, Gorm Gorm) Hall()
    {
        var world = GormHallWorld(balance: NoAttacks);
        EnterGormHall(world);
        return (world, world.Gorm!);
    }

    private static Vector3 Chest(Gorm gorm) => gorm.Position + new Vector3(0f, gorm.Body.Height / 2f, 0f);

    private static float FlatDistance(Player player, Gorm gorm) =>
        Vector2.Distance(new Vector2(player.Position.X, player.Position.Z), new Vector2(gorm.Position.X, gorm.Position.Z));

    // One tick with `input`, the player looking at Gorm's middle; the events of that tick.
    private static List<GameEvent> Aimed(GameWorld world, PlayerInput input)
    {
        PhotoStudio.Face(world.Player, Chest(world.Gorm!));
        world.Tick(input);
        return [.. world.Events];
    }

    private static List<GameEvent> Aimed(GameWorld world, PlayerInput input, int ticks) =>
        Enumerable.Range(0, ticks).SelectMany(tick => Aimed(world, tick == 0 ? input : PlayerInput.None)).ToList();

    private static void Roar(Gorm gorm)
    {
        gorm.BeginPhase2(new List<GameEvent>());
        Assert.Equal(GormState.Roaring, gorm.State);
    }

    private static void WaitOutTheRoar(GameWorld world, Gorm gorm)
    {
        for (var tick = 0; tick <= RoarTicks && gorm.State == GormState.Roaring; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.NotEqual(GormState.Roaring, gorm.State);
    }

    // The weapon in hand: given to the player and, for a ranged one, drawn.
    private static void Arm(GameWorld world, WeaponKind weapon)
    {
        world.Give(world.Player, GiveOptions.Find(weapon.ToString().ToLowerInvariant()));
        var slot = world.Player.RangedSlots.ToList().FindIndex(held => held?.Kind == weapon);
        if (slot < 0)
        {
            world.Wield(world.Player, weapon);
        }
        else
        {
            world.Tick(PlayerInput.None with { SelectSlot = slot });
        }

        for (var tick = 0; tick < 2 * SimulationClock.TicksPerSecond; tick++)
        {
            world.Tick(PlayerInput.None);
        }
    }

    private static void AssertOnHisSurface(AttackDeflected off, Gorm gorm, Player player)
    {
        Assert.Equal(gorm.Id, off.TargetId);
        Assert.Equal(player.Id, off.PlayerId);
        Assert.Equal(off.Point, off.Place);
        Assert.Equal(0f, off.Normal.Y);
        Assert.Equal(1f, off.Normal.Length(), 0.001f);
        Assert.True(Vector3.Dot(off.Normal, player.Position - gorm.Position) > 0f, "It bounced on the far side.");
        var out_ = new Vector2(off.Point.X - gorm.Position.X, off.Point.Z - gorm.Position.Z).Length();
        Assert.InRange(out_, 0.1f, BodySizes.Gorm.Radius + 0.3f);
    }

    [Theory]
    [InlineData(WeaponKind.Pistol)]
    [InlineData(WeaponKind.Rifle)]
    [InlineData(WeaponKind.Blunderbuss)]
    [InlineData(WeaponKind.StakeCrossbow)]
    public void A_shot_bounces_off_the_roaring_gorm_and_hurts_him_again_once_the_roar_is_over(WeaponKind weapon)
    {
        var (world, gorm) = Hall();
        Arm(world, weapon);
        var shoot = PlayerInput.None with { Shoot = true };
        Roar(gorm);
        var health = gorm.Health;

        var events = Aimed(world, shoot);

        Assert.Equal(health, gorm.Health);
        var off = events.OfType<AttackDeflected>().First();
        Assert.Equal(weapon, off.Weapon);
        AssertOnHisSurface(off, gorm, world.Player);
        Assert.DoesNotContain(events, e => e is GormHit or TargetHitBy);
        // It stops at him: no mark in the wall behind him (pellets of a spread that pass him by may still strike it).
        var eye = world.Player.EyePosition;
        Assert.DoesNotContain(events.OfType<BulletImpact>(),
            impact => Raycast.AgainstCylinder(eye, Vector3.Normalize(impact.Point - eye), gorm.Body) is not null);

        WaitOutTheRoar(world, gorm);
        world.Tick(PlayerInput.None with { Reload = true });
        for (var tick = 0; tick < 3 * SimulationClock.TicksPerSecond; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        var after = Aimed(world, shoot, 2);
        Assert.Contains(after, e => e is GormHit);
        Assert.DoesNotContain(after, e => e is AttackDeflected);
        Assert.True(gorm.Health < health);
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.HuntersAxe)]
    [InlineData(WeaponKind.Whip)]
    public void A_blow_bounces_off_the_roaring_gorm(WeaponKind weapon)
    {
        var (world, gorm) = Hall();
        if (weapon != WeaponKind.SilverBlade)   // the blade is in hand from the start
        {
            Arm(world, weapon);
        }

        for (var tick = 0; tick < 6 * SimulationClock.TicksPerSecond && FlatDistance(world.Player, gorm) > 2.2f; tick++)
        {
            Aimed(world, PlayerInput.None with { Move = new Vector2(0f, 1f) });   // he stops short of the club's reach
        }

        Roar(gorm);
        var health = gorm.Health;

        var events = Aimed(world, PlayerInput.None with { Melee = true }, SimulationClock.TicksPerSecond);

        Assert.Equal(health, gorm.Health);
        var off = Assert.Single(events.OfType<AttackDeflected>());
        Assert.Equal(weapon, off.Weapon);
        AssertOnHisSurface(off, gorm, world.Player);
        Assert.DoesNotContain(events, e => e is GormHit or TargetHitBy or MeleePulled);
    }

    [Fact]
    public void A_thrown_knife_glances_off_the_roaring_gorm_and_flies_back_from_him()
    {
        var (world, gorm) = Hall();
        Arm(world, WeaponKind.ThrowingKnives);
        Roar(gorm);
        var health = gorm.Health;
        var events = new List<GameEvent>(Aimed(world, PlayerInput.None with { Shoot = true }));

        for (var tick = 0; tick < RoarTicks / 2 && !events.OfType<AttackDeflected>().Any(); tick++)
        {
            events.AddRange(Aimed(world, PlayerInput.None));
        }

        var off = Assert.Single(events.OfType<AttackDeflected>());
        AssertOnHisSurface(off, gorm, world.Player);
        var glanced = Assert.Single(events.OfType<KnifeRicocheted>(), ricochet => ricochet.Point == off.Point);
        Assert.True(Vector3.Dot(glanced.Direction, off.Normal) > 0f, "The knife did not turn away from him.");
        Assert.Equal(health, gorm.Health);
        Assert.DoesNotContain(events, e => e is GormHit or TargetHitBy);
        Assert.All(world.StuckKnives, knife => Assert.NotEqual(gorm.Id, knife.TargetId));
    }

    [Fact]
    public void Every_effect_on_gorm_ends_when_he_roars_and_none_takes_hold_until_he_is_done()
    {
        var (world, gorm) = Hall();
        StatusKind[] kinds = [StatusKind.Marked, StatusKind.CleansingFlame, StatusKind.GraveChill, StatusKind.Stun];
        foreach (var kind in kinds)
        {
            Assert.True(world.ApplyStatus(gorm, kind, world.Player));
        }

        var events = new List<GameEvent>();
        gorm.BeginPhase2(events);

        Assert.Equal(kinds.Select(kind => new StatusEnded(gorm.Id, kind)).OrderBy(e => e.Kind), events.OfType<StatusEnded>());
        var health = gorm.Health;
        foreach (var kind in kinds)
        {
            Assert.False(world.ApplyStatus(gorm, kind, world.Player));
            Assert.False(gorm.Status.Has(kind));
        }

        WaitOutTheRoar(world, gorm);
        Assert.Equal(health, gorm.Health);
        Assert.True(world.ApplyStatus(gorm, StatusKind.Stun, world.Player));
    }

    [Fact]
    public void Damage_from_anywhere_is_ignored_while_he_roars()
    {
        var (_, gorm) = Hall();
        Roar(gorm);
        var health = gorm.Health;
        var events = new List<GameEvent>();

        Assert.Equal(0, gorm.TakeDamage(health, events));

        Assert.Equal(health, gorm.Health);
        Assert.Empty(events);
        Assert.False(gorm.IsDead);
    }
}
