using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// What a figure that backs away (<see cref="EscapeRoute"/>) remembers of its flight from players who stand still (the
/// crossbow skeleton, issue #334). Each tick of its own a way out can look good and yet lead nowhere: to and fro in a dead
/// end, or round a pillar and back again. If running brings it no farther away, or it only ever gets out of sight close
/// by, the flight is hopeless: it stands with its back to the wall until a player moves.
/// </summary>
internal sealed class EscapeMemory
{
    /// <summary>A player who is still this close to where he stood has not moved, in metres.</summary>
    public const float SamePlace = 1f;

    /// <summary>
    /// So long it runs without getting farther away than it was, in ticks. Ticks in which it does not move at all do not
    /// count: it is held by something then, which is a fault to be seen (bot mode "stuck") and no flight.
    /// </summary>
    public const int Patience = 120;

    /// <summary>So often it turns back on the run without getting farther away than it was.</summary>
    public const int MostTurns = 3;

    /// <summary>So often it gets out of sight close by and comes back.</summary>
    public const int MostHidings = 2;

    // Getting farther away by less than this is none, in metres.
    private const float LeastGain = 0.1f;

    // A tick in which it moved less than this it did not run, in metres.
    private const float LeastStep = 0.0005f;

    private readonly List<Vector3> _stood = [];
    private float _farthest;
    private Vector3 _last;
    private int _ticksWithoutGain;
    private int _turns;
    private Vector3? _heading;
    private int _hidings;

    /// <summary>True if running away from where the players stand has turned out to be of no use.</summary>
    public bool IsHopeless =>
        _ticksWithoutGain >= Patience || _turns >= MostTurns || _hidings >= MostHidings;

    /// <summary>Every tick: once a player it ran from is somewhere else (or dead), everything is open again.</summary>
    public void Watch(IReadOnlyList<Player> players)
    {
        if (_stood.Any(place => !players.Any(player => !player.IsDead && IsSamePlace(player.Position, place))))
        {
            Forget();
        }
    }

    /// <summary>A tick of running from <paramref name="threats"/>, the feet of the players who are too near (at least one).</summary>
    public void Run(Vector3 position, IReadOnlyList<Vector3> threats)
    {
        var moved = EnemySteering.FlatDistance(position, _last) >= LeastStep;
        _last = position;
        var distance = threats.Min(threat => EnemySteering.FlatDistance(position, threat));
        if (threats.Any(threat => !_stood.Any(place => IsSamePlace(threat, place))))
        {
            Forget();
            _stood.AddRange(threats);
            _farthest = distance;
        }
        else if (distance >= _farthest + LeastGain)
        {
            _farthest = distance;
            _ticksWithoutGain = 0;
            _turns = 0;
        }
        else if (moved)
        {
            _ticksWithoutGain++;
        }
    }

    /// <summary>The direction (length 1) it runs in this tick: turning back counts, a bend does not.</summary>
    public void Head(Vector3 way)
    {
        var along = _heading is { } last ? Vector3.Dot(last, way) : 1f;
        if (along < -0.5f)
        {
            _turns++;
        }

        if (MathF.Abs(along) > 0.5f)
        {
            _heading = way;
        }
    }

    /// <summary>It sees nobody any more: got away, or only out of sight closer than <paramref name="farEnough"/> metres?</summary>
    public void Stop(Vector3 position, float farEnough)
    {
        if (_stood.Any(place => EnemySteering.FlatDistance(position, place) < farEnough))
        {
            _hidings++;
            _ticksWithoutGain = 0;
            _turns = 0;
        }
        else
        {
            Forget();
        }
    }

    /// <summary>It attacks again, or somebody moved: the next flight is a new one.</summary>
    public void Forget()
    {
        _stood.Clear();
        _heading = null;
        _ticksWithoutGain = 0;
        _turns = 0;
        _hidings = 0;
    }

    private static bool IsSamePlace(Vector3 one, Vector3 other) => EnemySteering.FlatDistance(one, other) < SamePlace;
}
