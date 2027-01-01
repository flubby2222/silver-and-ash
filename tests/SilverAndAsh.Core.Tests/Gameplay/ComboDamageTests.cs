using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1797: the combo gives more damage instead of more experience (<see cref="ComboBalance.BonusIsDamage"/>, on as
/// shipped; "variant a" is the switch set to experience). Played tick by tick; the enemies stand still and
/// hold out as long as a test needs. They are crypt wardens, as tall as a player, so a level aim hits them all, one behind
/// the other; only the test of the head shot takes a ghoul. What a combo counts and what ends it:
/// <see cref="HandComboTests"/>.
/// </summary>
public class ComboDamageTests
{
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput Shoot = PlayerInput.None with { Shoot = true };

    // Every weapon of these tests does this much, so a share of the combo is a whole number of points.
    private const int Base = 100;

    private static readonly ComboBalance Combo = Balance.Default.Combo with { BonusIsDamage = true };
    private static readonly ComboBalance ExperienceCombo = Balance.Default.Combo with { BonusIsDamage = false };
    private static readonly int Warden = Balance.Default.Experience.CryptWarden;

    private static readonly Balance VariantB = Balance.Default with
    {
        Combo = Combo,
        Ghoul = Balance.Default.Ghoul with
        {
            MaxHealth = 1_000_000, Speed = 0.001f, AttackReach = 0.01f, HitReach = 0.01f, KnockbackFactor = 0f,
        },
        CryptWarden = Balance.Default.CryptWarden with
        {
            MaxHealth = 1_000_000, SightRange = 0.1f, Speed = 0.001f, HitReach = 0.01f, RingTriggerRange = 0.01f,
            KnockbackFactor = 0f, FrontDamageFactor = 1f,
        },
        Blade = Balance.Default.Blade with { Damage = Base },
        Pistol = Balance.Default.Pistol with { Damage = Base, MagazineSize = 100 },
        Blunderbuss = Balance.Default.Blunderbuss with { Damage = Base },
        ThrowingKnives = Balance.Default.ThrowingKnives with { Damage = Base },
    };

    [Theory]
    [InlineData(WeaponHand.Melee)]
    [InlineData(WeaponHand.Ranged)]
    public void Each_hit_does_the_damage_of_the_tier_it_brings_the_combo_to(WeaponHand first)
    {
        // Both starting hands, so a tier is reached once by a blow and once by a shot.
        var world = AtWardens(1, VariantB);
        for (var hit = 1; hit <= Combo.ThirdTierHits + 1; hit++)
        {
            var events = HitWith(world, (hit - 1) % 2 == 0 ? first : Other(first));

            Assert.Equal(hit, world.Player.Combo.Hits);
            Assert.Equal(Expected(hit), Assert.Single(events.OfType<CryptWardenHit>()).Damage);
        }

        // The values of the standard really differ from tier to tier, or the loop above proves nothing.
        Assert.Equal(
            [Base, Expected(Combo.FirstTierHits), Expected(Combo.SecondTierHits), Expected(Combo.ThirdTierHits)],
            new[] { Expected(Combo.FirstTierHits - 1), Expected(Combo.FirstTierHits), Expected(Combo.SecondTierHits), Expected(Combo.ThirdTierHits) });
        Assert.True(Base < Expected(Combo.FirstTierHits));
        Assert.True(Expected(Combo.FirstTierHits) < Expected(Combo.SecondTierHits));
        Assert.True(Expected(Combo.SecondTierHits) < Expected(Combo.ThirdTierHits));
    }

    [Fact]
    public void The_same_hand_twice_takes_the_bonus_away()
    {
        var world = AtWardens(1, VariantB);
        Alternate(world, Combo.FirstTierHits);   // ends with a shot

        var events = HitWith(world, WeaponHand.Ranged);

        Assert.Equal(1, world.Player.Combo.Hits);
        Assert.Equal(Base, Assert.Single(events.OfType<CryptWardenHit>()).Damage);
    }

    [Fact]
    public void In_variant_a_a_combo_changes_no_damage()
    {
        var world = AtWardens(1, VariantB with { Combo = ExperienceCombo });
        for (var hit = 1; hit <= ExperienceCombo.ThirdTierHits; hit++)
        {
            var events = HitWith(world, hit % 2 == 0 ? WeaponHand.Ranged : WeaponHand.Melee);

            Assert.Equal(Base, Assert.Single(events.OfType<CryptWardenHit>()).Damage);
        }

        Assert.Equal(3, world.Player.Combo.Tier);
        Assert.Equal(0f, world.Player.Combo.DamageBonus);
    }

    [Fact]
    public void A_head_shot_multiplies_the_combo_with_the_critical_damage_and_the_boons()
    {
        var balance = VariantB with { Boons = VariantB.Boons with { Offered = Enum.GetValues<Boon>().Length } };
        var world = new GameWorld(LevelParser.Parse("P\n.").WithEnemies([(0, 1)], []), 0, balance);
        var player = world.Player;
        foreach (var boon in new[] { Boon.Damage, Boon.CritDamage })
        {
            player.AddExperience(player.ExperienceToNextLevel, []);
            Assert.True(player.Choose(boon, []));
        }

        var ghoul = world.Ghouls[0];
        PhotoStudio.Face(player, ghoul.Position + new Vector3(0f, BodySizes.Ghoul.Height / 2f, 0f));   // it crawls
        Alternate(world, Combo.ThirdTierHits - 1, lastHand: WeaponHand.Melee);
        var head = ghoul.Position + new Vector3(0f, BodySizes.Ghoul.HeadTop - (BodySizes.Ghoul.HeadHeight / 2f), 0f)
            + (ghoul.Facing * BodySizes.Ghoul.HeadForward);
        var events = Run(world, PlayerInput.None, 400, () => player.Ranged.Cooldown.IsReady);
        PhotoStudio.Face(player, head);

        events = Shot(world);

        var shot = Assert.Single(events.OfType<GhoulHit>());
        Assert.True(shot.Critical);
        var expected = (int)MathF.Round(
            Base * (1f + Balance.Default.Boons.Damage) * (1f + Combo.ThirdTierDamage) * player.CritDamage, MidpointRounding.AwayFromZero);
        Assert.Equal(expected, shot.Damage);
        Assert.True(player.CritDamage > Balance.Default.Player.CritDamage);
    }

    public static TheoryData<WeaponKind, int> VolleysAndSwings() => new()
    {
        { WeaponKind.Pistol, 3 },            // one bullet through three
        { WeaponKind.Blunderbuss, 1 },       // all pellets
        { WeaponKind.ThrowingKnives, 1 },    // the knife counts where it lands, ticks after the throw
    };

    [Theory]
    [MemberData(nameof(VolleysAndSwings))]
    public void All_hits_of_the_shot_that_reaches_a_tier_have_its_bonus(WeaponKind ranged, int enemies)
    {
        var world = AtWardens(enemies, VariantB with { Pistol = VariantB.Pistol with { Pierce = 9 } });
        Alternate(world, Combo.FirstTierHits - 1, lastHand: WeaponHand.Melee);
        world.Player.Equip(0, ranged);

        var events = HitWith(world, WeaponHand.Ranged);
        events.AddRange(Run(world, PlayerInput.None, SimulationClock.TicksPerSecond / 2));

        var hits = events.OfType<CryptWardenHit>().ToList();
        var fewest = ranged == WeaponKind.ThrowingKnives ? 1 : ranged == WeaponKind.Blunderbuss ? 2 : enemies;
        Assert.True(hits.Count >= fewest, $"{hits.Count} hits");
        Assert.Equal(Combo.FirstTierHits, world.Player.Combo.Hits);
        Assert.All(hits, hit => Assert.Equal(Expected(Combo.FirstTierHits), hit.Damage));
    }

    [Fact]
    public void All_enemies_of_the_swing_that_reaches_a_tier_take_its_bonus()
    {
        var world = AtWardens(3, VariantB with { Blade = VariantB.Blade with { Range = 30f } });
        Alternate(world, Combo.FirstTierHits - 1, lastHand: WeaponHand.Ranged);

        var events = HitWith(world, WeaponHand.Melee);

        var hits = events.OfType<CryptWardenHit>().ToList();
        Assert.Equal(3, hits.Count);
        Assert.All(hits, hit => Assert.Equal(Expected(Combo.FirstTierHits), hit.Damage));
    }

    [Fact]
    public void The_cleansing_flame_takes_no_damage_from_the_combo()
    {
        var world = AtWardens(1, VariantB);
        Alternate(world, Combo.ThirdTierHits);
        Assert.Equal(3, world.Player.Combo.Tier);
        Assert.True(world.ApplyStatus(world.CryptWardens[0], StatusKind.CleansingFlame, world.Player));

        var events = Run(world, PlayerInput.None, SimulationClock.TicksPerSecond, () => false);

        var flame = Balance.Default.StatusEffects.CleansingFlame;
        var pulse = (int)MathF.Round(flame.DamagePerSecond * flame.TickSeconds, MidpointRounding.AwayFromZero);
        var pulses = events.OfType<CryptWardenHit>().ToList();
        Assert.NotEmpty(pulses);
        Assert.All(pulses, hit => Assert.Equal(pulse, hit.Damage));
        Assert.NotEqual(pulse, (int)MathF.Round(pulse * (1f + Combo.ThirdTierDamage), MidpointRounding.AwayFromZero));
    }

    [Fact]
    public void A_dummy_takes_no_damage_from_the_combo_and_the_warden_behind_it_does()
    {
        // A dummy is no enemy: it counts for no combo. The same swing reaches the warden behind it. The dummy stays up,
        // or the shots before the swing would fly past it.
        var level = LevelParser.Parse("P\nD\n.").WithEnemies([], [], null, [(0, 2)]);
        var balance = VariantB with
        {
            Blade = VariantB.Blade with { Range = 30f },
            Pistol = VariantB.Pistol with { Pierce = 9 },
            Dummy = VariantB.Dummy with { MaxHealth = 1_000_000 },
        };
        var world = new GameWorld(level, 0, balance);
        Alternate(world, Combo.FirstTierHits - 1, lastHand: WeaponHand.Ranged);

        var events = HitWith(world, WeaponHand.Melee);

        Assert.Equal(Base, Assert.Single(events.OfType<DummyHit>()).Damage);
        Assert.Equal(Expected(Combo.FirstTierHits), Assert.Single(events.OfType<CryptWardenHit>()).Damage);
    }

    [Fact]
    public void A_kill_gives_no_combo_experience_in_variant_b()
    {
        // Its health is exactly what the hits up to the third tier do: it falls to the hit that reaches the tier, and only
        // if every hit before it did its share.
        var hits = Combo.ThirdTierHits;
        var world = AtWardens(1, VariantB with { CryptWarden = VariantB.CryptWarden with { MaxHealth = TotalOf(hits) } });
        Alternate(world, hits - 1, lastHand: WeaponHand.Melee);
        Assert.True(world.CryptWardens[0].IsHittable);

        var last = HitWith(world, WeaponHand.Ranged);

        Assert.Single(last.OfType<CryptWardenDied>());
        Assert.Equal(Warden, Assert.Single(last.OfType<ExperienceGained>()).Amount);
        Assert.Empty(last.OfType<ComboKill>());
        Assert.Equal(Warden, world.Player.Experience);
    }

    [Fact]
    public void The_bonus_of_a_multi_kill_stays_in_variant_b()
    {
        var hits = Combo.SecondTierHits;
        var balance = VariantB with
        {
            CryptWarden = VariantB.CryptWarden with { MaxHealth = TotalOf(hits) },
            Blade = VariantB.Blade with { Range = 30f },
            Pistol = VariantB.Pistol with { Pierce = 9 },
        };
        var world = AtWardens(2, balance);
        Alternate(world, hits - 1, lastHand: WeaponHand.Ranged);

        var last = HitWith(world, WeaponHand.Melee);

        var bonus = Balance.Default.Experience.DoubleKillBonus;
        Assert.Equal(2, last.OfType<CryptWardenDied>().Count());
        Assert.Equal(new MultiKill(world.Player.Id, 2, bonus), Assert.Single(last.OfType<MultiKill>()));
        Assert.Empty(last.OfType<ComboKill>());
        Assert.Equal((int)Math.Round(2 * Warden * (1.0 + bonus), MidpointRounding.AwayFromZero), world.Player.Experience);
    }

    [Fact]
    public void The_tier_event_says_what_the_variant_gives()
    {
        foreach (var damage in new[] { false, true })
        {
            var world = AtWardens(1, VariantB with { Combo = Combo with { BonusIsDamage = damage } });

            var last = Alternate(world, Combo.FirstTierHits);

            var expected = damage
                ? new ComboTierReached(world.Player.Id, 1, 0f, Combo.FirstTierDamage)
                : new ComboTierReached(world.Player.Id, 1, Combo.FirstTierBonus);
            Assert.Equal(expected, Assert.Single(last.OfType<ComboTierReached>()));
        }
    }

    // ---- The messages over the crosshair -------------------------------------------------------------------------------

    [Fact]
    public void In_variant_b_the_message_comes_with_the_hit_that_reaches_a_tier_and_says_damage()
    {
        var world = AtWardens(1, VariantB);
        var notices = new EventNotices(world.Player.Id);
        var other = new EventNotices(world.Player.Id + 1);
        for (var hit = 1; hit <= Combo.ThirdTierHits; hit++)
        {
            // Long enough between two hits that no message is left over, short enough that the combo runs on.
            var events = HitWith(world, hit % 2 == 0 ? WeaponHand.Ranged : WeaponHand.Melee);
            string? shown = null;
            foreach (var gameEvent in events)
            {
                notices.OnEvent(gameEvent);
                other.OnEvent(gameEvent);
                shown = gameEvent is ComboTierReached ? notices.Combo : shown;
            }

            var expected = hit == Combo.FirstTierHits ? "Combo damage +10%"
                : hit == Combo.SecondTierHits ? "Combo damage +20%"
                : hit == Combo.ThirdTierHits ? "Combo damage +30%"
                : null;
            Assert.Equal(expected, shown);
            Assert.Null(notices.Kill);
            Assert.Null(other.Combo);
        }
    }

    [Fact]
    public void In_variant_a_the_tier_alone_says_nothing()
    {
        var world = AtWardens(1, VariantB with { Combo = ExperienceCombo });
        var notices = new EventNotices(world.Player.Id);

        var last = Alternate(world, ExperienceCombo.FirstTierHits);
        last.ForEach(notices.OnEvent);

        Assert.Single(last.OfType<ComboTierReached>());
        Assert.Null(notices.Combo);
    }

    [Fact]
    public void The_damage_message_stays_as_long_as_that_of_a_kill_and_goes_with_the_combo()
    {
        var ticks = SimulationClock.SecondsToTicks(EventNotices.KillSeconds);
        var notices = new EventNotices(0);
        notices.OnEvent(new ComboTierReached(0, 1, 0f, Combo.FirstTierDamage));
        for (var tick = 1; tick < ticks; tick++)
        {
            notices.Tick();
        }

        Assert.Equal("Combo damage +10%", notices.Combo);
        notices.Tick();
        Assert.Null(notices.Combo);

        notices.OnEvent(new ComboTierReached(0, 2, 0f, Combo.SecondTierDamage));
        notices.OnEvent(new ComboEnded(1, 6, ComboEnd.TimeUp));   // somebody else's
        Assert.Equal("Combo damage +20%", notices.Combo);
        notices.OnEvent(new ComboEnded(0, 6, ComboEnd.TimeUp));
        Assert.Null(notices.Combo);
    }

    [Fact]
    public void A_multi_kill_in_the_attack_that_reaches_a_tier_hides_neither_message()
    {
        var hits = Combo.FirstTierHits;
        var balance = VariantB with
        {
            CryptWarden = VariantB.CryptWarden with { MaxHealth = TotalOf(hits) },
            Blade = VariantB.Blade with { Range = 30f },
            Pistol = VariantB.Pistol with { Pierce = 9 },
        };
        var world = AtWardens(2, balance);
        var notices = new EventNotices(world.Player.Id);
        Alternate(world, hits - 1, lastHand: WeaponHand.Ranged).ForEach(notices.OnEvent);

        HitWith(world, WeaponHand.Melee).ForEach(notices.OnEvent);

        Assert.Equal("Combo damage +10%", notices.Combo);
        Assert.Equal("Double kill +25% XP", notices.Kill);
    }

    // The damage of the hit that is the <paramref name="hit"/>th of its combo.
    private static int Expected(int hit)
    {
        var share = hit >= Combo.ThirdTierHits ? Combo.ThirdTierDamage
            : hit >= Combo.SecondTierHits ? Combo.SecondTierDamage
            : hit >= Combo.FirstTierHits ? Combo.FirstTierDamage
            : 0f;
        return (int)MathF.Round(Base * (1f + share), MidpointRounding.AwayFromZero);
    }

    private static int TotalOf(int hits) => Enumerable.Range(1, hits).Sum(Expected);

    private static WeaponHand Other(WeaponHand hand) => hand == WeaponHand.Melee ? WeaponHand.Ranged : WeaponHand.Melee;

    // A corridor: the player looks along it (+Z, level) at `count` wardens one behind the other, the first in the blade's reach.
    private static GameWorld AtWardens(int count, Balance balance)
    {
        var rows = new[] { "P" }.Concat(Enumerable.Repeat(".", count));
        var cells = Enumerable.Range(1, count).Select(z => (0, z)).ToList();
        return new GameWorld(LevelParser.Parse(string.Join('\n', rows)).WithEnemies([], [], null, cells), 0, balance);
    }

    // `hits` hits, the hands in turn, the last one with `lastHand`; the events of the last one.
    private static List<GameEvent> Alternate(GameWorld world, int hits, WeaponHand lastHand = WeaponHand.Ranged)
    {
        List<GameEvent> last = [];
        for (var hit = 1; hit <= hits; hit++)
        {
            last = HitWith(world, (hits - hit) % 2 == 0 ? lastHand : Other(lastHand));
            Assert.Equal(hit, world.Player.Combo.Hits);
        }

        return last;
    }

    // Waits until the hand is ready and hits with it.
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
}
