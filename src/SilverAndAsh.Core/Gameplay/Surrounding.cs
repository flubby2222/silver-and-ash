using System.Numerics;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// How a ghoul comes at its target from another side than the others do (issue #1816). Seen from the target, all who are after
/// it on the floor push each other apart until there is enough room between any two, so those in the middle of a pack come
/// straight on and those at its edges bow out. It always comes nearer meanwhile, so nobody goes round and round, and it leads
/// a target that walks, so it comes at it from the side instead of running after it. No place is given out and no chance is rolled.
/// </summary>
internal sealed class Surrounding(SurroundBalance values, float reach, int ticksStraight)
{
    /// <summary>So many seconds on end it must have room beside its way before it turns aside (again).</summary>
    public const float StraightTime = 1f;

    private const float Rad = MathF.PI / 180f;

    // It turns aside no faster than that (radians a tick): the others move, and its way must not tremble with them.
    private const float TurnPerTick = 240f * Rad / SimulationClock.TicksPerSecond;

    private const float Beside = 3f;   // metres; from there on it keeps to one side
    private const float Near = 4f;   // metres; from there on its patience runs out

    private readonly int _patienceTicks = SimulationClock.SecondsToTicks(values.Patience);
    private readonly List<float> _apart = [];   // radians to each of the others, only within one Push
    private float _aside;            // radians off the straight way, to one side or the other
    private int _ticksStraight;      // so long it does not turn aside after it had no room
    private int _ticksNear;          // so long it has been near its target without getting into reach
    private int _side;               // the side it goes to since it came near: 1 or -1, as the push; 0: to none
    private Vector3 _walk;           // how the target walks, evened out

    /// <summary>It has its target in reach: if it loses it again, it has all its patience anew.</summary>
    public void Arrive() => (_aside, _ticksNear) = (0f, 0);

    /// <summary>
    /// Something is in its straight way: it goes its usual one, and turns aside again only once it has had room for a while.
    /// Else it would turn back and forth by a corner or a prop, where the way is free from one step and not from the next.
    /// </summary>
    public void KeepStraight() => (_aside, _ticksStraight) = (0f, ticksStraight);

    /// <summary>Round which side it came near its target, seen from there: 1 to +Z from +X, -1 the other way, 0 straight.</summary>
    public int Side => _side;

    /// <summary>
    /// How far (radians round <paramref name="target"/>, positive: to +Z from +X) the others push <paramref name="self"/>
    /// round it; 0 if nobody is too near to its line.
    /// </summary>
    public float Push(IEnemy self, Player target, IEnumerable<IEnemy> others)
    {
        var own = AngleOf(self.Body.Position, target);
        _apart.Clear();
        foreach (var other in others)
        {
            if (ReferenceEquals(other, self) || !other.WalksOnTheFloor || !other.IsHittable || !other.HasNoticed(target)
                || EnemySteering.FlatDistance(other.Body.Position, target.Position) > values.Within)
            {
                continue;
            }

            var apart = MathF.IEEERemainder(own - AngleOf(other.Body.Position, target), MathF.Tau);
            _apart.Add(apart == 0f ? self.Id.CompareTo(other.Id) * 0.0001f : apart);
        }

        var room = MathF.Min(values.Angle * Rad, MathF.Tau / (_apart.Count + 1));
        return _apart.Sum(apart => MathF.Sign(apart) * MathF.Max(0f, room - MathF.Abs(apart))) / 2f;
    }

    /// <summary>
    /// The point to head for from <paramref name="position"/> instead of straight for <paramref name="target"/>; that one's
    /// place itself if it goes straight. <paramref name="isFree"/> says whether it can go to a place and from there on to the target.
    /// </summary>
    public Vector3 Next(Vector3 position, Player target, float push, Func<Vector3, bool> isFree)
    {
        var distance = EnemySteering.FlatDistance(position, target.Position);
        _walk = Vector3.Lerp(_walk, target.Velocity with { Y = 0f }, 0.1f);
        _ticksStraight--;

        // The last metres it comes straight, and sooner if it takes too long: beside somebody who walks it would else keep
        // pace with them and never strike.
        _ticksNear = distance > Near ? 0 : _ticksNear + 1;
        var wanted = 0f;
        if (distance > MathF.Max(values.Straight, reach) && distance <= values.Within && _ticksStraight <= 0 && _ticksNear <= _patienceTicks)
        {
            // On a way that always keeps the same angle to the straight one it goes round the target by tan(angle) times the
            // logarithm of how much nearer it gets.
            var most = values.Aside * Rad;
            wanted = KeepToOneSide(Math.Clamp(MathF.Atan(push / MathF.Log(distance / reach)), -most, most), distance);
        }

        _aside += Math.Clamp(wanted - _aside, -TurnPerTick, TurnPerTick);
        if (MathF.Abs(_aside) < 0.5f * Rad)
        {
            return target.Position;
        }

        // The farther aside it goes, the more it leads; less again near by.
        var lead = values.Lead * MathF.Abs(_aside) / (values.Aside * Rad) * MathF.Min(1f, distance / Near);
        var straight = EnemySteering.FacingTowards(position, target.Position + (_walk * lead), Vector3.UnitX);
        for (var i = 0; i < 2; i++)
        {
            var (sin, cos) = MathF.SinCos(-_aside);
            var place = position + new Vector3((straight.X * cos) - (straight.Z * sin), 0f, (straight.X * sin) + (straight.Z * cos));
            if (isFree(place))
            {
                return place;
            }

            _aside /= 2f;
        }

        KeepStraight();
        return target.Position;
    }

    // Near by the others go round the target themselves while they wait: it must not swing to and fro with them.
    private float KeepToOneSide(float aside, float distance)
    {
        if (distance > Beside)
        {
            _side = 0;
            return aside;
        }

        if (_side == 0)
        {
            _side = MathF.Sign(_aside != 0f ? _aside : aside);
        }

        return MathF.Sign(aside) == _side ? aside : 0f;
    }

    private static float AngleOf(Vector3 place, Player target) =>
        MathF.Atan2(place.Z - target.Position.Z, place.X - target.Position.X);
}
