using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The setting "camera shake" (issue #1021): a slider from 0 (off) to 1, kept in settings.json.</summary>
public sealed class CameraShakeSettingTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"shake-{Guid.NewGuid():N}");

    private string FilePath => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void The_camera_shake_is_full_by_default_and_can_be_turned_off_in_steps()
    {
        Assert.Equal(1f, GameSettings.Default.CameraShake);
        Assert.Equal(0.7f, GameSettings.Default.ChangedCameraShake(-3).CameraShake);
        Assert.Equal(0f, GameSettings.Default.ChangedCameraShake(-10).CameraShake);
        Assert.Equal(1f, GameSettings.Default.ChangedCameraShake(+4).CameraShake);
    }

    [Fact]
    public void The_camera_shake_is_kept_in_the_file_and_read_back()
    {
        SettingsFile.Save(new GameSettings { CameraShake = 0.3f }, FilePath);

        Assert.Contains("\"cameraShake\": 0.3", File.ReadAllText(FilePath));
        Assert.Equal(0.3f, SettingsFile.Load(FilePath).CameraShake, 0.0001f);
    }

    [Fact]
    public void An_old_file_without_the_entry_keeps_the_full_shake_and_a_wild_value_is_brought_back()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, """{ "masterVolume": 0.5 }""");
        Assert.Equal(1f, SettingsFile.Load(FilePath).CameraShake);

        File.WriteAllText(FilePath, """{ "cameraShake": 7 }""");
        Assert.Equal(1f, SettingsFile.Load(FilePath).CameraShake);
    }

    [Fact]
    public void The_menu_has_a_slider_for_it_that_follows_the_value()
    {
        var font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));
        var hud = new HudLayout(HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), font);
        var layout = MenuLayout.For(font, hud);
        var picture = layout.Settings(MenuCanvas.For(854, 480), 4, new GameSettings { CameraShake = 0.4f });

        Assert.Equal(6, picture.Sliders.Count);
        Assert.Equal(0.4f, picture.Sliders[4].Fraction, 0.001f);
        Assert.Contains(picture.Texts, text => text.Text == "Camera shake");
        Assert.Contains(picture.Texts, text => text.Text.StartsWith("40", StringComparison.Ordinal));
    }

    [Fact]
    public void Dragging_the_fifth_slider_sets_the_camera_shake()
    {
        Assert.Equal(0.55f, SettingsSliderDrag.WithFraction(new GameSettings(), 4, 0.55f).CameraShake, 0.001f);
        Assert.Equal(0f, SettingsSliderDrag.WithFraction(new GameSettings(), 4, -3f).CameraShake);
        // The first row without a slider (since issue #1030 the sixth slider, hit-stop, stands in row 5).
        Assert.Throws<ArgumentOutOfRangeException>(() => SettingsSliderDrag.WithFraction(new GameSettings(), 6, 0.5f));
    }
}
