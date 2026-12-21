using SilverAndAsh.Core.Discovery;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Discovery;

/// <summary>
/// Issue #1312: the list of discovered pieces next to <c>settings.json</c>. Every test works in its own temporary folder, never in
/// the real <c>LocalApplicationData</c> one.
/// </summary>
public sealed class DiscoveredPiecesFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"discovered-{Guid.NewGuid():N}");

    private string FilePath => Path.Combine(_folder, "discovered.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private static readonly Equipment Blade = Equipment.Of(WeaponKind.SilverBlade);

    [Fact]
    public void Without_a_file_the_list_is_empty()
    {
        var pieces = DiscoveredPiecesFile.Load(FilePath);

        Assert.Equal(0, pieces.Count);
        Assert.False(pieces.Contains(Blade));
    }

    [Fact]
    public void A_saved_list_is_read_back_and_the_folder_is_made()
    {
        var pieces = new DiscoveredPieces();
        pieces.Add(Blade);

        Assert.True(DiscoveredPiecesFile.Save(pieces, FilePath));

        Assert.True(DiscoveredPiecesFile.Load(FilePath).Contains(Blade));
        Assert.False(DiscoveredPiecesFile.Load(FilePath).Contains(Equipment.Of(WeaponKind.Rifle)));
    }

    [Fact]
    public void Every_piece_has_its_own_stable_name_and_one_that_does_not_depend_on_a_number()
    {
        var names = Equipment.All.Select(DiscoveredPieces.NameOf).ToList();

        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.Equal("Weapon.SilverBlade", DiscoveredPieces.NameOf(Blade));
        Assert.All(names, name => Assert.DoesNotMatch(@"\d", name));
        Assert.Equal(Equipment.All.Count, DiscoveredPieces.All().Count);
    }

    [Theory]
    [InlineData("this is no json")]
    [InlineData("")]
    [InlineData("[1, 2, 3]")]
    [InlineData("""{ "pieces": "Weapon.SilverBlade" }""")]
    [InlineData("""{ "pieces": { "a": 1 } }""")]
    [InlineData("""{ "version": 1 }""")]
    public void A_broken_file_gives_an_empty_list_and_does_not_throw(string text)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, text);

        Assert.Equal(0, DiscoveredPiecesFile.Load(FilePath).Count);
    }

    [Fact]
    public void An_entry_that_is_no_text_is_skipped_and_the_others_are_kept()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, """{ "pieces": [ 7, null, "Weapon.SilverBlade", {"a":1}, "", true ] }""");

        var pieces = DiscoveredPiecesFile.Load(FilePath);

        Assert.Equal(1, pieces.Count);
        Assert.True(pieces.Contains(Blade));
    }

    [Fact]
    public void A_name_this_version_does_not_know_is_kept_and_written_back()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, """{ "pieces": [ "Weapon.FutureCannon", "Weapon.SilverBlade" ] }""");

        var pieces = DiscoveredPiecesFile.Load(FilePath);
        pieces.Add(Equipment.Of(WeaponKind.Rifle));
        Assert.True(DiscoveredPiecesFile.Save(pieces, FilePath));

        var again = DiscoveredPiecesFile.Load(FilePath);
        Assert.Contains("Weapon.FutureCannon", again.Names);
        Assert.True(again.Contains(Blade));
        Assert.True(again.Contains(Equipment.Of(WeaponKind.Rifle)));
        Assert.False(again.Contains(Equipment.Of(WeaponKind.Pistol)));
    }

    [Fact]
    public void A_failed_write_gives_false_and_leaves_the_good_file_as_it_was()
    {
        var good = new DiscoveredPieces();
        good.Add(Blade);
        Assert.True(DiscoveredPiecesFile.Save(good, FilePath));
        var before = File.ReadAllText(FilePath);

        // The place the new content is written to first is blocked: a folder of that name.
        Directory.CreateDirectory(FilePath + ".tmp");
        var more = DiscoveredPiecesFile.Load(FilePath);
        more.Add(Equipment.Of(WeaponKind.Rifle));

        Assert.False(DiscoveredPiecesFile.Save(more, FilePath));
        Assert.Equal(before, File.ReadAllText(FilePath));
        Assert.Equal(1, DiscoveredPiecesFile.Load(FilePath).Count);

        // Counter-test: with the block gone the same call works.
        Directory.Delete(FilePath + ".tmp");
        Assert.True(DiscoveredPiecesFile.Save(more, FilePath));
        Assert.Equal(2, DiscoveredPiecesFile.Load(FilePath).Count);
    }

    [Fact]
    public void A_folder_that_cannot_be_made_gives_false()
    {
        Directory.CreateDirectory(_folder);
        var blocker = Path.Combine(_folder, "blocker");
        File.WriteAllText(blocker, "a file where a folder should be");

        Assert.False(DiscoveredPiecesFile.Save(new DiscoveredPieces(), Path.Combine(blocker, "discovered.json")));
    }

    [Fact]
    public void A_good_write_leaves_no_second_file_behind()
    {
        Assert.True(DiscoveredPiecesFile.Save(new DiscoveredPieces(["Weapon.SilverBlade"]), FilePath));
        Assert.True(DiscoveredPiecesFile.Save(new DiscoveredPieces(["Weapon.SilverBlade", "Weapon.Rifle"]), FilePath));

        Assert.Equal([FilePath], Directory.GetFiles(_folder));
    }

    [Fact]
    public void The_file_names_its_version_and_lists_the_names_in_a_fixed_ordinal_order()
    {
        Assert.True(DiscoveredPiecesFile.Save(new DiscoveredPieces(["b", "a", "B", "Item.Leech"]), FilePath));

        using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(FilePath));
        Assert.Equal(1, document.RootElement.GetProperty("version").GetInt32());
        var names = document.RootElement.GetProperty("pieces").EnumerateArray().Select(entry => entry.GetString()!).ToArray();
        Assert.Equal(["B", "Item.Leech", "a", "b"], names);
    }

    [Fact]
    public void The_names_of_a_list_come_back_in_the_same_order_however_it_was_filled()
    {
        var one = new DiscoveredPieces(["b", "a", "B"]);
        var two = new DiscoveredPieces(["B", "b", "a"]);

        Assert.Equal(["B", "a", "b"], one.Names);
        Assert.Equal(one.Names, two.Names);
    }

    [Fact]
    public void The_pieces_entry_is_found_whatever_its_case_and_other_entries_are_ignored()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, "{\"Version\": 7, \"other\": [\"Weapon.Rifle\"], \"PIECES\": [\"Weapon.SilverBlade\"]}");

        var pieces = DiscoveredPiecesFile.Load(FilePath);

        Assert.Equal(["Weapon.SilverBlade"], pieces.Names);
    }

    [Fact]
    public void A_pieces_entry_that_is_no_array_gives_an_empty_list()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, "{\"pieces\": \"Weapon.Rifle\"}");

        Assert.Equal(0, DiscoveredPiecesFile.Load(FilePath).Count);
    }

    [Fact]
    public void Saving_nothing_is_refused_and_a_failed_move_leaves_no_second_file()
    {
        Assert.Throws<ArgumentNullException>(() => DiscoveredPiecesFile.Save(null!, FilePath));

        // The target is a folder: the content is written beside it, the move fails, and the leftover must be gone.
        Directory.CreateDirectory(FilePath);

        Assert.False(DiscoveredPiecesFile.Save(new DiscoveredPieces(["Weapon.Rifle"]), FilePath));
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void The_file_is_written_indented_so_that_a_person_can_read_it()
    {
        Assert.True(DiscoveredPiecesFile.Save(new DiscoveredPieces(["Weapon.Rifle"]), FilePath));

        Assert.Contains("\n", File.ReadAllText(FilePath).Trim());
    }
}
