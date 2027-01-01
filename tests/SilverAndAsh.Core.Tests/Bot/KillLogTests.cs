using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Bot;

/// <summary>The fight bot with both hands (issue #1593) and what it says about the experience of its kills.</summary>
public class KillLogTests
{
    private static readonly ExperienceBalance Experience = Balance.Default.Experience;
    // The experience the combo gives where it is switched to that (issue #1797: as shipped it gives damage).
    private static readonly ComboBalance Combo = Balance.Default.Combo with { BonusIsDamage = false };

    [Fact]
    public void Every_bonus_is_counted_for_the_kills_of_its_attack_only()
    {
        var log = new KillLog(Balance.Default);

        log.Add([new BatDied(1)], 0);
        log.Add([new GhoulDied(2), new BatDied(3), new BatDied(4), new MultiKill(0, 2, Experience.DoubleKillBonus)], 0);
        log.Add([new ComboCounted(0, 5, WeaponHand.Melee), new CryptWardenDied(5), new ComboKill(0, 1, Combo.FirstTierBonus)], 1);

        // The multi-kill is two bats of the second tick; the ghoul died of something else.
        Assert.Equal((3 * Experience.Bat) + Experience.Ghoul + Experience.CryptWarden, log.Result.Base);
        Assert.Equal(2 * Experience.Bat * Experience.DoubleKillBonus, log.Result.MultiKill, 3);
        Assert.Equal(Experience.CryptWarden * Combo.FirstTierBonus, log.Result.Combo, 3);
        Assert.Equal((4, 1, 0, 0), log.Result.KillsAtTier);
        Assert.Equal(5, log.Result.LongestCombo);
    }

    [Fact]
    public void A_combo_kill_of_two_counts_as_combo_only_what_it_gives_above_the_multi_kill()
    {
        var log = new KillLog(Balance.Default);

        log.Add([new BatDied(1), new BatDied(2), new ComboKill(0, 2, Combo.SecondTierBonus)], 2);

        Assert.Equal(2 * Experience.Bat * Experience.DoubleKillBonus, log.Result.MultiKill, 3);
        Assert.Equal(2 * Experience.Bat * (Combo.SecondTierBonus - Experience.DoubleKillBonus), log.Result.Combo, 3);
    }

    // A real run: the bot changes hands, so its combo gets to the first tier; without the switch the line stays as it was.
    [Fact]
    public void With_both_hands_the_bot_reaches_the_first_tier()
    {
        var zero = new LevelZero(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));

        var balance = Balance.Default with { Combo = Combo };

        var both = new FightMode { Balance = balance, BothHands = true }.Fight(zero, 1, WeaponKind.SilverBlade, new Report());
        var one = new FightMode { Balance = balance }.Fight(zero, 1, WeaponKind.SilverBlade, new Report());

        Assert.NotNull(both.Experience);
        Assert.True(both.Experience.LongestCombo >= Combo.FirstTierHits, both.Line());
        Assert.True(both.Experience.Combo > 0, both.Line());
        Assert.Contains("longest combo", both.Line());
        Assert.Null(one.Experience);
        Assert.DoesNotContain("combo", one.Line());
    }

    [Fact]
    public void As_shipped_the_bot_reaches_the_first_tier_and_gets_no_experience_for_it()
    {
        var zero = new LevelZero(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));

        var both = new FightMode { Balance = Balance.Default, BothHands = true }.Fight(zero, 1, WeaponKind.SilverBlade, new Report());

        Assert.NotNull(both.Experience);
        Assert.True(both.Experience.LongestCombo >= Balance.Default.Combo.FirstTierHits, both.Line());
        Assert.Equal(0, both.Experience.Combo);
    }
}
