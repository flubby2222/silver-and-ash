using System.Globalization;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The crit damage a player reads (issue #1551): "Critical" on the card of a ranged weapon and "Crit damage" on the map
/// page follow the player's chosen boons and Hunter's Eye, as a real head hit does.
/// </summary>
public class CritDisplayTests
{
    private static readonly Balance Default = Balance.Default;

    /// <summary>Every level up offers the whole pool, so a test can choose any boon.</summary>
    private static readonly Balance OfferAll = Default with
    {
        Boons = Default.Boons with { Offered = Enum.GetValues<Boon>().Length },
    };

    private static GameWorld World(int boons, bool eye)
    {
        var world = new GameWorld(LevelParser.Parse("P"), balance: OfferAll);
        var player = world.Player;
        for (var i = 0; i < boons; i++)
        {
            player.AddExperience(player.ExperienceToNextLevel - player.Experience, []);
            Assert.True(player.Choose(Boon.CritDamage, []));
        }

        if (eye)
        {
            player.Take(ItemKind.HuntersEye);
        }

        return world;
    }

    private static float Crit(int boons, bool eye) =>
        Default.Player.CritDamage + (boons * Default.Boons.CritDamage) + (eye ? Default.Items.HuntersEyeCritDamage : 0f);

    private static IReadOnlyList<SheetLine> Card(GameWorld world, WeaponKind kind) =>
        GearCards.Of(world, world.Player, Equipment.Of(kind)).Values;

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    [Theory]
    [InlineData(WeaponKind.Pistol, 3, false)]
    [InlineData(WeaponKind.Pistol, 0, true)]
    [InlineData(WeaponKind.Pistol, 3, true)]
    [InlineData(WeaponKind.Blunderbuss, 3, false)]
    [InlineData(WeaponKind.Blunderbuss, 0, true)]
    [InlineData(WeaponKind.Blunderbuss, 3, true)]
    public void The_card_of_a_ranged_weapon_shows_the_players_head_hit(WeaponKind kind, int boons, bool eye)
    {
        var world = World(boons, eye);
        var values = world.Balance.Ranged(kind);
        var head = (int)MathF.Round(values.Damage * Crit(boons, eye), MidpointRounding.AwayFromZero);
        var expected = values.Pellets > 1 ? Text($"{head} x {values.Pellets}") : Text($"{head}");

        Assert.Equal(expected, Card(world, kind).Single(line => line.Label == "Critical").Value);
        Assert.True(
            head > (int)MathF.Round(values.Damage * Crit(0, eye: false), MidpointRounding.AwayFromZero),
            "Boons and eye add nothing - the test would prove nothing.");
    }

    [Theory]
    [InlineData(WeaponKind.SilverBlade)]
    [InlineData(WeaponKind.Club)]
    [InlineData(WeaponKind.HuntersAxe)]
    [InlineData(WeaponKind.Whip)]
    public void The_card_of_a_melee_weapon_has_no_critical_line(WeaponKind kind)
    {
        var world = World(boons: 3, eye: true);

        Assert.DoesNotContain(Card(world, kind), line => line.Label == "Critical");
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(0, true)]
    [InlineData(3, true)]
    public void The_map_page_shows_the_players_crit_damage(int boons, bool eye)
    {
        var world = World(boons, eye);

        var line = CharacterSheet.Stats(world, world.Player).Single(line => line.Label == "Crit damage");

        Assert.Equal(Text($"{Crit(boons, eye) * 100f:0.#} %"), line.Value);
    }
}
