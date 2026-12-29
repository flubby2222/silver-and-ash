using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>A budget that is exactly the price of what is left to buy still buys it (issue #1771).</summary>
public class EnemyPlacementBudgetTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    // Every combat room has the budget for exactly these, and only their kind has any weight.
    [Theory]
    [InlineData(2, 0, 0)]
    [InlineData(0, 2, 0)]
    [InlineData(0, 0, 1)] // without the last point it would get the ghoul every combat room is sure of
    public void A_budget_of_exactly_their_price_buys_them(int ghouls, int bats, int skeletons)
    {
        var standard = Balance.Default.Difficulty;
        var budget = (ghouls * standard.GhoulCost) + (bats * standard.BatCost) + (skeletons * standard.CrossbowSkeletonCost);
        var difficulty = standard with
        {
            BudgetNear = budget,
            BudgetFar = budget,
            GhoulWeightNear = Math.Min(1, ghouls),
            GhoulWeightFar = Math.Min(1, ghouls),
            BatWeightNear = Math.Min(1, bats),
            BatWeightFar = Math.Min(1, bats),
            CrossbowSkeletonWeight = Math.Min(1, skeletons),
            CrossbowSkeletonFromShare = 0f,
            CryptWardenRoomsBeforeBoss = 0,
        };

        for (var seed = 0; seed < 10; seed++)
        {
            var generated = EnemyPlacement.Populate(LevelGenerator.Generate(Templates, seed, Balance.Default.Layout), difficulty);
            Assert.All(generated.Rooms.Where(room => room.Kind == RoomKind.Combat), room =>
            {
                int Here(IReadOnlyList<System.Numerics.Vector3> positions) =>
                    positions.Count(position => room.FloorCells.Contains(Level.ToGrid(position.X, position.Z)));
                var level = generated.Level;
                Assert.Equal((ghouls, bats, skeletons), (Here(level.GhoulPositions), Here(level.BatPositions), Here(level.SkeletonPositions)));
            });
        }
    }
}
