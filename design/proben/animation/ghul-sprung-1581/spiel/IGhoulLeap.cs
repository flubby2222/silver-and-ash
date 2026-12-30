using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>Probe #1581, only for films, never on main: a leap that takes the ghoul over for a while.</summary>
public interface IGhoulLeap
{
    int Tick { get; }

    int LandsAt { get; }

    bool? Hit { get; }

    bool Active { get; }

    /// <summary>How fast the ghoul counts as moving while the leap has it: what its crawl goes by.</summary>
    Vector3 Velocity { get; }

    (Vector3 Position, Vector3 Facing)? Step(Ghoul ghoul, Player? target, ICollection<GameEvent> events);

    (float Phase, float Crawl)? Gait(float phase);

    GhoulPosture Posture(GhoulPosture shown);

    void Log(string file, Ghoul ghoul, GhoulPosture shown);
}
