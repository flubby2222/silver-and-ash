using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The damage numbers and flashes of impacts (issue #1035) that are still on their way in one player's picture. A flight
/// begins in the tick of the blow, but the hit-stop (<see cref="HitStop"/>) holds the drawn figure for a moment, so it
/// reaches the wall or the other body later: the hit of an impact waits here until the figure is drawn there. All impacts of
/// one tick wait for each other, so both of a collision show with the hurled one. Only the picture: the events of the tick
/// and the world stay as they are, and every other event passes at once.
/// </summary>
public sealed class HeldImpacts(HitStop hitStop)
{
    // Metres: a figure drawn this near to its place is there.
    private const float There = 0.1f;

    // One impact still on its way: where it happens, and where the figure was drawn when it did (null: not held then).
    private sealed record Way(int TargetId, Vector3 Place, Vector3? From);

    private sealed record Volley(List<Way> Ways, List<GameEvent> Hits);

    private readonly List<Volley> _waiting = [];
    private readonly List<GameEvent> _shown = [];

    /// <summary>What the last <see cref="Read"/> returned.</summary>
    public IReadOnlyList<GameEvent> Shown => _shown;

    /// <summary>
    /// Takes the events of one tick as the picture shows them (<see cref="HeldBlows.Shown"/>) and returns them without the
    /// hits of impacts that still wait, with those that have arrived. Call once for every tick in which the world went on.
    /// </summary>
    public IReadOnlyList<GameEvent> Read(IReadOnlyList<GameEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        _shown.Clear();
        var volley = new Volley([], []);
        int? struck = null;   // the target whose impact was just named: its hit is the next one
        foreach (var gameEvent in events)
        {
            if (gameEvent is EnemyImpact { Place: { } place } impact)
            {
                volley.Ways.Add(new Way(impact.TargetId, place, hitStop.HeldAt(impact.TargetId)));
                struck = impact.TargetId;
            }
            else if (struck is { } id && DamageNumbers.TargetOf(gameEvent) == id)
            {
                volley.Hits.Add(gameEvent);
                struck = null;
                continue;
            }

            _shown.Add(gameEvent);
        }

        if (volley.Hits.Count > 0)
        {
            _waiting.Add(volley);
        }

        // A blow of this very tick holds its target only after this (HitStop.OnEvent): such a volley is looked at next tick.
        foreach (var arrived in _waiting.Where(entry => entry.Ways.All(way => Arrived(way, events))).ToList())
        {
            _shown.AddRange(arrived.Hits);
            _waiting.Remove(arrived);
        }

        return _shown;
    }

    private bool Arrived(Way way, IReadOnlyList<GameEvent> events)
    {
        if (events.Any(gameEvent => gameEvent is TargetHitBy hit && hit.TargetId == way.TargetId))
        {
            return false;
        }

        if (hitStop.HeldAt(way.TargetId) is not { } drawn)
        {
            return true;
        }

        // There, or past it along the way the figure had still to go: it slides on along a wall or a column.
        var toGo = ImpactGeometry.Flat(way.Place - (way.From ?? drawn));
        var past = ImpactGeometry.Flat(drawn - way.Place);
        return past.Length() <= There || Vector2.Dot(past, toGo) > 0f;
    }
}
