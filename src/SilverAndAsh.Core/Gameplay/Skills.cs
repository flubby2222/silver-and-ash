using System.Collections.Immutable;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// An active skill a player learns at an Ash Altar (issue #513). A further one is a further value here, its row in the
/// table of <see cref="Skills"/> and its values under <c>skills.&lt;name&gt;</c> (<see cref="SkillsBalance"/>).
/// </summary>
public enum SkillKind
{
    /// <summary>A ring of ash around the player that hurts the enemies and pushes them back.</summary>
    AshNova,
}

/// <summary>One row of the table of skills.</summary>
/// <param name="Kind">Which skill.</param>
/// <param name="Name">Its name as a player reads it.</param>
/// <param name="Cooldown">How long it waits after a use, in seconds.</param>
/// <param name="Cast">What it does in the world, for the player who set it off.</param>
internal sealed record SkillRow(SkillKind Kind, string Name, Func<SkillsBalance, float> Cooldown, Action<GameWorld, Player> Cast);

/// <summary>The table of the skills that are built.</summary>
public static class Skills
{
    private static readonly ImmutableArray<SkillRow> Rows =
    [
        new(SkillKind.AshNova, "Ash Nova", balance => balance.AshNova.Cooldown, (world, player) => world.CastAshNova(player)),
    ];

    /// <summary>Every skill that is built.</summary>
    public static ImmutableArray<SkillKind> Kinds { get; } = [.. Rows.Select(row => row.Kind)];

    /// <summary>The name of <paramref name="kind"/> as a player reads it.</summary>
    public static string NameOf(SkillKind kind) => Of(kind).Name;

    internal static SkillRow Of(SkillKind kind) => Rows.Single(row => row.Kind == kind);

    // What an altar offers: `count` different skills of the pool (all of them if there are fewer), in the order drawn.
    internal static ImmutableArray<SkillKind> Draw(IReadOnlyList<SkillKind> pool, int count, Random random)
    {
        var left = pool.ToList();
        var offer = ImmutableArray.CreateBuilder<SkillKind>();
        while (left.Count > 0 && offer.Count < count)
        {
            var index = random.Next(left.Count);
            offer.Add(left[index]);
            left.RemoveAt(index);
        }

        return offer.ToImmutable();
    }
}
