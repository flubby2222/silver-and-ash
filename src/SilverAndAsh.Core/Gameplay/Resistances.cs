namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// What is left of a state on one kind of enemy (issue #1036): the share of its time and of its strength, each 0 to 1.
/// Nothing left of either and the state does not act.
/// </summary>
internal readonly record struct Resisted(float Time, float Strength)
{
    /// <summary>True if the state acts on the enemy at all.</summary>
    public bool Acts => Time > 0f && Strength > 0f;
}

/// <summary>
/// The one place that reads the table of resistances (issue #1036, <see cref="ResistancesBalance"/>): which row belongs to
/// an enemy, and what that row leaves of each state. A new kind of enemy is one more row, a new state one more column.
/// </summary>
internal static class Resistances
{
    // The kind of enemy together with its class, as in WeightClasses: that tells the variant ghoul from the ordinary one.
    private static readonly IReadOnlyDictionary<(Type Kind, EnemyClass Class), Func<ResistancesBalance, ResistanceBalance>> Rows =
        new Dictionary<(Type Kind, EnemyClass Class), Func<ResistancesBalance, ResistanceBalance>>
        {
            [(typeof(Ghoul), EnemyClass.Normal)] = values => values.Ghoul,
            [(typeof(Ghoul), EnemyClass.Elite)] = values => values.VariantGhoul,
            [(typeof(Bat), EnemyClass.Normal)] = values => values.Bat,
            [(typeof(CrossbowSkeleton), EnemyClass.Elite)] = values => values.CrossbowSkeleton,
            [(typeof(CryptWarden), EnemyClass.ElitePlus)] = values => values.CryptWarden,
            [(typeof(Gorm), EnemyClass.Boss)] = values => values.Gorm,
        };

    // The states that go on an enemy (StatusKind): a flame, a mark and the leech are all or nothing, a stun is shortened,
    // a grave chill weakened. The stagger is no StatusKind; the world reads ResistanceBalance.Stagger of the row itself.
    private static readonly IReadOnlyDictionary<StatusKind, Func<ResistanceBalance, Resisted>> Columns =
        new Dictionary<StatusKind, Func<ResistanceBalance, Resisted>>
        {
            [StatusKind.Marked] = row => AllOrNothing(row.Marked),
            [StatusKind.CleansingFlame] = row => AllOrNothing(row.CleansingFlame),
            [StatusKind.GraveChill] = row => new(Time: 1f, Strength: row.GraveChill),
            [StatusKind.Stun] = row => new(Time: row.Stun, Strength: 1f),
            [StatusKind.Leech] = row => AllOrNothing(row.Leech),
        };

    /// <summary>The row of <paramref name="enemy"/>. An enemy without a row is a mistake in the table and says so.</summary>
    public static ResistanceBalance Of(IEnemy enemy, ResistancesBalance values)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        ArgumentNullException.ThrowIfNull(values);
        return Rows.TryGetValue((enemy.GetType(), enemy.Class), out var row)
            ? row(values)
            : throw new InvalidOperationException($"{enemy.GetType().Name} ({enemy.Class}) has no resistances - add a row to {nameof(Resistances)}.");
    }

    /// <summary>What is left of a state of <paramref name="kind"/> on <paramref name="enemy"/>.</summary>
    public static Resisted To(IEnemy enemy, StatusKind kind, ResistancesBalance values) => Columns[kind](Of(enemy, values));

    private static Resisted AllOrNothing(bool acts) => acts ? new(1f, 1f) : new(0f, 0f);
}
