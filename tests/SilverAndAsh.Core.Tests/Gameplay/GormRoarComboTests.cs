using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1618: while Gorm roars and everything bounces off him the time of a combo stands and the combo stays as it is;
/// afterwards it runs on with what was left. Real ticks with <see cref="Balance.Default"/>, only his attacks and his charge
/// switched off; he roars because the drop of the boss music begins.
/// </summary>
public class GormRoarComboTests
{
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };
    private static readonly PlayerInput Reload = PlayerInput.None with { Reload = true };
    private static readonly PlayerInput OtherSlot = PlayerInput.None with { SelectSlot = 1 };

    private static readonly Balance NoAttacks = Balance.Default with
    {
        Gorm = Balance.Default.Gorm with { NearRange = 0f, FarRange = 0f, ChargeRange = 0f },
    };

    private static readonly int RoarTicks = SimulationClock.SecondsToTicks(Balance.Default.Gorm.RoarTime);
    private static readonly int PistolReload = SimulationClock.SecondsToTicks(Balance.Default.Pistol.ReloadTime);

    private static readonly int BladeAndPistol =
        SimulationClock.SecondsToTicks(Balance.Default.Blade.Cooldown)
        + SimulationClock.SecondsToTicks(Balance.Default.Pistol.Cooldown)
        + SimulationClock.SecondsToTicks(Balance.Default.Combo.ExtraTime);

    // The ticks from the wounded Gorm to the end of the tick he begins to roar in: the same in every world of these tests.
    private static readonly int TicksToRoar = CountTicksToRoar();

    [Fact]
    public void A_combo_almost_out_of_time_survives_the_roar_and_the_first_hit_after_it_counts_on()
    {
        const int left = 4;
        var world = Roaring(BladeAndPistol - left);
        Assert.Equal((1, left), (world.Player.Combo.Hits, world.Player.Combo.TicksLeft));

        var roar = Wait(world, RoarTicks);

        Assert.False(world.Gorm!.Deflects);
        Assert.DoesNotContain(roar, e => e is ComboEnded);
        var after = Tick(world, Melee);
        after.AddRange(Tick(world, PlayerInput.None));   // let go: the blade strikes
        Assert.Contains(after, e => e is GormHit);
        Assert.Equal(new ComboCounted(world.Player.Id, 2, WeaponHand.Ranged), Assert.Single(after.OfType<ComboCounted>()));
        Assert.DoesNotContain(after, e => e is ComboEnded);
    }

    [Fact]
    public void After_the_roar_exactly_the_time_from_before_it_is_left()
    {
        var world = Roaring(ticksAfterTheShot: 50);
        var left = BladeAndPistol - 50;
        AssertTime(world, left, BladeAndPistol);

        for (var tick = 0; tick < RoarTicks; tick++)
        {
            Assert.True(world.Gorm!.Deflects);
            Tick(world, PlayerInput.None);
            Assert.True(world.Player.Combo.IsTimeStanding);
            AssertTime(world, left, BladeAndPistol);
        }

        Assert.False(world.Gorm!.Deflects);
        Tick(world, PlayerInput.None);
        Assert.False(world.Player.Combo.IsTimeStanding);
        AssertTime(world, left - 1, BladeAndPistol);
        Assert.Contains(Wait(world, left - 1), e => e is ComboEnded { Reason: ComboEnd.TimeUp });
    }

    [Fact]
    public void The_same_hand_twice_against_the_roaring_gorm_neither_counts_nor_breaks_the_combo()
    {
        var world = Roaring(ticksAfterTheShot: 60);
        var events = new List<GameEvent>();
        for (var shot = 0; shot < 2; shot++)
        {
            events.AddRange(Tick(world, Shoot));
            events.AddRange(Wait(world, SimulationClock.SecondsToTicks(Balance.Default.Pistol.Cooldown)));
        }

        Assert.True(world.Gorm!.Deflects);
        Assert.Equal(2, events.OfType<AttackDeflected>().Count());
        Assert.DoesNotContain(events, e => e is ComboCounted or ComboEnded or ComboTierReached);
        Assert.Equal((1, WeaponHand.Melee), (world.Player.Combo.Hits, world.Player.Combo.NextHand));
        AssertTime(world, BladeAndPistol - 60, BladeAndPistol);
    }

    [Fact]
    public void Breaking_a_reload_off_in_the_roar_leaves_the_time_it_gave()
    {
        // Outside the roar this ends the combo: less is left than the reload gave.
        var world = Roaring(BladeAndPistol + 5, reloadAt: BladeAndPistol - 10);
        AssertTime(world, PistolReload - 5, BladeAndPistol + PistolReload);

        var events = Tick(world, OtherSlot);

        Assert.Single(events.OfType<ReloadCancelled>());
        events.AddRange(Wait(world, RoarTicks - 1));
        Assert.DoesNotContain(events, e => e is ComboEnded);
        AssertTime(world, PistolReload - 5, BladeAndPistol + PistolReload);
        Tick(world, PlayerInput.None);
        AssertTime(world, PistolReload - 6, BladeAndPistol + PistolReload);
    }

    [Fact]
    public void A_reload_that_begins_in_the_roar_and_runs_on_after_it_gives_only_what_is_left_of_it()
    {
        const int inTheRoar = 20;
        var world = Roaring(ticksAfterTheShot: 50);
        Wait(world, RoarTicks - inTheRoar);
        Assert.Contains(Tick(world, Reload), e => e is ReloadStarted);
        AssertTime(world, BladeAndPistol - 50, BladeAndPistol);
        Wait(world, inTheRoar - 1);
        Assert.False(world.Gorm!.Deflects);
        AssertTime(world, BladeAndPistol - 50, BladeAndPistol);
        var rest = world.Player.Ranged.Magazine.ReloadTicksLeft;
        Assert.InRange(rest, 1, PistolReload - 1);

        Tick(world, PlayerInput.None);

        AssertTime(world, BladeAndPistol - 50 + rest - 1, BladeAndPistol + rest);

        // Broken off after the roar it takes that rest back, as always.
        Tick(world, OtherSlot);
        AssertTime(world, BladeAndPistol - 50 - 2, BladeAndPistol);
    }

    [Fact]
    public void A_reload_within_the_roar_gives_nothing()
    {
        var world = Roaring(ticksAfterTheShot: 50);

        var events = Tick(world, Reload);
        events.AddRange(Wait(world, RoarTicks - 1));

        Assert.Single(events.OfType<ReloadFinished>());
        Tick(world, PlayerInput.None);
        AssertTime(world, BladeAndPistol - 51, BladeAndPistol);
    }

    [Fact]
    public void A_charge_within_the_roar_is_not_used_up_and_the_next_one_holds_the_time()
    {
        var world = Roaring(ticksAfterTheShot: 50);
        ChargeAndLetGo(world);
        Wait(world, RoarTicks - 11);
        Assert.False(world.Gorm!.Deflects);

        for (var tick = 0; tick < 10; tick++)
        {
            Tick(world, Melee);
            Assert.True(world.Player.Combo.IsTimeStanding);
            AssertTime(world, BladeAndPistol - 50, BladeAndPistol);
        }
    }

    [Fact]
    public void A_charge_that_held_the_time_before_the_roar_and_ends_in_it_is_used_up()
    {
        var world = Roaring(ticksAfterTheShot: 50, chargeAt: 45);
        var left = world.Player.Combo.TicksLeft;
        Assert.True(world.Player.MeleeCharge.IsPaying);
        Assert.InRange(left, BladeAndPistol - 45, BladeAndPistol - 44);   // it has stood since the charge began
        Wait(world, RoarTicks);

        Tick(world, Melee);

        Assert.True(world.Player.MeleeCharge.IsPaying);
        Assert.False(world.Player.Combo.IsTimeStanding);
        AssertTime(world, left - 1, BladeAndPistol);
    }

    // Ten ticks of charging into the roaring Gorm, then let go.
    private static void ChargeAndLetGo(GameWorld world)
    {
        for (var tick = 0; tick < 10; tick++)
        {
            Tick(world, Melee);
        }

        Assert.True(world.Player.MeleeCharge.IsPaying);
        Assert.Contains(Tick(world, PlayerInput.None), e => e is AttackDeflected);
    }

    // The wounded Gorm in the blade's reach, one counted shot, and after so many ticks he has just begun to roar.
    // `reloadAt`, `chargeAt`: the reload, the held charge begins that many ticks after the shot.
    private static GameWorld Roaring(int ticksAfterTheShot, int reloadAt = -1, int chargeAt = int.MaxValue)
    {
        var world = BeforeTheWoundedGorm();
        Wait(world, TicksToRoar - ticksAfterTheShot - 1);
        Assert.Contains(Tick(world, Shoot), e => e is GormHit);
        AssertTime(world, BladeAndPistol, BladeAndPistol);
        for (var tick = 1; tick <= ticksAfterTheShot; tick++)
        {
            Assert.False(world.Gorm!.Deflects);
            Tick(world, tick == reloadAt ? Reload : tick >= chargeAt ? Melee : PlayerInput.None);
        }

        Assert.Contains(world.Events, e => e is GormRoared);
        Assert.True(world.Gorm!.Deflects);
        return world;
    }

    private static GameWorld BeforeTheWoundedGorm()
    {
        var world = GormHallWorld(balance: NoAttacks);
        world.Player.Equip(1, WeaponKind.Rifle);   // for a reload to break off
        EnterGormHall(world);
        var gorm = world.Gorm!;
        for (var tick = 0; tick < 6 * SimulationClock.TicksPerSecond && Vector3.Distance(world.Player.Position, gorm.Position) > 2.2f; tick++)
        {
            Tick(world, PlayerInput.None with { Move = new Vector2(0f, 1f) });
        }

        gorm.TakeDamage(gorm.Health - (int)(gorm.MaxHealth * Balance.Default.Music.TensionHealth) + 1, []);
        return world;
    }

    private static int CountTicksToRoar()
    {
        var world = BeforeTheWoundedGorm();
        for (var tick = 1; tick < 60 * SimulationClock.TicksPerSecond; tick++)
        {
            if (Tick(world, PlayerInput.None).Any(e => e is GormRoared))
            {
                return tick;
            }
        }

        throw new InvalidOperationException("Gorm never roared.");
    }

    private static List<GameEvent> Wait(GameWorld world, int ticks) =>
        Enumerable.Range(0, ticks).SelectMany(_ => Tick(world, PlayerInput.None)).ToList();

    // One tick, the player looking at Gorm's middle.
    private static List<GameEvent> Tick(GameWorld world, PlayerInput input)
    {
        PhotoStudio.Face(world.Player, world.Gorm!.Position + new Vector3(0f, world.Gorm.Body.Height / 2f, 0f));
        return Run(world, input, 1);
    }

    private static void AssertTime(GameWorld world, int left, int full) =>
        Assert.Equal((left, full), (world.Player.Combo.TicksLeft, world.Player.Combo.FullTicks));
}
