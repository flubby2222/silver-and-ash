using System.Globalization;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The effect lines of the items follow balance.json (issue #1178): the numbers are worked out from the balancing
/// values, not written into the text. Every test changes a value from <see cref="Balance.Default"/> and expects the
/// line to show the new number.
/// </summary>
public class ItemEffectLineTests
{
    private static readonly ItemsBalance Standard = Balance.Default.Items;

    /// <summary>An item, the standard values with the item's value changed, and the line that must follow.</summary>
    public static TheoryData<ItemKind, ItemsBalance, string> ChangedValues() => new()
    {
        { ItemKind.HuntersBoots, Standard with { HuntersBootsSpeed = Standard.HuntersBootsSpeed + 0.07f }, $"You run {Text((Standard.HuntersBootsSpeed + 0.07f) * 100)}% faster." },
        { ItemKind.IronFlask, Standard with { IronFlaskHeal = Standard.IronFlaskHeal + 0.2f }, $"Blood vials heal {Text((Standard.IronFlaskHeal + 0.2f) * 100)}% more." },
        { ItemKind.SilverRosary, Standard with { SilverRosaryHeal = Standard.SilverRosaryHeal + 4 }, $"Every kill heals {Standard.SilverRosaryHeal + 4}." },
        { ItemKind.QuickdrawHolster, Standard with { QuickdrawHolsterReload = Standard.QuickdrawHolsterReload + 0.1f }, $"Ranged weapons reload {Text((Standard.QuickdrawHolsterReload + 0.1f) * 100)}% faster." },
        { ItemKind.HuntersEye, Standard with { HuntersEyeCritDamage = Standard.HuntersEyeCritDamage + 0.25f }, $"Headshots gain +{Text((Standard.HuntersEyeCritDamage + 0.25f) * 100)}% crit damage." },
        { ItemKind.Leech, Standard with { Leech = new() { Share = Standard.Leech.Share + 0.03f } }, $"{Text((Standard.Leech.Share + 0.03f) * 100)}% of the damage you deal heals you." },
        { ItemKind.AshenHeart, Standard with { AshenHeartHealth = Standard.AshenHeartHealth + 15 }, $"Once: instead of dying, go on with {Standard.AshenHeartHealth + 15} health. Then it breaks." },
    };

    [Theory]
    [MemberData(nameof(ChangedValues))]
    public void The_effect_line_shows_the_changed_value(ItemKind kind, ItemsBalance changed, string expected)
    {
        Assert.Equal(expected, Items.Info(kind, changed).Effect);
        Assert.NotEqual(Items.Info(kind, Standard).Effect, Items.Info(kind, changed).Effect);
    }

    [Theory]
    [MemberData(nameof(ChangedValues))]
    public void The_equipment_card_shows_the_changed_value(ItemKind kind, ItemsBalance changed, string expected)
    {
        Assert.Equal(expected, EquipmentCardText.Effect(Equipment.Of(kind), changed));
    }

    [Fact]
    public void Blade_Parry_has_no_number_and_stays_the_same()
    {
        var changed = Standard with { HuntersBootsSpeed = 0.9f };

        Assert.Equal(Items.Info(ItemKind.BladeParry, Standard).Effect, Items.Info(ItemKind.BladeParry, changed).Effect);
    }

    [Fact]
    public void The_item_BladeParry_is_shown_as_Parry_Shield()
    {
        Assert.Equal("Parry Shield", Items.Info(ItemKind.BladeParry, Standard).Name);
    }

    [Fact]
    public void Without_values_the_standard_balancing_is_used()
    {
        Assert.All(Enum.GetValues<ItemKind>(), kind => Assert.Equal(Items.Info(kind, Standard).Effect, Items.Info(kind).Effect));
    }

    [Fact]
    public void A_share_with_a_fraction_keeps_it()
    {
        var changed = Standard with { IronFlaskHeal = 0.125f };

        Assert.Equal("Blood vials heal 12.5% more.", Items.Info(ItemKind.IronFlask, changed).Effect);
    }

    private static string Text(float percent) => percent.ToString("0.#", CultureInfo.InvariantCulture);
}
