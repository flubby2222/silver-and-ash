using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1593: the time of a combo, its tiers and what its kills give. Played tick by tick with
/// <see cref="Balance.Default"/>, the combo switched to experience (<see cref="ComboBalance.BonusIsDamage"/> off; as
/// shipped it gives damage, <see cref="ComboDamageTests"/>); the crypt wardens only stand there and hold out as long as a
/// test needs. What a combo counts and what ends it: <see cref="ComboTests"/>.
/// </summary>
public class HandComboTests
{
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };
    private static readonly PlayerInput Reload = PlayerInput.None with { Reload = true };

    private static readonly ComboBalance Combo = Balance.Default.Combo;
    private static readonly int Warden = Balance.Default.Experience.CryptWarden;

    // The wardens stand still and hurt nobody; the combo gives experience (issue #1797).
    private static readonly Balance Still = Balance.Default with
    {
        Combo = Balance.Default.Combo with { BonusIsDamage = false },
        CryptWarden = Balance.Default.CryptWarden with { MaxHealth = 1_000_000, SightRange = 0.1f, Speed = 0.001f, HitReach = 0.01f, RingTriggerRange = 0.01f },
    };

    private static readonly int PistolReload = Ticks(Balance.Default.Pistol.ReloadTime);

    private static int Ticks(float seconds) => SimulationClock.SecondsToTicks(seconds);

    private static int Time(WeaponKind melee, WeaponKind ranged) =>
        Ticks(Balance.Default.Melee(melee).Cooldown) + Ticks(Balance.Default.Ranged(ranged).Cooldown) + Ticks(Combo.ExtraTime);

    private static readonly int BladeAndPistol = Time(WeaponKind.SilverBlade, WeaponKind.Pistol);

    public static TheoryData<WeaponKind, WeaponKind> Pairs() => new()
    {
        { WeaponKind.SilverBlade, WeaponKind.Pistol },
        { WeaponKind.HuntersAxe, WeaponKind.Rifle },
        { WeaponKind.Whip, WeaponKind.Blunderbuss },
        { WeaponKind.Club, WeaponKind.StakeCrossbow },
        { WeaponKind.SilverBlade, WeaponKind.ThrowingKnives },
    };

    [Theory]
    [MemberData(nameof(Pairs))]
    public void The_time_is_both_cooldowns_and_the_extra_time(WeaponKind melee, WeaponKind ranged)
    {
        var world = AtWardens(1, Still);
        world.Player.EquipMelee(melee);
        world.Player.Equip(0, ranged);

        Swing(world);

        AssertTime(world, Time(melee, ranged), Time(melee, ranged));
        Assert.False(world.Player.Combo.IsTimeStanding);
        world.Tick(PlayerInput.None);
        AssertTime(world, Time(melee, ranged) - 1, Time(melee, ranged));
    }

    [Fact]
    public void Nothing_runs_before_the_first_hit()
    {
        var world = AtWardens(1, Still);

        var events = Run(world, PlayerInput.None, 5);

        AssertNoCombo(world);
        Assert.DoesNotContain(events, IsAboutTheCombo);
    }

    [Fact]
    public void The_combo_ends_when_its_time_is_up()
    {
        var world = AtWardens(1, Still);
        Swing(world);

        var before = Run(world, PlayerInput.None, BladeAndPistol - 1);
        Assert.DoesNotContain(before, IsAboutTheCombo);
        Assert.Equal(1, world.Player.Combo.TicksLeft);
        world.Tick(PlayerInput.None);

        Assert.Equal(new ComboEnded(world.Player.Id, 1, ComboEnd.TimeUp), Assert.Single(world.Events.OfType<ComboEnded>()));
        AssertNoCombo(world);
    }

    [Fact]
    public void A_pause_holds_the_time_with_the_world()
    {
        var world = AtWardens(1, Still);
        Swing(world);

        RunTicks(world, PlayerInput.None with { Paused = true }, 2 * BladeAndPistol);

        AssertTime(world, BladeAndPistol, BladeAndPistol);
    }

    [Fact]
    public void A_miss_breaks_nothing_but_the_time_runs_on()
    {
        var world = AtWardens(1, Still);
        Shot(world);
        LookAway(world);
        RunTicks(world, PlayerInput.None, Ticks(Balance.Default.Pistol.Cooldown));

        // Both hands miss: the same one as the hit, and the other.
        var events = Shot(world);
        events.AddRange(Swing(world));

        Assert.Single(events.OfType<ShotFired>());
        Assert.Single(events.OfType<MeleeSwung>());
        Assert.DoesNotContain(events, IsAboutTheCombo);
        Assert.Equal(1, world.Player.Combo.Hits);

        // One tick for the shot, one for the swing: in the tick the blade goes up the time stands.
        AssertTime(world, BladeAndPistol - Ticks(Balance.Default.Pistol.Cooldown) - 2, BladeAndPistol);
    }

    [Fact]
    public void Damage_the_player_takes_breaks_nothing()
    {
        // This warden fights back.
        var world = AtWardens(1, Balance.Default with
        {
            CryptWarden = Balance.Default.CryptWarden with { MaxHealth = 1_000_000, RingTriggerRange = 0.01f },
        });

        var events = new List<GameEvent>();
        var hits = 0;
        while (!events.OfType<PlayerHit>().Any())
        {
            Assert.True(hits < 12, "The warden never hit - the test proves nothing.");
            events.AddRange(HitWith(world, hits++ % 2 == 0 ? WeaponHand.Ranged : WeaponHand.Melee));
        }

        Assert.True(hits > 1);
        Assert.Equal(hits, world.Player.Combo.Hits);
        Assert.Empty(events.OfType<ComboEnded>());
    }

    [Fact]
    public void A_reload_adds_its_time_once()
    {
        var world = AtWardens(1, Still);
        Shot(world);
        RunTicks(world, PlayerInput.None, 9);

        world.Tick(Reload);
        AssertTime(world, BladeAndPistol - 10 + PistolReload, BladeAndPistol + PistolReload);

        // Done, one shot missed, reloaded again: nothing on top until the next hit counts.
        RunTicks(world, PlayerInput.None, PistolReload);
        Assert.False(world.Player.Ranged.Magazine.IsReloading);
        LookAway(world);
        world.Tick(Shoot);
        world.Tick(Reload);
        Assert.True(world.Player.Ranged.Magazine.IsReloading);
        AssertTime(world, BladeAndPistol - 12, BladeAndPistol + PistolReload);
    }

    [Theory]
    [InlineData(WeaponHand.Ranged, 2)]   // shot, then the blade during the reload: it counts up
    [InlineData(WeaponHand.Melee, 1)]    // blade, then the blade again: a new combo starts - with the same time
    public void A_hit_during_a_reload_keeps_what_the_reload_still_needs(WeaponHand first, int hits)
    {
        var world = AtWardens(1, Still);
        Shot(world);   // so there is something to reload
        RunTicks(world, PlayerInput.None, Ticks(Balance.Default.Pistol.Cooldown));
        HitWith(world, first);
        RunTicks(world, PlayerInput.None, Ticks(Balance.Default.Blade.Cooldown));
        world.Tick(Reload);
        RunTicks(world, PlayerInput.None, 20);

        Swing(world);

        var left = world.Player.Ranged.Magazine.ReloadTicksLeft;
        Assert.Equal(PistolReload - 22, left);
        Assert.Equal(hits, world.Player.Combo.Hits);
        AssertTime(world, BladeAndPistol + left, BladeAndPistol + left);
    }

    [Fact]
    public void The_crossbow_and_the_blade_keep_the_combo_going_through_every_reload()
    {
        // Issue #1593: "the time is always enough for good play". Shoot, reload at once, strike once meanwhile.
        var world = AtWardens(1, Still);
        world.Player.Equip(0, WeaponKind.StakeCrossbow);
        var events = new List<GameEvent>();

        for (var round = 0; round < 4; round++)
        {
            events.AddRange(HitWith(world, WeaponHand.Ranged));
            events.AddRange(Run(world, Reload, 1));
            events.AddRange(Swing(world));
        }

        Assert.Equal(8, world.Player.Combo.Hits);
        Assert.Empty(events.OfType<ComboEnded>());
    }

    public static TheoryData<string> WaysToBreakAReloadOff() => new() { "switch", "dodge", "dash", "swap" };

    // A rifle to change to: in the second ranged place, or for "swap" (issue #1576) at the player's feet with every place
    // taken, so that F trades the pistol in the hand for it.
    private static void ProvideARifle(GameWorld world, string way)
    {
        var player = world.Player;
        if (way != "swap")
        {
            player.Equip(1, WeaponKind.Rifle);
            return;
        }

        player.Equip(0, WeaponKind.Rifle);
        player.Equip(1, WeaponKind.Blunderbuss);
        player.Equip(2, WeaponKind.StakeCrossbow);
        world.Give(player, Equipment.Of(WeaponKind.Pistol));   // lays the rifle down
    }

    // One tick with the input that breaks the reload off.
    private static List<GameEvent> BreakOff(GameWorld world, string way)
    {
        if (way == "swap")
        {
            var down = new Vector2(0f, 85f * MathF.PI / 180f / ControlSettings.MouseSensitivity);
            world.Player.Look(PlayerInput.None with { Look = down });
            return Run(world, PlayerInput.None with { Interact = true }, 1);
        }

        return Run(world, way == "switch" ? PlayerInput.None with { SelectSlot = 1 } : PlayerInput.None with { Dash = true }, 1);
    }

    // Takes the pistol into the hand again where breaking off put it away.
    private static void TakeThePistolBack(GameWorld world, string way)
    {
        if (way == "switch")
        {
            world.Tick(PlayerInput.None with { SelectSlot = 0 });
        }
        else if (way == "swap")
        {
            world.Tick(PlayerInput.None with { Interact = true });
        }

        Assert.Equal(WeaponKind.Pistol, world.Player.Ranged.Kind);
    }

    [Theory]
    [MemberData(nameof(WaysToBreakAReloadOff))]
    public void Breaking_a_reload_off_takes_its_time_away(string way)
    {
        var world = AtWardens(1, Still);
        ProvideARifle(world, way);
        Shot(world);
        var hit = world.Ticks;
        if (way == "dash")
        {
            RunTicks(world, PlayerInput.None with { Jump = true }, 8);   // the dash needs the air
        }

        world.Tick(Reload);
        Assert.Equal(BladeAndPistol + PistolReload, world.Player.Combo.FullTicks);
        RunTicks(world, PlayerInput.None, 5);

        var events = BreakOff(world, way);

        Assert.Single(events.OfType<ReloadCancelled>());
        AssertTime(world, BladeAndPistol - (int)(world.Ticks - hit), BladeAndPistol);

        // A reload that starts anew gives nothing until the next hit counts.
        RunTicks(world, PlayerInput.None, 30);
        TakeThePistolBack(world, way);

        Assert.Single(Run(world, Reload, 1).OfType<ReloadStarted>());
        AssertTime(world, BladeAndPistol - (int)(world.Ticks - hit), BladeAndPistol);
    }

    [Theory]
    [MemberData(nameof(WaysToBreakAReloadOff))]
    public void Breaking_a_reload_off_after_a_hit_during_it_takes_the_rest_away_that_the_hit_was_given(string way)
    {
        // Shot, reload, the blade hits meanwhile (its time has the rest of the reload in it), then the reload is broken off.
        var world = AtWardens(1, Still);
        ProvideARifle(world, way);
        Shot(world);
        if (way == "dash")
        {
            RunTicks(world, PlayerInput.None with { Jump = true }, 8);   // the dash needs the air
        }

        world.Tick(Reload);
        Swing(world);
        var hit = world.Ticks;
        var rest = world.Player.Ranged.Magazine.ReloadTicksLeft;
        Assert.Equal(2, world.Player.Combo.Hits);
        AssertTime(world, BladeAndPistol + rest, BladeAndPistol + rest);

        var events = BreakOff(world, way);

        Assert.Single(events.OfType<ReloadCancelled>());
        AssertTime(world, BladeAndPistol - (int)(world.Ticks - hit), BladeAndPistol);

        // That hit has had its reload: one that starts anew gives nothing until the next hit counts.
        RunTicks(world, PlayerInput.None, 30);
        TakeThePistolBack(world, way);

        Assert.Single(Run(world, Reload, 1).OfType<ReloadStarted>());
        AssertTime(world, BladeAndPistol - (int)(world.Ticks - hit), BladeAndPistol);
        Assert.Equal(2, world.Player.Combo.Hits);
    }

    [Fact]
    public void A_reload_without_a_combo_starts_no_time()
    {
        var world = AtWardens(1, Still);
        LookAway(world);
        Shot(world);
        AssertNoCombo(world);

        Assert.Single(Run(world, Reload, 1).OfType<ReloadStarted>());

        AssertNoCombo(world);
        RunTicks(world, PlayerInput.None, PistolReload);
        AssertNoCombo(world);
    }

    [Fact]
    public void A_reload_that_starts_in_the_tick_the_time_is_up_does_not_save_the_combo()
    {
        var world = AtWardens(1, Still);
        Shot(world);
        RunTicks(world, PlayerInput.None, BladeAndPistol - 1);
        AssertTime(world, 1, BladeAndPistol);

        var events = Run(world, Reload, 1);

        Assert.Single(events.OfType<ReloadStarted>());
        Assert.Equal(new ComboEnded(world.Player.Id, 1, ComboEnd.TimeUp), Assert.Single(events.OfType<ComboEnded>()));
        AssertNoCombo(world);
    }

    [Fact]
    public void Breaking_a_reload_off_late_ends_the_combo_at_once()
    {
        // More time gone by than the combo had without the reload: the crossbow's is long enough for that.
        var world = AtWardens(1, Still);
        world.Player.Equip(0, WeaponKind.StakeCrossbow);
        world.Player.Equip(1, WeaponKind.Rifle);
        var full = Time(WeaponKind.SilverBlade, WeaponKind.StakeCrossbow);
        Shot(world);
        world.Tick(Reload);
        RunTicks(world, PlayerInput.None, full);
        Assert.Equal(1, world.Player.Combo.Hits);

        var events = Run(world, PlayerInput.None with { SelectSlot = 1 }, 1);

        Assert.Equal(new ComboEnded(world.Player.Id, 1, ComboEnd.TimeUp), Assert.Single(events.OfType<ComboEnded>()));
        AssertNoCombo(world);
    }

    [Fact]
    public void A_dodge_that_lets_the_reload_run_on_leaves_its_time()
    {
        // Issue #1281: a reload that is nearly done goes on through a dodge.
        var world = AtWardens(1, Still);
        Shot(world);
        world.Tick(Reload);
        var buffer = Ticks(Balance.Default.Player.ReloadDashBuffer);
        RunTicks(world, PlayerInput.None, PistolReload - buffer + 1);

        var events = Run(world, PlayerInput.None with { Dash = true }, 1);

        Assert.Single(events.OfType<PlayerDodged>());
        Assert.Empty(events.OfType<ReloadCancelled>());
        AssertTime(world, BladeAndPistol + buffer - 3, BladeAndPistol + PistolReload);
    }

    [Fact]
    public void Breaking_a_second_reload_off_takes_nothing_from_the_time_of_the_first()
    {
        var world = AtWardens(1, Still);
        world.Player.Equip(1, WeaponKind.Rifle);
        Shot(world);
        world.Tick(Reload);
        RunTicks(world, PlayerInput.None, PistolReload);
        LookAway(world);
        world.Tick(Shoot);
        world.Tick(Reload);
        var left = world.Player.Combo.TicksLeft;

        var events = Run(world, PlayerInput.None with { SelectSlot = 1 }, 1);

        Assert.Single(events.OfType<ReloadCancelled>());
        AssertTime(world, left - 1, BladeAndPistol + PistolReload);
    }

    [Fact]
    public void Charging_a_blow_holds_the_time_until_it_is_full()
    {
        var world = AtWardens(1, Still);
        Shot(world);
        var charge = Ticks(Balance.Default.Blade.ChargeTime);

        for (var tick = 0; tick < charge; tick++)
        {
            world.Tick(Melee);
            Assert.True(world.Player.Combo.IsTimeStanding);
            AssertTime(world, BladeAndPistol, BladeAndPistol);
        }

        // Full: holding it on costs time again.
        RunTicks(world, Melee, 10);
        Assert.True(world.Player.MeleeCharge.IsFull);
        Assert.False(world.Player.Combo.IsTimeStanding);
        AssertTime(world, BladeAndPistol - 10, BladeAndPistol);
    }

    [Fact]
    public void Only_the_first_charge_after_a_hit_holds_the_time()
    {
        var world = AtWardens(1, Still);
        Shot(world);
        LookAway(world);
        RunTicks(world, Melee, 10);
        world.Tick(PlayerInput.None);   // a blow into the air
        RunTicks(world, PlayerInput.None, Ticks(Balance.Default.Blade.Cooldown));
        var left = world.Player.Combo.TicksLeft;

        RunTicks(world, Melee, 10);

        Assert.True(world.Player.MeleeCharge.IsPaying);
        Assert.False(world.Player.Combo.IsTimeStanding);
        AssertTime(world, left - 10, BladeAndPistol);
    }

    [Fact]
    public void A_hit_that_counts_lets_a_charge_hold_the_time_again()
    {
        // The blade is being charged while the pistol hits: the new time stands from the start.
        var world = AtWardens(1, Still);
        Shot(world);
        Swing(world);
        RunTicks(world, PlayerInput.None, Ticks(Balance.Default.Pistol.Cooldown));
        RunTicks(world, Melee, 5);

        world.Tick(Melee with { Shoot = true });

        Assert.Equal(3, world.Player.Combo.Hits);
        Assert.True(world.Player.Combo.IsTimeStanding);
        world.Tick(Melee);
        AssertTime(world, BladeAndPistol, BladeAndPistol);
    }

    [Fact]
    public void A_charge_that_stalls_for_want_of_stamina_holds_the_time_no_longer()
    {
        // It can never become full in this hold - the time must not stand for ever.
        var world = AtWardens(1, Still);
        Shot(world);
        while (world.Player.Stamina.TryPay())
        {
        }

        RunTicks(world, Melee, 200, () => world.Player.MeleeCharge.IsStalled);
        Assert.True(world.Player.MeleeCharge.IsStalled);
        var left = world.Player.Combo.TicksLeft;
        RunTicks(world, Melee, 10);

        Assert.False(world.Player.Combo.IsTimeStanding);
        AssertTime(world, left - 10, BladeAndPistol);
    }

    [Fact]
    public void Every_tier_is_told_once_when_its_hits_are_reached()
    {
        var world = AtWardens(1, Still with { Pistol = Still.Pistol with { MagazineSize = 100 } });
        var events = new List<GameEvent>();

        var hits = Combo.ThirdTierHits + 2;
        for (var hit = 1; hit <= hits; hit++)
        {
            events.AddRange(HitWith(world, hit % 2 == 1 ? WeaponHand.Ranged : WeaponHand.Melee));
            var (tier, bonus) = hit >= Combo.ThirdTierHits ? (3, Combo.ThirdTierBonus)
                : hit >= Combo.SecondTierHits ? (2, Combo.SecondTierBonus)
                : hit >= Combo.FirstTierHits ? (1, Combo.FirstTierBonus)
                : (0, 0f);
            Assert.Equal((hit, tier, bonus), (world.Player.Combo.Hits, world.Player.Combo.Tier, world.Player.Combo.Bonus));
        }

        var id = world.Player.Id;
        Assert.Equal(
            Enumerable.Range(1, hits).Select(hit => new ComboCounted(id, hit, hit % 2 == 1 ? WeaponHand.Melee : WeaponHand.Ranged)),
            events.OfType<ComboCounted>());
        Assert.Equal(
            new[]
            {
                new ComboTierReached(id, 1, Combo.FirstTierBonus),
                new ComboTierReached(id, 2, Combo.SecondTierBonus),
                new ComboTierReached(id, 3, Combo.ThirdTierBonus),
            },
            events.OfType<ComboTierReached>());
    }

    public static TheoryData<int, float> KillingHits() => new()
    {
        { 1, 0f },
        { Combo.FirstTierHits - 1, 0f },
        { Combo.FirstTierHits, Combo.FirstTierBonus },   // the killing hit counts up first
        { Combo.SecondTierHits - 1, Combo.FirstTierBonus },
        { Combo.SecondTierHits, Combo.SecondTierBonus },
        { Combo.ThirdTierHits, Combo.ThirdTierBonus },
    };

    [Theory]
    [MemberData(nameof(KillingHits))]
    public void A_kill_gives_the_bonus_of_the_tier_its_hit_reaches(int hits, float bonus)
    {
        var world = AtWardens(1, FallingAt(hits));

        var last = Alternate(world, hits);

        Assert.Single(last.OfType<CryptWardenDied>());
        Assert.Equal(With(bonus, Warden), Assert.Single(last.OfType<ExperienceGained>()).Amount);
        Assert.Empty(last.OfType<MultiKill>());
        if (bonus == 0f)
        {
            Assert.Empty(last.OfType<ComboKill>());
        }
        else
        {
            Assert.Equal(new ComboKill(world.Player.Id, 1, bonus), Assert.Single(last.OfType<ComboKill>()));
        }
    }

    [Fact]
    public void Hits_that_kill_nobody_tell_of_no_kill_on_any_tier()
    {
        // Every hit strikes both wardens, and both live on through all three tiers.
        var world = AtWardens(2, Still with
        {
            Blade = Still.Blade with { Range = 30 },
            Pistol = Still.Pistol with { Pierce = 9, MagazineSize = 100 },
        });
        var events = new List<GameEvent>();

        for (var hit = 1; hit <= Combo.ThirdTierHits + 2; hit++)
        {
            events.AddRange(HitWith(world, hit % 2 == 1 ? WeaponHand.Ranged : WeaponHand.Melee));
        }

        Assert.Equal(3, world.Player.Combo.Tier);
        Assert.Equal(2 * (Combo.ThirdTierHits + 2), events.OfType<CryptWardenHit>().Count());
        Assert.Empty(events.OfType<ComboKill>());
        Assert.Empty(events.OfType<MultiKill>());
        Assert.Empty(events.OfType<ExperienceGained>());
    }

    [Fact]
    public void A_kill_with_the_same_hand_breaks_the_combo_first_and_gives_nothing_on_top()
    {
        var world = AtWardens(1, FallingAt(Combo.FirstTierHits + 1));
        Alternate(world, Combo.FirstTierHits);
        Assert.Equal(1, world.Player.Combo.Tier);

        var last = HitWith(world, WeaponHand.Ranged);   // the last one was a shot, too

        Assert.Single(last.OfType<CryptWardenDied>());
        Assert.Equal(Warden, Assert.Single(last.OfType<ExperienceGained>()).Amount);
        Assert.Empty(last.OfType<ComboKill>());
        Assert.Equal(1, world.Player.Combo.Hits);
    }

    [Fact]
    public void A_kill_gives_no_extra_time()
    {
        var world = AtWardens(1, FallingAt(1));

        Assert.Single(Swing(world).OfType<CryptWardenDied>());

        AssertTime(world, BladeAndPistol, BladeAndPistol);
    }

    [Fact]
    public void A_kill_of_the_cleansing_flame_gives_the_bonus_of_the_tier_running_then()
    {
        // One point of health is left after the first tier: the flame takes it.
        var hits = Combo.FirstTierHits;
        var balance = FallingAt(hits);
        var world = AtWardens(1, balance with { CryptWarden = balance.CryptWarden with { MaxHealth = balance.CryptWarden.MaxHealth + 1 } });
        Alternate(world, hits);
        var left = world.Player.Combo.TicksLeft;
        Assert.True(world.ApplyStatus(world.CryptWardens[0], StatusKind.CleansingFlame, world.Player));

        var ticks = 0;
        var events = Run(world, PlayerInput.None, left - 1, () => { ticks++; return world.CryptWardens[0].IsDead; });

        Assert.Single(events.OfType<CryptWardenDied>());
        Assert.Equal(With(Combo.FirstTierBonus, Warden), Assert.Single(events.OfType<ExperienceGained>()).Amount);
        Assert.Equal(new ComboKill(world.Player.Id, 1, Combo.FirstTierBonus), Assert.Single(events.OfType<ComboKill>()));

        // It is no hit: nothing counted, nothing broken, no new time.
        Assert.Empty(events.OfType<ComboCounted>());
        Assert.Empty(events.OfType<ComboEnded>());
        Assert.Equal(hits, world.Player.Combo.Hits);
        Assert.True(world.Player.Combo.TicksLeft < left);
    }

    public static TheoryData<int, int> CombosAndGroups() => new()
    {
        // The combo's bonus is the higher one, both are the same (then the multi-kill is named), the multi-kill's is.
        { Combo.SecondTierHits, 2 },
        { Combo.FirstTierHits, 2 },
        { Combo.FirstTierHits, 3 },
        { Combo.SecondTierHits, 5 },
    };

    [Theory]
    [MemberData(nameof(CombosAndGroups))]
    public void Of_a_combo_and_a_multi_kill_only_the_higher_bonus_counts(int hits, int kills)
    {
        // Every hit reaches the whole row, so all of them fall to the last one.
        var balance = FallingAt(hits);
        balance = balance with
        {
            Blade = balance.Blade with { Range = 30 },
            Pistol = balance.Pistol with { Pierce = 9 },
        };
        var world = AtWardens(kills, balance);

        var last = Alternate(world, hits);

        Assert.Equal(kills, last.OfType<CryptWardenDied>().Count());
        Assert.Equal(hits, world.Player.Combo.Hits);
        var multi = MultiKillRules.Bonus(kills, Balance.Default.Experience);
        var combo = world.Player.Combo.Bonus;
        Assert.Equal(With(MathF.Max(multi, combo), kills * Warden), last.OfType<ExperienceGained>().Sum(gained => gained.Amount));
        GameEvent news = combo > multi ? new ComboKill(world.Player.Id, kills, combo) : new MultiKill(world.Player.Id, kills, multi);
        Assert.Equal(news, Assert.Single(last, gameEvent => gameEvent is ComboKill or MultiKill));
    }

    [Theory]
    [MemberData(nameof(CombosAndGroups))]
    public void The_higher_bonus_also_counts_with_a_boon_and_a_level_up_in_the_middle_of_the_group(int hits, int kills)
    {
        var balance = FallingAt(hits);
        balance = balance with
        {
            Blade = balance.Blade with { Range = 30 },
            Pistol = balance.Pistol with { Pierce = 9 },
            Boons = balance.Boons with { Offered = Enum.GetValues<Boon>().Length },
        };
        var world = AtWardens(kills, balance);
        var player = world.Player;
        player.AddExperience(player.ExperienceToNextLevel, []);
        Assert.True(player.Choose(Boon.Experience, []));
        List<GameEvent> last = [];
        for (var hit = 1; hit <= hits; hit++)
        {
            if (hit == hits)
            {
                // One point short after the first death: the second one levels up.
                var first = WithBoon(With(HigherBonus(1), Warden));
                player.AddExperience((int)((player.ExperienceToNextLevel - player.Experience - first - 1) / player.ExperienceMultiplier), []);
            }

            last = HitWith(world, (hits - hit) % 2 == 0 ? WeaponHand.Ranged : WeaponHand.Melee);
        }

        // Each death pays what the grown group is owed at the higher bonus of the moment; the boon is rounded per death.
        var owed = Enumerable.Range(0, kills + 1).Select(count => With(HigherBonus(count), count * Warden)).ToList();
        var paid = Enumerable.Range(1, kills).Select(count => WithBoon(owed[count] - owed[count - 1]));
        Assert.Equal(paid, last.OfType<ExperienceGained>().Select(gained => gained.Amount));

        var steps = last.Where(gameEvent => gameEvent is ExperienceGained or LevelUp).ToList();
        Assert.IsType<LevelUp>(steps[2]);

        var multi = MultiKillRules.Bonus(kills, Balance.Default.Experience);
        var combo = Tier(hits);
        GameEvent news = combo > multi ? new ComboKill(player.Id, kills, combo) : new MultiKill(player.Id, kills, multi);
        Assert.Equal(news, Assert.Single(last, gameEvent => gameEvent is ComboKill or MultiKill));

        float HigherBonus(int count) => MathF.Max(MultiKillRules.Bonus(count, Balance.Default.Experience), Tier(hits));
    }

    public static TheoryData<int, int, string?> KillsAndTexts() => new()
    {
        // hits of the combo with the last blow, kills with it, how the message begins (null: none)
        { Combo.FirstTierHits - 1, 1, null },
        { Combo.FirstTierHits, 1, "Combo XP" },
        { Combo.SecondTierHits, 1, "Combo XP" },
        { Combo.ThirdTierHits, 1, "Combo XP" },
        { Combo.SecondTierHits, 2, "Combo XP" },         // the combo's bonus is the higher one
        { Combo.FirstTierHits, 2, "Double kill" },       // both are the same
        { Combo.FirstTierHits, 3, "Triple kill" },       // the multi-kill's is the higher one
        { Combo.ThirdTierHits, 5, "Multikill" },         // both are the same
        { Combo.FirstTierHits - 1, 2, "Double kill" },   // no tier yet
    };

    [Theory]
    [MemberData(nameof(KillsAndTexts))]
    public void The_message_over_the_crosshair_names_the_bonus_the_experience_really_got(int hits, int kills, string? kind)
    {
        // Issue #1017. Every hit reaches the whole row, so all of them fall to the last one.
        var balance = FallingAt(hits);
        var world = AtWardens(kills, balance with
        {
            Blade = balance.Blade with { Range = 30 },
            Pistol = balance.Pistol with { Pierce = 9 },
        });
        var notices = new EventNotices(world.Player.Id);

        var last = Alternate(world, hits);
        last.ForEach(notices.OnEvent);

        var paid = last.OfType<ExperienceGained>().Sum(gained => gained.Amount);
        var percent = (int)Math.Round((100.0 * paid / (kills * Warden)) - 100, MidpointRounding.AwayFromZero);
        Assert.Equal(kind is null, percent == 0);
        Assert.Equal(kind switch { null => null, "Combo XP" => $"Combo XP +{percent}%", _ => $"{kind} +{percent}% XP" }, notices.Kill);
    }

    private static float Tier(int hits) => hits >= Combo.SecondTierHits ? Combo.SecondTierBonus : Combo.FirstTierBonus;

    private static int WithBoon(int experience) =>
        (int)Math.Round(experience * (1 + (decimal)Balance.Default.Boons.Experience), MidpointRounding.AwayFromZero);

    [Fact]
    public void The_death_of_the_player_ends_the_combo_and_a_knife_still_in_the_air_starts_none()
    {
        var world = AtWardens(2, FallingAt(1));
        Swing(world);
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        world.Tick(Shoot);
        Assert.Single(world.FlyingKnives);
        world.Player.TakeDamage(world.Player.MaxHealth, new List<GameEvent>());

        var events = Run(world, PlayerInput.None, 40);

        Assert.Equal(new ComboEnded(world.Player.Id, 1, ComboEnd.Died), Assert.Single(events.OfType<ComboEnded>()));
        Assert.Single(events.OfType<CryptWardenDied>());
        Assert.Empty(events.OfType<ComboCounted>());
        AssertNoCombo(world);
    }

    [Fact]
    public void What_a_combo_tells_names_its_player()
    {
        var world = AtWardens(1, FallingAt(Combo.FirstTierHits));
        world.Player.Id = 3;

        var last = Alternate(world, Combo.FirstTierHits);

        Assert.Equal(3, Assert.Single(last.OfType<ComboCounted>()).PlayerId);
        Assert.Equal(3, Assert.Single(last.OfType<ComboTierReached>()).PlayerId);
        Assert.Equal(3, Assert.Single(last.OfType<ComboKill>()).PlayerId);
    }

    private static bool IsAboutTheCombo(GameEvent gameEvent) => gameEvent is ComboCounted or ComboEnded or ComboTierReached or ComboKill;

    private static int With(float bonus, int experience) => (int)Math.Round(experience * (1.0 + bonus), MidpointRounding.AwayFromZero);

    // Every hit does the same damage, whatever the hand and the side it comes from, and `hits` of them kill a warden.
    private static Balance FallingAt(int hits) => Still with
    {
        Blade = Still.Blade with { Damage = 10 },
        Pistol = Still.Pistol with { Damage = 10, MagazineSize = 100 },
        ThrowingKnives = Still.ThrowingKnives with { Damage = 10 },
        CryptWarden = Still.CryptWarden with { MaxHealth = 10 * hits, FrontDamageFactor = 1f },
    };

    // A corridor: the player looks along it (+Z, level) at `count` wardens one behind the other, the first in the blade's reach.
    private static GameWorld AtWardens(int count, Balance balance)
    {
        var rows = new[] { "P" }.Concat(Enumerable.Repeat(".", count));
        var cells = Enumerable.Range(1, count).Select(z => (0, z)).ToList();
        return new GameWorld(LevelParser.Parse(string.Join('\n', rows)).WithEnemies([], [], null, cells), 0, balance);
    }

    // `hits` hits, the hands in turn, a shot first if the last one is to be a shot; the events of the last one.
    private static List<GameEvent> Alternate(GameWorld world, int hits)
    {
        List<GameEvent> last = [];
        for (var hit = 1; hit <= hits; hit++)
        {
            last = HitWith(world, (hits - hit) % 2 == 0 ? WeaponHand.Ranged : WeaponHand.Melee);
            Assert.Equal(hit, world.Player.Combo.Hits);
        }

        return last;
    }

    // Waits until the hand is ready, then one attack with it: its events.
    private static List<GameEvent> HitWith(GameWorld world, WeaponHand hand)
    {
        var player = world.Player;
        var events = Run(world, PlayerInput.None, 400, () => hand == WeaponHand.Melee
            ? player.MeleeCooldown.IsReady
            : player.Ranged.Cooldown.IsReady && !player.Ranged.Magazine.IsReloading);
        events.AddRange(hand == WeaponHand.Melee ? Swing(world) : Shot(world));
        return events;
    }

    // Press and let go: the blade strikes in the second tick.
    private static List<GameEvent> Swing(GameWorld world)
    {
        var events = Run(world, Melee, 1);
        events.AddRange(Run(world, PlayerInput.None, 1));
        return events;
    }

    private static List<GameEvent> Shot(GameWorld world) => Run(world, Shoot, 1);

    // Straight away from the wardens: whatever the player does now misses them.
    private static void LookAway(GameWorld world) =>
        PhotoStudio.Face(world.Player, world.Player.EyePosition - Vector3.UnitZ);

    private static void AssertTime(GameWorld world, int left, int full) =>
        Assert.Equal((left, full), (world.Player.Combo.TicksLeft, world.Player.Combo.FullTicks));

    private static void AssertNoCombo(GameWorld world)
    {
        var combo = world.Player.Combo;
        Assert.Equal((0, 0, 0f), (combo.Hits, combo.Tier, combo.Bonus));
        Assert.Null(combo.NextHand);
        Assert.Equal((0, 0, false), (combo.TicksLeft, combo.FullTicks, combo.IsTimeStanding));
    }
}
