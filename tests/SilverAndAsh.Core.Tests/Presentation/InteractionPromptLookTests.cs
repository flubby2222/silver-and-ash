using System.Text.Json;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #832: the prompt "[F] Take Rifle (Rare)" lies over the glow of the piece, which has the colour of its tier.
/// Its text is a neutral, light colour of the main palette whatever the tier - never a tier colour again.
/// </summary>
public class InteractionPromptLookTests
{
    public static TheoryData<ItemTier> Tiers() => [.. Enum.GetValues<ItemTier>()];

    [Theory]
    [MemberData(nameof(Tiers))]
    public void Equipment_of_any_tier_is_offered_in_the_colour_of_every_other_offer(ItemTier tier)
    {
        var door = InteractionPromptLook.TextOf(new InteractionOffer("Open", true));

        var equipment = InteractionPromptLook.TextOf(new InteractionOffer($"Take Rifle ({tier})", true, tier));

        Assert.Equal(door, equipment);
        Assert.Equal(InteractionPromptLook.Text, equipment);
    }

    [Theory]
    [MemberData(nameof(Tiers))]
    public void No_offer_has_a_colour_of_its_tier(ItemTier tier)
    {
        var ofTheTier = TierColours()[tier];

        Assert.DoesNotContain(InteractionPromptLook.TextOf(new InteractionOffer("Take Leech", true, tier)), ofTheTier);
        Assert.DoesNotContain(InteractionPromptLook.TextOf(new InteractionOffer("Locked - needs a key", false, tier)), ofTheTier);
    }

    [Theory]
    [MemberData(nameof(Tiers))]
    public void What_is_not_possible_is_dimmer_whatever_the_tier(ItemTier tier)
    {
        var colour = InteractionPromptLook.TextOf(new InteractionOffer("Locked - needs a key", false, tier));

        Assert.Equal(InteractionPromptLook.NotPossible, colour);
        Assert.Equal(colour, InteractionPromptLook.TextOf(new InteractionOffer("Locked - needs a key", false)));
        Assert.True(Brightness(colour) < Brightness(InteractionPromptLook.Text), "What is not possible must be dimmer than an offer.");
    }

    [Fact]
    public void The_text_is_the_bone_white_of_the_hud_and_the_shadow_its_shadow()
    {
        var hud = HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json")));

        Assert.Equal(hud.TextMain, InteractionPromptLook.Text);
        Assert.Equal(hud.TextShadow, InteractionPromptLook.Shadow);
        Assert.Contains(InteractionPromptLook.Text, Ramp(InteractionPromptLook.TextRamp));
        Assert.Contains(InteractionPromptLook.Shadow, Ramp(InteractionPromptLook.ShadowRamp));
    }

    [Fact]
    public void The_text_is_lighter_and_the_shadow_darker_than_every_tier_colour()
    {
        // The glow behind the prompt has a colour of the tier: the text stands out upwards, its shadow downwards.
        var all = TierColours().Values.SelectMany(colours => colours).ToList();

        Assert.All(all, colour => Assert.True(Brightness(InteractionPromptLook.Text) > Brightness(colour) + 20f,
            $"The text is not clearly lighter than the tier colour ({colour.R}, {colour.G}, {colour.B})."));
        Assert.All(all, colour => Assert.True(Brightness(InteractionPromptLook.Shadow) < Brightness(colour) - 20f,
            $"The shadow is not clearly darker than the tier colour ({colour.R}, {colour.G}, {colour.B})."));
    }

    [Fact]
    public void The_palette_names_colours_for_each_of_the_five_tiers()
    {
        // Counter-proof of the reading: an empty list would let every check above pass.
        var colours = TierColours();

        Assert.Equal(Enum.GetValues<ItemTier>().Order(), colours.Keys.Order());
        Assert.All(colours.Values, ofATier => Assert.True(ofATier.Count >= 1));
        Assert.Contains(new HudColor(64, 112, 190), colours[ItemTier.Rare]);
        Assert.Contains(new HudColor(150, 20, 30), colours[ItemTier.Vampiric]);
    }

