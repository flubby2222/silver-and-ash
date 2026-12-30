using System.Numerics;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The mouse on the sliders of the settings (issue #426): a press puts the value at the pointer, holding the button
/// drags it both ways, letting go ends the drag - without a window, on the canvas of <see cref="MenuLayout.Settings"/>.
/// </summary>
public class SettingsSliderDragTests
{
    private const int Master = 1;

    private static readonly MenuParts Parts =
        MenuParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/menu/menu_parts.json")));

    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private static readonly HudLayout HudLayout = new(
        HudParts.Parse(File.ReadAllText(RepositoryFiles.Find("assets/hud/hud_parts.json"))), Font);

    private static readonly MenuLayout Layout = MenuLayout.For(Font, HudLayout);

    private static int SensitivityRow => MenuLayout.SettingsLabels.ToList().IndexOf("Mouse sensitivity");

    // The three volumes stand on the page "Audio", the sensitivity on "Controls" (issue #1805). The window passes the
    // sliders of the open page to a drag: those of "Audio" here, and for the sensitivity its own.
    private static readonly IReadOnlyList<MenuSlider> Audio = Layout.Settings(
        MenuCanvas.For(854, 480), MenuLayout.SettingsLabels.ToList().IndexOf("Master volume"), new GameSettings()).Sliders;

    private static readonly IReadOnlyList<MenuSlider> Controls =
        Layout.Settings(MenuCanvas.For(854, 480), SensitivityRow, new GameSettings()).Sliders;

    // All four in the order sensitivity, master, effects, ambience.
    private static readonly IReadOnlyList<MenuSlider> Sliders = [.. Controls, .. Audio];

    private static IReadOnlyList<MenuSlider> PageWith(int slider) => slider < Controls.Count ? Controls : Audio;

    private static float Trough => MenuLayout.SliderRight - MenuLayout.SliderLeft;

    [Fact]
    public void A_held_slider_follows_the_pointer_right_and_back_left()
    {
        var drag = new SettingsSliderDrag();
        var slider = Sliders[Master];
        var settings = new GameSettings { MasterVolume = 0.5f };

        settings = drag.Update(settings, Audio, At(slider, 0.5f), pressed: true, held: true);
        Assert.Equal(0.5f, settings.MasterVolume, 3);

        settings = drag.Update(settings, Audio, At(slider, 0.8f), pressed: false, held: true);
        Assert.Equal(0.8f, settings.MasterVolume, 3);

        // Back to the left - the bug of issue #426: the value must follow the pointer down again.
        settings = drag.Update(settings, Audio, At(slider, 0.3f), pressed: false, held: true);
        Assert.Equal(0.3f, settings.MasterVolume, 3);

        settings = drag.Update(settings, Audio, At(slider, 0.1f), pressed: false, held: true);
        Assert.Equal(0.1f, settings.MasterVolume, 3);
        Assert.Equal(slider.Row, drag.Row);
    }

    [Fact]
    public void Dragging_past_the_ends_stops_at_the_lowest_and_highest_value_and_leaves_other_rows_alone()
    {
        var drag = new SettingsSliderDrag();
        var slider = Sliders[Master];
        var settings = new GameSettings();

        settings = drag.Update(settings, Audio, At(slider, 0.5f), pressed: true, held: true);
        // Far left, and on another row's height: the dragged slider still follows the pointer.
        settings = drag.Update(settings, Audio, new Vector2(slider.Left - 200f, Sliders[3].CentreY), pressed: false, held: true);
        Assert.Equal(0f, settings.MasterVolume);
        Assert.Equal(1f, settings.AmbienceVolume);

        settings = drag.Update(settings, Audio, new Vector2(slider.Left + Trough + 200f, slider.CentreY), pressed: false, held: true);
        Assert.Equal(1f, settings.MasterVolume);
        Assert.Equal(1f, settings.MouseSensitivity);
        Assert.Equal(1f, settings.EffectsVolume);
    }

    [Theory]
    [InlineData(0, 0.75f)]
    [InlineData(1, 0.25f)]
    [InlineData(2, 0f)]
    [InlineData(3, 1f)]
    public void A_click_puts_the_slider_where_the_pointer_is(int row, float fraction)
    {
        var drag = new SettingsSliderDrag();

        var settings = drag.Update(new GameSettings(), PageWith(row), At(Sliders[row], fraction), pressed: true, held: true);

        Assert.Equal(Sliders[row].Row, drag.Row);
        Assert.Equal(fraction, Value(settings, row), 2);
    }

    [Fact]
    public void Letting_go_ends_the_drag()
    {
        var drag = new SettingsSliderDrag();
        var slider = Sliders[Master];
        var settings = drag.Update(new GameSettings(), Audio, At(slider, 0.4f), pressed: true, held: true);

        settings = drag.Update(settings, Audio, At(slider, 0.4f), pressed: false, held: false);
        Assert.Null(drag.Row);
        settings = drag.Update(settings, Audio, At(slider, 0.9f), pressed: false, held: false);

        Assert.Equal(0.4f, settings.MasterVolume, 3);
    }

    [Fact]
    public void A_drag_ended_while_the_button_is_down_does_not_come_back_on_the_next_visit()
    {
        // Review of #442: drag "Master", press Esc with the button still down, let go elsewhere, click "Settings" again.
        var drag = new SettingsSliderDrag();
        var slider = Sliders[Master];
        var settings = drag.Update(new GameSettings(), Audio, At(slider, 0.7f), pressed: true, held: true);

        drag.End();
        Assert.False(drag.IsDragging);

        // The page shows again while the click that opened it is still held: no press on a slider, so nothing moves.
        settings = drag.Update(settings, Audio, At(slider, 0.2f), pressed: false, held: true);
        settings = drag.Update(settings, Audio, At(slider, 0.1f), pressed: false, held: true);

        Assert.Equal(0.7f, settings.MasterVolume, 3);
        Assert.Null(drag.Row);
    }

    [Fact]
    public void A_drag_is_written_once_when_it_ends_not_on_every_frame()
    {
        var drag = new SettingsSliderDrag();
        var slider = Sliders[Master];
        var settings = new GameSettings();
        var unsaved = false;
        var writes = new List<float>();

        void Frame(float fraction, bool pressed, bool held)
        {
            var changed = drag.Update(settings, Audio, At(slider, fraction), pressed, held);
            unsaved |= changed != settings;
            settings = changed;
            if (drag.WriteNow(unsaved))
            {
                writes.Add(settings.MasterVolume);
                unsaved = false;
            }
        }

        Frame(0.5f, pressed: true, held: true);
        for (var fraction = 0.55f; fraction <= 0.951f; fraction += 0.05f)
        {
            Frame(fraction, pressed: false, held: true);
        }

        for (var fraction = 0.9f; fraction >= 0.199f; fraction -= 0.1f)
        {
            Frame(fraction, pressed: false, held: true);
        }

        Assert.Empty(writes);
        Assert.Equal(0.2f, settings.MasterVolume, 3);

        Frame(0.2f, pressed: false, held: false);
        Assert.Equal(0.2f, Assert.Single(writes), 3);

        // A drag ended by leaving the page is written, too.
        Frame(0.6f, pressed: true, held: true);
        Assert.Single(writes);
        drag.End();
        Assert.True(drag.WriteNow(unsaved));
    }

    [Fact]
    public void Without_a_drag_a_change_is_written_at_once()
    {
        var drag = new SettingsSliderDrag();

        Assert.True(drag.WriteNow(unsaved: true));
        Assert.False(drag.WriteNow(unsaved: false));
    }

    [Fact]
    public void A_press_on_a_label_or_beside_the_sliders_drags_nothing()
    {
        var drag = new SettingsSliderDrag();
        var slider = Sliders[Master];
        var settings = new GameSettings { MasterVolume = 0.6f };

        var onLabel = new Vector2(slider.Left - SettingsSliderDrag.Grab - 20f, slider.CentreY);
        settings = drag.Update(settings, Audio, onLabel, pressed: true, held: true);
        Assert.Null(drag.Row);
        settings = drag.Update(settings, Audio, At(slider, 0.1f), pressed: false, held: true);

        Assert.Equal(0.6f, settings.MasterVolume, 3);
    }

    [Fact]
    public void A_pointer_outside_the_window_leaves_the_value()
    {
        var drag = new SettingsSliderDrag();
        var settings = drag.Update(new GameSettings(), Audio, At(Sliders[Master], 0.5f), pressed: true, held: true);

        settings = drag.Update(settings, Audio, new Vector2(float.NaN, float.NaN), pressed: false, held: true);

        Assert.Equal(0.5f, settings.MasterVolume, 3);
    }

    [Theory]
    [InlineData(0f, GameSettings.MinMouseSensitivity)]
    [InlineData(1f, GameSettings.MaxMouseSensitivity)]
    [InlineData(0.5f, 1.6f)]
    [InlineData(0.52f, 1.7f)]
    public void The_sensitivity_lands_on_whole_steps(float fraction, float sensitivity)
    {
        var settings = SettingsSliderDrag.WithFraction(new GameSettings(), SensitivityRow, fraction);

        Assert.Equal(sensitivity, settings.MouseSensitivity, 3);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.3f)]
    [InlineData(0.71f)]
    [InlineData(1f)]
    public void The_pointer_on_the_drawn_knob_gives_back_its_value(float fraction)
    {
        foreach (var slider in Sliders)
        {
            var edge = Parts.Slider(slider.Left, slider.CentreY, fraction).EdgeX;

            Assert.Equal(fraction, SettingsSliderDrag.Fraction(slider, edge), 3);
        }
    }

    [Fact]
    public void The_grab_area_of_a_slider_keeps_off_its_label_and_its_value()
    {
        var settings = new GameSettings { MouseSensitivity = GameSettings.MaxMouseSensitivity };
        var picture = Layout.Settings(MenuCanvas.For(854, 480), 0, settings);
        var audio = Layout.Settings(MenuCanvas.For(854, 480), MenuLayout.SettingsLabels.ToList().IndexOf("Master volume"), settings);
        var end = Layout.Settings(MenuCanvas.For(854, 480), SensitivityRow, settings);

        // All six sliders, over the three pages (issue #1805).
        Assert.Equal(6, picture.Sliders.Concat(audio.Sliders).Concat(end.Sliders).Select(slider => slider.Row).Distinct().Count());
        foreach (var page in new[] { picture, audio, end })
        {
            foreach (var slider in page.Sliders)
            {
                var row = page.RowOf(slider.Row);
                var texts = page.Texts.Where(text => row.Encloses(Layout.Bounds(text))).Select(Layout.Bounds).ToArray();
                Assert.Equal(2, texts.Length);
                Assert.Null(SettingsSliderDrag.SliderAt(page.Sliders, new Vector2(texts[0].Right, slider.CentreY)));
                Assert.Null(SettingsSliderDrag.SliderAt(page.Sliders, new Vector2(texts[1].X, slider.CentreY)));
                Assert.Equal(slider.Row, SettingsSliderDrag.SliderAt(page.Sliders, At(slider, 0f)));
                Assert.Equal(slider.Row, SettingsSliderDrag.SliderAt(page.Sliders, At(slider, 1f)));
            }
        }

        // The first switch below the sliders has none (nor have Display and Back).
        Assert.Null(SettingsSliderDrag.SliderAt(picture.Sliders, new Vector2(picture.Sliders[0].Left + 10f, picture.RowOf(MenuLayout.HealthBarsRow).CentreY)));
    }

    private static Vector2 At(MenuSlider slider, float fraction) => new(slider.Left + (Trough * fraction), slider.CentreY);

    private static float Value(GameSettings settings, int row) => row switch
    {
        0 => (settings.MouseSensitivity - GameSettings.MinMouseSensitivity) / (GameSettings.MaxMouseSensitivity - GameSettings.MinMouseSensitivity),
        1 => settings.MasterVolume,
        2 => settings.EffectsVolume,
        _ => settings.AmbienceVolume,
    };
}
