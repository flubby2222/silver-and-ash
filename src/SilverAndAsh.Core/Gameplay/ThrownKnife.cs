using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// A knife in flight (issue #204): thrown by a player, it flies in a straight line at its speed until it meets a target
/// or a wall, a column, the floor or the ceiling - or until it has flown its weapon's range. It hits what its line
/// crosses, and what it passes as close as its <see cref="ShotWidthBalance"/> says (issue #1028). Off stone it glances a
/// few times before it sticks (issue #822): <see cref="Ricochets"/>.
/// </summary>
public sealed class ThrownKnife
{
    internal ThrownKnife(
        int id, Player thrower, WeaponKind weapon, Vector3 position, Vector3 direction, ThrownBalance flight, float range, AttackKills kills)
    {
        Kills = kills;
        Id = id;
        Thrower = thrower;
        Weapon = weapon;
        Position = position;
        PreviousPosition = position;
        Direction = direction;
        LegStart = position;
        Flight = flight;
        RangeLeft = range;
        Range = range;
    }

    /// <summary>Number within its world (events and the stuck knife carry the same one).</summary>
    public int Id { get; }

    /// <summary>The weapon it was thrown from.</summary>
    public WeaponKind Weapon { get; }

    /// <summary>The player who threw it.</summary>
    public int ThrowerId => Thrower.Id;

    /// <summary>Where its point is.</summary>
    public Vector3 Position { get; internal set; }

    /// <summary>Where it was one tick earlier, for smooth drawing between ticks.</summary>
    public Vector3 PreviousPosition { get; internal set; }

    /// <summary>Where it flies, length 1. It changes when the knife glances off stone (issue #822).</summary>
    public Vector3 Direction { get; internal set; }

    /// <summary>
    /// How often it has glanced off stone so far (issue #822). At <see cref="ThrownBalance.Ricochets"/> the next stone
    /// keeps it.
    /// </summary>
    public int Ricochets { get; internal set; }

    /// <summary>Metres per second.</summary>
    public float Speed => Flight.Speed;

    /// <summary>Metres it may still fly.</summary>
    public float RangeLeft { get; internal set; }

    // The metres it may fly from the hand.
    internal float Range { get; }

    internal Player Thrower { get; }

    internal ThrownBalance Flight { get; }

    /// <summary>How wide it is for enemies and for the level (issue #1028).</summary>
    internal ShotWidthBalance Width { get; init; } = new();

    /// <summary>Where the straight line it flies on began: the hand, or the place it last glanced off.</summary>
    internal Vector3 LegStart { get; set; }

    /// <summary>What the throw it came from has killed so far - shared by all knives of that throw (issue #1015).</summary>
    internal AttackKills Kills { get; }
}

/// <summary>
/// A knife that sticks where it hit (issue #204): in a wall (then it stays where it is) or in a target (then it moves
/// along with it, and is gone when the target can no longer be hit). One that sticks in a shot body besides the round
/// one (Gorm's head, issues #1249, #1683) moves along with that body. A knife that counts as a hit in that head sticks
/// in it, also where it met the round body first.
/// </summary>
public sealed class StuckKnife
{
    private readonly Vector3 _offset;
    private readonly int _shotBody;

    internal StuckKnife(int id, WeaponKind weapon, ITarget? target, Vector3 point, Vector3 direction, int? shotBody = null)
    {
        Id = id;
        Weapon = weapon;
        Target = target;
        Direction = direction;
        _shotBody = target is null ? 0 : shotBody ?? ShotBodyOf(target, point);
        _offset = target is null ? point : point - Anchor(target, _shotBody);
    }

    /// <summary>The number it had in flight (<see cref="ThrownKnife.Id"/>).</summary>
    public int Id { get; }

    /// <summary>The weapon it was thrown from.</summary>
    public WeaponKind Weapon { get; }

    /// <summary>The target it sticks in, or null in a wall, a column, the floor or the ceiling.</summary>
    public int? TargetId => Target?.Id;

    /// <summary>Where its point is now: fixed in a wall, carried along in a target.</summary>
    public Vector3 Point => Target is null ? _offset : Anchor(Target, _shotBody) + _offset;

