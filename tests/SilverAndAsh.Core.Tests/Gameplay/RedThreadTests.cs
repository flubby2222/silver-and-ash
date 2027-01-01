using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1830: the Legendary item Red Thread. The same hand twice drops the combo one tier instead of ending it; from
/// the first tier, and below it, it ends as it always did. Played tick by tick with the shipped combo (more damage);
/// what is hit are crypt wardens that stand still and hold out. The combo without the item: <see cref="ComboDamageTests"/>
/// and <see cref="HandComboTests"/>.
/// </summary>
public class RedThreadTests
{
    private const int Base = 100;

    private static readonly ComboBalance Combo = Balance.Default.Combo with { BonusIsDamage = true };

    private static readonly int First = Combo.FirstTierHits;
    private static readonly int Second = Combo.SecondTierHits;
    private static readonly int Third = Combo.ThirdTierHits;

    private static readonly Balance Sturdy = Balance.Default with
    {
        Combo = Combo,
        CryptWarden = Balance.Default.CryptWarden with
        {
            MaxHealth = 1_000_000, SightRange = 0.1f, Speed = 0.001f, HitReach = 0.01f, RingTriggerRange = 0.01f,
            KnockbackFactor = 0f, FrontDamageFactor = 1f,
        },
        Blade = Balance.Default.Blade with { Damage = Base },
        Pistol = Balance.Default.Pistol with { Damage = Base, MagazineSize = 100 },
    };

    // Where the combo stands before the repeated hand, and what is left of it: the first hit of the tier below.
    public static TheoryData<int, int> Falls() => new()
    {
        { Second, First },
        { Second + 2, First },
        { Third - 1, First },
        { Third, Second },
        { Third + 3, Second },
    };

    [Theory]
    [MemberData(nameof(Falls))]
    public void The_same_hand_twice_drops_one_tier_and_the_combo_goes_on(int before, int after)
    {
        var world = AtWardens(1, withThread: true);
        Alternate(world, before);   // ends with a shot
        var tierBefore = world.Player.Combo.Tier;

        var events = HitWith(world, WeaponHand.Ranged);

        var combo = world.Player.Combo;
        Assert.Equal((after, tierBefore - 1, WeaponHand.Melee), (combo.Hits, combo.Tier, combo.NextHand));
        Assert.Equal(combo.FullTicks, combo.TicksLeft);
        Assert.Empty(events.OfType<ComboEnded>());
        Assert.Empty(events.OfType<ComboTierReached>());
        var id = world.Player.Id;
        Assert.Equal(
            new GameEvent[] { new ComboCounted(id, after, WeaponHand.Melee), new ComboTierLost(id, tierBefore - 1, 0f, Share(after)) },
            events.Where(gameEvent => gameEvent is ComboCounted or ComboTierLost));

        // The repeated hit itself does the damage of the tier it leaves the combo at, not that of the one it had.
        Assert.Equal(Damage(after), Assert.Single(events.OfType<CryptWardenHit>()).Damage);
        Assert.NotEqual(Damage(before), Damage(after));
    }

    // From below the first tier and from within it there is nothing to fall to.
    public static TheoryData<int> NothingToFallTo() => new() { 1, First - 1, First, Second - 1 };

    [Theory]
    [MemberData(nameof(NothingToFallTo))]
    public void From_the_first_tier_or_below_the_combo_ends_as_it_does_without_the_thread(int before)
    {
        var (with, without) = (AtWardens(1, withThread: true), AtWardens(1, withThread: false));
        Alternate(with, before);
        Alternate(without, before);

        var events = HitWith(with, WeaponHand.Ranged);

        Assert.Equal(HitWith(without, WeaponHand.Ranged), events);
        Assert.Equal(1, with.Player.Combo.Hits);
        Assert.Equal(new ComboEnded(with.Player.Id, before, ComboEnd.SameHand), Assert.Single(events.OfType<ComboEnded>()));
        Assert.Equal(Base, Assert.Single(events.OfType<CryptWardenHit>()).Damage);
    }

    [Theory]
    [MemberData(nameof(Falls))]
    public void Without_the_thread_the_same_hand_still_ends_the_combo_from_every_tier(int before, int afterWithThread)
    {
        var world = AtWardens(1, withThread: false);
        Alternate(world, before);

        var events = HitWith(world, WeaponHand.Ranged);

        Assert.NotEqual(afterWithThread, world.Player.Combo.Hits);
        Assert.Equal(1, world.Player.Combo.Hits);
        Assert.Equal(new ComboEnded(world.Player.Id, before, ComboEnd.SameHand), Assert.Single(events.OfType<ComboEnded>()));
        Assert.Empty(events.OfType<ComboTierLost>());
        Assert.Equal(Base, Assert.Single(events.OfType<CryptWardenHit>()).Damage);
    }

