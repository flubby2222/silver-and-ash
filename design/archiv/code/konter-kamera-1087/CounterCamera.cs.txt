using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>How the camera answers a counter (issue #1087). Three candidates until one is chosen; the game itself uses <see cref="None"/> until then.</summary>
public enum CounterCamera
{
    /// <summary>Not at all: only the shake of the hit itself (<see cref="HitShake"/>).</summary>
    None,

    /// <summary>A shake, about twice as strong and nearly twice as long as that of a heavy hit.</summary>
    Shake,

    /// <summary>The picture jumps a little closer and eases back.</summary>
    ZoomIn,

    /// <summary>The picture jumps a little wider and eases back.</summary>
    ZoomOut,
}

/// <summary>
/// The zoom of one player's camera when a counter lands (issue #1087, <see cref="CounterLanded"/>): there within three ticks, held
/// while the hit-stop holds the enemy, then eased back while it flies. Pure picture: the middle of the picture stays where it is, and
/// aim, hit tests and the simulation never see it. The setting "camera shake" scales it (<see cref="CameraShake.Zoom"/>).
/// </summary>
public sealed class CounterZoom(int playerId, CounterCamera camera)
{
    /// <summary>How much bigger the picture gets at the peak of <see cref="CounterCamera.ZoomIn"/>.</summary>
    public const float In = 1.12f;

    /// <summary>The same for <see cref="CounterCamera.ZoomOut"/>: smaller.</summary>
    public const float Out = 0.89f;

    private const float RiseSeconds = 3f * SimulationClock.SecondsPerTick;
    private const float HoldSeconds = 4f * SimulationClock.SecondsPerTick;
    private const float BackSeconds = 17f * SimulationClock.SecondsPerTick;

    private float _age = float.PositiveInfinity;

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

    /// <summary>How much bigger the picture is now at full strength: 1 = as ever.</summary>
    public float Magnification => camera switch
    {
        CounterCamera.ZoomIn => 1f + ((In - 1f) * Share),
        CounterCamera.ZoomOut => 1f + ((Out - 1f) * Share),
        _ => 1f,
    };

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
}
