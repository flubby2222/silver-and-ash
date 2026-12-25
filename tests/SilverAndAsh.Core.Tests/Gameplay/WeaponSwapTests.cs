using System.Numerics;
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

    /// <summary>A player with every ranged place and every place of the bag taken, looking down at <paramref name="lying"/>.</summary>
    private static GameWorld NoRoomAt(WeaponKind lying)
    {
        var world = new GameWorld(LevelParser.Parse(Map), 1)
        {
            Showroom = new ShowroomExhibits(null, [], [], [new ExhibitWeapon(lying, Feet)], []),
        };
        var player = world.Player;
        player.Equip(1, WeaponKind.Blunderbuss);
        player.Equip(2, WeaponKind.StakeCrossbow);
        while (player.HasBagRoom)
        {
            Assert.True(player.Stow(WeaponKind.Whip));
        }

        player.Look(PlayerInput.None with { Look = new Vector2(0f, 85f * MathF.PI / 180f / ControlSettings.MouseSensitivity) });
        return world;
    }

    [Fact]
    public void A_melee_weapon_swaps_with_the_one_in_the_hand_which_then_lies_there()
    {
        var world = NoRoomAt(WeaponKind.Club);
        var player = world.Player;
        var lying = world.EquipmentDrops[0];
        var bag = player.Bag;
        var ranged = player.RangedSlots.ToList();
        Assert.Equal(new InteractionOffer("Swap Silver Blade for Club (Common)", true, ItemTier.Common, Swaps: true), lying.OfferFor(player));

        world.Tick(PressF);

        Assert.Equal(WeaponKind.Club, player.Melee);
        var left = Assert.IsType<WeaponDrop>(Assert.Single(world.EquipmentDrops));
        Assert.Equal(WeaponKind.SilverBlade, left.Kind);
        Assert.Equal(lying.Position, left.Position);
        Assert.False(left.Hovers);
        Assert.Equal(bag, player.Bag);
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
