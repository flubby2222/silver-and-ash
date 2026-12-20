using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The four pieces lying in the level with a model of their own (issue #1323): the table matches the files, every kind
/// of find has a piece, the silver grows with its amount, and a missing or altered file is caught by its checksum (the
/// game then draws the old placeholder).
/// </summary>
public class PickupLookTests
{
    public static TheoryData<PickupPiece> Pieces() => new(Enum.GetValues<PickupPiece>());

    [Fact]
    public void Every_piece_has_a_table_entry()
    {
        Assert.Equal(Enum.GetValues<PickupPiece>().Order(), PickupLook.All.Order());
    }

    [Theory]
    [MemberData(nameof(Pieces))]
    public void The_model_has_one_part_with_the_table_name_and_no_offset(PickupPiece piece)
    {
        var parts = GlbScene.Read(File.ReadAllBytes(Model(piece)));

        var part = Assert.Single(parts);
        Assert.Equal(PickupLook.Of(piece).Part, part.Name);
        Assert.Equal(Vector3.Zero, part.Pivot);
        Assert.Equal(PickupLook.PartsOf(piece).Single().Name, part.Name);
    }

    [Theory]
    [MemberData(nameof(Pieces))]
    public void The_model_stands_on_the_floor_and_is_not_bigger_than_sixty_five_centimetres(PickupPiece piece)
    {
        var part = GlbScene.Read(File.ReadAllBytes(Model(piece))).Single();
        var scale = PickupLook.Of(piece).Scale;

        Assert.InRange(part.PositionMin.Y * scale, -0.01f, 0.02f);
        var size = (part.PositionMax - part.PositionMin) * scale;
        Assert.InRange(Math.Max(size.X, Math.Max(size.Y, size.Z)), 0.2f, 0.65f);
    }

    [Theory]
    [MemberData(nameof(Pieces))]
    public void The_file_and_its_picture_are_in_the_checksum_list_and_match(PickupPiece piece)
    {
        var sums = Checksums();
        var glb = Model(piece);

        Assert.Null(sums.Check(glb));
        Assert.Null(sums.Check(Path.ChangeExtension(glb, ".png")));
    }

    [Fact]
    public void A_missing_or_altered_file_is_reported_so_the_game_keeps_its_placeholder()
    {
        // The loader (PickupModels.Load) skips a piece whose file does not pass this check; it needs a window to run,
        // so the check it relies on is tested here.
        var sums = Checksums();
        var folder = Path.Combine(Path.GetTempPath(), "pickup-look-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var name = PickupLook.Of(PickupPiece.Key).File;
            var copy = Path.Combine(folder, name);
            Assert.Contains("missing", sums.Check(copy));

            var bytes = File.ReadAllBytes(Model(PickupPiece.Key));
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
    public void Every_kind_of_find_lies_as_its_own_piece()
    {
        var pieces = Enum.GetValues<ConsumableKind>().Select(PickupLook.PieceOf)
            .Concat(Enum.GetValues<LootKind>().Select(PickupLook.PieceOf)).ToList();

        Assert.Equal(Enum.GetValues<PickupPiece>().Order(), pieces.Order());
    }

    [Theory]
    [InlineData(ConsumableKind.BloodVial, PickupPiece.BloodVial)]
    [InlineData(ConsumableKind.ConsecratedAmmo, PickupPiece.ConsecratedAmmo)]
    public void A_consumable_lies_as_its_own_model(ConsumableKind kind, PickupPiece expected)
    {
        Assert.Equal(expected, PickupLook.PieceOf(kind));
    }

    [Theory]
    [InlineData(LootKind.Key, PickupPiece.Key)]
    [InlineData(LootKind.Silver, PickupPiece.Silver)]
    public void A_loot_lies_as_its_own_model(LootKind kind, PickupPiece expected)
    {
        Assert.Equal(expected, PickupLook.PieceOf(kind));
    }

    [Fact]
    public void Silver_grows_with_the_amount_up_to_five_and_a_find_of_nothing_is_refused()
    {
        Assert.True(PickupLook.SilverScale(1) < PickupLook.SilverScale(3));
        Assert.True(PickupLook.SilverScale(3) < PickupLook.SilverScale(5));
        Assert.Equal(PickupLook.SilverScale(5), PickupLook.SilverScale(50));
        Assert.Equal(PickupLook.Of(PickupPiece.Silver).Scale, PickupLook.SilverScale(PickupLook.MostCoinsShown), 4);
        Assert.Throws<ArgumentOutOfRangeException>(() => PickupLook.SilverScale(0));
    }

    [Theory]
    [MemberData(nameof(Pieces))]
    public void Flash_and_glow_stay_in_range_rise_with_the_pulse_and_ignore_values_outside_it(PickupPiece piece)
    {
        foreach (var value in new[] { PickupLook.Flash(piece, 0f), PickupLook.Flash(piece, 1f), PickupLook.Glow(piece, 0f), PickupLook.Glow(piece, 1f) })
        {
            Assert.InRange(value, 0f, 1f);
        }

        Assert.True(PickupLook.Flash(piece, 1f) > PickupLook.Flash(piece, 0f));
        Assert.True(PickupLook.Glow(piece, 1f) > PickupLook.Glow(piece, 0f));
        Assert.Equal(PickupLook.Flash(piece, 1f), PickupLook.Flash(piece, 7f));
        Assert.Equal(PickupLook.Glow(piece, 0f), PickupLook.Glow(piece, -3f));
    }

    private static string Model(PickupPiece piece)
    {
        var path = RepositoryFiles.Find($"assets/models/{PickupLook.Of(piece).File}");
        Assert.True(File.Exists(path), $"{path} is missing.");
        return path;
    }

    private static ModelChecksums Checksums() =>
        ModelChecksums.Parse(File.ReadAllText(RepositoryFiles.Find($"assets/models/{ModelChecksums.FileName}")));
}
