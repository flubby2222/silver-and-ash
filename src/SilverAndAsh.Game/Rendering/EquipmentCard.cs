using Raylib_cs;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Game.Rendering;

/// <summary>
/// The card of a piece of equipment (issues #317, #1311): while a player looks at one, its card on the left and their
/// stats on the right; after taking it, the card alone for a few seconds - away from the crosshair, the prompts and the
/// displays in the corners. Both are drawn by <see cref="GearView"/> in the look C1. A Vampiric find also gets a short
/// blood-red glow from the screen edges. Pure presentation.
/// </summary>
internal sealed class EquipmentCard
{
    /// <summary>How long the card is shown, in seconds (fading in and out included).</summary>
    public const float Duration = 4.5f;

    private const float FadeIn = 0.25f;
    private const float FadeOut = 0.6f;
    private const float FlashDuration = 0.9f;

    private static readonly Color VampireEdge = new(120, 0, 14, 255);

    private Equipment? _piece;
    private float _seconds;
    private float _flash;

    /// <summary>Starts the card when <paramref name="playerId"/> took a piece - a new find replaces the one shown.</summary>
    public void OnEvent(GameEvent gameEvent, int playerId)
    {
        if (gameEvent is not EquipmentTaken taken || taken.PlayerId != playerId)
        {
            return;
        }

        _piece = taken.Piece;
        _seconds = 0f;
        _flash = taken.Tier == ItemTier.Vampiric ? 1f : 0f;
    }

    public void Update(float frameSeconds)
    {
        _flash = MathF.Max(0f, _flash - frameSeconds / FlashDuration);
        if (_piece is null)
        {
            return;
        }

        _seconds += frameSeconds;
        if (_seconds >= Duration)
        {
            _piece = null;
        }
    }

    /// <summary>
    /// Draws what a piece of equipment shows: while <paramref name="player"/> looks at one, its card on the left and
    /// their stats on the right (issue #1311); otherwise the card of the piece they took last, for a few seconds, without
    /// the panel. The Vampiric flash comes on top in both cases. With <paramref name="shown"/> false (a window lies over
    /// the picture, see <see cref="WorldHintRules"/>) only the flash is drawn. A piece a blow on its way has dropped
    /// (<paramref name="blows"/>, issue #1558) is not seen yet and has no card.
    /// </summary>
    public void Draw(HudView? hud, GameWorld world, Player player, HeldBlows blows, int pictureWidth, int pictureHeight, bool shown)
    {
        DrawFlash();
        if (hud is null || !shown)
        {
            return;
        }

        if (!blows.Hides(world.InteractionTarget(player)) && GearFocus.Of(world, player) is { } focus)
        {
            GearView.Draw(hud, focus.Card, focus, pictureWidth, pictureHeight, 1f, world.Ticks);
            return;
        }

        if (_piece is not { } piece)
        {
            return;
        }

        var fade = Math.Clamp(MathF.Min(_seconds / FadeIn, (Duration - _seconds) / FadeOut), 0f, 1f);
        var card = GearCards.Of(world, player, piece);
        GearView.Draw(hud, card, null, pictureWidth, pictureHeight, fade, world.Ticks);
    }

    /// <summary>The Vampiric find: a short, dark blood-red glow from the screen edges - softer than being hit.</summary>
    private void DrawFlash()
    {
        if (_flash <= 0f)
        {
            return;
        }

        var width = Raylib.GetScreenWidth();
        var height = Raylib.GetScreenHeight();
        var edge = new Color(VampireEdge.R, VampireEdge.G, VampireEdge.B, (byte)(130 * _flash * _flash));
        var clear = new Color(VampireEdge.R, VampireEdge.G, VampireEdge.B, (byte)0);
        var band = Math.Max(width, height) / 7;
        Raylib.DrawRectangleGradientH(0, 0, band, height, edge, clear);
        Raylib.DrawRectangleGradientH(width - band, 0, band, height, clear, edge);
        Raylib.DrawRectangleGradientV(0, 0, width, band, edge, clear);
        Raylib.DrawRectangleGradientV(0, height - band, width, band, clear, edge);
    }
}
