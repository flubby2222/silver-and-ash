using System.Text.RegularExpressions;

namespace SilverAndAsh.Core.Tests.Logging;

/// <summary>
/// Issue #1560: where the game writes the volumes into the log. SilverAndAsh.Game has no tests (it needs a window and a
/// sound device), so this reads the source; the lines themselves are tested in <see cref="VolumeLogTests"/>.
/// </summary>
public class VolumeLogSourceTests
{
    private static readonly string Menu = Read("src/SilverAndAsh.Game/MenuController.cs");
    private static readonly string Sound = Read("src/SilverAndAsh.Game/Audio/SoundPlayer.cs");

    [Fact]
    public void The_start_writes_the_volumes_once_the_settings_reach_the_sound()
    {
        Assert.Matches(@"void UseSound\(SoundPlayer player\)\s*\{[^}]*volumeLog\.Write\(Settings\);", Menu);
    }

    [Fact]
    public void A_change_is_written_after_the_drag_and_nowhere_per_frame()
    {
        // Behind the guard that holds the file back while a slider is dragged.
        Assert.Matches(
            @"void SaveSettingsWhenDue\(\)\s*\{\s*if \(!settingsDrag\.WriteNow\(settingsUnsaved\)\)\s*\{\s*return;\s*\}[^}]*volumeLog\.Write\(Settings\);",
            Menu);
        Assert.Equal(2, Regex.Count(Menu, @"volumeLog\.Write\("));
    }

    [Fact]
    public void The_total_volume_of_the_log_is_the_one_the_device_gets()
    {
        Assert.Contains("Raylib.SetMasterVolume(IsMuted ? 0f : SoundBoard.MasterVolume * _master);", Sound, StringComparison.Ordinal);

        // The fixed value looked like the player's volume and hid a silent game.
        Assert.DoesNotMatch(@"log\?\.Info\([^;]*master volume", Sound);
    }

    private static string Read(string path) => File.ReadAllText(RepositoryFiles.Find(path));
}
