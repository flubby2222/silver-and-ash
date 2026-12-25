using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The equipment page as a shrine (issue #1632): the comparison before equipping and where what sits.</summary>
public class ShrineTests
{
    private const string Map = "...\n.P.\n...";

    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private static readonly MenuLayout Layout = MenuLayout.For(Font, new HudLayout(
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), Font));

    private static readonly InventoryClick FirstOfBag = new(InventoryPlace.Bag, 0);

    public static TheoryData<int, int> Windows => new()
    {
        { 854, 480 }, { 1280, 720 }, { 1920, 1080 }, { 1280, 800 }, { 2240, 960 }, { 1024, 768 }, { 800, 600 }, { 600, 900 },
    };

    private static GameWorld World() => new(LevelParser.Parse(Map), 1);

    [Fact]
    public void A_weapon_of_the_bag_stands_beside_the_worn_one_with_the_values_of_the_balancing()
    {
        var world = World();
        world.Player.Equip(1, WeaponKind.Pistol);
        world.Player.Equip(2, WeaponKind.Pistol);
        world.Player.Equip(0, WeaponKind.Pistol);
        Assert.True(world.Player.Stow(WeaponKind.Rifle));
        var (rifle, pistol) = (Balance.Default.Ranged(WeaponKind.Rifle), Balance.Default.Ranged(WeaponKind.Pistol));

        var detail = ShrineDetail.OfPlace(world, world.Player, FirstOfBag)!;

        Assert.Equal("replaces Pistol [1]", detail.Note);
        var shot = detail.Rows.Single(row => row.Label == "Shot");
        Assert.Equal(FormattableString.Invariant($"{rifle.Cooldown:0.##} s"), shot.Value);
        Assert.Equal(FormattableString.Invariant($"+{rifle.Cooldown - pistol.Cooldown:0.##} s"), shot.Delta);
        Assert.False(shot.Better); // a longer wait between shots is the worse thing
        var range = detail.Rows.Single(row => row.Label == "Range");
        Assert.Equal(FormattableString.Invariant($"+{rifle.Range - pistol.Range:0.##} m"), range.Delta);
        Assert.True(range.Better);
    }

    [Fact]
    public void A_weapon_with_pellets_is_compared_by_the_damage_of_the_whole_shot()
    {
        var world = World();
        Assert.True(world.Player.Stow(WeaponKind.Blunderbuss));
        var (spread, pistol) = (Balance.Default.Ranged(WeaponKind.Blunderbuss), Balance.Default.Ranged(WeaponKind.Pistol));

        var damage = ShrineDetail.OfPlace(world, world.Player, FirstOfBag)!.Rows.Single(row => row.Label == "Damage");

        var difference = (spread.Damage * spread.Pellets) - (pistol.Damage * pistol.Pellets);
        Assert.Equal(FormattableString.Invariant($"{difference:+0;-0}"), damage.Delta);
        Assert.Equal(difference > 0, damage.Better);
    }

    [Fact]
    public void Into_a_free_place_the_values_stand_beside_the_weapon_in_the_hand()
    {
        var world = World();
        Assert.True(world.Player.Stow(WeaponKind.Rifle));
        var (rifle, pistol) = (Balance.Default.Ranged(WeaponKind.Rifle), Balance.Default.Ranged(WeaponKind.Pistol));

        var detail = ShrineDetail.OfPlace(world, world.Player, FirstOfBag)!;

        Assert.StartsWith("goes into free slot", detail.Note, StringComparison.Ordinal);
        var range = detail.Rows.Single(row => row.Label == "Range");
        Assert.Equal(FormattableString.Invariant($"+{rifle.Range - pistol.Range:0.##} m"), range.Delta);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void With_every_place_taken_the_weapon_in_the_hand_is_replaced_and_compared(int held)
    {
        var world = World();
        for (var slot = 0; slot < Player.RangedSlotCount; slot++)
        {
            world.Player.Equip(slot, slot == held ? WeaponKind.Blunderbuss : WeaponKind.Pistol);
        }

        world.Tick(PlayerInput.None with { SelectSlot = held });
        Assert.Equal(held, world.Player.SelectedSlot);
        Assert.True(world.Player.Stow(WeaponKind.Rifle));
        var (rifle, spread) = (Balance.Default.Ranged(WeaponKind.Rifle), Balance.Default.Ranged(WeaponKind.Blunderbuss));

        var detail = ShrineDetail.OfPlace(world, world.Player, FirstOfBag)!;

        Assert.Equal($"replaces {Weapons.Info(WeaponKind.Blunderbuss).Name} [{held + 1}]", detail.Note);
        var range = detail.Rows.Single(row => row.Label == "Range");
        Assert.Equal(FormattableString.Invariant($"+{rifle.Range - spread.Range:0.##} m"), range.Delta);
    }

    [Fact]
    public void A_slower_swing_is_the_worse_one()
    {
        var world = World();
        Assert.True(world.Player.Stow(WeaponKind.HuntersAxe));
        var (axe, blade) = (Balance.Default.Melee(WeaponKind.HuntersAxe), Balance.Default.Melee(WeaponKind.SilverBlade));
        Assert.True(axe.Cooldown > blade.Cooldown);

        var detail = ShrineDetail.OfPlace(world, world.Player, FirstOfBag)!;

        Assert.Equal($"replaces {Weapons.Info(WeaponKind.SilverBlade).Name} [LMB]", detail.Note);
        var swing = detail.Rows.Single(row => row.Label == "Swing");
        Assert.Equal(FormattableString.Invariant($"+{axe.Cooldown - blade.Cooldown:0.##} s"), swing.Delta);
        Assert.False(swing.Better);
    }

    // The frame of the board is drawn inside its rectangle: the metal takes 5 pixels (board_bottom in menu_tafel.png),
    // its rivets reach 7 (rivet_bottom).
    private const int BoardFrame = 7;

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_fullest_column_of_values_stays_inside_the_frame_of_the_board(int width, int height)
    {
        // Every line there can be: an effect on both weapons in hand (a line of its own each) and every boon.
        // The starting weapons carry none, so the hands get the club and the crossbow.
        var world = World();
        world.Player.EquipMelee(WeaponKind.Club);
        world.Player.Equip(0, WeaponKind.StakeCrossbow);
        world.WeaponEffects.Give(WeaponKind.Club, StatusKind.CleansingFlame);
        world.WeaponEffects.Give(WeaponKind.StakeCrossbow, StatusKind.GraveChill);
        var page = Layout.Equipment(MenuCanvas.For(width, height), 0);
        var board = page.Frame.Panels.Single().Rect;
        var stats = CharacterSheet.Stats(world, world.Player);
        var boons = Enum.GetValues<Boon>()
            .Select(boon => new SheetLine($"{BoonTexts.Name(boon)} x99", $"+999 % {BoonTexts.What(boon)}"))
            .ToList();
        Assert.Equal(2, stats.Count(line => line.Effect is not null));

        var texts = Layout.Values(page, stats, boons).Select(text => (text.Text, Rect: Layout.Bounds(text))).ToList();

        Assert.Equal(2 + (2 * (stats.Count + boons.Count)), texts.Count);
        for (var i = 0; i < texts.Count; i++)
        {
            var (text, rect) = texts[i];
            Assert.True(rect.Bottom <= board.Bottom - BoardFrame, $"'{text}' {rect} runs into the frame of {board}");
            Assert.True(rect.Right <= board.Right - BoardFrame, $"'{text}' {rect} runs into the frame of {board}");
            Assert.All(texts.Skip(i + 1), other =>
                Assert.False(rect.Overlaps(other.Rect), $"'{text}' runs into '{other.Text}'"));
        }
    }

    [Fact]
    public void The_note_names_the_place_the_click_then_really_takes()
    {
        var world = World();
        Assert.True(world.Player.Stow(WeaponKind.Rifle));

        var detail = ShrineDetail.OfPlace(world, world.Player, FirstOfBag)!;
        var free = Enumerable.Range(0, Player.RangedSlotCount).First(slot => world.Player.RangedSlots[slot] is null);
        world.Tick(PlayerInput.None with { PressMenu = MenuKey.Equipment });
        world.Tick(PlayerInput.None with { InventoryClick = FirstOfBag });

        Assert.Equal($"goes into free slot [{free + 1}]", detail.Note);
        Assert.Equal(WeaponKind.Rifle, world.Player.RangedSlots[free]!.Kind);
    }

    [Fact]
    public void A_weapon_in_hand_shows_its_values()
    {
        var world = World();

        var detail = ShrineDetail.OfPlace(world, world.Player, new InventorySpot(InventoryPlace.Melee, 0))!;

        // Name and value only: the difference to the worn weapon went with the bag (issue #1665).
        Assert.Equal(4, detail.Rows.Count);
        Assert.Equal(["Damage", "Swing", "Reach", "Arc"], detail.Rows.Select(row => row.Label));
        Assert.All(detail.Rows, row => Assert.NotEqual(string.Empty, row.Value));
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_niches_and_the_window_lie_in_the_board_and_off_each_other(int width, int height)
    {
        var canvas = MenuCanvas.For(width, height);
        var page = Layout.Equipment(canvas);
        var board = page.Frame.Panels.Single().Rect;
        var places = page.Hands.Concat(page.Items).Append(page.Window).ToList();

        Assert.Equal(Enum.GetValues<ItemKind>().Length, page.Items.Count);
        Assert.True(canvas.Bounds.Encloses(board));
        Assert.All(places, place => Assert.True(board.Encloses(place), $"{place} leaves the board {board}"));
        for (var i = 0; i < places.Count; i++)
        {
            Assert.All(places.Skip(i + 1), other => Assert.False(places[i].Overlaps(other), $"{places[i]} runs into {other}"));
        }
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_longest_texts_keep_in_the_board_and_off_the_niches(int width, int height)
    {
        var world = World();
        world.WeaponEffects.Give(WeaponKind.Blunderbuss, StatusKind.CleansingFlame);
        world.Player.Equip(1, WeaponKind.Blunderbuss);
        var page = Layout.Equipment(MenuCanvas.For(width, height));
        var board = page.Frame.Panels.Single().Rect;
        var boons = Enum.GetValues<Boon>().Select(boon => new SheetLine($"{boon} x99", "+999 % damage")).ToList();
        var values = Layout.Values(page, CharacterSheet.Stats(world, world.Player), boons);
        var window = Layout.Window(page, ShrineDetail.OfPlace(world, world.Player, new InventorySpot(InventoryPlace.Ranged, 1))!).All.ToList();
        var texts = page.Frame.Texts.Where(text => !MenuLayout.TabLabels.Contains(text.Text)).Concat(values).Concat(window).ToList();
        var niches = page.Hands.Concat(page.Items).Append(page.Window).ToList();

        for (var i = 0; i < texts.Count; i++)
        {
            var rect = Layout.Bounds(texts[i]);
            Assert.True(board.Encloses(rect), $"'{texts[i].Text}' leaves the board {board}");
            Assert.All(niches, niche => Assert.False(rect.Overlaps(niche), $"'{texts[i].Text}' lies on {niche}"));
            Assert.All(texts.Skip(i + 1), other =>
                Assert.False(rect.Overlaps(Layout.Bounds(other)), $"'{texts[i].Text}' runs into '{other.Text}'"));
        }
    }

    [Fact]
    public void The_pointer_finds_its_weapon_place_and_only_taken_item_niches()
    {
        var page = Layout.Equipment(MenuCanvas.For(854, 480));
        var middle = new Vector2(page.Items[2].CentreX, page.Items[2].CentreY);

        Assert.All(MenuLayout.Places, place =>
        {
            var niche = MenuLayout.NicheOf(page, place);
            Assert.Equal(place, MenuLayout.PlaceAt(page, new Vector2(niche.CentreX, niche.CentreY)));
        });
        Assert.Equal(2, MenuLayout.ItemAt(page, middle, 3));
        Assert.Null(MenuLayout.ItemAt(page, middle, 2));
        Assert.Null(MenuLayout.PlaceAt(page, middle));
    }

    [Fact]
    public void With_the_page_open_the_bottom_of_the_hud_gives_way_and_the_toast_stands_under_the_board()
    {
        var hud = new HudLayout(HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), Font);
        var world = World();
        var canvas = MenuCanvas.For(854, 480);
        world.Tick(PlayerInput.None with { PressMenu = MenuKey.Equipment });
        var readout = HudReadout.Of(world, world.Player);

        var picture = hud.Arrange(readout, "Picked up Hunter's Eye", new HudCanvas(canvas.Width, canvas.Height));

        Assert.True(readout.IsInventoryOpen);
        Assert.DoesNotContain(picture.Parts, part => part.Name.StartsWith("frame_weapon", StringComparison.Ordinal)
            || part.Name.StartsWith("frame_item", StringComparison.Ordinal) || part.Name is "frame_stamina" or "crosshair");
        var toast = hud.BodyOf(Assert.Single(picture.Parts, part => part.Name == "frame_toast"));
        Assert.True(toast.Y >= MenuLayout.ShrineBoard(canvas).Bottom, $"toast {toast} lies on the board");
    }
}
