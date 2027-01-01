namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// What one attack of a player killed (issue #1015): one melee swing, one whip crack, or one shot with all its pellets
/// and knives. Killing two or more enemies with it gives more experience (<see cref="MultiKillRules"/>) - all of the
/// group, the first death too. Every attack has its own tally; what dies later, of a Cleansing Flame, belongs to none.
/// A combo gives a bonus as well (issue #1593, <see cref="HandCombo"/>): the two are not added, the higher one counts.
/// <para>
/// The experience is paid with each death, at the rate the group has reached by then: what is due for the whole group
/// (the sum of its base experience times the bonus, rounded half away from zero) minus what was paid already. So the
/// first death pays as it always did, every further one adds its own experience plus the bonus on the whole group, and
/// the group's total is rounded once - no matter over how many ticks its members die (the knives of one throw land one
/// after the other). The experience boon is counted on each payment, as on every kill.
/// </para>
/// </summary>
internal sealed class AttackKills
{
    private long _baseExperience;
    private int _paid;
    private int _announced;

    /// <summary>How many enemies this attack has killed so far.</summary>
    public int Count { get; private set; }

    /// <summary>The share on top from the combo of its player (0.25 = +25 %); 0 before the attack hit an enemy.</summary>
    public float ComboBonus { get; private set; }

    /// <summary>The share of damage on top from the combo (issue #1797, 0.1 = +10 %), the same for every hit of the attack.</summary>
    public float ComboDamage { get; private set; }

    /// <summary>True once the attack has hit an enemy and got its bonus from the combo: it counts only once.</summary>
    public bool HasComboBonus { get; private set; }

    /// <summary>
    /// The attack hit its first enemy: every death it causes gives at least <paramref name="bonus"/> experience on top,
    /// and every further hit of it does <paramref name="damage"/> more damage.
    /// </summary>
    public void SetComboBonus(float bonus, float damage)
    {
        ComboBonus = bonus;
        ComboDamage = damage;
        HasComboBonus = true;
    }

    /// <summary>
    /// One more enemy worth <paramref name="experience"/> fell to this attack. Returns the experience to pay now.
    /// </summary>
    public int Add(int experience, ExperienceBalance values)
    {
        Count++;
        _baseExperience += experience;
        var bonus = Math.Max(MultiKillRules.Bonus(Count, values), ComboBonus);
        var due = (int)Math.Round(_baseExperience * (1.0 + bonus), MidpointRounding.AwayFromZero);
        var now = Math.Max(0, due - _paid);
        _paid += now;
        return now;
    }

    /// <summary>
    /// True if the group has grown since it was last asked - then <paramref name="kills"/> is its size, to be told to the
    /// player once.
    /// </summary>
    public bool TakeNews(out int kills)
    {
        kills = Count;
        if (Count == _announced)
        {
            return false;
        }

        _announced = Count;
        return true;
    }
}

/// <summary>The bonus of a multi-kill (issue #1015) by the number of enemies one attack killed.</summary>
public static class MultiKillRules
{
    /// <summary>
    /// The share of experience on top for <paramref name="kills"/> enemies (0.25 = +25 %): none for one, one value for
    /// two, one for three and four, one from five on.
    /// </summary>
    public static float Bonus(int kills, ExperienceBalance values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return kills switch
        {
            < 2 => 0f,
            2 => values.DoubleKillBonus,
            < 5 => values.TripleKillBonus,
            _ => values.MultiKillBonus,
        };
    }
}
