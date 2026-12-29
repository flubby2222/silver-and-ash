namespace SilverAndAsh.BotRun;

/// <summary>
/// The random halls of mode "furnished" (issue #1509): a walled square of 6 to 12 cells, some of them with props, a
/// player 'P' and the start of the enemy 'E'. The same seed gives the same hall. It is the generator of the test
/// <c>In_random_halls_every_enemy_comes_through</c> (tests/.../World/PropRoomWaysTests.cs), so a seed named there or
/// in a pull request is the same hall here.
/// </summary>
internal static class FurnishedHalls
{
    /// <summary>The share of cells with a prop when no density is given: drawn per hall between these two.</summary>
    public const double LeastShare = 0.03;

    public const double MostShare = 0.12;

    // The props of paket 1 (issue #1443), in this order: one more would turn the hall of every seed named so far into another one.
    private const string Symbols = "bpctseuk";

    /// <summary>The hall of <paramref name="seed"/> as a level text; <paramref name="density"/> replaces the drawn share.</summary>
    public static string Hall(int seed, double? density = null)
    {
        var random = new Random(seed);
        var size = 6 + random.Next(7);

        // Drawn even when a density is given, so the size of the hall of a seed stays as it is without one.
        var drawn = LeastShare + (random.NextDouble() * (MostShare - LeastShare));
        var share = density ?? drawn;
        var rows = Enumerable.Range(0, size + 2)
            .Select(z => Enumerable.Range(0, size + 2)
                .Select(x => x == 0 || z == 0 || x > size || z > size ? '#'
                    : random.NextDouble() < share ? Symbols[random.Next(Symbols.Length)] : '.')
                .ToArray())
            .ToArray();
        (int X, int Z) Cell() => (1 + random.Next(size), 1 + random.Next(size));

        var player = Cell();
        var enemy = Cell();
        while (enemy == player)
        {
            enemy = Cell();
        }

        rows[player.Z][player.X] = 'P';
        rows[enemy.Z][enemy.X] = 'E';
        return string.Join('\n', rows.Select(row => new string(row)));
    }
}
