using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The zoom of one player's camera when a counter lands (issue #1087, <see cref="CounterLanded"/>): the picture jumps a little closer
/// within three ticks, is held while the hit-stop holds the enemy, then eases back while it flies. Pure picture: its middle stays where
/// it is, and aim, hit tests and the simulation never see it. The setting "camera shake" scales it (<see cref="CameraShake.Zoom"/>).
/// </summary>
public sealed class CounterZoom(int playerId)
{
    /// <summary>How much bigger the picture gets at the peak.</summary>
    public const float Peak = 1.12f;

    private const float RiseSeconds = 3f * SimulationClock.SecondsPerTick;
    private const float HoldSeconds = 4f * SimulationClock.SecondsPerTick;
    private const float BackSeconds = 17f * SimulationClock.SecondsPerTick;

    private float _age = float.PositiveInfinity;

    /// <summary>How much bigger the picture is now at full strength: 1 = as ever.</summary>
    public float Magnification => 1f + ((Peak - 1f) * Share);

    // 0 to 1: quickly there (most of the way in the first tick), held, softly back.
    private float Share
    {
        get
        {
            if (_age < RiseSeconds)
            {
                var left = 1f - (_age / RiseSeconds);
                return 1f - (left * left);
            }

            var back = Math.Clamp((_age - RiseSeconds - HoldSeconds) / BackSeconds, 0f, 1f);
            return 1f - (back * back * (3f - (2f * back)));
        }
    }

    /// <summary>Reads one event of the tick. Several enemies countered by one swing land in the same tick: that is one zoom.</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        if (gameEvent is CounterLanded landed && landed.PlayerId == playerId)
        {
            _age = 0f;
        }
    }

    /// <summary>Lets <paramref name="frameSeconds"/> of real time pass; call once per frame, after the events.</summary>
    public void Step(float frameSeconds) => _age += frameSeconds;
}