    // Review of PR #834: the shadow was drawn as one joined line "[F] Take ...", the key and the text as two pieces. A
    // joined line has a gap between the key and the text, two pieces have none - the shadow of the text stood off twice
    // as far as that of the key. Here every glyph is placed as the game's font places it.
    [Theory]
    [InlineData("[F] ", "Take Rifle (Rare)", 854, 480)]
    [InlineData("[F] ", "Take Leech (Vampiric)", 1280, 720)]
    [InlineData("[T] ", "Travel", 1920, 1080)]
    [InlineData("", "Locked - needs a key", 854, 480)]
    public void The_shadow_of_every_glyph_stands_one_font_pixel_below_and_right_of_it(string key, string text, int width, int height)
    {
        var font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));
        var line = HudTextLines.Of(HudText.InteractionPrompt, height);
        var scale = PixelFont.ScaleFor(line.FontSize);

        var parts = InteractionPromptLook.Parts(key, text, InteractionPromptLook.Text, width, line, (piece, size) => font.Width(piece, PixelFont.ScaleFor(size)));

        List<(int X, int Y)> Glyphs(Func<PromptPart, bool> which) =>
            [.. parts.Where(which).SelectMany(part => font.Layout(part.Text).Select(glyph => (part.X + (glyph.X * scale), part.Y)))];
        var shadows = Glyphs(part => part.Colour == InteractionPromptLook.Shadow);
        var glyphs = Glyphs(part => part.Colour != InteractionPromptLook.Shadow);
        Assert.Equal((key + text).Count(character => character != ' '), glyphs.Count);
        Assert.Equal(glyphs.Select(glyph => (glyph.X + scale, glyph.Y + scale)), shadows);

        // The shadows lie under the pieces: all of them are drawn first.
        var firstPiece = parts.TakeWhile(part => part.Colour == InteractionPromptLook.Shadow).Count();
        Assert.All(parts.Skip(firstPiece), part => Assert.NotEqual(InteractionPromptLook.Shadow, part.Colour));
        Assert.DoesNotContain(parts, part => part.Text.Length == 0);
    }

    [Theory]
    [InlineData(true, "Take Rifle (Rare)")]
    [InlineData(false, "Locked - needs a key")]
    public void The_pieces_of_an_offer_are_centred_with_the_key_only_if_f_would_do_something(bool possible, string text)
    {
        var line = new HudTextLine(300, 22);
        var offer = new InteractionOffer(text, possible, ItemTier.Rare);

        var parts = InteractionPromptLook.Parts(offer, 854, line, (piece, _) => piece.Length * 10);

        var pieces = parts.Where(part => part.Colour != InteractionPromptLook.Shadow).ToList();
        var key = possible ? InteractionPromptLook.InteractKey : string.Empty;
        var left = (854 - ((key.Length + text.Length) * 10)) / 2;
        PromptPart[] expected = possible
            ? [new(key, left, 300, InteractionPromptLook.Key), new(text, left + (key.Length * 10), 300, InteractionPromptLook.Text)]
            : [new(text, left, 300, InteractionPromptLook.NotPossible)];
        Assert.Equal(expected, pieces);
        Assert.Equal(pieces.Count * 2, parts.Count);
    }

    // How light a colour looks, 0 to 255 (Rec. 601).
    private static float Brightness(HudColor colour) => 0.299f * colour.R + 0.587f * colour.G + 0.114f * colour.B;

    // The body colours of each tier in the main palette ("body", and "body_hell" of the pulsing Vampiric one): what
    // chests, frames and the shimmer of loot are coloured with.
    private static Dictionary<ItemTier, List<HudColor>> TierColours()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(RepositoryFiles.Find("assets/palette/hauptpalette.json")));
        return json.RootElement.GetProperty("stufenfarben").EnumerateArray().ToDictionary(
            entry => Enum.Parse<ItemTier>(entry.GetProperty("stufe").GetString()!),
            entry => entry.EnumerateObject()
                .Where(property => property.Name.StartsWith("body", StringComparison.Ordinal))
                .Select(property => Colour(property.Value))
                .ToList());
    }

    // The steps of the ramp called name, from the ground or the accent ramps of the main palette.
    private static HashSet<HudColor> Ramp(string name)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(RepositoryFiles.Find("assets/palette/hauptpalette.json")));
        var ramp = json.RootElement.GetProperty("grund").EnumerateArray()
            .Concat(json.RootElement.GetProperty("akzent").EnumerateArray())
            .Single(entry => entry.GetProperty("name").GetString() == name)
            .GetProperty("farben").EnumerateArray()
            .Select(Colour)
            .ToHashSet();
        Assert.True(ramp.Count >= 4, $"The ramp {name} has {ramp.Count} steps.");
        return ramp;
    }

    private static HudColor Colour(JsonElement channels)
    {
        var values = channels.EnumerateArray().Select(channel => (byte)channel.GetInt32()).ToArray();
        return new HudColor(values[0], values[1], values[2]);
    }
}
