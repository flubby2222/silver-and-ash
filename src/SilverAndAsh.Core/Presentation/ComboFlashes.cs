using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>One flash of a combo hit: where it stands in the world and how far it has gone, 0 (new) to below 1 (gone).</summary>
public readonly record struct ComboFlash(Vector3 Place, float Age);

/// <summary>
/// The flash on a target when a player completes the combo of both hands on it (<see cref="ComboLanded"/>, issue #1016):
/// a short burst of light where the enemy was struck. No symbol and no text - the hit shows on the enemy. Counted in
/// ticks, so it stands still with the world; the game only draws it.
/// </summary>
/// <param name="playerId">The player whose screen this is; the combos of other players are ignored.</param>
public sealed class ComboFlashes(int playerId)
{
    /// <summary>How long a flash lives.</summary>
    public const float Seconds = 0.25f;

    /// <summary>The radius of the burst in the world, in metres.</summary>
    public const float RadiusMetres = 0.35f;

    /// <summary>The smallest radius in picture pixels, so a combo far off is still seen.</summary>
    public const int MinRadiusPx = 9;

    /// <summary>The largest radius in picture pixels, so a combo in melee does not fill the picture.</summary>
    public const int MaxRadiusPx = 48;

    private readonly int _lifeTicks = SimulationClock.SecondsToTicks(Seconds);
    private readonly List<(Vector3 Place, int Ticks)> _flashes = [];

    /// <summary>The flashes to draw now.</summary>
    public IReadOnlyList<ComboFlash> Current =>
        _flashes.Select(flash => new ComboFlash(flash.Place, (float)flash.Ticks / _lifeTicks)).ToList();

    /// <summary>Starts a flash if <paramref name="gameEvent"/> is a combo of this player.</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        if (gameEvent is ComboLanded { Place: { } place } combo && combo.PlayerId == playerId)
        {
            _flashes.Add((place, 0));
        }
    }

    /// <summary>One simulation tick goes by.</summary>
    public void Tick()
    {
        for (var i = _flashes.Count - 1; i >= 0; i--)
        {
            var (place, ticks) = _flashes[i];
            if (ticks + 1 >= _lifeTicks)
            {
                _flashes.RemoveAt(i);
            }
            else
            {
                _flashes[i] = (place, ticks + 1);
            }
        }
    }

    /// <summary>
    /// The radius in picture pixels of a flash <paramref name="distance"/> metres from the eye, in a picture
    /// <paramref name="pictureHeight"/> lines high: the burst has one size in the world, within its limits.
    /// </summary>
    public static int RadiusPx(float distance, int pictureHeight)
    {
        var pixelsPerMetre = pictureHeight / 2f / MathF.Tan(CameraFrame.FieldOfViewDegrees * MathF.PI / 360f) / MathF.Max(distance, 0.1f);
        return Math.Clamp((int)MathF.Round(RadiusMetres * pixelsPerMetre), MinRadiusPx, MaxRadiusPx);
    }
}
