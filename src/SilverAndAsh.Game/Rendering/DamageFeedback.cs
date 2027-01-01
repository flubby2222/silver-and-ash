using System.Numerics;
using Raylib_cs;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// What the player sees when hurt (the picture darkening for a moment is <see cref="ScreenEffectsView"/>, issue #370; the
/// shake of the camera is <see cref="SilverAndAsh.Core.Presentation.HitShake"/>, issue #1021).
/// At death the picture turns red (the end screen with "YOU DIED" follows). When healed, "+50" rises next to the health bar.
/// (A level up shows the bonus window instead - <see cref="BoonWindow"/>.) Pure presentation - Core reports
/// <see cref="PlayerHit"/>, <see cref="PlayerDied"/> and <see cref="PlayerHealed"/>. (The trembling of the ground when a
/// stone lands or a wall breaks is <see cref="SilverAndAsh.Core.Presentation.GroundQuake"/>, issue #1329.)
/// </summary>
internal sealed class DamageFeedback
{
    private const float HealSeconds = 1.2f;
    private const float DeathFadeSeconds = 1f;

    private float _deathFade;
    private bool _isDead;
    private float _time;
    private float _heal;
    private int _healAmount;

    public void OnEvent(GameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case PlayerHealed healed:
                _heal = 1f;
                _healAmount = healed.Amount;
                break;
            case PlayerDied:
                _isDead = true;
                break;
        }
    }

    public void Update(float frameSeconds)
    {
        _time += frameSeconds;
        _heal = MathF.Max(0f, _heal - frameSeconds / HealSeconds);
        if (_isDead)
        {
            _deathFade = MathF.Min(1f, _deathFade + frameSeconds / DeathFadeSeconds);
        }
    }

    /// <summary>The red of the death screen, part of the picture. Call after the 3D picture, before the HUD.</summary>
    public void DrawDeathFade()
    {
        if (_deathFade > 0f)
        {
            // Only the red: "YOU DIED" with the numbers of the run follows on the end screen.
            Raylib.DrawRectangle(0, 0, Raylib.GetScreenWidth(), Raylib.GetScreenHeight(), new Color(90, 0, 8, (int)(170 * _deathFade)));
        }
    }

    /// <summary>
    /// The number of a heal beside the health bar, part of the HUD over the picture <paramref name="pictureWidth"/> x
    /// <paramref name="pictureHeight"/>; beside the corner left <paramref name="free"/> for a camera (issue #1278).
    /// </summary>
    public void DrawHealNumber(FreeCorner free, int pictureWidth, int pictureHeight)
    {
        var height = Raylib.GetScreenHeight();

        if (_heal > 0f)
        {
            // "+50" bottom left, clear of the minimap (issue #1463), rising a little and fading out.
            var text = $"+{_healAmount}";
            var rise = (int)(18 * (1f - _heal));
            var screen = Letterbox.Fit(pictureWidth, pictureHeight, Raylib.GetScreenWidth(), height);
            var x = free.ClearOfFreeArea(MinimapLayout.ClearOfMinimap(250, height), HudCanvas.For(pictureWidth), screen);
            PixelText.Draw(text, x, height - 70 - rise, 24, new Color(235, 205, 120, (int)(255 * MathF.Min(1f, _heal * 2f))));
        }
    }
}
