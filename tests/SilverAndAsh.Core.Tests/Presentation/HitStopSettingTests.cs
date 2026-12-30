using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The setting "hit-stop" (issue #1030): a slider from 0 (off) to 1, kept in settings.json, picture only.</summary>
public sealed class HitStopSettingTests : IDisposable
{
    private const float Frame = SimulationClock.SecondsPerTick;
    private const float Tolerance = 0.0001f;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"hitstop-{Guid.NewGuid():N}");

    private string FilePath => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private static MenuLayout Layout()
    {
        var font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));
        var hud = new HudLayout(HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), font);
        return MenuLayout.For(font, hud);
    }

    private static int HitStopRow => Array.IndexOf([.. MenuLayout.SettingsLabels], "Hit-stop");

    [Fact]
    public void The_hit_stop_is_full_by_default_and_can_be_turned_off_in_steps()
    {
        Assert.Equal(1f, GameSettings.Default.HitStop);
        Assert.Equal(0.7f, GameSettings.Default.ChangedHitStop(-3).HitStop);
        Assert.Equal(0f, GameSettings.Default.ChangedHitStop(-10).HitStop);
        Assert.Equal(1f, GameSettings.Default.ChangedHitStop(+4).HitStop);
    }

    [Fact]
    public void The_hit_stop_is_kept_in_the_file_and_read_back()
    {
        SettingsFile.Save(new GameSettings { HitStop = 0.3f }, FilePath);

        Assert.Contains("\"hitStop\": 0.3", File.ReadAllText(FilePath));
        Assert.Equal(0.3f, SettingsFile.Load(FilePath).HitStop, Tolerance);
    }

    [Fact]
    public void An_old_file_without_the_entry_loads_with_the_full_hit_stop_and_a_wild_value_is_brought_back()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, """{ "masterVolume": 0.5, "cameraShake": 0.2 }""");
        var old = SettingsFile.Load(FilePath);
        Assert.Equal(1f, old.HitStop);
        Assert.Equal(0.5f, old.MasterVolume, Tolerance);
        Assert.Equal(0.2f, old.CameraShake, Tolerance);

        File.WriteAllText(FilePath, """{ "hitStop": -4 }""");
        Assert.Equal(0f, SettingsFile.Load(FilePath).HitStop);
    }

    [Fact]
    public void The_menu_has_a_slider_under_the_camera_shake_that_follows_the_value_and_the_mouse()
    {
        var picture = Layout().Settings(MenuCanvas.For(854, 480), HitStopRow, new GameSettings { HitStop = 0.4f });

        Assert.Equal(MenuLayout.SettingsLabels.ToList().IndexOf("Camera shake") + 1, HitStopRow);
        Assert.Equal(0.4f, picture.Sliders[HitStopRow].Fraction, 0.001f);
        var row = picture.Rows[HitStopRow];
        var texts = picture.Texts.Where(text => text.Top >= row.Y && text.Top < row.Bottom).Select(text => text.Text);
        Assert.Equal(["Hit-stop", "40%"], texts);
        Assert.Equal(0.55f, SettingsSliderDrag.WithFraction(new GameSettings(), HitStopRow, 0.55f).HitStop, 0.001f);
        Assert.Equal(1f, SettingsSliderDrag.WithFraction(new GameSettings(), HitStopRow, 0.55f).CameraShake);
    }

    [Fact]
    public void Every_slider_of_the_page_takes_a_press_on_its_own_line_and_the_lines_above_and_below_it_end_there()
    {
        // The three pages: all six sliders (issue #1805).
        var audio = MenuLayout.SettingsLabels.ToList().IndexOf("Master volume");
        var last = MenuLayout.SettingsLabels.ToList().IndexOf("Mouse sensitivity");
        foreach (var selected in new[] { 0, audio, last })
        {
            var picture = Layout().Settings(MenuCanvas.For(854, 480), selected, new GameSettings());
            foreach (var slider in picture.Sliders)
            {
                var x = slider.Left + 10f;
                Assert.Equal(slider.Row, SettingsSliderDrag.SliderAt(picture.Sliders, new Vector2(x, slider.CentreY - 15f)));
                Assert.Equal(slider.Row, SettingsSliderDrag.SliderAt(picture.Sliders, new Vector2(x, slider.CentreY + 15f)));
            }
        }
    }

    [Fact]
    public void Every_slider_knows_its_row_below_switches_too_and_back_comes_last()
    {
        // The mouse takes the row from the slider itself (MenuSlider.Row, issue #1030), not from its place among them.
        var sliders = Enumerable.Range(0, SettingsRows.All.Count).Where(entry => SettingsRows.All[entry] is SliderRow).ToArray();

        Assert.Equal(6, sliders.Length);
        foreach (var entry in sliders)
        {
            var picture = Layout().Settings(MenuCanvas.For(854, 480), entry, new GameSettings());
            var slider = Assert.Single(picture.Sliders, s => s.Row == entry);
            Assert.Equal(picture.RowOf(entry).CentreY, slider.CentreY);
        }

        Assert.IsType<BackRow>(SettingsRows.All[^1]);
        Assert.Single(SettingsRows.All, row => row is BackRow);
    }

    [Fact]
    public void Every_row_changes_something_that_survives_a_restart_and_back_changes_nothing()
    {
        // A new row without its entry in the settings file fails here.
        foreach (var row in SettingsRows.All)
        {
            var changed = row.Changed(GameSettings.Default, -1);
            if (row is BackRow)
            {
                Assert.Equal(GameSettings.Default, changed);
                continue;
            }

            Assert.NotEqual(GameSettings.Default, changed);
            SettingsFile.Save(changed, FilePath);
            Assert.Equal(changed, SettingsFile.Load(FilePath));
        }
    }

    [Fact]
    public void Enter_or_a_click_moves_a_switch_on_and_leaves_a_slider_where_it_is()
    {
        var settings = GameSettings.Default with { MasterVolume = 0.5f, HitStop = 0.5f };
        foreach (var row in SettingsRows.All)
        {
            var clicked = row.Changed(settings, 0);
            if (row is SliderRow or BackRow)
            {
                Assert.Equal(settings, clicked);
            }
            else
            {
                Assert.NotEqual(settings, clicked);
            }
        }
    }

    [Theory]
    [InlineData(1f, Weapon.Blade, 4)]
    [InlineData(0.5f, Weapon.Blade, 2)]
    [InlineData(1f, Weapon.Club, 7)]
    [InlineData(0.5f, Weapon.Club, 4)]
    [InlineData(5f, Weapon.Club, 7)]
    public void The_setting_scales_how_long_the_picture_holds(float strength, Weapon weapon, int frames)
    {
        var hold = new HitStop(0, HitStopSettings.Default) { Strength = strength };
        hold.OnEvent(new TargetHitBy(7, 0, weapon));

        var held = 0;
        do
        {
            hold.Step(Frame);
            held++;
        }
        while (hold.WeaponSeconds <= 0f && held < 100);

        Assert.Equal(frames, held);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    public void Switched_off_nothing_holds(float strength)
    {
        var hold = new HitStop(0, HitStopSettings.Default) { Strength = strength };
        var from = new Vector3(0f, 0f, 5f);
        hold.Shown(7, from);

        hold.OnEvent(new TargetHitBy(7, 0, Weapon.Club));
        hold.Step(Frame);

        Assert.False(hold.IsHolding);
        Assert.Equal(Frame, hold.WeaponSeconds, Tolerance);
        Assert.Equal(Frame, hold.SecondsFor(7), Tolerance);
        Assert.Equal(new Vector3(0f, 0f, 6f), hold.Shown(7, new Vector3(0f, 0f, 6f)));
    }

    [Fact]
    public void The_game_hands_the_setting_to_the_picture_and_keeps_it_through_a_restart()
    {
        // The window code has no tests of its own: without these lines the slider would do nothing in the game.
        var game = RepositoryFiles.Find("src/SilverAndAsh.Game");
        var session = File.ReadAllText(Path.Combine(game, "RunSession.cs"));

        Assert.Contains("session.HitStopStrength = menus.Settings.HitStop;", File.ReadAllText(Path.Combine(game, "GameLoop.cs")));
        Assert.Equal(2, session.Split("new HitStop(Player.Id, HitStopSettings.Default) { Strength = HitStopStrength };").Length - 1);
        Assert.Contains("HitStop.Strength = value;", session);
    }

    // What the simulation holds after one tick.
    private readonly record struct State(Vector3 Player, int Health, float Yaw, Vector3 Ghoul, int GhoulHealth, int Events);

    // What the picture shows of it in the frame after that tick.
    private readonly record struct Shown(float WeaponSeconds, Vector3 Ghoul, Vector2 Camera);

    // The same inputs tick by tick, with the picture's side as the game runs it: the events of every tick, then one frame.
    private static (List<State> States, List<Shown> Picture, int Hits) Play(GameSettings settings)
    {
        var balance = Balance.Default with
        {
            Player = Balance.Default.Player with { MaxHealth = 100_000 },
            Ghoul = Balance.Default.Ghoul with { MaxHealth = 100_000 },
        };
        var world = new GameWorld(LevelParser.Parse("P\nG"), 1, balance);
        var hold = new HitStop(world.Player.Id, HitStopSettings.Default) { Strength = settings.HitStop };
        var shake = new HitShake(world.Player.Id, balance.HitShake);
        var states = new List<State>();
        var picture = new List<Shown>();
        var hits = 0;

        for (var tick = 0; tick < 600; tick++)
        {
            var look = new Vector2(tick % 90 < 45 ? 1f : -1f, 0f);
            world.Tick(PlayerInput.None with { Melee = tick % 20 == 0, Look = look });
            var toImpact = HitStop.SecondsToImpact(
                world.Player.Melee, world.Player.MeleeCooldown.DurationTicks * SimulationClock.SecondsPerTick);
            foreach (var gameEvent in world.Events)
            {
                hits += gameEvent is TargetHitBy ? 1 : 0;
                hold.OnEvent(gameEvent, toImpact);
                shake.OnEvent(gameEvent, toImpact);
            }

            hold.Step(Frame);
            shake.Step(Frame);
            var ghoul = world.Ghouls[0];
            states.Add(new State(world.Player.Position, world.Player.Health, world.Player.View.YawRadians, ghoul.Position,
                ghoul.Health, world.Events.Count));
            picture.Add(new Shown(hold.WeaponSeconds, hold.Shown(ghoul.Id, ghoul.ShownPosition),
                CameraShake.Offset(settings.CameraShake, shake.Offset(1f), Vector2.Zero, Vector2.Zero)));
        }

        return (states, picture, hits);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.5f, 0.5f)]
    [InlineData(1f, 0f)]
    [InlineData(0f, 1f)]
    public void With_every_setting_the_same_input_ends_in_the_same_game_state_tick_for_tick(float hitStop, float cameraShake)
    {
        var standard = Play(GameSettings.Default);
        var changed = Play(GameSettings.Default with { HitStop = hitStop, CameraShake = cameraShake });

        Assert.True(standard.Hits > 5, $"only {standard.Hits} hits: the run does not try the effects");
        Assert.Equal(standard.States, changed.States);
        // The setting did take effect: the picture of the run differs.
        Assert.NotEqual(standard.Picture, changed.Picture);
    }
}