    /// <summary>The way it flew in, length 1 - the handle points back along it.</summary>
    public Vector3 Direction { get; }

    internal ITarget? Target { get; }

    // What the knife is carried by: the round body, or the shot body it sticks in (Gorm's bent head moves from where his
    // hammer came down to where his club sticks, issue #1249).
    private static Vector3 Anchor(ITarget target, int shotBody) =>
        shotBody == 0 ? target.Body.Position : target.ShotBodies[shotBody].Position;

    // Which of the target's shot bodies holds the point: 0 for the round body, else the first one that does.
    private static int ShotBodyOf(ITarget target, Vector3 point)
    {
        if (target.Body.Contains(point, SkinTolerance))
        {
            return 0;
        }

        var bodies = target.ShotBodies;
        for (var index = 0; index < bodies.Count; index++)
        {
            if (bodies[index].Contains(point, SkinTolerance))
            {
                return index;
            }
        }

        return 0;
    }

    private const float SkinTolerance = 0.01f;
}

/// <summary>
/// The knives of one world (issue #204): those in flight and those that stick. The world throws them, moves them once
/// a tick and says what a hit on a target does; everything about the flight is here.
/// </summary>
internal sealed class ThrownKnives
{
    // How far behind the point a knife meets a target the zone may lie (metres): more than through the widest body.
    private const float ZoneDepth = 3f;

    // How much further than its stretch of a tick a knife looks for the place where it is nearest to a target (metres).
    private const float PassingLook = 0.1f;

    private readonly List<ThrownKnife> _flying = [];
    private readonly List<StuckKnife> _stuck = [];
    private int _nextId;

    /// <summary>The knives in flight, oldest first.</summary>
    public IReadOnlyList<ThrownKnife> Flying => _flying;

    /// <summary>The knives that stick, oldest first.</summary>
    public IReadOnlyList<StuckKnife> Stuck => _stuck;

    /// <summary>
    /// <paramref name="thrower"/> throws a knife of <paramref name="weapon"/> from <paramref name="origin"/> in
    /// <paramref name="direction"/>; it flies as <paramref name="flight"/> says, <paramref name="range"/> metres at most.
    /// Its deaths count in <paramref name="kills"/>, the tally its throw shares (issue #1015); without one it has its own.
    /// It is as wide as <paramref name="width"/> says (issue #1028); without it, a line.
    /// </summary>
    public ThrownKnife Throw(
        Player thrower, WeaponKind weapon, Vector3 origin, Vector3 direction, ThrownBalance flight, float range, AttackKills? kills = null,
        ShotWidthBalance? width = null)
    {
        var knife = new ThrownKnife(_nextId++, thrower, weapon, origin, Vector3.Normalize(direction), flight, range, kills ?? new AttackKills())
        {
            Width = width ?? new ShotWidthBalance(),
        };
        _flying.Add(knife);
        return knife;
    }

    /// <summary>
    /// One tick of flight for every knife. Each flies its stretch of this tick as a line: the nearest thing on it stops
    /// the knife - a target of <paramref name="targets"/> that can be hit (then <paramref name="strike"/> deals the
    /// damage; if it says the hit did not count, the knife flies on through) or the stone of <paramref name="level"/>.
    /// <paramref name="spentIn"/> may take a knife that met the level (a prop that breaks, issue #1443): then it is gone.
    /// A knife that may still glance off (<see cref="ThrownBalance.Ricochets"/>, issue #822) does not stick in stone: it
    /// flies the rest of its stretch mirrored, reported as <see cref="KnifeRicocheted"/>.
    /// What sticks is reported as <see cref="KnifeStuck"/>, in stone also as <see cref="BulletImpact"/>. Afterwards the
    /// knives in targets that can no longer be hit are gone.
    /// </summary>
    public void Move(
        Level level, IReadOnlyList<ITarget> targets, Func<ThrownKnife, ITarget, HitZone, bool> strike, ICollection<GameEvent> events,
        Func<ThrownKnife, RayHit, bool>? spentIn = null)
    {
        foreach (var knife in _flying)
        {
            if (Fly(knife, level, targets, strike, events, spentIn) is not var (stuck, stone))
            {
                continue;
            }

            var flown = knife.Range - knife.RangeLeft + (stone?.Distance ?? 0f);
            knife.RangeLeft = 0f;
            Stick(stuck, knife.Flight.StuckMax);
            events.Add(new KnifeStuck(stuck.Id, knife.ThrowerId, stuck.Weapon, stuck.Point, stuck.Direction, stuck.TargetId) { Place = stuck.Point });
            if (stone is { } wall)
            {
                events.Add(new BulletImpact(wall.Point, wall.Normal, stuck.Weapon) { Direction = stuck.Direction, Flown = flown });
            }
        }

        _flying.RemoveAll(knife => knife.RangeLeft <= 0f);
        _stuck.RemoveAll(knife => knife.Target is { IsHittable: false });
    }

