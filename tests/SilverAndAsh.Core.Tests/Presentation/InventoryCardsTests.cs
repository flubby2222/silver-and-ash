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

        var rifle = ShrineDetail.OfPlace(world, player, new InventoryClick(InventoryPlace.Ranged, 1))!;

        Assert.Equal("Rifle", rifle.Name);
        // The window writes tier and hand with a dash between them ("Rare - Ranged").
        Assert.Equal($"{floor.Piece.Tier} - {Weapons.Info(WeaponKind.Rifle).Hand}", rifle.TierLine);
        Assert.Equal(floor.Values, rifle.Rows.Select(row => new SheetLine(row.Label, row.Value)));
        // The note of a weapon in hand is its description and nothing else: no line with a key.
        Assert.Equal(floor.Description, rifle.Note);
        Assert.Equal(WeaponKind.SilverBlade, ShrineDetail.OfPlace(world, player, new InventoryClick(InventoryPlace.Melee, 0))!.Piece.Weapon);
        Assert.Equal(WeaponKind.Club, ShrineDetail.OfPlace(world, player, new InventoryClick(InventoryPlace.Bag, 0))!.Piece.Weapon);
    }

    [Fact]
    public void An_empty_place_has_no_card()
    {
        var world = World();

        Assert.Null(ShrineDetail.OfPlace(world, world.Player, new InventoryClick(InventoryPlace.Ranged, 2)));
        Assert.Null(ShrineDetail.OfPlace(world, world.Player, new InventoryClick(InventoryPlace.Bag, 0)));
    }

    [Fact]
    public void A_weapon_with_a_status_effect_names_it_on_its_card()
    {
        var world = World();
        world.WeaponEffects.RollFind(WeaponKind.Club);
        Assert.True(world.Player.Stow(WeaponKind.Club));

        var detail = ShrineDetail.OfPlace(world, world.Player, new InventoryClick(InventoryPlace.Bag, 0))!;

        Assert.Equal(WeaponEffects.Label("Club", world.WeaponEffects.Of(WeaponKind.Club)), detail.Name);
    }

    [Fact]
    public void An_item_has_its_card()
    {
        var world = World();

        var detail = ShrineDetail.OfItem(world, ItemKind.HuntersEye);

        Assert.Equal(Equipment.Of(ItemKind.HuntersEye), detail.Piece);
        // The note is the effect and nothing else: no line with a key.
        Assert.Equal(Items.Info(ItemKind.HuntersEye, world.Balance.Items).Effect, detail.Note);
        Assert.Empty(detail.Rows);
    }

    [Theory]
    [InlineData(854, 480)]
    [InlineData(1920, 1080)]
    [InlineData(1280, 800)]
    [InlineData(600, 900)]
    public void The_card_stays_on_the_canvas_and_never_covers_the_pointer(int width, int height)
    {
        var world = World();
        var canvas = MenuCanvas.For(width, height);
        var page = Layout.Equipment(canvas, 0);
        var detail = ShrineDetail.OfPlace(world, world.Player, new InventoryClick(InventoryPlace.Ranged, 0))!;
        var shown = Layout.Window(page, detail).All.Select(Layout.Bounds).Append(page.Window).ToList();

        Assert.All(shown, bounds =>
        {
            Assert.InRange(bounds.X, 0, canvas.Width - bounds.Width);
            Assert.InRange(bounds.Y, 0, canvas.Height - bounds.Height);
        });

        // Every point the pointer can rest on to choose a piece: the window and its texts cover none of them.
        foreach (var niche in page.Hands.Concat(page.Bag).Concat(page.Items))
        {
            for (var y = niche.Y; y < niche.Bottom; y += 4)
            {
                for (var x = niche.X; x < niche.Right; x += 4)
                {
                    Assert.All(shown, bounds => Assert.False(bounds.Contains(new Vector2(x, y)), $"covers {x},{y}"));
                }
            }
        }
    }

    [Fact]
    public void The_card_stands_right_of_the_pointer_and_left_of_it_near_the_right_edge()
    {
        // Issue #1632, rule 5: the window in the middle takes the card's place. It does not follow the pointer: it stands
        // in the middle of the board, right of every weapon niche and left of every item niche.
        var page = Layout.Equipment(MenuCanvas.For(854, 480), 0);
        var board = page.Frame.Panels.Single().Rect;

        Assert.InRange(page.Window.CentreX - board.CentreX, -1f, 1f);
        Assert.All(page.Hands.Concat(page.Bag), niche => Assert.True(niche.Right <= page.Window.X, $"{niche} right of the window"));
        Assert.All(page.Items, niche => Assert.True(niche.X >= page.Window.Right, $"{niche} left of the window"));
    }

    [Theory]
    [InlineData(854, 480)]
    [InlineData(1280, 800)]
    public void The_line_of_the_item_list_under_the_pointer_is_found_also_after_scrolling(int width, int height)
    {
        // Issue #1632, rule 4: eight niches stand in place of the list, turned row by row where there are more items.
        var page = Layout.Equipment(MenuCanvas.For(width, height), 0);
        Assert.All(Enumerable.Range(0, page.Items.Count), i => Assert.Equal(
            8 + i, MenuLayout.ItemAt(page, new Vector2(page.Items[i].CentreX, page.Items[i].CentreY), 24, row: 2)));
        var count = page.Items.Count;

        Assert.Equal(Rows.Count, count);
        for (var i = 0; i < count; i++)
        {
            var niche = page.Items[i];

            Assert.Equal(i, MenuLayout.ItemAt(page, new Vector2(niche.CentreX, niche.CentreY), count));
            Assert.Equal(i, MenuLayout.ItemAt(page, new Vector2(niche.X + 1, niche.Y + 1), count));
            Assert.Equal(i, MenuLayout.ItemAt(page, new Vector2(niche.Right - 1, niche.Bottom - 1), count));
        }

        var (first, last) = (page.Items[0], page.Items[^1]);
        Assert.Null(MenuLayout.ItemAt(page, new Vector2(first.X + 3, first.Y - 12), count));
        Assert.Null(MenuLayout.ItemAt(page, new Vector2(first.X - 5, first.Y + 3), count));
        Assert.Null(MenuLayout.ItemAt(page, new Vector2(last.X + 3, last.Bottom + 20), count));
    }
}
