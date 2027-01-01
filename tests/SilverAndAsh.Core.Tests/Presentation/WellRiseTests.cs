using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The pieces coming up out of Sirius' Relief (issue #438), with the shipped loot models: the table of poses fits them, and
/// each comes to rest where it can be taken.
/// </summary>
public class WellRiseTests
{
    private static readonly Vector3 Well = new(5f, 0f, 3f);

    private static IReadOnlyList<Vector3> CornersOf(Equipment piece) => WellPoses.CornersOf(
        piece, file => GlbMeshes.Read(File.ReadAllBytes(RepositoryFiles.Find(Path.Combine("assets", "models", file)))))!;

    private static Equipment Named(string name) => Equipment.All.Single(piece => piece.Name == name);

    public static TheoryData<string> Pieces => [.. Equipment.All.Select(piece => piece.Name)];

    // Red after a changed model or a new piece: the table is written by tools/well-poses.cs.
    [Fact]
    public void TheTableHoldsThePoseTheSearchFindsForEveryModel()
    {
        var wrong = new List<string>();
        foreach (var piece in Equipment.All)
        {
            var corners = CornersOf(piece);
            var found = WellRise.FindPose(corners);

            // By the cost and not by the pose itself: two poses as good as each other may swap on another machine.
            if (!WellPoses.Knows(piece) || WellRise.CostOf(corners, WellPoses.Of(piece)) > WellRise.CostOf(corners, found) + 0.001f)
            {
                wrong.Add($"{piece.Name}: table {WellPoses.Of(piece)}, search {found}");
            }
        }

        Assert.True(wrong.Count == 0, "Run 'dotnet run tools/well-poses.cs' and commit WellPoses.Table.cs. " + string.Join("; ", wrong));
    }

    // The motion as it was accepted: tip about z and x and turn in steps of ten degrees, and the size the piece rises at.
    [Theory]
    [InlineData("Silver Blade", 2, 0, 0, 1.00f)]
    [InlineData("Pistol", 0, 0, 0, 1.00f)]
    [InlineData("Club", 3, 1, 2, 0.81f)]
    [InlineData("Rifle", 2, 0, 0, 1.00f)]
    [InlineData("Blunderbuss", 0, 0, 0, 1.00f)]
    [InlineData("Hunting Axe", 3, 0, 1, 1.00f)]
    [InlineData("Whip", 1, -4, 2, 0.33f)]
    [InlineData("Crossbow", 6, -1, 15, 0.46f)]
    [InlineData("Knives", -1, 2, 15, 0.55f)]
    [InlineData("Hunter's Boots", -7, -6, 16, 0.55f)]
    [InlineData("Iron Flask", 0, 0, 0, 1.00f)]
    [InlineData("Silver Rosary", 0, 0, 0, 1.00f)]
    [InlineData("Quickdraw Holster", 0, 0, 0, 1.00f)]
    [InlineData("Parry Shield", -1, 0, 2, 0.89f)]
    [InlineData("Hunter's Eye", 0, 0, 0, 1.00f)]
    [InlineData("Leech", 0, 0, 0, 1.00f)]
    [InlineData("Ashen Heart", 0, 1, 2, 1.00f)]
    [InlineData("Red Thread", 0, 0, 0, 1.00f)]
    public void EveryPieceComesUpInItsShape(string name, int tipZ, int tipX, int turn, float scale)
    {
        var piece = Named(name);

        var shape = WellRise.ShapeOf(CornersOf(piece), WellPoses.Of(piece));

        const float Step = MathF.PI / 18f;
        Assert.Equal(tipZ * Step, shape.TipZ, 4);
        Assert.Equal(tipX * Step, shape.TipX, 4);
        Assert.Equal(turn * Step, shape.Yaw, 4);
        Assert.InRange(shape.Scale, scale - 0.006f, scale + 0.006f);
    }

    [Theory]
    [MemberData(nameof(Pieces))]
    public void APieceComesToRestAtItsSizeWithinReach(string name)
    {
        var piece = Named(name);
        var shape = WellRise.ShapeOf(CornersOf(piece), WellPoses.Of(piece));
        var settled = WellThrowTiming.SettleTick(piece.Tier);
        for (var quarter = 0; quarter < 4; quarter++)
        {
            var angle = (MathF.PI / 4f) + (quarter * MathF.PI / 2f);

            var (place, under) = WellRise.PiecePlace(shape, piece.Tier, settled, Well, angle, bob: 0f);

            var placed = shape.Corners.Select(corner => Vector3.Transform(corner, place)).ToList();
            Assert.Equal(Well.Y + WellThrowTiming.RestHeight, placed.Min(corner => corner.Y), 3);
            Assert.Equal(Well.Y + WellThrowTiming.RestHeight, under.Y, 3);

            // Lying as loot again: neither tipped nor small.
            Assert.Equal(shape.Corners.Max(corner => corner.Y) - shape.Corners.Min(corner => corner.Y),
                placed.Max(corner => corner.Y) - placed.Min(corner => corner.Y), 3);

            // The box the piece is taken by stands at the rest place of the rules; the picture's middle lies inside it.
            var box = WellThrowTiming.RestPlace(Well, angle);
            Assert.InRange(under.X, box.X - EquipmentDrop.BoxRadius, box.X + EquipmentDrop.BoxRadius);
            Assert.InRange(under.Z, box.Z - EquipmentDrop.BoxRadius, box.Z + EquipmentDrop.BoxRadius);
        }
    }
}
