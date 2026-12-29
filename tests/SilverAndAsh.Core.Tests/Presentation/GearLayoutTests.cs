using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>Where the card and the stat panel stand: not on top of each other and not on the HUD, the crosshair or the prompts (issue #1311).</summary>
public class GearLayoutTests
{
    private static readonly PixelFont Font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private static readonly HudParts Parts = HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json")));

    private static readonly HudLayout Hud = new(Parts, Font);

    // The picture is 854 x 480 in both 1280 x 720 and 1920 x 1080; the narrower ones are the other shapes of window.
    public static TheoryData<int> PictureWidths => new() { 854, 768, 640 };

    /// <summary>A player with every boon twice, so the panel is as long as it gets.</summary>
    private static (GameWorld World, Player Player) Busy()
    {
        var world = new GameWorld(LevelParser.Parse("P"), 1);
        foreach (var boon in Enum.GetValues<Boon>().Concat(Enum.GetValues<Boon>()))
        {
            world.Player.AddExperience(Balance.Default.Experience.LevelCosts[0].Cost, []);
            world.Tick(PlayerInput.None with { ChooseBoon = boon });
        }

        return (world, world.Player);
    }

    private static GearFocus FocusOf(GameWorld world, Player player, Equipment piece) =>
        new(GearCards.Of(world, player, piece, new InteractionOffer("Locked - needs a key", false, piece.Tier), $"{piece.Name} - Marked"),
            CharacterSheet.Stats(world, player), CharacterSheet.Boons(player, world.Balance.Boons));

    [Theory]
    [MemberData(nameof(PictureWidths))]
    public void Card_and_panel_stay_clear_of_each_other_the_hud_and_the_crosshair(int pictureWidth)
    {
        var (world, player) = Busy();
        var canvas = HudCanvas.For(pictureWidth);
        var readout = HudReadout.Of(world, player);
        var picture = Hud.Arrange(readout, "Picked up the Hunting Axe (Epic)", canvas);
        var taken = picture.Parts.Select(Hud.Bounds).Concat(picture.Texts.Select(Hud.Bounds)).ToList();
        var crosshair = new HudRect((canvas.Width / 2) - 20, (canvas.Height / 2) - 20, 40, 40);
        var top = GearLayout.Top(Hud);

        foreach (var piece in Equipment.All)
        {
            var focus = FocusOf(world, player, piece);
            var card = GearLayout.Card(focus.Card, Font, top).Bounds;
            var panel = GearLayout.Panel(focus, Font, canvas, top).Bounds;

            Assert.False(card.Overlaps(panel), $"{piece.Name}: card and panel");
            Assert.False(card.Overlaps(crosshair), $"{piece.Name}: card and crosshair");
            Assert.False(panel.Overlaps(crosshair), $"{piece.Name}: panel and crosshair");
            Assert.All(taken, other => Assert.False(card.Overlaps(other) || panel.Overlaps(other), $"{piece.Name} on {other}"));
            Assert.True(card.X >= HudLayout.Spacing && panel.Right <= canvas.Width - HudLayout.Spacing, piece.Name);
            Assert.True(Math.Max(card.Bottom, panel.Bottom) <= canvas.Height - HudLayout.Spacing, $"{piece.Name}: bottom");
        }
    }

    [Fact]
    public void The_card_stands_under_the_corner_display_and_the_panel_at_the_same_height()
    {
        var (world, player) = Busy();
        var focus = FocusOf(world, player, Equipment.Of(WeaponKind.HuntersAxe));
        var top = GearLayout.Top(Hud);

        var card = GearLayout.Card(focus.Card, Font, top).Bounds;
        var panel = GearLayout.Panel(focus, Font, HudCanvas.For(854), top).Bounds;

        Assert.True(top >= Hud.TopLeftBottom + HudLayout.Spacing);
        Assert.Equal(top, card.Y);
        Assert.Equal(top, panel.Y);
    }

    [Fact]
    public void Every_line_stays_inside_its_frame_and_the_label_and_value_of_a_row_do_not_touch()
    {
        var (world, player) = Busy();
        foreach (var piece in Equipment.All)
        {
            var focus = FocusOf(world, player, piece);
            var card = GearLayout.Card(focus.Card, Font, GearLayout.Top(Hud));
            var panel = GearLayout.Panel(focus, Font, HudCanvas.For(854), GearLayout.Top(Hud));
            var inner = GearLayout.CardWidth - (2 * GearLayout.Inset);

            Assert.All(card.NameLines.Concat(card.Description).Concat(card.NoteLines), line => Assert.True(Font.Width(line) <= inner, line));
            Assert.All(card.Rows, row => Assert.True(Font.Width(row.Line.Label) + Font.Width(row.Line.Value) + GearLayout.LeaderGap <= inner, row.Line.Label));
            Assert.All(panel.Stats.Concat(panel.Boons), row => Assert.True(
                Font.Width(row.Line.Label) + Font.Width(row.Line.Value) + GearLayout.LeaderGap <= panel.Bounds.Width - (2 * GearLayout.Inset), row.Line.Label));
            Assert.All(card.Rows.Select(row => row.Top).Concat(panel.Stats.Select(row => row.Top)), top => Assert.True(top > 0));
            Assert.True(card.OfferTop + GearLayout.TextPitch <= card.Bounds.Bottom);
        }
    }

    [Fact]
    public void A_card_without_the_key_is_one_line_shorter()
    {
        var (world, player) = Busy();
        var piece = Equipment.Of(WeaponKind.Rifle);
        var withKey = GearCards.Of(world, player, piece, new InteractionOffer("Take", true, piece.Tier));
        var without = GearCards.Of(world, player, piece);

        Assert.Equal(
            GearLayout.TextPitch + 3,
            GearLayout.Card(withKey, Font, 40).Bounds.Height - GearLayout.Card(without, Font, 40).Bounds.Height);
    }

    [Fact]
    public void Wrap_breaks_at_spaces_and_keeps_a_word_that_is_too_wide_whole()
    {
        var lines = GearLayout.Wrap(Font, "one two three four five six seven eight", 60);

        Assert.True(lines.Count > 1);
        Assert.Equal("one two three four five six seven eight", string.Join(' ', lines));
        Assert.Equal(["Supercalifragilistic"], GearLayout.Wrap(Font, "Supercalifragilistic", 10));
        Assert.Empty(GearLayout.Wrap(Font, string.Empty, 60));
    }
}
