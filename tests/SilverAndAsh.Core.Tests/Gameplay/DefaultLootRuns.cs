using SilverAndAsh.Core.Balancing;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The played levels 0 of the seeds 1 .. <see cref="Seeds"/> with the standard balancing values, computed once for all
/// loot tests that ask (issue #1620): every seed builds its level, the world plays its loot rules as the loot report does
/// (<see cref="LootReport.Measure"/> on a new run - what <see cref="LootReport.Run"/> does for each seed). Only copies of
/// what the tests read are kept, no world: no test can change what another one gets.
/// </summary>
internal static class DefaultLootRuns
{
    public const int Seeds = 200;

    public sealed record PlayedChest(ChestPlan Plan);

    public sealed record PlayedPool(IReadOnlyList<Equipment> Left);

    /// <summary>What a test reads of the world after the run: its chests and what is left in its loot pool.</summary>
    public sealed record PlayedWorld(IReadOnlyList<PlayedChest> Chests, PlayedPool LootPool);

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
        var run = LootReport.Measure(world);
        var chests = world.Chests.Select(chest => new PlayedChest(chest.Plan)).ToArray();
        return new(new(Array.AsReadOnly(chests), new(Array.AsReadOnly(world.LootPool.Left.ToArray()))), run);
    }
}
