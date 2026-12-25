namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// What one attack of a player killed (issue #1015): one melee swing, one whip crack, or one shot with all its pellets
/// and knives. Killing two or more enemies with it gives more experience (<see cref="MultiKillRules"/>) - all of the
/// group, the first death too. Every attack has its own tally; what dies later, of a Cleansing Flame, belongs to none.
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

    /// <summary>
    /// One more enemy worth <paramref name="experience"/> fell to this attack. Returns the experience to pay now.
    /// </summary>
    public int Add(int experience, ExperienceBalance values)
    {
        Count++;
        _baseExperience += experience;
        var due = (int)Math.Round(_baseExperience * (1.0 + MultiKillRules.Bonus(Count, values)), MidpointRounding.AwayFromZero);
        var now = Math.Max(0, due - _paid);
        _paid += now;
        return now;
    }

    /// <summary>
    /// True if the group has grown to two or more since it was last asked - then <paramref name="kills"/> is its size,
    /// to be told to the player once.
    /// </summary>
    public bool TakeNews(out int kills)
    {
        kills = Count;
        if (Count < 2 || Count == _announced)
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
