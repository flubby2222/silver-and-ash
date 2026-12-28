namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// How heavy an enemy is for the blows it takes: it decides how long a charged blow staggers it (issue #1086) and how much
/// of a push it takes at most (issue #1087, <see cref="WeightBalance"/>). Not to be
/// confused with <see cref="EnemyClass"/>, which only says what its health bar looks like.
/// </summary>
public enum WeightClass
{
    /// <summary>A small foe: the ghoul, the bat.</summary>
    Light,

    /// <summary>A big foe: the variant ghoul, the crossbow skeleton, the crypt warden.</summary>
    Heavy,

    /// <summary>The boss: Gorm.</summary>
    Boss,
}

/// <summary>Which enemy has which <see cref="WeightClass"/> - one table; a new kind of enemy is one more row.</summary>
internal static class WeightClasses
{
    // The kind of enemy together with its class: that tells the variant ghoul from the ordinary one.
    private static readonly IReadOnlyDictionary<(Type Kind, EnemyClass Class), WeightClass> Table =
        new Dictionary<(Type Kind, EnemyClass Class), WeightClass>
        {
            [(typeof(Ghoul), EnemyClass.Normal)] = WeightClass.Light,
            [(typeof(Ghoul), EnemyClass.Elite)] = WeightClass.Heavy,
            [(typeof(Bat), EnemyClass.Normal)] = WeightClass.Light,
            [(typeof(CrossbowSkeleton), EnemyClass.Elite)] = WeightClass.Heavy,
            [(typeof(CryptWarden), EnemyClass.ElitePlus)] = WeightClass.Heavy,
            [(typeof(Gorm), EnemyClass.Boss)] = WeightClass.Boss,
        };

    /// <summary>The weight class of <paramref name="enemy"/>. An enemy without a row is a mistake in the table and says so.</summary>
    public static WeightClass Of(IEnemy enemy)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        return Table.TryGetValue((enemy.GetType(), enemy.Class), out var weight)
            ? weight
            : throw new InvalidOperationException($"{enemy.GetType().Name} ({enemy.Class}) has no weight class - add a row to {nameof(WeightClasses)}.");
    }
}
