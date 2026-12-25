using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>When the quick swap lies open, what a digit means and where the bag is drawn (issue #1634).</summary>
public class QuickSwapViewTests
{
    private static readonly HudParts Parts =
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json")));

    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private static readonly HudLayout Layout = new(Parts, Font);

    private static readonly TafelParts Panel =
        TafelParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/menu/menu_tafel.json")));

    [Theory]
    [InlineData(true, false, false, false, false, false, true)]
    [InlineData(false, false, false, false, false, false, false)]   // Q not held
    [InlineData(true, true, false, false, false, false, false)]     // dead
    [InlineData(true, false, true, false, false, false, false)]     // Esc menu or end screen
    [InlineData(true, false, false, true, false, false, false)]     // bonus choice
    [InlineData(true, false, false, false, true, false, false)]     // map or equipment page
    [InlineData(true, false, false, false, false, true, false)]     // destination choice
    public void The_bag_lies_open_only_while_q_is_held_and_nothing_is_in_the_way(
        bool held, bool dead, bool frozen, bool boon, bool menu, bool travel, bool open) =>
        Assert.Equal(open, QuickSwapRules.IsOpen(held, dead, frozen, boon, menu, travel));

    [Theory]
    [InlineData(0, false, 0, null)]
    [InlineData(2, false, 2, null)]
    [InlineData(3, false, null, null)]   // without Q there is no fourth place
    [InlineData(5, false, null, null)]
    [InlineData(0, true, null, 0)]       // with Q a digit never draws a ranged place
    [InlineData(5, true, null, 5)]
    [InlineData(6, true, null, null)]
    [InlineData(null, true, null, null)]
    public void A_digit_draws_a_ranged_place_or_with_the_bag_open_swaps_a_bag_place(
        int? digit, bool open, int? slot, int? place) =>
        Assert.Equal(new DigitChoice(slot, place), QuickSwapRules.Digit(digit, open));

    private static GameWorld World()
    {
        var world = new GameWorld(LevelParser.Parse("...\n.P.\n..."), 1);
        world.Player.Equip(1, WeaponKind.Blunderbuss);
        Assert.True(world.Player.Stow(WeaponKind.HuntersAxe));
        Assert.True(world.Player.Stow(WeaponKind.Rifle));
        return world;
    }

    private static HudPicture Picture(bool open, int width = 854, IReadOnlySet<WeaponKind>? turning = null)
    {
        var world = World();
        return Layout.Arrange(HudReadout.Of(world, world.Player, open), null, HudCanvas.For(width), turning);
    }

    [Fact]
    public void Closed_the_hud_shows_no_bag()
    {
        var picture = Picture(open: false);

        Assert.Null(picture.QuickSwapPanel);
        Assert.Empty(picture.TierLines);
        Assert.DoesNotContain(picture.Texts, text => text.Text == HudLayout.QuickSwapHeld);
    }

    [Fact]
    public void Open_the_hud_shows_six_places_with_their_digits_and_the_weapons_in_them()
    {
        var turning = new HashSet<WeaponKind> { WeaponKind.HuntersAxe, WeaponKind.Rifle };
        var closed = Picture(open: false, turning: turning);
        var open = Picture(open: true, turning: turning);

        Assert.Equal(6, open.Parts.Count(part => part.Name == "frame_weapon_0") - closed.Parts.Count(part => part.Name == "frame_weapon_0"));
        var panel = open.QuickSwapPanel!.Value;
        var digits = open.Texts.Where(text => text.Top > panel.Y && text.Top < panel.Bottom && text.Text.Length == 1).Select(text => text.Text);
        Assert.Equal(["1", "2", "3", "4", "5", "6"], digits);
        var models = open.Models.Skip(closed.Models.Count).ToList();
        Assert.Equal([WeaponKind.HuntersAxe, WeaponKind.Rifle], models.Select(model => model.Kind));
        Assert.Equal([WeaponPicture.HudPlaces, WeaponPicture.HudPlaces + 1], models.Select(model => model.Place));
        Assert.Equal(
            [TierLooks.Of(Weapons.Info(WeaponKind.HuntersAxe).Tier), TierLooks.Of(Weapons.Info(WeaponKind.Rifle).Tier)],
            open.TierLines.Select(line => line.Colour));
    }

    [Theory]
    [InlineData(768)]
    [InlineData(854)]
    [InlineData(1920)]
    public void The_bag_stays_clear_of_the_crosshair_and_of_everything_the_weapon_column_shows(int width)
    {
        var canvas = HudCanvas.For(width);
        var closed = Picture(open: false, width);
        var open = Picture(open: true, width);
        var panel = open.QuickSwapPanel!.Value;

        // The arch rises above the body; its real pieces say how far.
        var pieces = Panel.Panel(panel);
        var top = pieces.Min(piece => piece.Target.Y);
        var bottom = pieces.Max(piece => piece.Target.Bottom);
        var left = pieces.Min(piece => piece.Target.X);
        var right = pieces.Max(piece => piece.Target.Right);
        var crosshair = closed.Parts.Single(part => part.Name == "crosshair");
        Assert.True(top > crosshair.Y + Parts["crosshair"].Height + 40, $"the panel starts at {top}");
        Assert.True(left >= 0 && right <= canvas.Width, $"{left} to {right} on {canvas.Width}");

        // Above the fields, the large rounds number and its magazine size.
        var fieldsTop = closed.Parts.Where(part => part.Name.StartsWith("frame_weapon_", StringComparison.Ordinal)).Min(part => part.Y);
        var roundsTop = closed.Texts.Where(text => text.X > canvas.Width / 2 && text.Top > canvas.Height / 2).Min(text => text.Top);
        Assert.True(bottom <= Math.Min(fieldsTop, roundsTop), $"the panel ends at {bottom}, the column starts at {Math.Min(fieldsTop, roundsTop)}");

        // Words and fields inside the panel.
        foreach (var part in open.Parts.Where(part => part.Name == "frame_weapon_0" && part.Y < fieldsTop))
        {
            Assert.InRange(part.X, panel.X, panel.Right - Parts["frame_weapon_0"].Width);
            Assert.InRange(part.Y, panel.Y, panel.Bottom - Parts["frame_weapon_0"].Height);
        }

        foreach (var text in open.Texts.Where(text => text.Top >= panel.Y && text.Top < panel.Bottom))
        {
            Assert.InRange(text.X, panel.X, panel.Right - Font.Width(text.Text, text.Scale));
        }
    }
}
