using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The leap of the stronger ghoul (issue #1581): out of its crawl it gathers itself, takes off, strikes in passing and runs on. The point it
/// leaps at is set when it takes off, without any lead: whoever walks to the side is missed. It announces a leap only if it can also take off
/// when its target walks on as it does. At somebody who has meanwhile got too far away or to a place without room it leaps as far as it can and
/// falls short. It is announced, countered and kept apart from other attacks like the blow. Clock and measures: <see cref="GhoulLeap"/>.
/// </summary>
public sealed partial class Ghoul
{
    // It leaps only at somebody it crawls towards already, and takes off only if it has come round to its line.
    private const float MostTurnAtStart = 40f * MathF.PI / 180f;
    private const float MostTurnAtTakeOff = 8f * MathF.PI / 180f;

    // It leaps only at somebody whose feet are at most this much (metres) higher or lower: in a jump, yes, on a ledge, no.
    private const float MostHeight = 1.3f;

    // After the run-out it needs this much more floor (metres) for the bow back.
    private const float RoomToTurn = 1f;

    // Without room for the whole flight it tries one that is this much (metres) shorter, and so on.
    private const float ShorterBy = 0.25f;

    // A flight that gets less than this share of its way in a tick has met something.
    private const float Stopped = 0.3f;

    // Beside a player it passes there is this much air (metres), so that nobody who stands still is pushed.
    private const float PassingGap = 0.02f;

    /// <summary>Its leap; null for the ordinary ghoul, which has none.</summary>
    public GhoulLeap? Leap { get; }

    // Asked after every step of its crawl: whether it announces a leap now.
    private void LeapIfItMay(Level level, Player target, IReadOnlyList<CylinderBody> obstacles, IEnumerable<IEnemy> others, ICollection<GameEvent> events)
    {
        if (Leap is null || !_setsDownItsHand)
        {
            return;
        }

        var distance = EnemySteering.FlatDistance(Position, target.Position);
        if (!Leap.Wants(distance)
            || GhoulLeap.LinePast(Position, target.Position, Leap.WouldBeMirrored) is not { } line
            || MathF.Abs(OffFrom(line.Yaw)) > MostTurnAtStart
            || !WillTakeOff(level, target, obstacles, others, distance)
            || _turns?.TryTakeNow(this, [target], GhoulLeapMotion.StrikesAt) == false)
        {
            return;
        }

        State = GhoulState.Leaping;
        Leap.Announce(distance, -OffFrom(line.Yaw));
        events.Add(new GhoulLeapAnnounced(Id) { Place = Position });
    }

    // Whether it can take off at the end of the announcement if everybody walks on until then as they do now, and at least for a short leap if the
    // target stops. This only says whether it announces the leap: the point it leaps at is the one where the target really stands then.
    private bool WillTakeOff(Level level, Player target, IReadOnlyList<CylinderBody> obstacles, IEnumerable<IEnemy> others, float distance)
    {
        const float Seconds = GhoulLeapMotion.TakesOffAt * SimulationClock.SecondsPerTick;
        var walk = (target.Velocity with { Y = 0f }) * Seconds;
        var inTheWay = obstacles.Concat(others.SelectMany(other => OnItsWay(other, target.Position + walk, _ghoul.Speed * Seconds))).ToList();
        return WillTakeOff(level, target, inTheWay, distance, walk, Leap!.Longest)
            && WillTakeOff(level, target, inTheWay, distance, Vector3.Zero, Leap.Shortest);
    }

    // The same if the target has walked by `walk` until then; asked is only the room for `most` metres of the flight.
    private bool WillTakeOff(Level level, Player target, IReadOnlyList<CylinderBody> inTheWay, float distance, Vector3 walk, float most)
    {
        // It turns after the target all the time: on the whole it gets to where the target is half way.
        if (GhoulLeap.LinePast(Position, target.Position + (walk / 2f), Leap!.WouldBeMirrored) is not { } way)
        {
            return false;
        }

        var takeOff = Position + (Along(way.Yaw) * GhoulLeap.Approach(distance));
        return GhoulLeap.LinePast(takeOff, target.Position + walk, Leap.WouldBeMirrored) is { } line
            && MathF.Abs(MathF.IEEERemainder(line.Yaw - way.Yaw, MathF.Tau)) <= MostTurnAtStart
            && Leap.CanFly(Leap.Reach(line.Length))
            && HasRoomToLeap(level, target, inTheWay, takeOff, line.Yaw, MathF.Min(Leap.Reach(line.Length), most));
    }

    // Where another enemy may be until the take-off: it walks up to `target` as well, as fast as this one, until it can strike.
    private IEnumerable<CylinderBody> OnItsWay(IEnemy other, Vector3 target, float farthest)
    {
        if (ReferenceEquals(other, this) || !other.IsHittable || !other.WalksOnTheFloor)
        {
            yield break;
        }

        var body = other.Body;
        var way = (target - body.Position) with { Y = 0f };
        var distance = way.Length();
        for (var gone = body.Radius; gone <= MathF.Min(farthest, distance - _ghoul.AttackReach); gone += body.Radius)
        {
            yield return body with { Position = body.Position + (way * (gone / distance)) };
        }
    }

    // Whether the way from here to `takeOff`, past the target and out again is free, and nothing keeps the strike from the target.
    private bool HasRoomToLeap(
        Level level, Player target, IReadOnlyList<CylinderBody> obstacles, Vector3 takeOff, float yaw, float flight)
    {
        var runsOut = GhoulLeap.RunOut(GhoulLeap.SpeedFor(flight), _ghoul.Speed) + RoomToTurn;
        return MathF.Abs(target.Position.Y - Position.Y) < MostHeight
            && EnemySteering.BlowReaches(level, Eye, target)
            && LeapRoom.IsFree(
                level, Body, takeOff, takeOff + (Along(yaw) * (flight + runsOut)), GhoulLeapMotion.Rise.Max(),
                obstacles.Where(body => body != target.Body).ToList());
    }

    // In the air nothing stops it: a stagger from there on begins when it has landed.
    bool IEnemy.StaggerWaits => !IsDead && Leap is { Phase: GhoulLeapPhase.Flying };

    // One tick of the leap. A push does not hold it up: it is moved by it on its way.
    private void LeapOn(Level level, Player target, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        // On the floor a stagger stops it (issue #1086); in the air nothing holds it, it staggers when it has landed.
        if (Leap!.Phase != GhoulLeapPhase.Flying && (Stagger.IsActive || (target.IsDead && Leap.Phase != GhoulLeapPhase.Landing)))
        {
            BreakOffLeap(events);
            Stand(level, obstacles);
            return;
        }

        Leap.Step();
        switch (Leap.Phase)
        {
            case GhoulLeapPhase.Announcing:
                Approach(level, target, obstacles);
                if (Leap.Ticks == GhoulLeapMotion.TakesOffAt)
                {
                    TakeOff(level, target, obstacles, events);
                }

                break;

            case GhoulLeapPhase.Flying:
                Fly(level, target, obstacles, events);
                break;

            case GhoulLeapPhase.Landing:
                RunOut(level, target, obstacles);
                break;

            default:
                BowBack(level, target, obstacles);
                break;
        }
    }

    // It turns onto the line past the target, wherever that walks meanwhile, and goes on as its movement says.
    private void Approach(Level level, Player target, IReadOnlyList<CylinderBody> obstacles)
    {
        if (GhoulLeap.LinePast(Position, target.Position, Leap!.IsMirrored) is { } line)
        {
            Facing = Along(YawOf(Facing) + Math.Clamp(OffFrom(line.Yaw + Leap.TurnOff), -GhoulLeap.MostTurn, GhoulLeap.MostTurn));
        }

        Move(level, (Facing * (Leap.ApproachSpeed * GraveChill.Pace(Status, _chill))) + Knockback.Velocity, obstacles);
    }

    private void TakeOff(Level level, Player target, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        if (GhoulLeap.LinePast(Position, target.Position, Leap!.IsMirrored) is not { } line
            || MathF.Abs(OffFrom(line.Yaw)) > MostTurnAtTakeOff
            || FreeFlight(level, target, obstacles, line.Yaw, Leap.Reach(line.Length)) is not { } flight)
        {
            BreakOffLeap(events);
            return;
        }

        Facing = Along(line.Yaw);
        Leap.TakeOff(target.Position, flight, Position.Y, flight < line.Length);
        events.Add(new GhoulLeapt(Id, target.Position) { Place = Position });
    }

    // How far it flies along `yaw`: `most` metres, or as much less as there is room for. Null if not even the shortest flight has any.
    private float? FreeFlight(Level level, Player target, IReadOnlyList<CylinderBody> obstacles, float yaw, float most)
    {
        var flight = most;
        while (!Leap!.CanFly(flight) || !HasRoomToLeap(level, target, obstacles, Position, yaw, flight))
        {
            if (flight <= Leap.Shortest)
            {
                return null;
            }

            flight = MathF.Max(flight - ShorterBy, Leap.Shortest);
        }

        return flight;
    }

    private void Fly(Level level, Player target, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        var speed = Leap!.SpeedNow(_ghoul.Speed);
        var before = Position;
        (Position, Velocity) = _steering.Glide(
            level, Position, (Facing * speed) + Knockback.Velocity, Leap.Floor + Leap.Rise, Passing(target, obstacles));
        if (Leap.StrikesNow)
        {
            var hit = LeapHits(level, target);
            if (hit)
            {
                Leap.Hit();
                target.TakeDamage(Leap.Damage, events);
            }

            events.Add(new GhoulStruck(Id, hit, InLeap: true) { Place = Position });
        }

        // Something has come into its way: it does not hang there, it drops. A player it runs into is no such thing - there it strikes.
        var done = Vector3.Dot(Position - before, Facing);
        if (done < Stopped * speed * SimulationClock.SecondsPerTick && !Knockback.IsActive
            && EnemySteering.FlatDistance(Position, target.Position) > GhoulLeapMotion.PassesAt + PassingGap)
        {
            BreakOffLeap(events);
            return;
        }

        if (Leap.Ticks == GhoulLeapMotion.LandsAt)
        {
            Velocity = Velocity with { Y = 0f };
            Leap.Land();
            events.Add(new GhoulLeapLanded(Id) { Place = Position });
        }
    }

    // The point is where the target stood at the take-off; who is out of the circle round it by now is missed. A leap that falls short hits nobody.
    private bool LeapHits(Level level, Player target) =>
        !target.IsDead && !Leap!.FallsShort && Leap.IsInHitCircle(target.Position)
        && MathF.Abs(target.Position.Y - Leap.Floor) < BodySizes.Ghoul.Height * _body
        && EnemySteering.BlowReaches(level, Eye, target);

    private void RunOut(Level level, Player target, IReadOnlyList<CylinderBody> obstacles)
    {
        var crawl = _ghoul.Speed * GraveChill.Pace(Status, _chill);
        var speed = Leap!.SpeedNow(crawl);
        Move(level, (Facing * speed) + Knockback.Velocity, Passing(target, obstacles));
        Leap.RunsOn(speed, crawl);
        if (Leap.Ticks == GhoulLeapMotion.EndsAt)
        {
            Leap.TurnBack();
        }
    }

    // It crawls on and bows round until it faces its way again: it never turns on the spot after a leap.
    private void BowBack(Level level, Player target, IReadOnlyList<CylinderBody> obstacles)
    {
        var next = _steering.NextPoint(WaysIn(level), level, Position, target.Position) ?? target.Position;
        var way = EnemySteering.FacingTowards(Position, _steering.PastSolids(level, Position, next), Facing);
        Facing = Along(YawOf(Facing) + Leap!.Turn(OffFrom(YawOf(way))));
        Move(level, (Facing * (_ghoul.Speed * GraveChill.Pace(Status, _chill))) + Knockback.Velocity, obstacles);
        if (Leap.HasTurnedBack(OffFrom(YawOf(way))))
        {
            Leap.End();
            State = GhoulState.Chasing;
        }
    }

    // The leap is off, in whatever phase; out of the air it falls. True if an announced strike is off with it.
    private bool BreakOffLeap(ICollection<GameEvent> events)
    {
        if (State != GhoulState.Leaping)
        {
            return false;
        }

        State = GhoulState.Chasing;
        var announced = Leap!.BreakOff(Velocity);
        Velocity = Velocity with { Y = 0f };
        if (announced)
        {
            events.Add(new GhoulLeapBrokenOff(Id) { Place = Position });
        }

        return announced;
    }

    /// <summary>
    /// Countered in the air, but the weapon is still on its way: it hangs in its leap and only loses speed, so the blow that arrives tears it out
    /// of the air and it does not drop before.
    /// </summary>
    public bool AwaitsBlowInTheAir => Leap is { IsFalling: true } && !IsDead && Knockback.IsActive && Knockback.Velocity == Vector3.Zero;

    // Pushed by a heavy blow; held until the weapon arrives (a counter), it moves on with what is left of its leap.
    private void BePushed(Level level, IReadOnlyList<CylinderBody> obstacles)
    {
        if (AwaitsBlowInTheAir)
        {
            (Position, _) = _steering.Glide(level, Position, Leap!.Momentum, Position.Y, obstacles);
            return;
        }

        Move(level, Knockback.Velocity == Vector3.Zero ? Leap?.Momentum ?? Vector3.Zero : Knockback.Velocity, obstacles);
    }

    // Dead in the air it falls to the floor; its leap stays where it was, as its wind-up does.
    private void LieDead(Level level, IReadOnlyList<CylinderBody> obstacles, ICollection<GameEvent> events)
    {
        if (Leap is not null && State == GhoulState.Leaping && !_fellDead)
        {
            Leap.Fall(Velocity);
            Velocity = Velocity with { Y = 0f };
        }

        if (!_fellDead && State == GhoulState.Leaping && Leap!.IsAnnounced)
        {
            events.Add(new GhoulLeapBrokenOff(Id) { Place = Position });
        }

        _fellDead = true;
        if (Leap is not null && (Leap.IsFalling || Leap.Momentum != Vector3.Zero))
        {
            Stand(level, obstacles);
            return;
        }

        Velocity = Vector3.Zero;
    }

    // What it bumps into while it passes its target: the target is made just so slim that the line past it is free.
    private List<CylinderBody> Passing(Player target, IReadOnlyList<CylinderBody> obstacles)
    {
        var slim = MathF.Max(0.05f, GhoulLeapMotion.PassesAt - Body.Radius - PassingGap);
        return obstacles.Select(body => body == target.Body ? body with { Radius = slim } : body).ToList();
    }

    // How far (radians) the direction `yaw` is off where it faces.
    private float OffFrom(float yaw) => MathF.IEEERemainder(yaw - YawOf(Facing), MathF.Tau);

    private static float YawOf(Vector3 way) => MathF.Atan2(way.X, way.Z);

    private static Vector3 Along(float yaw) => new(MathF.Sin(yaw), 0f, MathF.Cos(yaw));
}
