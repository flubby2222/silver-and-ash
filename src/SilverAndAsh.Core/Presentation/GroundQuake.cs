using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The trembling of the ground as a small turn of the camera (issue #1329): a stone that lands
/// (<see cref="StoneLanded"/>) or a cracked wall that breaks (<see cref="WallBroken"/>) shakes the picture for a moment.
/// Pure picture, no randomness: the turn is a fixed wave of the age. <see cref="Offset"/> is the raw turn at full strength;
/// the setting "camera shake" scales it with all other shakes in one place, <see cref="CameraShake"/>.
/// </summary>
public sealed class GroundQuake
{
    private const float QuakeSeconds = 1.5f;
    private const float QuakeRadians = 0.02f;
    private const float StoneStrength = 0.25f;
    private const float WallStrength = 0.45f;

    private float _quake;
    private float _time;

    /// <summary>Reads one event of the tick; a landed stone or a broken wall starts (or renews) the trembling.</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case StoneLanded:
                _quake = MathF.Max(_quake, StoneStrength);
                break;
            case WallBroken:
                _quake = MathF.Max(_quake, WallStrength);
                break;
        }
    }

    /// <summary>Lets <paramref name="frameSeconds"/> of real time pass; call once per frame, after the events.</summary>
    public void Step(float frameSeconds)
    {
        _time += frameSeconds;
        _quake = MathF.Max(0f, _quake - (frameSeconds / QuakeSeconds));
    }

    /// <summary>The turn of the camera as (right, up) in radians at full strength - add it to the looking direction.</summary>
    public Vector2 Offset() =>
        new Vector2(MathF.Sin(_time * 41f), MathF.Sin(_time * 57f)) * QuakeRadians * MathF.Sqrt(_quake);
}
