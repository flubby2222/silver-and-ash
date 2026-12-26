using System.Globalization;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.BotRun;

/// <summary>
/// What the kills of a run gave (issue #1593), without the experience boon: <paramref name="Base"/> for the kills alone,
/// <paramref name="MultiKill"/> on top if only the multi-kill bonus counted (issue #1015), <paramref name="Combo"/> on top
/// of both because of the combo. <paramref name="KillsAtTier"/>: the kills with tier 0, 1, 2 and 3.
/// </summary>
internal sealed record KillExperience(double Base, double MultiKill, double Combo, int LongestCombo, (int None, int First, int Second, int Third) KillsAtTier)
{
    /// <summary>Two runs together.</summary>
    public KillExperience With(KillExperience other) => new(
        Base + other.Base, MultiKill + other.MultiKill, Combo + other.Combo, Math.Max(LongestCombo, other.LongestCombo),
        (KillsAtTier.None + other.KillsAtTier.None, KillsAtTier.First + other.KillsAtTier.First,
            KillsAtTier.Second + other.KillsAtTier.Second, KillsAtTier.Third + other.KillsAtTier.Third));

    public string Text() => string.Create(CultureInfo.InvariantCulture,
        $"experience of kills {Base:0} +{MultiKill:0} multi-kill +{Combo:0} combo ({Percent:+0.0;-0.0;0.0}% by the combo) | kills at tier 0/1/2/3: {KillsAtTier.None}/{KillsAtTier.First}/{KillsAtTier.Second}/{KillsAtTier.Third} | longest combo {LongestCombo}");

    private double Percent => Base + MultiKill == 0 ? 0 : 100 * Combo / (Base + MultiKill);
}

/// <summary>
/// Reads the kills of one player out of the events of every tick. The deaths of an attack come right before the event
/// that names its bonus; that event counts the whole attack, so the log looks back at the last deaths. Knives of one throw
/// that kill in different ticks are the exception: the later one counts only what died in its own tick.
/// </summary>
internal sealed class KillLog(Balance balance)
{
    public KillExperience Result { get; private set; } = new(0, 0, 0, 0, default);

    /// <summary>One tick: its events, and the tier of the combo after it.</summary>
    public void Add(IReadOnlyList<GameEvent> events, int tier)
    {
        var deaths = new List<int>();
        foreach (var gameEvent in events)
        {
            switch (gameEvent)
            {
                case ComboCounted counted:
                    Result = Result with { LongestCombo = Math.Max(Result.LongestCombo, counted.Hits) };
                    break;
                case MultiKill multi:
                    var group = Last(deaths, multi.Kills);
                    Result = Result with { MultiKill = Result.MultiKill + (group * multi.Bonus) };
                    break;
                case ComboKill combo:
                    var beaten = Last(deaths, combo.Kills);
                    var multiKill = MultiKillRules.Bonus(combo.Kills, balance.Experience);
                    Result = Result with
                    {
                        MultiKill = Result.MultiKill + (beaten * multiKill),
                        Combo = Result.Combo + (beaten * (combo.Bonus - multiKill)),
                    };
                    break;
                default:
                    if (ExperienceOf(gameEvent) is { } experience)
                    {
                        deaths.Add(experience);
                        Result = Result with { Base = Result.Base + experience, KillsAtTier = OneMore(Result.KillsAtTier, tier) };
                    }

                    break;
            }
        }
    }

    private static int Last(List<int> deaths, int count) => deaths.TakeLast(count).Sum();

    private int? ExperienceOf(GameEvent gameEvent) => gameEvent switch
    {
        GhoulDied => balance.Experience.Ghoul,
        BatDied => balance.Experience.Bat,
        CryptWardenDied => balance.Experience.CryptWarden,
        CrossbowSkeletonDied => balance.Experience.CrossbowSkeleton,
        _ => null,
    };

    private static (int None, int First, int Second, int Third) OneMore((int None, int First, int Second, int Third) kills, int tier) => tier switch
    {
        0 => kills with { None = kills.None + 1 },
        1 => kills with { First = kills.First + 1 },
        2 => kills with { Second = kills.Second + 1 },
        _ => kills with { Third = kills.Third + 1 },
    };
}
