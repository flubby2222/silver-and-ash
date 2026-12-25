using System.Numerics;
using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Where the picture puts the knives that stick in stone (issues #1613, #1629): at the place of their mark
/// (<see cref="ShotMarks"/>), which at a door or a wall piece is not where Core has them. Core's knives stay where they
/// are; a knife in a body, or one never reported here, is drawn where Core says.
/// </summary>
public sealed class StuckKnifePlaces
{
    // How far beside its flight a knife that found nothing to stick in (a gap between bars) looks for something drawn.
    private static readonly float[] Beside = [0.03f, 0.06f, 0.1f, 0.15f];

    // The knives of this tick that stuck in stone, until the impact that goes with each.
    private readonly List<(int Id, Vector3 Point)> _thrown = [];

    // Null: nothing drawn to stick in - the knife is not shown.
    private readonly Dictionary<int, MarkPlace?> _places = [];

    /// <summary>Call for every event of a tick, before <see cref="Put"/> for it.</summary>
    public void OnEvent(GameEvent gameEvent)
    {
        if (gameEvent is KnifeStuck { TargetId: null } stuck)
        {
            _thrown.Add((stuck.KnifeId, stuck.Point));
        }
    }

    /// <summary>
    /// The impact in stone that goes with a knife, and <paramref name="place"/>, where <see cref="ShotMarks.Place"/> put
    /// its mark in <paramref name="world"/>. Ignored for any other impact.
    /// </summary>
    public void Put(BulletImpact impact, MarkPlace? place, DrawnWorld world)
    {
        ArgumentNullException.ThrowIfNull(impact);
        var index = _thrown.FindIndex(knife => knife.Point == impact.Point);
        if (impact.Weapon != WeaponKind.ThrowingKnives || index < 0)
        {
            return;
        }

        _places[_thrown[index].Id] = place ?? PlaceBeside(impact, world);
        _thrown.RemoveAt(index);
    }

    /// <summary>
    /// Where the point of <paramref name="knife"/> is drawn, or null for not at all: what it stuck in has moved away (a
    /// door that opened).
    /// </summary>
    public Vector3? PointOf(StuckKnife knife)
    {
        ArgumentNullException.ThrowIfNull(knife);
        if (!_places.TryGetValue(knife.Id, out var place))
        {
            return knife.Point;
        }

        return place is { IsStillThere: true } ? place.Point : null;
    }

    /// <summary>
    /// Once after the events of a tick: forgets the knives that are not among <paramref name="stuck"/> any more, and
    /// those no impact came for.
    /// </summary>
    public void Keep(IReadOnlyList<StuckKnife> stuck)
    {
        _thrown.Clear();
        foreach (var id in _places.Keys.Where(id => stuck.All(knife => knife.Id != id)).ToList())
        {
            _places.Remove(id);
        }
    }

    // The nearest to the flight of the knife that has something drawn: the bar beside the gap it flew into.
    private static MarkPlace? PlaceBeside(BulletImpact impact, DrawnWorld world)
    {
        var across = Vector3.Cross(impact.Normal, MathF.Abs(impact.Normal.Y) > 0.9f ? Vector3.UnitZ : Vector3.UnitY);
        var up = Vector3.Cross(across, impact.Normal);
        foreach (var far in Beside)
        {
            foreach (var side in (Vector3[])[across, -across, up, -up])
            {
                if (ShotMarks.Place(impact with { Point = impact.Point + (side * far) }, world) is { } place)
                {
                    return place;
                }
            }
        }

        return null;
    }
}
