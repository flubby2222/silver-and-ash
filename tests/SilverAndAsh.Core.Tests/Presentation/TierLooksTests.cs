using System.Text.Json;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>Issue #1305: every tier has its own colour - green, blue, purple, orange, blood red - as the palette names it.</summary>
public class TierLooksTests
{
    public static TheoryData<ItemTier> Tiers() => [.. Enum.GetValues<ItemTier>()];

    [Fact]
    public void Every_tier_has_a_colour_and_no_two_alike()
    {
        Assert.Equal(Enum.GetValues<ItemTier>().Order(), TierLooks.Colours.Keys.Order());
        Assert.Equal(TierLooks.Colours.Count, TierLooks.Colours.Values.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(Tiers))]
    public void The_colour_of_a_tier_is_the_one_of_the_palette(ItemTier tier)
    {
        var palette = PaletteEntry(tier);

        Assert.Equal(Colour(palette.GetProperty("body")), TierLooks.Of(tier));
    }

    [Fact]
    public void Vampiric_pulses_up_to_the_lighter_red_of_the_palette()
    {
        Assert.Equal(Colour(PaletteEntry(ItemTier.Vampiric).GetProperty("body_hell")), TierLooks.VampiricBright);
    }

    [Fact]
    public void The_tiers_follow_the_usual_loot_colours()
    {
        // Green, blue, purple, orange, red: the strongest channel of each colour says which it is.
        var common = TierLooks.Of(ItemTier.Common);
        var rare = TierLooks.Of(ItemTier.Rare);
        var epic = TierLooks.Of(ItemTier.Epic);
        var legendary = TierLooks.Of(ItemTier.Legendary);
        var vampiric = TierLooks.Of(ItemTier.Vampiric);

        Assert.True(common.G > common.R && common.G > common.B, "Common is not green.");
        Assert.True(rare.B > rare.R && rare.B > rare.G, "Rare is not blue.");
        Assert.True(epic.B > epic.G && epic.R > epic.G, "Epic is not purple.");
        Assert.True(legendary.R > legendary.G && legendary.G > legendary.B, "Legendary is not orange.");
        Assert.True(vampiric.R > 4 * vampiric.G && vampiric.R > 4 * vampiric.B, "Vampiric is not blood red.");
    }

    [Theory]
    [InlineData(ItemTier.Common)]
    [InlineData(ItemTier.Rare)]
    [InlineData(ItemTier.Epic)]
    [InlineData(ItemTier.Legendary)]
    public void Every_tier_but_vampiric_stays_still(ItemTier tier)
    {
        foreach (var seconds in new[] { 0f, 0.4f, 1.3f, 2.7f, 10f })
        {
            Assert.Equal(TierLooks.Of(tier), TierLooks.At(tier, seconds));
        }
    }

    [Fact]
    public void Vampiric_pulses_between_its_two_reds()
    {
        // 0.5 + 0.5 sin 2s: dark at 2s = 3/2 pi, bright at 2s = pi/2, halfway at 0.
        var dark = TierLooks.At(ItemTier.Vampiric, 3f * MathF.PI / 4f);
        var bright = TierLooks.At(ItemTier.Vampiric, MathF.PI / 4f);
        var half = TierLooks.At(ItemTier.Vampiric, 0f);

        Assert.Equal(TierLooks.Of(ItemTier.Vampiric), dark);
        Assert.InRange(bright.R, TierLooks.VampiricBright.R - 1, TierLooks.VampiricBright.R);
        Assert.InRange(bright.G, TierLooks.VampiricBright.G - 1, TierLooks.VampiricBright.G);
        Assert.InRange(bright.B, TierLooks.VampiricBright.B - 1, TierLooks.VampiricBright.B);
        // Halfway between 175 (dark) and 225 (bright), the two reds of issue #1556.
        Assert.Equal(200, half.R);
    }