    /// <summary>
    /// How far along the line from <paramref name="origin"/> in <paramref name="direction"/> a knife meets
    /// <paramref name="target"/>, or null if it misses. 0 if it starts inside one of its bodies: a target that moved
    /// onto the knife between two ticks is hit, not flown through.
    /// </summary>
    internal static float? DistanceTo(ITarget target, Vector3 origin, Vector3 direction)
    {
        float? nearest = null;
        foreach (var body in target.ShotBodies)
        {
            if (IsInside(origin, body))
            {
                return 0f;
            }

            if (Raycast.AgainstCylinder(origin, direction, body) is { } distance && (nearest is null || distance < nearest))
            {
                nearest = distance;
            }
        }

        return nearest;
    }

    /// <summary>
    /// How many metres a knife that is at <paramref name="origin"/> now and flies in <paramref name="direction"/>
    /// (length 1), <paramref name="perTick"/> metres each tick, has free before the first thing on its line stops it -
    /// the stone of <paramref name="level"/> or one of <paramref name="targets"/> that can be hit -, or
    /// <paramref name="most"/> if nothing does before that. A target is taken to go on as
    /// <paramref name="movedPerTick"/> says (metres per tick): one that walks into the line is met where it will be,
    /// not where it is now (issue #842). With <paramref name="knife"/>, the one that flies there, someone it only passes
    /// stops it too, as close as its width says (issue #1028).
    /// Changes nothing: for drawing the knife (issue #831), not for the flight itself.
    /// </summary>
    internal static float FreeAhead(
        Level level, IReadOnlyList<ITarget> targets, Vector3 origin, Vector3 direction, float most, float perTick, Func<ITarget, Vector3> movedPerTick,
        ThrownKnife? knife = null)
    {
        var free = Raycast.AgainstLevel(level, origin, direction, most)?.Distance ?? most;
        foreach (var target in targets.Where(candidate => candidate.IsHittable))
        {
            if (DistanceToMoving(target, movedPerTick(target), origin, direction, free, perTick) is { } distance && distance < free)
            {
                free = distance;
            }
        }

        return knife is null ? free : MathF.Min(free, PassesAhead(knife, level, targets, origin, direction, free, perTick, movedPerTick) ?? free);
    }

    // Where on the next `most` metres of its line a knife will strike someone it only passes (StrikePassed), if every target
    // goes on as `movedPerTick` says: tick by tick, as it will look for them. Null if nobody.
    private static float? PassesAhead(
        ThrownKnife knife, Level level, IReadOnlyList<ITarget> targets, Vector3 origin, Vector3 direction, float most, float perTick,
        Func<ITarget, Vector3> movedPerTick)
    {
        if (knife.Width.Enemies <= 0f || perTick <= 0f)
        {
            return null;
        }

        var line = WideShot.AgainstLevel(level, origin, direction, knife.RangeLeft, knife.Width.World)?.Distance ?? knife.RangeLeft;
        var ticks = (int)MathF.Ceiling(MathF.Min(most, line) / perTick);
        for (var tick = 1; tick <= ticks; tick++)
        {
            var ahead = tick;
            var flown = (tick - 1) * perTick;
            var from = origin + (direction * flown);
            var passed = Passed(knife, level, targets, from, direction, perTick, MathF.Min(line - flown, perTick + PassingLook), Moved);
            if (passed.Count > 0 && !MeetsSomeone(targets, from, direction, line - flown, Moved))
            {
                return flown + passed[0].Graze.Distance;
            }

            Vector3 Moved(ITarget target) => movedPerTick(target) * ahead;
        }

        return null;
    }

