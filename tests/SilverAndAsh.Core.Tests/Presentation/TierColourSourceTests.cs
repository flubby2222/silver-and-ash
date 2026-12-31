using System.Text.Json;
using System.Text.RegularExpressions;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1556: a tier has one colour everywhere. <see cref="TierLooks"/> is the only source; the light of an opening
/// chest and the gems of the life bars ask it, the drawing code in Game (which has no tests) is held by its source text,
/// and no file may write the numbers of a tier colour a second time.
/// </summary>
public class TierColourSourceTests
{
    public static TheoryData<ItemTier> Tiers() => [.. Enum.GetValues<ItemTier>()];

    [Theory]
    [MemberData(nameof(Tiers))]
    public void The_last_strike_of_a_chest_shines_in_the_colour_of_the_tier(ItemTier tier)
    {
        Assert.Equal(TierLooks.Of(tier), ChestReveal.StageColour(ChestReveal.StrikeCount(tier)));
    }

    [Fact]
    public void Every_strike_shines_in_the_colour_of_its_tier()
    {
        var strikes = Enumerable.Range(1, ChestReveal.StrikeCount(ItemTier.Vampiric));

        Assert.Equal(
            Enum.GetValues<ItemTier>().Order().Select(TierLooks.Of),
            strikes.Select(ChestReveal.StageColour));
    }

    [Theory]
    [MemberData(nameof(Tiers))]
    public void The_light_in_a_chest_has_the_colour_of_a_tier_from_the_first_tick_on(ItemTier tier)
    {
        // Issue #1556, the client's verdict of 2026-12-24: the yellow light before green is to be green. The game draws the
        // glowing plane in the colour of the stage, and before the first strike the stage is 0.
        var colours = Enumerable.Range(0, ChestReveal.TotalTicks(tier))
            .Select(tick => ChestReveal.StageColour(ChestReveal.Stage(tier, tick)))
            .ToList();

        Assert.Equal(TierLooks.Of(ItemTier.Common), colours[0]);
        Assert.All(colours, colour => Assert.Contains(colour, TierLooks.Colours.Values));
    }

    [Fact]
    public void The_gems_of_the_life_bars_are_the_blue_and_the_orange_of_the_tiers()
    {
        Assert.Equal(TierLooks.Of(ItemTier.Rare), EnemyLifeBarLayout.EliteGem);
        Assert.Equal(TierLooks.Of(ItemTier.Legendary), EnemyLifeBarLayout.ElitePlusGem);
    }

    [Theory]
    [InlineData("Elite", ItemTier.Rare)]
    [InlineData("Elite plus", ItemTier.Legendary)]
    public void The_palette_names_the_gems_in_the_colours_of_the_tiers(string enemyClass, ItemTier tier)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(RepositoryFiles.Find("assets/palette/hauptpalette.json")));
        var body = json.RootElement.GetProperty("lebensbalken").EnumerateArray()
            .Single(entry => entry.GetProperty("klasse").GetString() == enemyClass)
            .GetProperty("body");

        Assert.Equal(TierLooks.Of(tier), new HudColor((byte)body[0].GetInt32(), (byte)body[1].GetInt32(), (byte)body[2].GetInt32()));
    }

    // Each place in Game that colours by tier, and the call through which it must get the colour.
    [Theory]
    [InlineData("TierColours.cs", "TierLooks.At(")]
    [InlineData("PickupView.cs", "TierColours.Of(drop.Piece.Tier")]
    [InlineData("InventoryWindow.cs", "TierColours.Of(")]
    [InlineData("WeaponPictureView.cs", "TierColours.Of(")]
    [InlineData("GearView.cs", "TierLooks.Of(")]
    [InlineData("ChestRevealView.cs", "ChestReveal.StageColour(")]
    [InlineData("ChestRevealView.cs", "TierColours.Of(")]
    [InlineData("ChestShardView.cs", "ChestReveal.StageColour(")]
    public void The_game_takes_the_colour_of_a_tier_from_the_one_source(string file, string call)
    {
        var source = File.ReadAllText(RepositoryFiles.Find($"src/SilverAndAsh.Game/Rendering/{file}"));

        Assert.Contains(call, source);
    }

    // Issue #1556: each place in Game that writes a tier in its colour asks for the colour of lettering.
    [Theory]
    [InlineData("InventoryWindow.cs", "TierColours.Lettering(detail.Piece.Tier,")]
    [InlineData("InventoryWindow.cs", "DrawText(texts.Name, lettering)")]
    [InlineData("GearView.cs", "TierColours.Lettering(card.Piece.Tier,")]
    public void The_game_writes_a_tier_in_the_colour_of_its_lettering(string file, string call)
    {
        var source = File.ReadAllText(RepositoryFiles.Find($"src/SilverAndAsh.Game/Rendering/{file}"));

        Assert.Contains(call, source);
    }

    [Fact]
    public void A_text_in_its_own_colour_still_marks_its_effect()
    {
        // Issue #1632: the name in the window of the inventory has the colour of its tier, its effect word that of the
        // effect.
        var source = File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/Rendering/MenuArt.cs")).Replace("\r", "");
        var start = source.IndexOf("void DrawText(MenuText text, Color color)", StringComparison.Ordinal);
        var body = source[start..source.IndexOf("\n    }", start, StringComparison.Ordinal)];

        Assert.Contains("MarkEffect(text)", body);
    }

    [Fact]
    public void No_other_source_file_writes_the_numbers_of_a_tier_colour_again()
    {
        var colours = TierLooks.Colours.Values.Append(TierLooks.VampiricBright).ToList();
        var written = new Regex(string.Join('|', colours.Select(c => $@"\(\s*{c.R}\s*,\s*{c.G}\s*,\s*{c.B}\s*[,)]")));
        var root = Path.GetDirectoryName(RepositoryFiles.Find("Directory.Build.props"))!;
        var files = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .ToList();

        var copies = files.Where(file => written.IsMatch(File.ReadAllText(file)))
            .Select(file => Path.GetFileName(file))
            .Order()
            .ToList();

        // Not colours of a tier: the blood red ramp of the level up window and the fresh blood of a life bar share
        // steps of the palette's blood red row with the Vampiric colour. The burning damage number has the palette's
        // orange, the step the Legendary tier uses, without meaning a tier (issue #343, "Geänderte Regel"). The star of a
        // counter is blood red all over (issues #1087, #1798): its heart the red the glowing eyes in GhoulViews.cs had
        // before it, its rim the darker step the Vampiric tier uses.
        Assert.True(files.Count > 100, $"Only {files.Count} source files were read.");
        Assert.Equal(["BoonWindow.cs", "CounterStarView.cs", "DamageNumbers.cs", "NormalLifeBarShape.cs", "TierLooks.cs"], copies);
    }
}
