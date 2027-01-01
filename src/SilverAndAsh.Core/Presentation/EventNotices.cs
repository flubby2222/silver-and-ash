using System.Globalization;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The messages over the crosshair about what has just happened to one player (issues #1015, #1017): the bonus a kill
/// brought - that of a multi-kill or that of the combo, whichever counted -, a level up, and, where the combo gives more
/// damage (issue #1797), the tier it has just reached: each on a line of its own (<see cref="HudTextLines"/>), because one
/// attack can bring all of them. A new message of a kind replaces the old one at once. What a player can do - reload, open, take - stays under the crosshair. Counted in
/// ticks, so it stands still with the world; the game only draws the texts.
/// </summary>
/// <param name="playerId">The player whose screen this is; the events of other players are ignored.</param>
public sealed class EventNotices(int playerId)
{
    /// <summary>How long the bonus of a kill stays.</summary>
    public const float KillSeconds = 1.2f;

    /// <summary>How long a level up stays - a little longer, as it is the rarer news.</summary>
    public const float LevelUpSeconds = 1.8f;

    /// <summary>How many ticks each step of the bonus's entrance lasts.</summary>
    public const int PopTicksPerStep = 4;

    /// <summary>What a level up says.</summary>
    public const string LevelUpText = "Level up!";

    private readonly int _killShown = SimulationClock.SecondsToTicks(KillSeconds);
    private readonly int _levelUpShown = SimulationClock.SecondsToTicks(LevelUpSeconds);
    private string? _kill;
    private int _killTicksLeft;
    private int _levelUpTicksLeft;
    private string? _combo;
    private int _comboTicksLeft;

    /// <summary>The bonus of a kill to show now, or null.</summary>
    public string? Kill => _killTicksLeft > 0 ? _kill : null;

    /// <summary>
    /// How many steps the bonus is shown enlarged right now (<see cref="HudTextLines.KillNoticeAt"/>): it appears
    /// large and settles to 0 within a few ticks.
    /// </summary>
    public int KillPopStep =>
        Kill is null ? 0 : Math.Max(0, HudTextLines.KillPopSteps - ((_killShown - _killTicksLeft) / PopTicksPerStep));

    /// <summary>The level up to show now, or null.</summary>
    public string? LevelUp => _levelUpTicksLeft > 0 ? LevelUpText : null;

    /// <summary>
    /// The damage the combo gives from now on, to show now, or null (issue #1797). It comes with the tier, not with a kill
    /// - reached, or fallen to with the Red Thread (issue #1830) -, stays as long as the bonus of a kill and goes when the
    /// combo ends.
    /// </summary>
    public string? Combo => _comboTicksLeft > 0 ? _combo : null;

    /// <summary>Takes up <paramref name="gameEvent"/> if it is news of this player.</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case MultiKill kill when kill.PlayerId == playerId:
                ShowKill(TextFor(kill.Kills, kill.Bonus));
                break;
            case ComboKill kill when kill.PlayerId == playerId:
                ShowKill(ComboTextFor(kill.Bonus));
                break;
            case LevelUp up when up.PlayerId == playerId:
                _levelUpTicksLeft = _levelUpShown;
                break;
            case ComboTierReached reached when reached.PlayerId == playerId && reached.Damage > 0f:
                ShowCombo(ComboDamageTextFor(reached.Damage));
                break;
            case ComboTierLost lost when lost.PlayerId == playerId && lost.Damage > 0f:
                ShowCombo(ComboFallTextFor(lost.Damage));
                break;
            case ComboEnded ended when ended.PlayerId == playerId:
                _comboTicksLeft = 0;
                break;
        }
    }

    /// <summary>One simulation tick goes by.</summary>
    public void Tick()
    {
        _killTicksLeft = Math.Max(0, _killTicksLeft - 1);
        _levelUpTicksLeft = Math.Max(0, _levelUpTicksLeft - 1);
        _comboTicksLeft = Math.Max(0, _comboTicksLeft - 1);
    }

    /// <summary>
    /// The message for <paramref name="kills"/> enemies killed with one attack and <paramref name="bonus"/> experience on
    /// top (0.25 = 25 %), e.g. "Double kill +25% XP".
    /// </summary>
    public static string TextFor(int kills, float bonus) => $"{NameOf(kills)} +{Percent(bonus)}% XP";

    /// <summary>The message for a kill the combo gives <paramref name="bonus"/> more experience for, e.g. "Combo XP +25%".</summary>
    public static string ComboTextFor(float bonus) => $"Combo XP +{Percent(bonus)}%";

    /// <summary>The message for a tier that makes every hit do <paramref name="damage"/> more, e.g. "Combo damage +10%".</summary>
    public static string ComboDamageTextFor(float damage) => $"Combo damage +{Percent(damage)}%";

    /// <summary>
    /// The message for a combo the Red Thread kept, now at a tier that makes every hit do <paramref name="damage"/> more,
    /// e.g. "Combo damage drops to +10%".
    /// </summary>
    public static string ComboFallTextFor(float damage) => $"Combo damage drops to +{Percent(damage)}%";

    private void ShowCombo(string text)
    {
        _combo = text;
        _comboTicksLeft = _killShown;
    }

    private void ShowKill(string text)
    {
        _kill = text;
        _killTicksLeft = _killShown;
    }

    private static string Percent(float bonus) =>
        ((int)MathF.Round(bonus * 100f, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture);

    private static string NameOf(int kills) => kills switch
    {
        < 2 => throw new ArgumentOutOfRangeException(nameof(kills), kills, "One kill is no multi-kill."),
        2 => "Double kill",
        3 => "Triple kill",
        4 => "4 kills",
        _ => "Multikill",
    };
}
