using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests;

/// <summary>
/// The test option <c>--give</c> (issue #791): weapons and items by name, and where each lands with the player.
/// </summary>
public class GiveOptionsTests
{
    private static readonly Level Corridor = LevelParser.Parse("P\n.\n.");

    [Fact]
    public void Every_weapon_and_item_can_be_found_by_its_name_in_any_case()
    {
        Assert.All(Equipment.All, piece =>
        {
            var name = piece.Weapon?.ToString() ?? piece.Item!.Value.ToString();
            Assert.Equal(piece, GiveOptions.Find(name.ToLowerInvariant()));
            Assert.Equal(piece, GiveOptions.Find(name.ToUpperInvariant()));
        });
    }

    [Theory]
    [InlineData("sword")]
    [InlineData("0")]
    [InlineData(" club")]
    public void An_unknown_name_is_rejected_with_the_known_ones(string name)
    {
        var error = Assert.Throws<ArgumentException>(() => GiveOptions.Find(name));

        Assert.Equal($"Unknown weapon '{name}'. Known: {GiveOptions.Known}.", error.Message);
    }

    [Fact]
    public void The_known_names_are_every_weapon_then_every_item_in_lower_case()
    {
        var names = Enum.GetNames<WeaponKind>().Concat(Enum.GetNames<ItemKind>()).Select(name => name.ToLowerInvariant());

        Assert.Equal(string.Join(", ", names), GiveOptions.Known);
    }

    [Fact]
    public void A_given_item_is_carried_from_the_start()
    {
        var world = new GameWorld(Corridor);

        GiveOptions.GiveTo(world, [Equipment.Of(ItemKind.Leech), Equipment.Of(ItemKind.AshenHeart)]);

        Assert.Equal([ItemKind.Leech, ItemKind.AshenHeart], world.Player.Items);
    }

    [Fact]
    public void A_given_melee_weapon_goes_into_the_hand_and_the_one_before_into_the_bag()
    {
        var world = new GameWorld(Corridor);
        var before = world.Player.Melee;

        GiveOptions.GiveTo(world, [Equipment.Of(WeaponKind.Club)]);

        Assert.Equal(WeaponKind.Club, world.Player.Melee);
        Assert.Contains(before, world.Player.Bag);
        Assert.Empty(world.Player.Items);
    }

