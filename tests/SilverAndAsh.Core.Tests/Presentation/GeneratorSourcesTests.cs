using System.Text.RegularExpressions;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #544: a generator in tools/models that builds from a picture in assets/ writes down what it read in a
/// *_sources.sha256 file. Once the picture changes, what was built from it is out of date and a test stays red until the
/// generator has run again. Older generators also have a test next to the look tests of what they build.
/// </summary>
public class GeneratorSourcesTests
{
    private const string Textures = "assets/textures/textures.sha256";
    private const string Models = "assets/models/models.sha256";

    /// <summary>A call that reads a picture, directly or through one of the kits, or the path of the textures.</summary>
    private static readonly Regex ReadsPicture = new(
        """
        images\.load\(|imbuf\.load\(|load_png\(|read_png\(|load_tile\(|column_atlas\(|boden_stufen\(|"assets",\s*"textures"
        """);

    private static readonly Regex SourcesFile = new(
        """
        ^SOURCES = os\.path\.join\(\w+, "(\w+_sources\.sha256)"\)
        """,
        RegexOptions.Multiline);

    /// <summary>
    /// Scripts that match <see cref="ReadsPicture"/> but put no picture from assets/ into a file of the game, each with the
    /// reason. A new script belongs here only if that holds for it; otherwise it notes its sources.
    /// </summary>
    private static readonly Dictionary<string, string> NothingToNote = new()
    {
        ["bauteil_kit.py"] = "kit for design samples",
        ["blade.py"] = "reads back the blade.png it has just written",
        ["blatt.py"] = "sheet of pictures for judging",
        ["column_base.py"] = "library of column_break.py, which notes the sources",
        ["drehfilm.py"] = "films a model and reads its own renders",
        ["gegenstandsblatt.py"] = "sheet of pictures for judging",
        ["gehalten_nah.py"] = "close-up pictures for judging",
        ["herz_blatt.py"] = "sheet of pictures for judging",
        ["holzverbau.py"] = "library; only its sample of a broken wall shows the picture, no part erdraum_bauen.py builds for the game",
        ["kachel_bausteine.py"] = "library of wall_tiles.py, which notes the sources",
        ["kartenbild.py"] = "reads its own renders",
        ["kartenbild_blatt.py"] = "sheet of pictures for judging",
        ["nachtextur_blatt.py"] = "sheet of pictures for judging",
        ["pillar_kit.py"] = "library; the generators that use it note the sources",
        ["probe_raum.py"] = "room for judging pictures of design samples",
        ["psx.py"] = "library",
        ["silhouetten.py"] = "sheet of pictures for judging",
        ["teleporter.py"] = "reads its own renders",
        ["tuer_werkzeug.py"] = "library of door.py and boss_portal.py, which note the sources",
        ["waffen_ansichten.py"] = "sheet of pictures for judging",
    };

    [Theory]
    [InlineData("shock_wave", "catacomb_wall.png", Textures)]
    [InlineData("column_break", "catacomb_wall.png", Textures)]
    [InlineData("warden_r6_auge", "warden_r6.png", Models)]
    [InlineData("warden_r7", "warden_r6.png", Models)]
    [InlineData("warden_death", "warden_r7.glb", Models)]
    [InlineData("warden_r6_dunkel", "warden_r6.png", Models)]
    public void The_generator_ran_on_the_picture_in_the_game(string generator, string picture, string checksums)
    {
        var built = Assert.Single(Lines(RepositoryFiles.Find($"tools/models/{generator}_sources.sha256")));

        Assert.EndsWith(" " + picture, built);
        Assert.True(
            Lines(RepositoryFiles.Find(checksums)).Contains(built),
            $"tools/models/{generator}.py ran on '{built}', which is no longer in {checksums}. " +
            $"Run tools/models/{generator}.py again (see assets/HERKUNFT.md).");
    }

    [Fact]
    public void Every_sources_file_names_pictures_as_they_are_in_the_game()
    {
        var current = Lines(RepositoryFiles.Find(Textures)).Concat(Lines(RepositoryFiles.Find(Models))).ToHashSet();
        var notes = Directory.GetFiles(ToolsFolder(), "*_sources.sha256");

        Assert.NotEmpty(notes);
        Assert.All(notes, note =>
        {
            var built = Lines(note);

            Assert.NotEmpty(built);
            Assert.All(built, line => Assert.True(
                current.Contains(line),
                $"{Path.GetFileName(note)} names '{line}', which is no longer in assets/. " +
                "Run the generator again (see assets/HERKUNFT.md)."));
        });
    }

    [Fact]
    public void Every_generator_that_reads_a_picture_notes_what_it_read()
    {
        var missing = Directory.GetFiles(ToolsFolder(), "*.py")
            .Where(path => !NothingToNote.ContainsKey(Path.GetFileName(path)))
            .Where(path => ReadsPicture.IsMatch(File.ReadAllText(path)) && !NotesItsSources(path))
            .Select(Path.GetFileName)
            .ToList();

        Assert.True(
            missing.Count == 0,
            $"These scripts in tools/models read a picture but note no sources: {string.Join(", ", missing)}. " +
            "Write a *_sources.sha256 file (see write_sources in pillar_kit.py), or, if nothing of the picture ends up " +
            "in the game, add the script to NothingToNote with the reason.");
    }

    private static bool NotesItsSources(string script)
    {
        var note = SourcesFile.Match(File.ReadAllText(script));
        return note.Success && File.Exists(Path.Combine(ToolsFolder(), note.Groups[1].Value));
    }

    private static string ToolsFolder() => Path.GetDirectoryName(RepositoryFiles.Find("tools/models/checksums.py"))!;

    private static List<string> Lines(string path) => File.ReadAllLines(path)
        .Select(line => line.Trim())
        .Where(line => line.Length > 0 && !line.StartsWith('#'))
        .ToList();
}
