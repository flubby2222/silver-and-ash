using System.Numerics;
using SilverAndAsh.Core.Logging;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Logging;

/// <summary>The volumes of the settings in the log (issue #1560): text, warning at 0, one line per change.</summary>
public sealed class VolumeLogTests : IDisposable
{
    private readonly TemporaryDirectory _folder = new();
    private readonly FileLog _log;

    public VolumeLogTests() => _log = FileLog.Start(_folder.Path);

    public void Dispose()
    {
        _log.Dispose();
        _folder.Dispose();
    }

    [Fact]
    public void Names_the_three_volumes_and_the_total_they_make()
    {
        new VolumeLog(_log).Write(new GameSettings { MasterVolume = 0.5f, EffectsVolume = 0.8f, AmbienceVolume = 0.3f });

        Assert.Equal(
            ["[INFO ] Volume settings: master 50%, effects 80%, ambience 30%; total volume 0.35."],
            Lines());
    }

    [Fact]
    public void A_master_volume_of_zero_is_a_warning()
    {
        new VolumeLog(_log).Write(new GameSettings { MasterVolume = 0f });

        Assert.Equal(
            ["[WARN ] Volume settings: master 0%, effects 100%, ambience 100%; total volume 0.00. The game is silent: turn up 'Master volume' in the settings."],
            Lines());
    }

    [Fact]
    public void Unchanged_volumes_write_nothing_and_each_volume_counts_as_a_change()
    {
        var volumes = new VolumeLog(_log);

        volumes.Write(new GameSettings());
        volumes.Write(new GameSettings { MouseSensitivity = 2f });
        Assert.Single(Lines());

        volumes.Write(new GameSettings { MasterVolume = 0.9f });
        volumes.Write(new GameSettings { MasterVolume = 0.9f, EffectsVolume = 0.9f });
        volumes.Write(new GameSettings { MasterVolume = 0.9f, EffectsVolume = 0.9f, AmbienceVolume = 0.9f });
        Assert.Equal(4, Lines().Length);
    }

    // As the game runs it (MenuController): every frame takes the dragged value, and the line is written where the
    // settings are written - only once the drag says so.
    [Fact]
    public void A_drag_on_the_master_slider_writes_one_line_when_it_ends()
    {
        // The volumes are in view once the list stands at its end; the master's slider is the first there (issue #1805).
        const int master = 0;
        var font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));
        var hud = new HudLayout(HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), font);
        var last = MenuLayout.SettingsLabels.ToList().IndexOf("Mouse sensitivity");
        var sliders = MenuLayout.For(font, hud).Settings(MenuCanvas.For(854, 480), last, new GameSettings()).Sliders;
        Assert.Equal(MenuLayout.SettingsLabels.ToList().IndexOf("Master volume"), sliders[master].Row);
        var drag = new SettingsSliderDrag();
        var volumes = new VolumeLog(_log);
        var settings = new GameSettings();
        volumes.Write(settings);
        var unsaved = false;

        for (var frame = 0; frame <= 12; frame++)
        {
            // Pressed in frame 0, held until frame 10 and moving left to the end of the trough, then let go.
            var point = new Vector2(sliders[master].Left + 60f - (8f * Math.Min(frame, 10)), sliders[master].CentreY);
            var changed = drag.Update(settings, sliders, point, pressed: frame == 0, held: frame <= 10);
            unsaved |= changed != settings;
            settings = changed;
            if (drag.WriteNow(unsaved))
            {
                unsaved = false;
                volumes.Write(settings);
            }

            Assert.Equal(frame <= 10 ? 1 : 2, Lines().Length);
        }

        Assert.Equal(0f, settings.MasterVolume);
        Assert.StartsWith("[WARN ] Volume settings: master 0%,", Lines()[1], StringComparison.Ordinal);
    }

    // The log's lines without their time, read while the log is still open.
    private string[] Lines()
    {
        using var stream = new FileStream(_log.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd()
            .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line[line.IndexOf('[', StringComparison.Ordinal)..])
            .ToArray();
    }
}
