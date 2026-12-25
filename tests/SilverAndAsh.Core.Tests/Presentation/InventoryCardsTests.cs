using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The card of what the pointer rests on in the inventory (issue #1576).</summary>
public class InventoryCardsTests
{
    private const string Map = "...\n.P.\n...";

    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private static readonly MenuLayout Layout = MenuLayout.For(Font, new HudLayout(
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), Font));

    private static IReadOnlyList<InventoryItemRow> Rows => InventoryItems.Rows(Enum.GetValues<ItemKind>());

    private static GameWorld World() => new(LevelParser.Parse(Map), 1);

    [Fact]
    public void A_weapon_has_the_card_of_the_floor_without_a_line_with_a_key()
    {
        var world = World();
        var player = world.Player;
        player.Equip(1, WeaponKind.Rifle);
        Assert.True(player.Stow(WeaponKind.Club));
        var floor = GearCards.Of(world, player, Equipment.Of(WeaponKind.Rifle), new InteractionOffer("Take Rifle (Rare)", true, ItemTier.Rare));

        var rifle = InventoryCards.OfPlace(world, player, new InventoryClick(InventoryPlace.Ranged, 1))!;

        Assert.Equal("Rifle", rifle.Name);
        Assert.Equal(floor.TierLine, rifle.TierLine);
        Assert.Equal(floor.Values, rifle.Values);
        Assert.Equal(floor.Description, rifle.Description);
        Assert.Equal(string.Empty, rifle.Offer);
        Assert.Equal(WeaponKind.SilverBlade, InventoryCards.OfPlace(world, player, new InventoryClick(InventoryPlace.Melee, 0))!.Piece.Weapon);
        Assert.Equal(WeaponKind.Club, InventoryCards.OfPlace(world, player, new InventoryClick(InventoryPlace.Bag, 0))!.Piece.Weapon);
    }

    [Fact]
    public void An_empty_place_has_no_card()
    {
        var world = World();

        Assert.Null(InventoryCards.OfPlace(world, world.Player, new InventoryClick(InventoryPlace.Ranged, 2)));
        Assert.Null(InventoryCards.OfPlace(world, world.Player, new InventoryClick(InventoryPlace.Bag, 0)));
    }

    [Fact]
    public void A_weapon_with_a_status_effect_names_it_on_its_card()
    {
        var world = World();
        world.WeaponEffects.RollFind(WeaponKind.Club);
        Assert.True(world.Player.Stow(WeaponKind.Club));

        var card = InventoryCards.OfPlace(world, world.Player, new InventoryClick(InventoryPlace.Bag, 0))!;

        Assert.Equal(WeaponEffects.Label("Club", world.WeaponEffects.Of(WeaponKind.Club)), card.Name);
    }

    [Fact]
    public void An_item_has_its_card()
    {
        var world = World();

        var card = InventoryCards.OfItem(world, world.Player, ItemKind.HuntersEye);

        Assert.Equal(Equipment.Of(ItemKind.HuntersEye), card.Piece);
        Assert.Equal(Items.Info(ItemKind.HuntersEye, world.Balance.Items).Effect, card.Description);
        Assert.Equal(string.Empty, card.Offer);
    }

    [Theory]
    [InlineData(854, 480)]
    [InlineData(1920, 1080)]
    [InlineData(1280, 800)]
    [InlineData(600, 900)]
    public void The_card_stays_on_the_canvas_and_never_covers_the_pointer(int width, int height)
    {
        var world = World();
        var card = InventoryCards.OfPlace(world, world.Player, new InventoryClick(InventoryPlace.Ranged, 0))!;
        var canvas = MenuCanvas.For(width, height);

        for (var y = 0; y <= canvas.Height; y += 20)
        {
            for (var x = 0; x <= canvas.Width; x += 20)
            {
                var bounds = InventoryCards.Place(card, Font, canvas, new Vector2(x, y)).Bounds;

                Assert.InRange(bounds.X, 0, canvas.Width - bounds.Width);
                Assert.InRange(bounds.Y, 0, canvas.Height - bounds.Height);
                Assert.False(x >= bounds.X && x < bounds.Right && y >= bounds.Y && y < bounds.Bottom, $"covers {x},{y}");
            }
        }
    }

    [Fact]
    public void The_card_stands_right_of_the_pointer_and_left_of_it_near_the_right_edge()
    {
        var world = World();
        var card = InventoryCards.OfItem(world, world.Player, ItemKind.HuntersEye);
        var canvas = MenuCanvas.For(854, 480);

        Assert.Equal(100 + InventoryCards.PointerGap, InventoryCards.Place(card, Font, canvas, new Vector2(100, 100)).Bounds.X);
        var left = InventoryCards.Place(card, Font, canvas, new Vector2(800, 100)).Bounds;
        Assert.Equal(800 - InventoryCards.PointerGap, left.Right);
    }

    [Theory]
    [InlineData(854, 480)]
    [InlineData(1280, 800)]
    public void The_line_of_the_item_list_under_the_pointer_is_found_also_after_scrolling(int width, int height)
    {
        var many = Enumerable.Range(0, 40).Select(i => Rows[i % Rows.Count]).ToList();
        var page = Layout.Equipment(MenuCanvas.For(width, height), 0, many, 5);

        Assert.NotEmpty(page.Items);
        for (var line = 0; line < page.Items.Count; line++)
        {
            var name = page.Items[line].Name;

            Assert.Equal(page.FirstItem + line, Layout.ItemAt(page, new Vector2(name.X + 3, name.Top + 3)));
        }

        Assert.Null(Layout.ItemAt(page, new Vector2(page.Items[0].Name.X + 3, page.Items[0].Name.Top - 12)));
        Assert.Null(Layout.ItemAt(page, new Vector2(page.Divider.X - 5, page.Items[0].Name.Top + 3)));
        Assert.Null(Layout.ItemAt(page, new Vector2(page.Items[0].Name.X + 3, page.Items[^1].Name.Top + 20)));
    }
}