    [Fact]
    public void While_the_hands_alternate_the_thread_changes_nothing()
    {
        var (with, without) = (AtWardens(1, withThread: true), AtWardens(1, withThread: false));
        for (var hit = 1; hit <= Third + 2; hit++)
        {
            var hand = hit % 2 == 0 ? WeaponHand.Ranged : WeaponHand.Melee;

            Assert.Equal(HitWith(without, hand), HitWith(with, hand));
            Assert.Equal(
                (without.Player.Combo.Hits, without.Player.Combo.Tier, without.Player.Combo.TicksLeft, without.Player.Combo.FullTicks),
                (with.Player.Combo.Hits, with.Player.Combo.Tier, with.Player.Combo.TicksLeft, with.Player.Combo.FullTicks));
        }
    }

    [Fact]
    public void Every_repeated_hand_costs_one_more_tier_until_the_combo_ends()
    {
        var world = AtWardens(1, withThread: true);
        Alternate(world, Third);

        HitWith(world, WeaponHand.Ranged);
        Assert.Equal((Second, 2), (world.Player.Combo.Hits, world.Player.Combo.Tier));
        HitWith(world, WeaponHand.Ranged);
        Assert.Equal((First, 1), (world.Player.Combo.Hits, world.Player.Combo.Tier));
        var events = HitWith(world, WeaponHand.Ranged);

        Assert.Equal(1, world.Player.Combo.Hits);
        Assert.Equal(new ComboEnded(world.Player.Id, First, ComboEnd.SameHand), Assert.Single(events.OfType<ComboEnded>()));
    }

    [Fact]
    public void After_a_fall_the_next_tier_is_reached_again_with_its_hits()
    {
        var world = AtWardens(1, withThread: true);
        Alternate(world, Third);
        HitWith(world, WeaponHand.Ranged);

        var hand = WeaponHand.Melee;
        for (var hit = Second + 1; hit <= Third; hit++)
        {
            var events = HitWith(world, hand);

            Assert.Equal(hit, world.Player.Combo.Hits);
            Assert.Equal(hit == Third ? 1 : 0, events.OfType<ComboTierReached>().Count());
            Assert.Equal(Damage(hit), Assert.Single(events.OfType<CryptWardenHit>()).Damage);
            hand = Other(hand);
        }
    }

    [Fact]
    public void All_that_one_swing_hits_takes_the_damage_of_the_fallen_tier()
    {
        var world = AtWardens(2, withThread: true, Sturdy with { Blade = Sturdy.Blade with { Range = 30f } });
        Alternate(world, Third, lastHand: WeaponHand.Melee);

        var events = HitWith(world, WeaponHand.Melee);

        Assert.Equal([Damage(Second), Damage(Second)], events.OfType<CryptWardenHit>().Select(hit => hit.Damage));
        Assert.Equal(Second, world.Player.Combo.Hits);
    }

    [Fact]
    public void After_a_fall_the_time_runs_out_as_ever()
    {
        var world = AtWardens(1, withThread: true);
        Alternate(world, Third);
        HitWith(world, WeaponHand.Ranged);
        var left = world.Player.Combo.TicksLeft;

        var before = Run(world, PlayerInput.None, left - 1);
        Assert.Equal(1, world.Player.Combo.TicksLeft);
        Assert.Empty(before.OfType<ComboEnded>());
        var last = Run(world, PlayerInput.None, 1);

        Assert.Equal(new ComboEnded(world.Player.Id, Second, ComboEnd.TimeUp), Assert.Single(last.OfType<ComboEnded>()));
        Assert.Equal(0, world.Player.Combo.Hits);

        // The next hit starts anew, thread or not.
        HitWith(world, WeaponHand.Ranged);
        Assert.Equal(1, world.Player.Combo.Hits);
    }

    [Fact]
    public void After_a_fall_a_dodge_and_a_weapon_switch_leave_the_combo_alone()
    {
        // A second gun in the next place to switch to; the combo is fought with the pistol.
        var world = AtWardens(1, withThread: true);
        world.Player.Equip(1, WeaponKind.Rifle);
        Alternate(world, Third);
        HitWith(world, WeaponHand.Ranged);
        var left = world.Player.Combo.TicksLeft;
        var slot = world.Player.SelectedSlot;

        var events = Run(world, PlayerInput.None with { Dash = true }, 1);
        events.AddRange(Run(world, PlayerInput.None with { CycleSlot = 1 }, 1));

        Assert.Single(events.OfType<PlayerDodged>());
        Assert.NotEqual(slot, world.Player.SelectedSlot);
        Assert.Equal((Second, left - 2), (world.Player.Combo.Hits, world.Player.Combo.TicksLeft));
    }

