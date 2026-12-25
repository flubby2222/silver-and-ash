using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>Q and a digit swap a weapon of the bag into the hand at once, by the rules of the inventory (issue #1634).</summary>
public class QuickSwapTests
{
    private const string Map = "...\n.P.\n...\n...\n...";

    private static readonly PlayerInput HoldMelee = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput PullTrigger = PlayerInput.None with { Shoot = true };
    private static readonly PlayerInput OpenInventory = PlayerInput.None with { PressMenu = MenuKey.Equipment };

    private static PlayerInput Quick(int place) => PlayerInput.None with { QuickSwap = place };

    private static PlayerInput ClickBag(int place) =>
        PlayerInput.None with { InventoryClick = new InventoryClick(InventoryPlace.Bag, place) };

    // Pistol, blunderbuss and crossbow in the ranged places, a club and a rifle in bag places 0 and 1.
    private static GameWorld Armed()
    {
        var world = new GameWorld(LevelParser.Parse(Map), 1);
        world.Player.Equip(1, WeaponKind.Blunderbuss);
        world.Player.Equip(2, WeaponKind.StakeCrossbow);
        Assert.True(world.Player.Stow(WeaponKind.Club));
        Assert.True(world.Player.Stow(WeaponKind.Rifle));
        return world;
    }

    private static List<GameEvent> Run(GameWorld world, params PlayerInput[] inputs)
    {
        var events = new List<GameEvent>();
        foreach (var input in inputs)
        {
            world.Tick(input);
            events.AddRange(world.Events);
        }

        return events;
    }

    [Fact]
    public void A_melee_weapon_of_the_bag_changes_places_with_the_one_in_the_hand()
    {
        var world = Armed();
        var ranged = world.Player.RangedSlots.ToList();

        world.Tick(Quick(0));

        Assert.Equal(WeaponKind.Club, world.Player.Melee);
        Assert.Equal(WeaponKind.SilverBlade, world.Player.Bag[0]);
        Assert.Equal(ranged, world.Player.RangedSlots);
        Assert.False(world.Player.Menu.IsOpen);
    }

    [Fact]
    public void A_ranged_weapon_of_the_bag_goes_into_the_hand_and_both_keep_their_magazines()
    {
        var world = Armed();
        var player = world.Player;
        var pistol = player.Ranged;
        var rifle = player.BagRanged(1)!;
        Assert.True(pistol.Magazine.TryTake());
        Assert.True(rifle.Magazine.TryTake());

        var events = Run(world, Quick(1));

        Assert.Same(rifle, player.Ranged);
        Assert.Same(pistol, player.BagRanged(1));
        Assert.Equal(pistol.Magazine.Size - 1, pistol.Magazine.Rounds);
        Assert.Equal(rifle.Magazine.Size - 1, rifle.Magazine.Rounds);
        Assert.Equal(WeaponKind.Rifle, Assert.Single(events.OfType<WeaponSwitched>()).Kind);
    }

    [Fact]
    public void With_a_ranged_place_free_the_digit_still_swaps_with_the_weapon_in_the_hand()
    {
        var world = new GameWorld(LevelParser.Parse(Map), 1);
        Assert.True(world.Player.Stow(WeaponKind.Rifle));
        var pistol = world.Player.Ranged;

        world.Tick(Quick(0));

        Assert.Equal(WeaponKind.Rifle, world.Player.Ranged.Kind);
        Assert.Same(pistol, world.Player.BagRanged(0));
        Assert.Null(world.Player.RangedSlots[1]);
    }

    [Theory]
    [InlineData(2)]     // an empty place
    [InlineData(5)]     // the last empty place
    [InlineData(-1)]
    [InlineData(6)]     // no such place
    public void An_empty_or_unknown_place_does_nothing(int place)
    {
        var world = Armed();
        var bag = world.Player.Bag;
        var ranged = world.Player.RangedSlots.ToList();

        var events = Run(world, Quick(place));

        Assert.Equal(bag, world.Player.Bag);
        Assert.Equal(ranged, world.Player.RangedSlots);
        Assert.Equal(WeaponKind.SilverBlade, world.Player.Melee);
        Assert.Empty(events);
    }

    [Fact]
    public void A_dead_player_swaps_nothing()
    {
        var world = Armed();
        world.Player.TakeDamage(10_000, new List<GameEvent>());
        Assert.True(world.Player.IsDead);

        world.Tick(Quick(0));

        Assert.Equal(WeaponKind.SilverBlade, world.Player.Melee);
        Assert.Equal(WeaponKind.Club, world.Player.Bag[0]);
    }

    [Fact]
    public void A_struck_melee_weapon_swapped_away_and_back_is_still_waiting()
    {
        var world = Armed();
        var player = world.Player;
        Assert.Single(Run(world, HoldMelee, PlayerInput.None).OfType<MeleeSwung>());
        var wait = player.MeleeCooldown;

        world.Tick(Quick(0));
        var left = wait.RemainingSeconds;
        Assert.True(left > 0f);
        Run(world, [.. Enumerable.Repeat(PlayerInput.None, 600)]);
        Assert.Equal(left, wait.RemainingSeconds);   // nothing ticks it in the bag
        world.Tick(Quick(0));

        Assert.Same(wait, player.MeleeCooldown);
        Assert.False(player.MeleeCooldown.IsReady);
    }

    [Fact]
    public void Swapping_while_charging_drops_the_charge_and_the_held_button_swings_nothing()
    {
        var world = Armed();
        Run(world, HoldMelee, HoldMelee);
        Assert.True(world.Player.MeleeCharge.IsCharging);

        var events = Run(world, HoldMelee with { QuickSwap = 0 }, HoldMelee, PlayerInput.None);

        Assert.Single(events.OfType<MeleeChargeDropped>());
        Assert.Empty(events.OfType<MeleeSwung>());
        Assert.Empty(events.OfType<MeleeChargeStarted>());
    }

    [Fact]
    public void Swapping_while_reloading_breaks_the_reload_off_and_nothing_reloads_in_the_bag()
    {
        var world = Armed();
        var pistol = world.Player.Ranged;
        Assert.True(pistol.Magazine.TryTake());
        world.Tick(PlayerInput.None with { Reload = true });
        Assert.True(pistol.Magazine.IsReloading);

        var events = Run(world, Quick(1));

        Assert.False(pistol.Magazine.IsReloading);
        Assert.Single(events.OfType<ReloadCancelled>());
        Run(world, [.. Enumerable.Repeat(PlayerInput.None, 600)]);
        Assert.Equal(pistol.Magazine.Size - 1, pistol.Magazine.Rounds);
    }

    [Fact]
    public void The_weapon_taken_up_does_not_fire_from_a_trigger_already_held()
    {
        var world = Armed();
        world.Tick(PullTrigger);

        var events = Run(world, PullTrigger with { QuickSwap = 1 }, PullTrigger, PullTrigger);

        Assert.Empty(events.OfType<ShotFired>());
    }

    // The same moment - a swing and a shot behind, both waits running, a combo counting - swapped once by Q and a digit and
    // once by a click in the inventory: everything that happens afterwards and everything left of waits and magazines is alike.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void The_quick_swap_leaves_the_player_as_a_click_in_the_inventory_does(int place)
    {
        var quick = Armed();
        var clicked = Armed();
        foreach (var world in new[] { quick, clicked })
        {
            Run(world, OpenInventory, PullTrigger, PlayerInput.None, HoldMelee, PlayerInput.None);
        }

        var quickEvents = Run(quick, Quick(place), PlayerInput.None, HoldMelee, PlayerInput.None, PullTrigger);
        var clickEvents = Run(clicked, ClickBag(place), PlayerInput.None, HoldMelee, PlayerInput.None, PullTrigger);

        Assert.Equal(clickEvents, quickEvents);
        Assert.Equal(clicked.Player.Melee, quick.Player.Melee);
        Assert.Equal(clicked.Player.Bag, quick.Player.Bag);
        Assert.Equal(clicked.Player.MeleeCooldown.RemainingSeconds, quick.Player.MeleeCooldown.RemainingSeconds);
        Assert.Equal(clicked.Player.Ranged.Cooldown.RemainingSeconds, quick.Player.Ranged.Cooldown.RemainingSeconds);
        Assert.Equal(clicked.Player.Ranged.Magazine.Rounds, quick.Player.Ranged.Magazine.Rounds);
    }
}
