using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// What an enemy goes round while it waits: <paramref name="Target"/>, a little inside <paramref name="Reach"/> metres, at
/// most at <paramref name="Speed"/> m/s. It keeps to one side for at least <paramref name="SideTicks"/> ticks. It begins
/// on the side it <paramref name="CameBy"/> (1 or -1; 0: straight or not known).
/// </summary>
internal readonly record struct ProwlRound(Vector3 Target, float Reach, float Speed, int SideTicks, int CameBy = 0);

/// <summary>
/// How an enemy on the floor goes round its target while it waits for its turn to attack (issue #1403). It walks on one
/// side as long as it can. Where the way ends (a wall, an edge, another body, or a place from which something hides the
/// target) it stands and sets out again only with room for more than a small step - on the other side not before
/// <see cref="ProwlRound.SideTicks"/> are over. In a crowd without room on either side it just stands, instead of
/// swinging to and fro. No chance is rolled.
/// </summary>
internal sealed class Prowling(float radius, float height, float stepHeight)
{
    private const float InsideReach = 0.2f;   // m, so that a small step of the target does not take it out of reach
    private const float Step = 0.15f;         // m: it looks ahead in steps this long, one of them while it walks
    private const int StepsToSetOut = 4;      // so much room (0.6 m) it wants before it sets out

    private static readonly int HeldUpTicks = SimulationClock.SecondsToTicks(0.25f);

    private float _side;              // which way round: 1 or -1; 0: not yet
    private int _onThisSide;          // ticks since it last changed sides
    private bool _walks;
    private int _gotNowhere;          // ticks it wanted to walk and did not
    private int _standsAtLeast;       // ticks until it tries this side again after it got nowhere

    /// <summary>
    /// Its flat velocity for this tick; zero while it stands. <paramref name="velocity"/> is how fast it really went in the
    /// last one, <paramref name="obstacles"/> the bodies in its way. It begins on the side it comes from; coming
    /// straight, its number <paramref name="id"/> decides, so several spread out. It never goes where <paramref name="inSight"/>
    /// says no: hidden from the target it would have to go round to it again, step back, wait, and so on (null: seen from everywhere).
    /// </summary>
    public Vector3 Next(
        Level ways, Vector3 position, Vector3 velocity, ProwlRound round, IReadOnlyList<CylinderBody> obstacles, int id,
        Func<Vector3, bool>? inSight = null)
    {
        if (_side == 0f)
        {
            _side = FirstSide(position, velocity, round, id);
        }

        _onThisSide++;
        _standsAtLeast--;
        if (_walks)
        {
            _gotNowhere = (velocity with { Y = 0f }).Length() < round.Speed / 4f ? _gotNowhere + 1 : 0;
            if (_gotNowhere >= HeldUpTicks)
            {
                _standsAtLeast = round.SideTicks;
            }
        }

        _walks = _standsAtLeast <= 0 && HasRoom(ways, position, round, obstacles, inSight, _side, _walks ? 1 : StepsToSetOut);
        if (!_walks && _onThisSide >= round.SideTicks && HasRoom(ways, position, round, obstacles, inSight, -_side, StepsToSetOut))
        {
            _side = -_side;
            _onThisSide = 0;
            _standsAtLeast = 0;
            _walks = true;
        }

        if (!_walks)
        {
            _gotNowhere = 0;
            return Vector3.Zero;
        }

        return Way(position, round, _side) * round.Speed;
    }

    private static float FirstSide(Vector3 position, Vector3 velocity, ProwlRound round, int id)
    {
        if (round.CameBy != 0)
        {
            return round.CameBy;
        }

        const float Straight = 0.05f;   // m/s across: slower than that it came straight
        var across = Vector3.Dot(velocity, Way(position, round with { Reach = InsideReach + EnemySteering.FlatDistance(position, round.Target) }, 1f));
        return MathF.Abs(across) > Straight ? MathF.Sign(across) : id % 2 == 0 ? 1f : -1f;
    }

    // The direction (length 1) round the target on that side, and back to its distance.
    private static Vector3 Way(Vector3 position, ProwlRound round, float side)
    {
        var offset = (position - round.Target) with { Y = 0f };
        var distance = offset.Length();
        var outward = distance > 0.01f ? offset / distance : Vector3.UnitX;
        var along = new Vector3(-outward.Z, 0f, outward.X) * side;
        return Vector3.Normalize(along + (outward * Math.Clamp((round.Reach - InsideReach - distance) * 4f, -2f, 2f)));
    }

    private bool HasRoom(
        Level ways, Vector3 position, ProwlRound round, IReadOnlyList<CylinderBody> obstacles, Func<Vector3, bool>? inSight, float side, int steps)
    {
        // Where this very tick takes it, too: something thin could hide the target between here and the end of the first step.
        if (inSight?.Invoke(position + (Way(position, round, side) * (round.Speed * SimulationClock.SecondsPerTick))) == false)
        {
            return false;
        }

        for (var i = 0; i < steps; i++)
        {
            var next = position + (Way(position, round, side) * Step);
            if (!Pathfinder.CanWalkStraight(ways, position, next, radius, stepHeight) || RunsInto(obstacles, position, next)
                || inSight?.Invoke(next) == false)
            {
                return false;
            }

            position = next;
        }

        return true;
    }

    // Away from a body it already touches it may always go.
    private bool RunsInto(IReadOnlyList<CylinderBody> obstacles, Vector3 from, Vector3 to)
    {
        for (var i = 0; i < obstacles.Count; i++)
        {
            var body = obstacles[i];
            var distance = EnemySteering.FlatDistance(to, body.Position);
            if (distance < radius + body.Radius && distance < EnemySteering.FlatDistance(from, body.Position)
                && body.Position.Y < to.Y + height && to.Y < body.Position.Y + body.Height)
            {
                return true;
            }
        }

        return false;
    }
}
