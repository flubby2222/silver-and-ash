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

    public static TheoryData<int, int> Windows => new()
    {
        { 854, 480 }, { 1280, 720 }, { 1920, 1080 }, { 1280, 800 }, { 2240, 960 }, { 1024, 768 }, { 800, 600 }, { 600, 900 },
    };

    private static GameWorld World() => new(LevelParser.Parse(Map), 1);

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
        var page = Layout.Equipment(MenuCanvas.For(width, height));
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
    public void A_weapon_in_hand_shows_its_values()
    {
        var world = World();

        var detail = ShrineDetail.OfPlace(world, world.Player, new InventorySpot(InventoryPlace.Melee, 0))!;

        // Name and value only: the difference to the worn weapon went with the bag (issue #1665).
        Assert.Equal(4, detail.Rows.Count);
        Assert.Equal(["Damage", "Swing", "Reach", "Arc"], detail.Rows.Select(row => row.Label));
        Assert.All(detail.Rows, row => Assert.NotEqual(string.Empty, row.Value));
    }

    [Fact]
    public void The_values_of_a_weapon_in_hand_are_those_of_the_balancing()
    {
        var world = World();
        var (blade, pistol) = (Balance.Default.Melee(WeaponKind.SilverBlade), Balance.Default.Ranged(WeaponKind.Pistol));

        var melee = ShrineDetail.OfPlace(world, world.Player, new InventorySpot(InventoryPlace.Melee, 0))!;
        var ranged = ShrineDetail.OfPlace(world, world.Player, new InventorySpot(InventoryPlace.Ranged, 0))!;

        string Melee(string label) => melee.Rows.Single(row => row.Label == label).Value;
        string Ranged(string label) => ranged.Rows.Single(row => row.Label == label).Value;
        Assert.Equal(FormattableString.Invariant($"{blade.Cooldown:0.##} s"), Melee("Swing"));
        Assert.Equal(FormattableString.Invariant($"{blade.Range:0.#} m"), Melee("Reach"));
        Assert.Equal(FormattableString.Invariant($"{blade.Angle:0} deg"), Melee("Arc"));
        Assert.Equal(FormattableString.Invariant($"{pistol.Cooldown:0.##} s"), Ranged("Shot"));
        Assert.Equal(FormattableString.Invariant($"{pistol.MagazineSize}"), Ranged("Magazine"));
        Assert.Equal(FormattableString.Invariant($"{pistol.Range:0.#} m"), Ranged("Range"));
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void The_niches_and_the_window_lie_in_the_board_and_off_each_other(int width, int height)
    {
        var canvas = MenuCanvas.For(width, height);
        var page = Layout.Equipment(canvas);
        var board = page.Frame.Panels.Single().Rect;
        var places = page.Hands.Concat(page.Items).Append(page.Window).ToList();

        Assert.Equal(Math.Min(Enum.GetValues<ItemKind>().Length, 8), page.Items.Count);   // #1632 rule 4: eight niches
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
