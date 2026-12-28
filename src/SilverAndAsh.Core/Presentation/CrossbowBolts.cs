using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The bolts of the crossbow skeletons in the picture (issue #334): which projectiles they are, their trails, and those
/// that stick in the stone for a while. Read once per tick; the rules never read it.
/// </summary>
public sealed class CrossbowBolts
{
    /// <summary>A pale, narrow band as behind the throwing knife, shorter: the bolt is slow. A player must see it coming.</summary>
    public static readonly TrailLook Trail = new(
        Length: 1.2f, Width: 0.045f, Behind: 0.3f, Clear: 0f, Hand: Vector2.Zero, Converge: 0f,
        Red: 214, Green: 204, Blue: 176, Opacity: [130, 80, 40]);

    /// <summary>A bolt in stone is seen this many ticks.</summary>
    public const int SticksFor = 240;

    // The bolt flies thicker and longer than the one on the crossbow: seen from the front it would be a dot.
    private static readonly Vector3 InFlight = new(2.2f, 2.2f, 1.4f);

    /// <summary>The middle of the bolt in the model at rest.</summary>
    public static readonly Vector3 Middle = new(0.055f, 1.432f, 0.78f);

    /// <summary>The parts of the model that are the bolt (order of <see cref="CrossbowSkeletonLook.Parts"/>).</summary>
    public static IReadOnlyList<int> Parts { get; } = [CrossbowSkeletonBones.Bolt, CrossbowSkeletonBones.BoltTip];

    // A bolt stops at most this far before what it met (metres): the steps it flies in.
    private const float ToTheSurface = 0.05f;

    // How deep its point is in the stone.
    private const float Deep = 0.1f;
    private const float Tip = 1.05f - 0.78f;

    private readonly Dictionary<int, Vector3> _flying = [];
    private readonly List<(Vector3 Origin, Vector3 Direction)> _shots = [];
    private readonly List<(Vector3 Point, Vector3 Direction, Vector3 Met, int Ticks, int? LostProp)> _stuck = [];
    private GameWorld? _world;

    /// <summary>The trails of the bolts in flight.</summary>
    public FlightTrails Trails { get; } = new(Trail, FlightTrail.OfBloodBolt);

    /// <summary>The bolts that stick in the stone: where the middle of each is and along what it flew.</summary>
    public IEnumerable<(Vector3 Point, Vector3 Direction)> Stuck => _stuck.Select(bolt => (bolt.Point, bolt.Direction));

    /// <summary>
    /// Reads one event of the tick. True if it is about one of these bolts - then no blood splashes there. A bolt that
    /// sticks in a prop that breaks or falls (issue #1443) goes with it: <see cref="Tick(GameWorld)"/> says when.
    /// </summary>
    public bool OnEvent(GameEvent gameEvent)
    {
        switch (gameEvent)
        {
            case CrossbowSkeletonShot shot:
                _shots.Add((shot.Origin, shot.Direction));
                return true;
            case ProjectileFired fired when _shots.FindIndex(shot => shot.Origin == fired.Origin) is >= 0 and var i:
                _flying[fired.ProjectileId] = _shots[i].Direction;
                _shots.RemoveAt(i);
                return true;
            case ProjectileImpact impact when _flying.Remove(impact.ProjectileId, out var direction):
                Trails.OnEvent(gameEvent);
                _stuck.Add((impact.Point + (direction * (Deep - (Tip * InFlight.Z))), direction, impact.Point + (direction * ToTheSurface), 0, null));
                return true;
            case ProjectileHitPlayer hit when _flying.Remove(hit.ProjectileId):
            case ProjectileParried parried when _flying.Remove(parried.ProjectileId):
                Trails.OnEvent(gameEvent);
                return true;
            case PropBroken broken:
                Lose(broken.PropId, broken.Prop);
                return false;
            case PropFalling falling:
                Lose(falling.PropId, falling.Fall.From);
                return false;
            default:
                return false;
        }
    }

    /// <summary>
    /// One tick of <paramref name="world"/> on, after its events. A bolt in a prop that broke or falls is gone in the tick
    /// in which that is seen, not when the rules say so (<see cref="PropImpact.GoneFromTick"/>): until then the prop still
    /// stands in the picture. In another world nothing is left of the last one.
    /// </summary>
    public void Tick(GameWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (_world is not null && !ReferenceEquals(world, _world))
        {
            _stuck.Clear();
            _flying.Clear();
        }

        _world = world;
        Tick(world.Projectiles);
        _stuck.RemoveAll(bolt => bolt.LostProp is { } id && !(PropImpact.GoneFromTick(world, world.Props[id]) > world.Ticks));
    }

    // The bolts in this prop go with it.
    private void Lose(int id, Prop prop)
    {
        for (var i = 0; i < _stuck.Count; i++)
        {
            if (prop.Contains(_stuck[i].Met))
            {
                _stuck[i] = _stuck[i] with { LostProp = id };
            }
        }
    }

    internal void Tick(IReadOnlyList<Projectile> projectiles)
    {
        ArgumentNullException.ThrowIfNull(projectiles);
        _shots.Clear();
        Trails.Step([.. projectiles.Where(projectile => projectile.Kind == ProjectileKind.CrossbowBolt)]);
        for (var i = _stuck.Count - 1; i >= 0; i--)
        {
            _stuck[i] = _stuck[i] with { Ticks = _stuck[i].Ticks + 1 };
            if (_stuck[i].Ticks > SticksFor)
            {
                _stuck.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Where the part <paramref name="pivot"/> belongs to (shaft or point of the bolt; the pivot as in the model) is drawn
    /// for a bolt with its middle at <paramref name="centre"/>, flying along <paramref name="direction"/> (length 1).
    /// </summary>
    public static BonePlacement Place(Vector3 pivot, Vector3 centre, Vector3 direction)
    {
        var flat = new Vector2(direction.X, direction.Z).Length();
        var turn = Quaternion.CreateFromYawPitchRoll(MathF.Atan2(direction.X, direction.Z), -MathF.Atan2(direction.Y, flat), 0f);
        return new BonePlacement(turn, centre + Vector3.Transform((pivot - Middle) * InFlight, turn), InFlight);
    }
}
