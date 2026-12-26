namespace SilverAndAsh.Core.Presentation;

/// <summary>How the whip's loop hangs from the handle: swung to the front or back by <paramref name="Sway"/> degrees and curled tighter by <paramref name="Tension"/> (0 to 1).</summary>
public readonly record struct WhipLoop(float Sway, float Tension);

/// <summary>
/// The charge of the whip as it is seen (issue #983, version A "Spannen"), one per pair of hands: the loop curls tighter the
/// longer the charge is held, and it swings like a pendulum from the pull of the arm that draws back. The release hands the
/// loop to the strike as it is (<see cref="Released"/>), so the lash leaves it without a jump. It replaces the whirling loop.
/// </summary>
public sealed class WhipCharge
{
    private const float Omega = 9f;          // how fast the loop swings (1/s)
    private const float Damping = 0.22f;     // 1 = it does not swing over
    private const float PullDegrees = 91f;   // how strongly the arm's pull drives it
    private const float LongestStep = 1f / 60f;

    private float _speed;       // of the sway, degrees per second
    private float _windUp;

    /// <summary>The loop as of the last <see cref="Step"/>.</summary>
    public WhipLoop Loop { get; private set; }

    /// <summary>The loop as it was when the last swing began.</summary>
    public WhipLoop Released { get; private set; }

    /// <summary>A swing begins: the loop as it is goes over into the strike, and the one the lash returns to hangs still.</summary>
    public void Release()
    {
        Released = Loop;
        Loop = default;
        _speed = 0f;
    }

    /// <summary>One frame later. <paramref name="fraction"/>: how far the weapon is charged; <paramref name="windUp"/>: how far the arm is drawn back (both 0 to 1).</summary>
    public void Step(float frameSeconds, float windUp, bool charging, float fraction)
    {
        var pull = (windUp - _windUp) / MathF.Max(frameSeconds, 1e-4f);
        _windUp = windUp;

        // A long frame goes in short steps, so the pendulum swings the same at any frame rate.
        var steps = Math.Clamp((int)MathF.Ceiling((frameSeconds / LongestStep) - 0.01f), 1, 60);
        var seconds = frameSeconds / steps;
        var sway = Loop.Sway;
        for (var step = 0; step < steps; step++)
        {
            _speed += ((-Omega * Omega * sway) - (2f * Damping * Omega * _speed) + (PullDegrees * pull)) * seconds;
            sway += _speed * seconds;
        }

        // Not charging any more without a swing, the loop opens as the arm comes back.
        Loop = new WhipLoop(sway, charging ? fraction : MathF.Min(Loop.Tension, windUp));
    }
}