    [Fact]
    public void A_given_ranged_weapon_goes_into_the_first_free_place()
    {
        var world = new GameWorld(Corridor);
        var free = world.Player.RangedSlots.ToList().FindIndex(weapon => weapon is null);

        GiveOptions.GiveTo(world, [Equipment.Of(WeaponKind.Rifle)]);

        Assert.Equal(WeaponKind.Rifle, world.Player.RangedSlots[free]!.Kind);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void A_given_piece_lands_where_it_lands_when_taken_from_the_floor(bool rangedPlacesFull, bool bagFull)
    {
        // Issue #483: --give knows no shortcut. Each piece is once given and once taken from the floor with F - a melee
        // weapon then taken from the bag into the hand with a left click in the inventory, as --give does with it.
        Assert.All(Equipment.All, piece =>
        {
            var given = FloorWorld(null, rangedPlacesFull, bagFull);
            var taken = FloorWorld(piece, rangedPlacesFull, bagFull);

            GiveOptions.GiveTo(given, [piece]);
            TakeFromTheFloor(taken, piece);

            Assert.Equal(Carried(taken.Player), Carried(given.Player));
        });
    }

    [Fact]
    public void A_melee_weapon_without_room_in_the_bag_goes_into_the_hand_and_the_old_one_lies_at_the_feet()
    {
        // Like on the floor, where F swaps without room (issue #1576); before issue #483 --give lost the weapon in the hand.
        var world = FloorWorld(null, rangedPlacesFull: false, bagFull: true);
        var before = world.Player.Melee;
        var bag = world.Player.Bag;

        GiveOptions.GiveTo(world, [Equipment.Of(WeaponKind.Club)]);

        Assert.Equal(WeaponKind.Club, world.Player.Melee);
        Assert.Equal(bag, world.Player.Bag);
        var left = Assert.IsType<WeaponDrop>(Assert.Single(world.EquipmentDrops));
        Assert.Equal((before, world.Player.Position), (left.Kind, left.Position));
    }

    [Fact]
    public void The_world_changes_only_its_own_players()
    {
        var world = new GameWorld(Corridor);
        var stranger = new GameWorld(Corridor).Player;

        Assert.Throws<ArgumentException>(() => world.Give(stranger, Equipment.Of(ItemKind.Leech)));
        Assert.Throws<ArgumentException>(() => world.Wield(stranger, WeaponKind.Club));
        Assert.Throws<ArgumentException>(() => world.Look(stranger, PlayerInput.None));
        Assert.Throws<ArgumentException>(() => world.Hurt(stranger, 1));
        Assert.Empty(stranger.Items);
    }

    [Fact]
    public void Wielding_a_weapon_that_is_not_in_the_bag_changes_nothing()
    {
        var world = new GameWorld(Corridor);
        var before = world.Player.Melee;

        Assert.False(world.Wield(world.Player, WeaponKind.Club));
        Assert.Equal(before, world.Player.Melee);
    }

    [Fact]
    public void Hurting_a_player_through_the_world_is_a_hit_that_can_kill()
    {
        var world = new GameWorld(Corridor);

        var events = world.Hurt(world.Player, world.Player.Health + 1);

        Assert.True(world.Player.IsDead);
        Assert.NotEmpty(events);
        Assert.Empty(world.Events);
    }

    private const string FloorMap = "...\n.P.\n...\n...\n...";

    private static readonly PlayerInput PressF = PlayerInput.None with { Interact = true };
    private static readonly PlayerInput ToggleInventory = PlayerInput.None with { PressMenu = MenuKey.Equipment };

    // A world with piece (if any) lying at the player's feet, the player looking at it, ranged places and bag full or not.
    private static GameWorld FloorWorld(Equipment? piece, bool rangedPlacesFull, bool bagFull)
    {
        var feet = LevelParser.Parse(FloorMap).CellCenter(1, 1);
        var world = new GameWorld(LevelParser.Parse(FloorMap), 1)
        {
            Showroom = new ShowroomExhibits(
                null,
                [],
                [],
                piece?.Weapon is { } weapon ? [new ExhibitWeapon(weapon, feet)] : [],
                piece?.Item is { } item ? [new ExhibitItem(item, feet)] : []),
        };
        var player = world.Player;
        for (var slot = 0; rangedPlacesFull && slot < Player.RangedSlotCount; slot++)
        {
            if (player.RangedSlots[slot] is null)
            {
                player.Equip(slot, WeaponKind.Blunderbuss);
            }
        }

        while (bagFull && player.HasBagRoom)
        {
            Assert.True(player.Stow(WeaponKind.Club));
        }

        world.Look(player, PlayerInput.None with { Look = new Vector2(0f, 85f * MathF.PI / 180f / ControlSettings.MouseSensitivity) });
        return world;
    }

    // F on the piece at the feet; a melee weapon that came into the bag then into the hand with a left click on it.
    private static void TakeFromTheFloor(GameWorld world, Equipment piece)
    {
        Assert.Same(world.EquipmentDrops[0], world.InteractionTarget(world.Player));
        var bagBefore = world.Player.Bag;
        world.Tick(PressF);
        if (piece.Weapon is not { } weapon || Weapons.Info(weapon).Hand != WeaponHand.Melee)
        {
            return;
        }

        var index = Enumerable.Range(0, Player.InventorySlotCount).FirstOrDefault(place => world.Player.Bag[place] != bagBefore[place], -1);
        if (index < 0)
        {
            return;
        }

        world.Tick(ToggleInventory);
        world.Tick(PlayerInput.None with { InventoryClick = new InventoryClick(InventoryPlace.Bag, index) });
        world.Tick(ToggleInventory);
    }

    private static string Carried(Player player) =>
        $"melee {player.Melee}; ranged [{string.Join(", ", player.RangedSlots.Select(weapon => weapon?.Kind.ToString() ?? "-"))}] "
        + $"in hand {player.SelectedSlot}; bag [{string.Join(", ", player.Bag.Select(kind => kind?.ToString() ?? "-"))}]; "
        + $"items [{string.Join(", ", player.Items)}]";
}