    [Fact]
    public void The_message_and_the_crosshair_show_the_fall()
    {
        var world = AtWardens(1, withThread: true);
        var notices = new EventNotices(world.Player.Id);
        var crosshair = new ComboCrosshair(world.Player.Id);
        void Tell(List<GameEvent> events)
        {
            foreach (var gameEvent in events)
            {
                notices.OnEvent(gameEvent);
                crosshair.OnEvent(gameEvent);
            }
        }

        Tell(Alternate(world, Third));
        Assert.Equal("Combo damage +30%", notices.Combo);
        Assert.True(crosshair.Mark(world)!.Value.Flash > 0f);

        Tell(HitWith(world, WeaponHand.Ranged));

        Assert.Equal("Combo damage drops to +20%", notices.Combo);
        var mark = crosshair.Mark(world)!.Value;
        Assert.Equal((WeaponHand.Melee, 2, 0f), (mark.Hand, mark.Tier, mark.Flash));
    }

    [Fact]
    public void The_message_of_another_players_fall_is_not_shown()
    {
        var notices = new EventNotices(0);

        notices.OnEvent(new ComboTierLost(1, 2, 0f, Combo.SecondTierDamage));

        Assert.Null(notices.Combo);
    }

    [Fact]
    public void Without_the_item_the_rule_keeps_nothing_and_with_it_the_first_hit_of_the_tier_below()
    {
        ItemKind[] others = [.. Enum.GetValues<ItemKind>().Where(kind => kind != ItemKind.RedThread)];

        Assert.All(Enumerable.Range(0, 4), tier => Assert.Null(ItemEffects.ComboHitsKept(others, tier, Combo)));
        Assert.Equal(
            [null, null, First, Second],
            Enumerable.Range(0, 4).Select(tier => ItemEffects.ComboHitsKept([ItemKind.RedThread], tier, Combo)));
    }

    [Fact]
    public void The_Red_Thread_is_a_Legendary_item()
    {
        var info = Items.Info(ItemKind.RedThread);

        Assert.Equal(("Red Thread", ItemTier.Legendary), (info.Name, info.Tier));
        Assert.Equal("The same hand twice: your combo drops a tier instead of ending.", info.Effect);
        Assert.True(Items.HasEffect(ItemKind.RedThread));
    }

    private static float Share(int hits) =>
        hits >= Third ? Combo.ThirdTierDamage
        : hits >= Second ? Combo.SecondTierDamage
        : hits >= First ? Combo.FirstTierDamage
        : 0f;

    private static int Damage(int hits) => (int)MathF.Round(Base * (1f + Share(hits)), MidpointRounding.AwayFromZero);

    private static WeaponHand Other(WeaponHand hand) => hand == WeaponHand.Melee ? WeaponHand.Ranged : WeaponHand.Melee;

    // A corridor: the player looks along it (+Z, level) at `count` wardens one behind the other, the first in the blade's reach.
    private static GameWorld AtWardens(int count, bool withThread, Balance? balance = null)
    {
        var rows = new[] { "P" }.Concat(Enumerable.Repeat(".", count));
        var cells = Enumerable.Range(1, count).Select(z => (0, z)).ToList();
        var world = new GameWorld(
            LevelParser.Parse(string.Join('\n', rows)).WithEnemies([], [], null, cells), 0, balance ?? Sturdy);
        if (withThread)
        {
            world.Player.Take(ItemKind.RedThread);
        }

        return world;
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

    // Waits until the hand is ready and hits with it: a shot strikes in its tick, the blade when the button is let go.
    private static List<GameEvent> HitWith(GameWorld world, WeaponHand hand)
    {
        var player = world.Player;
        var events = Run(world, PlayerInput.None, 400, () => hand == WeaponHand.Melee
            ? player.MeleeCooldown.IsReady
            : player.Ranged.Cooldown.IsReady && !player.Ranged.Magazine.IsReloading);
        if (hand == WeaponHand.Ranged)
        {
            events.AddRange(Run(world, PlayerInput.None with { Shoot = true }, 1));
            return events;
        }

        events.AddRange(Run(world, PlayerInput.None with { Melee = true }, 1));
        events.AddRange(Run(world, PlayerInput.None, 1));
        return events;
    }
}
