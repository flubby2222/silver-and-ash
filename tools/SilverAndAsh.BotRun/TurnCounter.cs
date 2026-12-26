using System.Numerics;

namespace SilverAndAsh.BotRun;

/// <summary>
/// Counts how often a walker turns round (issue #1509): a flat step against the one before, by more than 120 degrees.
/// Standing still, and steps under a millimetre, change nothing. A walker that goes to and fro counts one per turn.
/// </summary>
internal sealed class TurnCounter(Vector3 start)
{
    private Vector3 _at = start;
    private Vector3 _heading;

    public int Turns { get; private set; }

    /// <summary>Takes in where the walker is now.</summary>
    public void Step(Vector3 position)
    {
        var step = (position - _at) with { Y = 0f };
        _at = position;
        if (step.Length() <= 0.001f)
        {
            return;
        }

        var heading = Vector3.Normalize(step);
        Turns += Vector3.Dot(heading, _heading) < -0.5f ? 1 : 0;
        _heading = heading;
    }
}