    // Where on the next `most` metres of its line a knife meets `target` if that goes on `moved` metres every tick -
    // tick by tick as Move does it: first the target moves, then the knife flies its stretch as a line. Null if it
    // does not. A knife that does not move meets only what is on its line now.
    private static float? DistanceToMoving(ITarget target, Vector3 moved, Vector3 origin, Vector3 direction, float most, float perTick)
    {
        if (perTick <= 0f || moved == Vector3.Zero)
        {
            return DistanceTo(target, origin, direction);
        }

        var ticks = perTick > 0f ? (int)MathF.Ceiling(most / perTick) : 0;
        for (var tick = 1; tick <= ticks; tick++)
        {
            // The target `tick` ticks further on, seen from the knife: the same as the knife that much further back.
            var flown = (tick - 1) * perTick;
            if (DistanceTo(target, origin + (direction * flown) - (moved * tick), direction) is { } distance && distance <= perTick)
            {
                return flown + distance;
            }
        }

        return null;
    }

    private static bool IsInside(Vector3 point, CylinderBody body)
    {
        var flat = new Vector2(point.X - body.Position.X, point.Z - body.Position.Z);
        return flat.LengthSquared() <= body.Radius * body.Radius
            && point.Y >= body.Position.Y
            && point.Y <= body.Position.Y + body.Height;
    }

    // Moves the knife its stretch of this tick: one line, or several if it glances off stone on the way (each of them
    // reported in `events`). Returns the knife as it sticks - with the stone it sticks in, if it is no target - or null
    // if it still flies (or its range is used up).
    private static (StuckKnife Knife, RayHit? Stone)? Fly(
        ThrownKnife knife, Level level, IReadOnlyList<ITarget> targets, Func<ThrownKnife, ITarget, HitZone, bool> strike, ICollection<GameEvent> events,
        Func<ThrownKnife, RayHit, bool>? spentIn)
    {
        knife.PreviousPosition = knife.Position;
        var stretch = MathF.Min(knife.Speed * SimulationClock.SecondsPerTick, knife.RangeLeft);

        // Ends at the latest with the stone after the last ricochet: every round but the last uses one of them up, apart
        // from the one bounce off a target that deflects (at most one a tick).
        var bounced = false;
        while (true)
        {
            var origin = knife.Position;
            var stone = WideShot.AgainstLevel(level, origin, knife.Direction, stretch, knife.Width.World);
            var free = stone?.Distance ?? stretch;
            var deflector = bounced ? null : FirstDeflector(knife, free, targets);
            if (StrikeFirst(knife, level, deflector?.Hit.Distance ?? free, targets, strike) is { } inTarget)
            {
                return (inTarget, null);
            }

            if (deflector is null && StrikePassed(knife, level, free, endsThere: stone is not null || stretch >= knife.RangeLeft, targets, strike) is { } grazed)
            {
                return (grazed, null);
            }

            if (deflector is { } off)
            {
                bounced = true;
                events.Add(new AttackDeflected(off.Target.Id, knife.ThrowerId, knife.Weapon, off.Hit.Point, off.Hit.Normal) { Place = off.Hit.Point });
                knife.Position = off.Hit.Point;
                events.Add(Ricochet(knife, off.Hit));
                stretch -= off.Hit.Distance;
                knife.RangeLeft -= off.Hit.Distance;
                continue;
            }

            if (stone is not { } wall)
            {
                knife.Position = origin + knife.Direction * stretch;
                knife.RangeLeft -= stretch;
                return null;
            }

            knife.Position = wall.Point;
            if (spentIn?.Invoke(knife, wall) == true)
            {
                // It is used up in what it met: nothing sticks.
                knife.RangeLeft = 0f;
                return null;
            }

            if (!GlancesOff(knife, wall))
            {
                return (new StuckKnife(knife.Id, knife.Weapon, null, wall.Point, knife.Direction), wall);
            }

            stretch -= wall.Distance;
            knife.RangeLeft -= wall.Distance;
            events.Add(Ricochet(knife, wall));
        }
    }

