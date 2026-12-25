using System.Globalization;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1580: every effect of a weapon has a colour of its own, apart from the colours of the item tiers, and a line
/// that says what it does, worked out from the balancing values.
/// </summary>
public class WeaponEffectLooksTests
{
    // The tier colours of issue #1556 (not merged when this was written); TierLooks holds them after the merge.
    private static readonly HudColor[] TierColoursOfIssue1556 =
        [new(96, 170, 104), new(40, 82, 170), new(174, 119, 209), new(234, 128, 38), new(175, 25, 35), new(225, 58, 48)];

    // Colour distance ΔE76 in CIELAB: 2 is just visible, two colours 30 apart are told apart at a glance.
    private const double LeastDistance = 30.0;

    // The contrast a small text asks for (WCAG 2, level AA).
    private const double LeastContrast = 4.5;

    [Fact]
    public void Every_effect_a_weapon_can_carry_has_one_look()
    {
        Assert.Equal(WeaponEffects.Choosable.Order(), WeaponEffectLooks.All.Select(look => look.Kind).Order());
        Assert.All(WeaponEffects.Choosable, effect => Assert.Equal(effect, WeaponEffectLooks.Of(effect).Kind));
    }

    [Fact]
    public void The_colours_keep_their_distance_from_every_tier_colour()
    {
        var tiers = TierLooks.Colours.Values.Append(TierLooks.VampiricBright).Concat(TierColoursOfIssue1556).ToArray();

        foreach (var look in WeaponEffectLooks.All)
        {
            Assert.All(tiers, tier => Assert.True(
                Distance(look.Colour, tier) >= LeastDistance, $"{look.Kind} {look.Colour} is {Distance(look.Colour, tier):0.0} from the tier colour {tier}."));
        }
    }

    [Fact]
    public void The_colours_keep_their_distance_from_each_other()
    {
        foreach (var look in WeaponEffectLooks.All)
        {
            Assert.All(WeaponEffectLooks.All.Where(other => other.Kind != look.Kind), other => Assert.True(
                Distance(look.Colour, other.Colour) >= LeastDistance, $"{look.Kind} is {Distance(look.Colour, other.Colour):0.0} from {other.Kind}."));
        }
    }

    [Fact]
    public void Dark_ink_reads_on_every_stripe()
    {
        Assert.All(WeaponEffectLooks.All, look => Assert.True(
            Contrast(look.Colour, WeaponEffectLooks.Ink) >= LeastContrast, $"{look.Kind}: {Contrast(look.Colour, WeaponEffectLooks.Ink):0.0}"));
    }

    [Fact]
    public void Each_line_says_the_numbers_of_the_balancing()
    {
        var values = Balance.Default.StatusEffects with
        {
            Marked = Balance.Default.StatusEffects.Marked with { Bonus = 0.5f, Seconds = 7f },
            CleansingFlame = Balance.Default.StatusEffects.CleansingFlame with { DamagePerSecond = 12f, Seconds = 3f },
            GraveChill = Balance.Default.StatusEffects.GraveChill with { Slow = 0.45f, Seconds = 2.5f },
            Stun = Balance.Default.StatusEffects.Stun with { Seconds = 0.7f },
            Leech = Balance.Default.StatusEffects.Leech with { Share = 0.075f },
        };

        string Line(StatusKind kind) => WeaponEffectLooks.Of(kind).Summary(values);

        Assert.Equal("Enemy takes 50% more damage for 7 s.", Line(StatusKind.Marked));
        Assert.Equal("Burns for 12 damage a second, 3 s.", Line(StatusKind.CleansingFlame));
        Assert.Equal("Slows by 45% for 2.5 s.", Line(StatusKind.GraveChill));
        Assert.Equal("Stuns for 0.7 s. Gorm only slows.", Line(StatusKind.Stun));
        Assert.Equal("Heals 7.5% of the damage dealt.", Line(StatusKind.Leech));
    }

    [Theory]
    [InlineData(0.15f, 1, "15% per hit")]
    [InlineData(0.125f, 1, "12.5% per hit")]
    [InlineData(0.2f, 9, "20% per pellet")]
    public void The_chance_is_told_in_percent_for_one_hit_or_one_pellet(float chance, int pellets, string text) =>
        Assert.Equal(text, WeaponEffectLooks.ChanceText(chance, pellets));

    private static double Distance(HudColor a, HudColor b)
    {
        var (l1, a1, b1) = Lab(a);
        var (l2, a2, b2) = Lab(b);
        return Math.Sqrt(((l1 - l2) * (l1 - l2)) + ((a1 - a2) * (a1 - a2)) + ((b1 - b2) * (b1 - b2)));
    }

    private static (double L, double A, double B) Lab(HudColor colour)
    {
        var (r, g, b) = (Linear(colour.R), Linear(colour.G), Linear(colour.B));
        static double F(double t) => t > 0.008856 ? Math.Cbrt(t) : (7.787 * t) + (16.0 / 116.0);
        var x = F(((0.4124 * r) + (0.3576 * g) + (0.1805 * b)) / 0.95047);
        var y = F((0.2126 * r) + (0.7152 * g) + (0.0722 * b));
        var z = F(((0.0193 * r) + (0.1192 * g) + (0.9505 * b)) / 1.08883);
        return ((116 * y) - 16, 500 * (x - y), 200 * (y - z));
    }

    private static double Contrast(HudColor a, HudColor b)
    {
        static double Luminance(HudColor c) => (0.2126 * Linear(c.R)) + (0.7152 * Linear(c.G)) + (0.0722 * Linear(c.B));
        var (x, y) = (Luminance(a), Luminance(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static double Linear(byte channel)
    {
        var share = channel / 255.0;
        return share <= 0.04045 ? share / 12.92 : Math.Pow((share + 0.055) / 1.055, 2.4);
    }
}
