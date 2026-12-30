using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The setting "Damage numbers" (issue #343): on as delivered (issue #1805), kept in the settings file, a row in the menu.
/// </summary>
public sealed class DamageNumbersSettingTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"damage-numbers-{Guid.NewGuid():N}");

    private string FilePath => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void It_is_on_as_delivered_and_for_an_old_file()
    {
        Assert.True(GameSettings.Default.DamageNumbers);
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, """{ "enemyHealthBars": true }""");

        Assert.True(SettingsFile.Load(FilePath).DamageNumbers);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_saved_value_is_read_back(bool on)
    {
        SettingsFile.Save(new GameSettings { DamageNumbers = on, EnemyHealthBars = !on }, FilePath);

        var read = SettingsFile.Load(FilePath);
        Assert.Equal(on, read.DamageNumbers);
        Assert.Equal(!on, read.EnemyHealthBars);
    }

    [Theory]
    [InlineData(true, "On")]
    [InlineData(false, "Off")]
    public void Its_row_shows_on_or_off(bool on, string shown)
    {
        var font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));
        var layout = new MenuLayout(font.Width, font.CapHeight, 100);
        var picture = layout.Settings(MenuCanvas.For(854, 480), MenuLayout.DamageNumbersRow, new GameSettings { DamageNumbers = on });
        var row = picture.Rows[MenuLayout.DamageNumbersRow];

        Assert.Equal(
            ["Damage numbers", shown],
            picture.Texts.Where(text => row.Encloses(layout.Bounds(text))).Select(text => text.Text));
        Assert.Equal("Damage numbers", MenuLayout.SettingsLabels[MenuLayout.DamageNumbersRow]);
    }
}