    // Every target on the next `free` metres of the knife's line, nearest first: the first whose hit counts keeps the
    // knife - it is returned as it sticks there. Null if none does.
    private static StuckKnife? StrikeFirst(
        ThrownKnife knife, Level level, float free, IReadOnlyList<ITarget> targets, Func<ThrownKnife, ITarget, HitZone, bool> strike)
    {
        var origin = knife.Position;
        foreach (var (target, distance) in targets.Where(candidate => candidate.IsHittable && !candidate.Deflects)
            .Select(candidate => (Target: candidate, Distance: DistanceTo(candidate, origin, knife.Direction)))
            .Where(hit => hit.Distance <= free)
            .OrderBy(hit => hit.Distance)
            .Select(hit => (hit.Target, hit.Distance!.Value))
            .ToList())
        {
            var point = origin + knife.Direction * distance;
            var clear = Raycast.AgainstLevel(level, point, knife.Direction, ZoneDepth)?.Distance ?? ZoneDepth;
            var zone = target.ZoneAlong(point, knife.Direction, clear);
            if (strike(knife, target, zone))
            {
                var head = zone == HitZone.BossHead ? InBossHead(target, point, knife.Direction, clear) : null;
                knife.Position = head ?? point;
                int? body = head is null ? null : target.ShotBodies.Count - 1;
                return new StuckKnife(knife.Id, knife.Weapon, target, knife.Position, knife.Direction, body);
            }
        }

        return null;
    }

    // A target the knife passes on the next `free` metres without meeting it, as close as its width says (issue #1028): it is
    // returned as it sticks in its side. Only when it is nearest to it, and only if nobody stands on its line further on: an
    // exact throw hits what it always did. Always a hit in the body. Null if there is none.
    private static StuckKnife? StrikePassed(
        ThrownKnife knife, Level level, float free, bool endsThere, IReadOnlyList<ITarget> targets, Func<ThrownKnife, ITarget, HitZone, bool> strike)
    {
        if (knife.Width.Enemies <= 0f)
        {
            return null;
        }

        // Looks a little further than it flies: whom it comes nearer to still is the next tick's business.
        var origin = knife.Position;
        var look = endsThere ? free : MathF.Min(knife.RangeLeft, free + PassingLook);
        var passed = Passed(knife, level, targets, origin, knife.Direction, free, look, Standing);
        if (passed.Count == 0)
        {
            return null;
        }

        var line = WideShot.AgainstLevel(level, origin, knife.Direction, knife.RangeLeft, knife.Width.World)?.Distance ?? knife.RangeLeft;
        if (MeetsSomeone(targets, origin, knife.Direction, line, Standing))
        {
            return null;
        }

        foreach (var (target, graze) in passed)
        {
            knife.Position = graze.Point;
            if (strike(knife, target, HitZone.Body))
            {
                return new StuckKnife(knife.Id, knife.Weapon, target, knife.Position, knife.Direction);
            }
        }

        knife.Position = origin;
        return null;
    }

    // Everyone `knife` is nearest to on the next `free` metres from `origin` when it looks `look` metres ahead, nearest first.
    // `moved` is how far each will have gone by then.
    private static List<(ITarget Target, Graze Graze)> Passed(
        ThrownKnife knife, Level level, IReadOnlyList<ITarget> targets, Vector3 origin, Vector3 direction, float free, float look,
        Func<ITarget, Vector3> moved) =>
        targets.Where(candidate => candidate.IsHittable && !candidate.Deflects)
            .Select(candidate => (Target: candidate, Graze: Passing(
                level, candidate, knife.LegStart, origin, direction, look, knife.Width.Enemies, moved(candidate))))
            .Where(hit => hit.Graze is { } graze && graze.Distance <= free && (graze.Distance > 0f || origin != knife.LegStart))   // not behind the hand
            .Select(hit => (hit.Target, hit.Graze!.Value))
            .OrderBy(hit => hit.Value.Distance)
            .ToList();