    [Theory]
    [InlineData(ItemTier.Common, 96, 170, 104)]
    [InlineData(ItemTier.Rare, 40, 82, 170)]
    [InlineData(ItemTier.Epic, 174, 119, 209)]
    [InlineData(ItemTier.Legendary, 234, 128, 38)]
    [InlineData(ItemTier.Vampiric, 175, 25, 35)]
    public void The_colours_are_set_B_of_the_trial_piece_the_client_chose(ItemTier tier, byte r, byte g, byte b)
    {
        // Issue #1556: the values stand in the issue (rows in reihen.json of issue #1311). The other tests compare code
        // and palette; this one holds both against the choice.
        Assert.Equal(new HudColor(r, g, b), TierLooks.Of(tier));
    }

    [Fact]
    public void A_tier_without_a_colour_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TierLooks.Of((ItemTier)99));
    }

    [Fact]
    public void The_refusal_names_the_tier_and_its_value()
    {
        // Issue #1305, Stryker: what a caller can rely on is which argument was wrong and what it held; the wording of the
        // message is for people reading a log and deliberately not checked.
        var refusal = Assert.Throws<ArgumentOutOfRangeException>(() => TierLooks.Of((ItemTier)99));

        Assert.Equal("tier", refusal.ParamName);
        Assert.Equal((ItemTier)99, refusal.ActualValue);
    }

    // Issue #1556, the client's verdict of 2026-12-25: only the blue lettering brighter, everything else stays.
    [Theory]
    [MemberData(nameof(Tiers))]
    public void Only_the_blue_lettering_differs_from_the_colour_of_its_tier(ItemTier tier)
    {
        var lettering = TierLooks.Lettering(tier, TierLooks.Of(tier));

        Assert.Equal(tier == ItemTier.Rare ? new HudColor(173, 196, 238) : TierLooks.Of(tier), lettering);
    }

    [Fact]
    public void The_bright_lettering_is_the_one_of_the_palette()
    {
        var named = Enum.GetValues<ItemTier>().Where(tier => PaletteEntry(tier).TryGetProperty("schrift", out _)).ToList();

        Assert.Equal(TierLooks.BrightLettering.Keys.Order(), named);
        Assert.All(named, tier => Assert.Equal(Colour(PaletteEntry(tier).GetProperty("schrift")), TierLooks.BrightLettering[tier]));
    }

    // The grounds the lettering stands on: the panel of the windows (MenuArt.PlainPanel), the box of a weapon under the
    // mouse (InventoryWindow.BoxHovered over it) and the band of a Rare card. 4.5 is what WCAG asks of small text.
    [Theory]
    [InlineData(26, 24, 36)]
    [InlineData(51, 39, 48)]
    [InlineData(29, 44, 89)]
    public void The_blue_lettering_reads_on_a_dark_ground(byte r, byte g, byte b)
    {
        var lettering = TierLooks.Lettering(ItemTier.Rare, TierLooks.Of(ItemTier.Rare));

        Assert.True(Contrast(lettering, new HudColor(r, g, b)) >= 4.5, $"Contrast {Contrast(lettering, new HudColor(r, g, b)):F2}.");
    }

    private static double Contrast(HudColor one, HudColor other)
    {
        static double Linear(byte channel)
        {
            var value = channel / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        static double Luminance(HudColor colour) =>
            (0.2126 * Linear(colour.R)) + (0.7152 * Linear(colour.G)) + (0.0722 * Linear(colour.B));

        var (light, dark) = (Math.Max(Luminance(one), Luminance(other)), Math.Min(Luminance(one), Luminance(other)));
        return (light + 0.05) / (dark + 0.05);
    }

    private static JsonElement PaletteEntry(ItemTier tier)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(RepositoryFiles.Find("assets/palette/hauptpalette.json")));
        return json.RootElement.GetProperty("stufenfarben").EnumerateArray()
            .Single(entry => entry.GetProperty("stufe").GetString() == tier.ToString())
            .Clone();
    }

    private static HudColor Colour(JsonElement rgb) =>
        new((byte)rgb[0].GetInt32(), (byte)rgb[1].GetInt32(), (byte)rgb[2].GetInt32());
}
