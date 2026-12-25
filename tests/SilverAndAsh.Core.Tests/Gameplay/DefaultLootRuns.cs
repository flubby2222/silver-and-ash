using System.Collections.Frozen;
using SilverAndAsh.Core.Balancing;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The played levels 0 of the seeds 1 .. <see cref="Seeds"/> with the standard balancing values, computed once for all
/// loot tests that ask (issue #1620): every seed builds its level, the world plays its loot rules as the loot report does
/// (<see cref="LootReport.Measure"/> on a new run - what <see cref="LootReport.Run"/> does for each seed). Only copies of
/// what the tests read are kept, no world, and every list and table in them is read-only (issue #1161): no test can change
/// what another one gets, whatever order the tests run in. A test that is about computing twice (the same seeds give the
/// same loot) computes its second time itself.
/// </summary>
internal static class DefaultLootRuns
{
    public const int Seeds = 200;

    public sealed record PlayedChest(ChestPlan Plan);

    /// <summary>What a test reads of the world after the run: its chests.</summary>
    public sealed record PlayedWorld(IReadOnlyList<PlayedChest> Chests);

    public sealed record Played(PlayedWorld World, LootRun Run);

    private static readonly Lazy<Played[]> All = new(() =>
    {
        var levelZero = new LevelZero(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));
        return Enumerable.Range(1, Seeds).AsParallel().AsOrdered().Select(seed => Play(levelZero, seed)).ToArray();
    });

    /// <summary>The level of <paramref name="seed"/> (1 .. <see cref="Seeds"/>).</summary>
    public static Played Of(int seed) => All.Value[seed - 1];

    /// <summary>The runs of the seeds 1 .. <paramref name="count"/>, in seed order, as <see cref="LootReport.Run"/> gives them.</summary>
    public static IReadOnlyList<LootRun> Runs(int count) => All.Value.Take(count).Select(played => played.Run).ToArray();

    private static Played Play(LevelZero levelZero, int seed)
    {
        var world = levelZero.NewRun(seed, Balance.Default);
        var run = ReadOnly(LootReport.Measure(world));
        var chests = world.Chests.Select(chest => new PlayedChest(chest.Plan)).ToArray();
        return new(new(Array.AsReadOnly(chests)), run);
    }

    // The same run with tables and a list that throw on any write, also behind a cast.
    private static LootRun ReadOnly(LootRun run) => run with
    {
        BySource = run.BySource.ToFrozenDictionary(),
        Pieces = Array.AsReadOnly(run.Pieces.ToArray()),
        ChestsByTier = run.ChestsByTier?.ToFrozenDictionary(),
    };
}