    // Whether the next `line` metres from `origin` go through a target.
    private static bool MeetsSomeone(IReadOnlyList<ITarget> targets, Vector3 origin, Vector3 direction, float line, Func<ITarget, Vector3> moved) =>
        targets.Any(target => target.IsHittable && DistanceTo(target, origin - moved(target), direction) <= line);

    private static Vector3 Standing(ITarget target) => Vector3.Zero;

    /// <summary>
    /// Where a shot from <paramref name="origin"/> in <paramref name="direction"/> (length 1) passes the nearest shot body of
    /// <paramref name="target"/> within <paramref name="reach"/> metres, if no more than <paramref name="radius"/> metres
    /// from it and an exact shot from <paramref name="start"/>, where its straight line began, could have hit it there (issue #1028).
    /// The target stands <paramref name="moved"/> from where it is now.
    /// </summary>
    internal static Graze? Passing(
        Level level, ITarget target, Vector3 start, Vector3 origin, Vector3 direction, float reach, float radius, Vector3 moved = default)
    {
        Graze? nearest = null;
        foreach (var body in target.ShotBodies)
        {
            if (WideShot.Past(origin - moved, direction, reach, body, radius) is { } graze
                && (nearest is null || graze.Distance < nearest.Value.Distance)
                && WideShot.IsOpen(level, start, graze.Point + moved))
            {
                nearest = graze with { Point = graze.Point + moved };
            }
        }

        return nearest;
    }

    // Where a knife that counts as a hit in a boss's head (the last of its shot bodies) goes into that head: at `point`
    // if it is in it already, else further along its line, through the round body. Null if the line does not reach it.
    private static Vector3? InBossHead(ITarget target, Vector3 point, Vector3 direction, float clear)
    {
        var head = target.ShotBodies[^1];
        if (head.Contains(point, 0.01f))
        {
            return point;
        }

        return Raycast.AgainstCylinder(point, direction, head) is { } distance && distance <= clear
            ? point + (direction * distance)
            : null;
    }

    // The nearest target on the next `free` metres that the knife bounces off (issue #1584), and where. Only one it flies
    // towards: a knife that has just bounced off and is still inside one of its bodies flies on.
    private static (ITarget Target, RayHit Hit)? FirstDeflector(ThrownKnife knife, float free, IReadOnlyList<ITarget> targets)
    {
        (ITarget Target, RayHit Hit)? nearest = null;
        foreach (var target in targets.Where(candidate => candidate.IsHittable && candidate.Deflects))
        {
            if (DistanceTo(target, knife.Position, knife.Direction) is not { } distance
                || distance > free || (nearest is { } best && best.Hit.Distance <= distance))
            {
                continue;
            }

            var point = knife.Position + (knife.Direction * distance);
            var normal = Deflection.Normal(target.Body, point, knife.Direction);
            if (Vector3.Dot(knife.Direction, normal) < 0f)
            {
                nearest = (target, new RayHit(distance, point, normal));
            }
        }

        return nearest;
    }

    /// <summary>
    /// Whether the knife glances off the stone it met (issue #822): as long as it has ricochets left. A knife that
    /// starts inside the stone (distance 0) has no surface to glance off - it sticks where it is.
    /// </summary>
    private static bool GlancesOff(ThrownKnife knife, RayHit stone) =>
        knife.Ricochets < knife.Flight.Ricochets && stone.Distance > 0f;

    /// <summary>
    /// The knife glances off <paramref name="stone"/> (issue #822): its direction is mirrored at the surface, it keeps
    /// its speed, and the ricochet is counted. Returns the event that reports it.
    /// </summary>
    private static KnifeRicocheted Ricochet(ThrownKnife knife, RayHit stone)
    {
        knife.Direction = Vector3.Normalize(Vector3.Reflect(knife.Direction, stone.Normal));
        knife.Ricochets++;
        knife.LegStart = stone.Point;
        return new KnifeRicocheted(knife.Id, knife.ThrowerId, knife.Weapon, stone.Point, stone.Normal, knife.Direction, knife.Ricochets) { Place = stone.Point };
    }

    private void Stick(StuckKnife knife, int most)
    {
        _stuck.Add(knife);
        if (_stuck.Count > most)
        {
            _stuck.RemoveRange(0, _stuck.Count - most);
        }
    }
}
