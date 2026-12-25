using System.Text.RegularExpressions;
using SilverAndAsh.Core.Audio;

namespace SilverAndAsh.Core.Tests.Audio;

/// <summary>
/// The key that switched between the sound packs is gone (issue #1572): the game plays <see cref="SoundPack.Default"/>
/// and nothing else. The game loop has no tests of its own, so its sources are read.
/// </summary>
public class NoSoundPackKeyTests
{
    private static readonly string Game = Path.GetDirectoryName(
        RepositoryFiles.Find("src/SilverAndAsh.Game/SilverAndAsh.Game.csproj"))!;

    [Fact]
    public void The_game_loads_exactly_the_files_of_the_default_pack()
    {
        Assert.Equal(SoundPack.Default.Files.Order(), SoundBoard.GameFiles.Order());
        Assert.Empty(SoundBoard.GameFiles.Intersect(SoundPack.Old.Files));
    }

    [Fact]
    public void The_sound_player_loads_those_files()
    {
        var player = File.ReadAllText(Path.Combine(Game, "Audio", "SoundPlayer.cs"));

        Assert.Contains("foreach (var name in SoundBoard.GameFiles)", player);
    }

    [Fact]
    public void No_key_of_the_game_switches_the_pack()
    {
        var sources = Directory.EnumerateFiles(Game, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToList();

        Assert.Contains(sources, path => path.EndsWith("GameLoop.cs", StringComparison.Ordinal));
        Assert.All(sources, path =>
        {
            var code = File.ReadAllText(path);
            Assert.DoesNotMatch(new Regex(@"\bKeyboardKey\.K\b"), code);
            Assert.DoesNotContain("SoundPackSwitch", code);
            Assert.DoesNotContain("SoundPack.Old", code);
        });
    }
}
