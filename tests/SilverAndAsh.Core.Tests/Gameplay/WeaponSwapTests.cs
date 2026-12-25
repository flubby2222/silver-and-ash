using System.Numerics;
using SilverAndAsh.Core.Audio;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>No weapon is ever thrown away: without room, F swaps it with the one in the hand (issue #1576).</summary>
public class WeaponSwapTests
{
    private const string Map = "...\n.P.\n...\n...\n...";

    private static readonly PlayerInput PressF = PlayerInput.None with { Interact = true };

    private static Vector3 Feet => LevelParser.Parse(Map).CellCenter(1, 1);

    /// <summary>A player with every ranged place taken, looking down at <paramref name="lying"/>.</summary>
    private static GameWorld NoRoomAt(WeaponKind lying)
    {
        var world = new GameWorld(LevelParser.Parse(Map), 1)
        {
            Showroom = new ShowroomExhibits(null, [], [], [new ExhibitWeapon(lying, Feet)], []),
        };
        var player = world.Player;
        player.Equip(1, WeaponKind.Blunderbuss);
        player.Equip(2, WeaponKind.StakeCrossbow);
        player.Look(PlayerInput.None with { Look = new Vector2(0f, 85f * MathF.PI / 180f / ControlSettings.MouseSensitivity) });
        return world;
    }

    [Fact]
    public void A_melee_weapon_swaps_with_the_one_in_the_hand_which_then_lies_there()
    {
        var world = NoRoomAt(WeaponKind.Club);
        var player = world.Player;
        var lying = world.EquipmentDrops[0];
        var ranged = player.RangedSlots.ToList();
        Assert.Equal(new InteractionOffer("Swap Silver Blade for Club (Common)", true, ItemTier.Common, Swaps: true), lying.OfferFor(player));

        world.Tick(PressF);

        Assert.Equal(WeaponKind.Club, player.Melee);
        var left = Assert.IsType<WeaponDrop>(Assert.Single(world.EquipmentDrops));
        Assert.Equal(WeaponKind.SilverBlade, left.Kind);
        Assert.Equal(lying.Position, left.Position);
        Assert.False(left.Hovers);
        Assert.Equal(ranged, player.RangedSlots);
        Assert.Single(world.Events.OfType<EquipmentTaken>());
        Assert.Equal(WeaponKind.SilverBlade, Assert.Single(world.Events.OfType<WeaponDropped>()).Kind);
    }

    [Fact]
    public void A_ranged_weapon_swaps_with_the_one_in_the_hand_and_both_keep_their_magazines()
    {
        var world = NoRoomAt(WeaponKind.Rifle);
        var player = world.Player;
        var pistol = player.Ranged;
        Assert.True(pistol.Magazine.TryTake());

        world.Tick(PressF);

        var rifle = player.Ranged;
        Assert.Equal(WeaponKind.Rifle, rifle.Kind);
        Assert.Equal(0, player.SelectedSlot);
        Assert.Equal(new WeaponSwitched(player.Id, 0, WeaponKind.Rifle), Assert.Single(world.Events.OfType<WeaponSwitched>()));
        var left = Assert.IsType<WeaponDrop>(Assert.Single(world.EquipmentDrops));
        Assert.Same(pistol, left.Ranged);
        Assert.Equal(pistol.Magazine.Size - 1, pistol.Magazine.Rounds);

        // And back again: the pistol returns with its magazine, the rifle lies there with the one it was left with.
        Assert.True(rifle.Magazine.TryTake());
        world.Tick(PlayerInput.None);
        world.Tick(PressF);

        Assert.Same(pistol, player.Ranged);
        Assert.Equal(pistol.Magazine.Size - 1, pistol.Magazine.Rounds);
        Assert.Same(rifle, Assert.IsType<WeaponDrop>(Assert.Single(world.EquipmentDrops)).Ranged);
    }

    [Fact]
    public void Swapping_breaks_off_the_reload_of_the_weapon_laid_down()
    {
        var world = NoRoomAt(WeaponKind.Rifle);
        var pistol = world.Player.Ranged;
        Assert.True(pistol.Magazine.TryTake());
        world.Tick(PlayerInput.None with { Reload = true });
        Assert.True(pistol.Magazine.IsReloading);

        world.Tick(PressF);

        Assert.False(pistol.Magazine.IsReloading);
        Assert.Single(world.Events.OfType<ReloadCancelled>());
    }

    private static readonly int BladeWait = SimulationClock.SecondsToTicks(Balance.Default.Blade.Cooldown);
    private static readonly PlayerInput HoldMelee = PlayerInput.None with { Melee = true };
    private static readonly PlayerInput PullTrigger = PlayerInput.None with { Shoot = true };

    /// <summary>Runs <paramref name="inputs"/> through the world tick by tick and returns everything that happened.</summary>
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

    private static PlayerInput[] Idle(int ticks) => [.. Enumerable.Repeat(PlayerInput.None, ticks)];

    [Theory]
    [InlineData(0)]     // F, F at once
    [InlineData(600)]   // the blade lies far longer than its wait
    public void A_struck_melee_weapon_swapped_away_and_back_is_still_waiting(int idle)
    {
        var world = NoRoomAt(WeaponKind.Club);
        var player = world.Player;
        Assert.Single(Run(world, HoldMelee, PlayerInput.None).OfType<MeleeSwung>());
        var wait = player.MeleeCooldown;

        world.Tick(PressF);
        var leftAt = wait.RemainingSeconds;
        Assert.Equal((BladeWait - 1) * SimulationClock.SecondsPerTick, leftAt, 5);
        Assert.True(player.MeleeCooldown.IsReady, "the club was never struck");
        Run(world, Idle(idle));
        Assert.Equal(leftAt, wait.RemainingSeconds);
        world.Tick(PressF);

        Assert.Equal(WeaponKind.SilverBlade, player.Melee);
        Assert.Equal(leftAt, player.MeleeCooldown.RemainingSeconds);
        var events = Run(world, HoldMelee, PlayerInput.None);
        Assert.DoesNotContain(events, gameEvent => gameEvent is MeleeChargeStarted or MeleeSwung);
    }

    [Fact]
    public void A_struck_melee_weapon_still_waits_when_it_is_taken_back_into_the_bag()
    {
        // The bag is full with a pistol among its weapons, ranged places are free: the blade is swapped away, the pistol
        // then goes into a ranged place, and the blade is taken up again into the freed bag place (issue #1576).
        var world = new GameWorld(LevelParser.Parse(Map), 1)
        {
            Showroom = new ShowroomExhibits(null, [], [], [new ExhibitWeapon(WeaponKind.Club, Feet)], []),
        };
        var player = world.Player;
        Assert.True(player.Stow(WeaponKind.Pistol));
        while (player.HasBagRoom)
        {
            Assert.True(player.Stow(WeaponKind.Whip));
        }

        player.Look(PlayerInput.None with { Look = new Vector2(0f, 85f * MathF.PI / 180f / ControlSettings.MouseSensitivity) });
        var toggle = PlayerInput.None with { PressMenu = MenuKey.Equipment };
        static PlayerInput ClickBag(int index) => PlayerInput.None with { InventoryClick = new InventoryClick(InventoryPlace.Bag, index) };
        Run(world, HoldMelee, PlayerInput.None);
        var wait = player.MeleeCooldown;
        world.Tick(PressF);
        var leftAt = wait.RemainingSeconds;
        Run(world, toggle, ClickBag(0), toggle);
        Assert.True(player.HasBagRoom);

        world.Tick(PressF);
        Assert.Equal(WeaponKind.SilverBlade, player.Bag[0]);
        Assert.Empty(world.EquipmentDrops);
        Run(world, toggle, ClickBag(0));

        Assert.Equal(WeaponKind.SilverBlade, player.Melee);
        Assert.Same(wait, player.MeleeCooldown);
        // Only the tick of the click counts down again, in the hand.
        Assert.Equal(leftAt - SimulationClock.SecondsPerTick, player.MeleeCooldown.RemainingSeconds, 5);
        Assert.False(player.MeleeCooldown.IsReady);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(600)]
    public void A_ranged_weapon_swapped_away_and_back_after_a_shot_is_still_waiting(int idle)
    {
        var world = NoRoomAt(WeaponKind.Rifle);
        var player = world.Player;
        var pistol = player.Ranged;
        Assert.Single(Run(world, PullTrigger).OfType<ShotFired>());

        world.Tick(PressF);
        Run(world, Idle(idle));
        world.Tick(PressF);

        Assert.Same(pistol, player.Ranged);
        Assert.False(pistol.Cooldown.IsReady);
        Assert.Empty(Run(world, PullTrigger).OfType<ShotFired>());
        Assert.Equal(pistol.Magazine.Size - 1, pistol.Magazine.Rounds);
    }

    [Fact]
    public void A_swap_finishes_no_reload_and_shortens_none()
    {
        var world = NoRoomAt(WeaponKind.Rifle);
        var player = world.Player;
        var pistol = player.Ranged;
        var full = SimulationClock.SecondsToTicks(Balance.Default.Ranged(WeaponKind.Pistol).ReloadTime);
        Assert.True(pistol.Magazine.TryTake());
        Run(world, [PlayerInput.None with { Reload = true }, .. Idle(full / 2)]);

        world.Tick(PressF);
        Run(world, Idle(full * 2));
        world.Tick(PressF);

        Assert.Same(pistol, player.Ranged);
        Assert.False(pistol.Magazine.IsReloading);
        Assert.Equal(pistol.Magazine.Size - 1, pistol.Magazine.Rounds);
        // The next reload starts from nothing and takes its full time.
        Run(world, [PlayerInput.None with { Reload = true }, .. Idle(full - 2)]);
        Assert.Equal(pistol.Magazine.Size - 1, pistol.Magazine.Rounds);
        Run(world, Idle(2));
        Assert.Equal(pistol.Magazine.Size, pistol.Magazine.Rounds);
    }

    [Theory]
    [InlineData(WeaponKind.HuntersAxe, SoundKind.AxeCharge, false)]   // F before the charge sound has started
    [InlineData(WeaponKind.HuntersAxe, SoundKind.AxeCharge, true)]    // F while it plays
    [InlineData(WeaponKind.Whip, SoundKind.WhipCharge, false)]
    [InlineData(WeaponKind.Whip, SoundKind.WhipCharge, true)]
    public void A_swap_in_the_middle_of_a_charge_ends_its_sound(WeaponKind held, SoundKind charge, bool playing)
    {
        var world = NoRoomAt(WeaponKind.SilverBlade);
        var player = world.Player;
        player.EquipMelee(held);
        var full = SimulationClock.SecondsToTicks(Balance.Default.Melee(held).ChargeTime);
        var start = full - SoundBoard.ChargeLeadTicks(charge);
        var swapAt = playing ? start + 2 : 2;
        Assert.InRange(swapAt, 2, playing ? full - 1 : start - 1);
        var sounds = new SoundCues(world.Seed);
        var cues = new List<(int Tick, SoundCue Cue)>();
        var events = new List<GameEvent>();

        // The attack button stays down throughout.
        for (var tick = 0; tick < full * 2; tick++)
        {
            world.Tick(HoldMelee with { Interact = tick == swapAt });
            events.AddRange(world.Events);
            cues.AddRange(sounds.For(world.Events, SoundPack.Pack1).Where(cue => cue.Kind == charge).Select(cue => (tick, cue)));
        }

        Assert.Equal(WeaponKind.SilverBlade, player.Melee);
        Assert.Single(events.OfType<MeleeChargeStarted>());
        Assert.Single(events.OfType<MeleeChargeDropped>());
        (int Tick, bool Stop)[] expected = playing ? [(start, false), (swapAt, true)] : [];
        Assert.Equal(expected, cues.Select(cue => (cue.Tick, cue.Cue.Stop)));
        Assert.Empty(sounds.PlayingChargeFiles);
    }

    [Fact]
    public void A_swap_without_a_charge_drops_none()
    {
        var world = NoRoomAt(WeaponKind.Club);

        // Struck and let go: nothing is charging when F comes.
        Run(world, HoldMelee, PlayerInput.None);

        Assert.DoesNotContain(Run(world, PressF), gameEvent => gameEvent is MeleeChargeDropped);
    }

    [Fact]
    public void A_weapon_swapped_out_of_a_piece_over_a_chest_hovers_where_that_one_did()
    {
        var world = NoRoomAt(WeaponKind.Rifle);
        world.EquipmentDrops[0].BeginReveal(7, 0);

        world.Tick(PressF);

        var left = Assert.Single(world.EquipmentDrops);
        Assert.True(left.Hovers);
        Assert.Equal(7, left.ChestId);
        Assert.False(left.IsRevealing);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]   // the inventory open
    public void With_no_piece_in_reach_no_input_lays_a_weapon_or_an_item_down(bool inventoryOpen)
    {
        // Issue #1665: nothing leaves a player unless another weapon comes in its place. Every input is given through the
        // real tick with nothing on the floor.
        var world = new GameWorld(LevelParser.Parse(Map), 1);
        var player = world.Player;
        player.Equip(1, WeaponKind.Rifle);
        player.Equip(2, WeaponKind.Blunderbuss);
        world.Give(player, Equipment.Of(ItemKind.Leech));
        world.Give(player, Equipment.Of(ItemKind.IronFlask));
        List<WeaponKind> Carried() => [player.Melee, .. player.RangedSlots.Select(slot => slot!.Kind)];
        var before = Carried();
        var none = PlayerInput.None;
        if (inventoryOpen)
        {
            world.Tick(none with { PressMenu = MenuKey.Equipment });
        }

        PlayerInput[] inputs =
        [
            none with { Move = new Vector2(1f, 1f) }, none with { Look = new Vector2(40f, 200f) }, none with { Jump = true },
            none with { Dash = true }, none with { Melee = true }, none with { Shoot = true }, none with { Interact = true },
            none with { Reload = true }, none with { SelectSlot = 1 }, none with { SelectSlot = 2 }, none with { CycleSlot = 1 },
            none with { CycleSlot = -1 }, none with { ChooseBoon = Boon.Damage }, none with { TeleportTo = 0 },
            none with { PressMenu = MenuKey.Equipment }, none with { PressMenu = MenuKey.Map },
            none with { PressMenu = MenuKey.Close },
        ];

        foreach (var input in inputs)
        {
            Run(world, input, none, none);

            Assert.Empty(world.EquipmentDrops);
            Assert.Equal(before, Carried());
            Assert.Equal([ItemKind.Leech, ItemKind.IronFlask], player.Items);
        }
    }

    [Fact]
    public void No_click_into_the_inventory_throws_a_weapon_away()
    {
        var world = new GameWorld(LevelParser.Parse(Map), 1);
        var player = world.Player;
        player.Equip(1, WeaponKind.Rifle);
        Assert.True(player.Stow(WeaponKind.Club));
        Assert.True(player.Stow(WeaponKind.Whip));
        List<WeaponKind> Carried() =>
            [.. new[] { player.Melee }.Concat(player.RangedSlots.OfType<RangedWeapon>().Select(weapon => weapon.Kind)).Concat(player.Bag.OfType<WeaponKind>()).Order()];
        var before = Carried();
        world.Tick(PlayerInput.None with { PressMenu = MenuKey.Equipment });
        InventoryClick[] places =
        [
            new(InventoryPlace.Melee, 0),
            .. Enumerable.Range(0, Player.RangedSlotCount).Select(slot => new InventoryClick(InventoryPlace.Ranged, slot)),
            .. Enumerable.Range(0, Player.InventorySlotCount).Select(index => new InventoryClick(InventoryPlace.Bag, index)),
        ];

        foreach (var place in places)
        {
            world.Tick(PlayerInput.None with { InventoryClick = place });

            Assert.Empty(world.EquipmentDrops);
            Assert.Equal(before, Carried());
        }
    }
}
