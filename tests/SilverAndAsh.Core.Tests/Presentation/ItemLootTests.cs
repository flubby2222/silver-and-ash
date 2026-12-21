using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The items lying on the floor as their own model (issue #1349): every item has a table entry and a file that is in the
/// checksum list, the frame lifts the model clear of the floor and centres it, and the way back to the box.
/// </summary>
public class ItemLootTests
{
    public static TheoryData<ItemKind> EveryItem => [.. Enum.GetValues<ItemKind>()];

    private static string FileOf(ItemKind kind) => RepositoryFiles.Find("assets/models/" + ItemLoot.LieOf(kind)!.Value.File);

    private static ModelChecksums Checksums() =>
        ModelChecksums.Parse(File.ReadAllText(RepositoryFiles.Find($"assets/models/{ModelChecksums.FileName}")));

    // Every corner of the item's real file, in the file's own space.
    private static List<Vector3> CornersOf(ItemKind kind)
    {
        var lie = ItemLoot.LieOf(kind)!.Value;
        var file = File.ReadAllBytes(FileOf(kind));
        var pivot = GlbScene.Read(file).Single(part => part.Name == lie.Part).Pivot;
        return [.. GlbVertices.Read(file)[lie.Part].Select(corner => corner + pivot)];
    }

    [Fact]
    public void Every_item_lies_as_a_model_and_no_entry_is_missing()
    {
        Assert.Equal(Enum.GetValues<ItemKind>().Order(), ItemLoot.WithModel.Order());
    }

    [Theory]
    [MemberData(nameof(EveryItem))]
    public void An_item_has_a_file_with_the_part_of_its_table_entry_that_matches_the_checksum_list(ItemKind kind)
    {
        var lie = ItemLoot.LieOf(kind);

        Assert.NotNull(lie);
        Assert.True(File.Exists(FileOf(kind)), $"{lie.Value.File} is missing.");
        Assert.Null(Checksums().Check(FileOf(kind)));
        Assert.Contains(GlbScene.Read(File.ReadAllBytes(FileOf(kind))), part => part.Name == lie.Value.Part);
    }

    [Theory]
    [MemberData(nameof(EveryItem))]
    public void A_lying_item_floats_clear_of_the_floor_and_is_centred_on_the_upright(ItemKind kind)
    {
        var frame = ItemLoot.Frame(kind, CornersOf(kind));
        var laid = CornersOf(kind).Select(corner => Vector3.Transform(corner, frame)).ToList();
        var min = laid.Aggregate(Vector3.Min);
        var max = laid.Aggregate(Vector3.Max);

        Assert.Equal(ItemLoot.Lowest, min.Y, 4);
        Assert.True(ItemLoot.Lowest >= 3f * LootShimmer.Bob, "The bobbing must not dip it into the floor or its glow.");
        Assert.Equal(0f, (min.X + max.X) / 2f, 4);
        Assert.Equal(0f, (min.Z + max.Z) / 2f, 4);
        Assert.InRange(Math.Max(max.X - min.X, Math.Max(max.Y - min.Y, max.Z - min.Z)), 0.2f, 0.8f);
    }

    [Fact]
    public void A_missing_or_altered_file_is_reported_so_the_game_keeps_the_box()
    {
        // The loader (LootModels.Load) skips an item whose file does not pass this check; it needs a window to run,
        // so the check it relies on is tested here.
        var sums = Checksums();
        var folder = Path.Combine(Path.GetTempPath(), "item-loot-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var copy = Path.Combine(folder, ItemLoot.LieOf(ItemKind.Leech)!.Value.File);
            Assert.Contains("missing", sums.Check(copy));

            var bytes = File.ReadAllBytes(FileOf(ItemKind.Leech));
            bytes[^1] ^= 0xFF;
            File.WriteAllBytes(copy, bytes);
            Assert.Contains("SHA-256", sums.Check(copy));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void An_item_without_an_entry_has_no_lie_and_no_frame_so_it_stays_a_box()
    {
        const ItemKind unknown = (ItemKind)999;

        Assert.Null(ItemLoot.LieOf(unknown));
        Assert.Throws<ArgumentOutOfRangeException>(() => ItemLoot.Frame(unknown, [Vector3.Zero, Vector3.One]));
    }

    [Fact]
    public void A_frame_needs_corners()
    {
        Assert.Throws<ArgumentException>(() => ItemLoot.Frame(ItemKind.Leech, []));
    }
}
