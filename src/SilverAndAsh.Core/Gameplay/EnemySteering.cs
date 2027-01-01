using System.Numerics;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>How an enemy measures the distance to a player it might see (<see cref="EnemySteering.CanSee"/>).</summary>
internal enum SightMeasure
{
    /// <summary>
    /// For an enemy on the floor (the ghoul): the distance on the ground plane, feet to feet. Its sight range is a
    /// distance to walk, like its reach and its way - a player on a ledge above it is as near as one beside it.
    /// </summary>
    AlongTheFloor,

    /// <summary>
    /// For an enemy in the air (the bat): the straight distance from its body to the player's eyes. Its height is part
    /// of the way to the player - measured on the ground plane, a bat under a high ceiling would notice a player from
    /// as far away as one hovering at eye level, and it could not even dive that far.
    /// </summary>
    ThroughTheAir,
}

/// <summary>
/// What every enemy does alike when it goes after a player (issue #482): choosing its target, seeing it, finding the
/// way to it, turning and walking. An enemy has one of these (composition, no base class) and keeps what is its own -
/// its states, its attacks, its timing. A new kind of enemy uses it instead of copying these pieces once more.
/// <para>
/// It holds the way it follows (the waypoints and the count to the next search) and the measures of the body it steers;
/// the body's place, speed and direction stay with the enemy and come in with every call.
/// </para>
/// </summary>
internal sealed class EnemySteering
{
    /// <summary>A waypoint this near (metres, on the ground plane) counts as reached: on to the next one.</summary>
    public const float WaypointReached = 0.25f;

    // The same on a way that fits the body (issue #1510), which bends close round the props; and how far the target may
    // move within its cell before that way is searched anew.
    private const float FittedPointReached = 0.1f;
    private const float FittedTargetMoved = 0.5f;

    // Where there is no such way, it is looked for again only after so many searches of the grid: looking in vain is what
    // costs most.
    private const int SearchesWithoutFittedWay = 4;

    // By the mirrors (issue #1611): the last metres to the target that the straight check leaves out. Less than the closest
    // a walker ever comes to a player (0.75 m, the two bodies), so it need not fit where the player stands, only get there.
    private const float TargetStretch = 0.6f;

    private readonly float _radius;
    private readonly float _height;
    private readonly float _gravity;
    private readonly float _stepHeight;
    private readonly int _repathTicks;
    private readonly float _near;

    private List<Vector3> _waypoints = [];
    private int _repathTicksLeft;
    private (int X, int Z) _pathGoal;

    // How long it still heads straight by the mirrors without asking again, and for the target in which cell (issue #1655).
    private int _mirrorTicksLeft;
    private (int X, int Z) _mirrorGoal;

    // Issue #1510: whether it follows a way that fits its body (FittedWay), and where the target stood when that was searched
    // (null: it left the place it was searched from, see Prowl).
    private bool _followsFittedWay;
    private Vector3? _fittedFor;
    private int _unfittedTicksLeft;
    private bool _waitsForFittedWay;

    private readonly Prowling _prowling;

    // Issue #1731: the way round a column or the staircase right between it and its target (null: it has none of its own for
    // that), and whether it is on it.
    private readonly RoundWalk? _roundWalk;
    private bool _goesRound;

    /// <summary>
    /// Steering for a body of <paramref name="radius"/> and <paramref name="height"/> that falls with
    /// <paramref name="gravity"/>, searches its way anew every <paramref name="repathTicks"/> and gets over steps of
    /// <paramref name="stepHeight"/> on its way (a flier: over every floor). It need not get closer to its target than
    /// <paramref name="near"/> (middle to middle; by default until the two bodies almost touch). With
    /// <paramref name="goesRound"/> it goes close round a column to a target right behind it (<see cref="RoundWalk"/>); that is
    /// for those who want to get up to a player, not for one that keeps its distance.
    /// </summary>
    public EnemySteering(
        float radius, float height, float gravity, int repathTicks, float stepHeight = BodySizes.Player.StepHeight, float? near = null,
        bool goesRound = true)
    {
        _radius = radius;
        _height = height;
        _gravity = gravity;
        _repathTicks = repathTicks;
        _stepHeight = stepHeight;
        _near = near ?? radius + BodySizes.Player.Radius + 0.1f;
        _prowling = new Prowling(radius, height, stepHeight);
        _roundWalk = goesRound ? new RoundWalk(radius, height, stepHeight, _near, repathTicks) : null;
    }

    /// <summary>Its searches for ways that fit its body. A world lets all its enemies share theirs and take turns.</summary>
    public FittedWaySearches FittedWays { get; set; } = new();

    /// <summary>The waypoints still ahead on the way last searched (empty while it goes straight or round a column, or knows no way).</summary>
    public IReadOnlyList<Vector3> Waypoints => _waypoints;

    /// <summary>The distance between two points on the ground plane - heights do not count.</summary>
    public static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    /// <summary>
    /// The player an enemy at <paramref name="from"/> goes after (online co-op rule 1: one of THE players, and only a
    /// living one): the nearest one it sees (<paramref name="sees"/>) - or, if it sees none but is
    /// <paramref name="alerted"/> (it was hit), the nearest one at all. Null if there is none. Of two equally near
    /// players the earlier in the list is taken.
    /// </summary>
    public static Player? ChooseTarget(IReadOnlyList<Player> players, Vector3 from, Func<Player, bool> sees, bool alerted = false)
    {
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(sees);
        var living = players.Where(player => !player.IsDead).ToList();
        return Nearest(living.Where(sees), from) ?? (alerted ? Nearest(living, from) : null);
    }

    /// <summary>The nearest living player to <paramref name="from"/>, seen or not - for an enemy that always knows where they are (Gorm).</summary>
    public static Player? NearestLiving(IReadOnlyList<Player> players, Vector3 from) =>
        ChooseTarget(players, from, sees: _ => true);

    private static Player? Nearest(IEnumerable<Player> players, Vector3 from) =>
        players.MinBy(player => FlatDistance(from, player.Position));

    /// <summary>
    /// True if an enemy sees <paramref name="player"/>: within <paramref name="range"/> - measured as
    /// <paramref name="measure"/> says, from its <paramref name="feet"/> along the floor or from its
    /// <paramref name="eye"/> through the air - and nothing between its <paramref name="eye"/> and the player's eyes.
    /// One check for every enemy; the two measures are the one difference between them, and
    /// <see cref="SightMeasure"/> says why (issue #482).
    /// </summary>
    public static bool CanSee(Level level, Vector3 feet, Vector3 eye, Player player, float range, SightMeasure measure)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(player);
        var distance = measure == SightMeasure.AlongTheFloor
            ? FlatDistance(feet, player.Position)
            : Vector3.Distance(eye, player.EyePosition);
        return distance <= range && LineOfSight.IsClear(level, eye, player.EyePosition);
    }

    /// <summary>
    /// The flat direction (length 1) from <paramref name="from"/> towards <paramref name="point"/> - or
    /// <paramref name="current"/> if the point lies right above or below: then there is no direction to turn to.
    /// </summary>
    public static Vector3 FacingTowards(Vector3 from, Vector3 point, Vector3 current)
    {
        var flat = (point - from) with { Y = 0f };
        return flat.LengthSquared() > 0.0001f ? Vector3.Normalize(flat) : current;
    }

    /// <summary>True if the body can go from <paramref name="position"/> straight to <paramref name="target"/> in <paramref name="ways"/>.</summary>
    public bool CanGoStraight(Level ways, Vector3 position, Vector3 target) =>
        Pathfinder.CanWalkStraight(ways, position, target, _radius, _stepHeight);

    /// <summary>
    /// <see cref="CanGoStraight"/> for one that circles round <paramref name="target"/> (a bat): a column between the two
    /// does not count. Else it would turn from its circle to the way round the column and back with every step (issue #1495).
    /// </summary>
    public bool CanCircle(Level ways, Vector3 position, Vector3 target) =>
        Pathfinder.HasNoWallBetween(ways, position, target, _radius, _stepHeight);

    /// <summary>
    /// The point to head for on the way from <paramref name="position"/> to <paramref name="target"/>: the target
    /// itself if nothing is in the way or it is right by it at a teleporter (<see cref="IsByTheMirrors"/>), otherwise the
    /// next waypoint (<see cref="NextWaypoint"/>). With only a column or the staircase between the two it goes round that
    /// (<see cref="RoundWalk"/>, issue #1731).
    /// Null if there is no way. <paramref name="ways"/> is the level the way is searched in (chest cells may be wall there),
    /// <paramref name="level"/> the one whose columns it must get past.
    /// </summary>
    public Vector3? NextPoint(Level ways, Level level, Vector3 position, Vector3 target)
    {
        var round = _roundWalk?.Next(ways, level, position, target);
        _goesRound = round is not null;
        if (_goesRound)
        {
            ForgetWay();
            return round;
        }

        if (_followsFittedWay
            ? CanGoStraight(ways, position, target) && FitsStraight(ways, level, position, target)
            : CanGoStraight(ways, position, target) || HeadsStraightByTheMirrors(ways, level, position, target))
        {
            ForgetWay();
            return target;
        }

        return NextWaypoint(ways, level, position, target);
    }

    // Straight by the mirrors, once chosen, holds as long as a searched way does: until the next search would be due or the
    // target changes its cell. Asked anew in every tick, the answer could change with each step - the straight way led past
    // the mirrors to where it touches the cell of a chest, the searched way led back round that chest - and the walker
    // stepped to and fro between the two for good (issue #1655).
    private bool HeadsStraightByTheMirrors(Level ways, Level level, Vector3 position, Vector3 target)
    {
        var goal = Level.ToGrid(target.X, target.Z);
        if (--_mirrorTicksLeft > 0 && goal == _mirrorGoal)
        {
            return true;
        }

        var straight = CanGoStraightByTheMirrors(ways, level, position, target);
        _mirrorTicksLeft = straight ? _repathTicks : 0;
        _mirrorGoal = goal;
        return straight;
    }

    // By the mirrors only the teleporter's cell, a wall in the map of the ways, is passed over - never a chest or a prop
    // that map closes, nor a real wall: the round body has to fit past it (the square around it is too strict at a corner).
    private bool CanGoStraightByTheMirrors(Level ways, Level level, Vector3 position, Vector3 target)
    {
        if (!IsByTheMirrors(level, position, target) || !PassesOnlyTheMirrors(ways, level, position, target))
        {
            return false;
        }

        var length = FlatDistance(position, target);
        var checkedTo = Vector3.Lerp(position, target, length > TargetStretch ? 1f - (TargetStretch / length) : 0f);
        return Pathfinder.CanWalkStraightRound(level, position, checkedTo, _radius, _stepHeight);
    }

    // False if the middle of the straight way runs through a cell that only the map of the ways closes (a chest, a prop),
    // other than the cell of a teleporter.
    private static bool PassesOnlyTheMirrors(Level ways, Level level, Vector3 from, Vector3 to)
    {
        const float SampleStep = 0.1f;
        var samples = Math.Max(1, (int)MathF.Ceiling(FlatDistance(from, to) / SampleStep));
        for (var i = 0; i <= samples; i++)
        {
            var point = Vector3.Lerp(from, to, (float)i / samples);
            var (x, z) = Level.ToGrid(point.X, point.Z);
            if (ways[x, z].IsSolid && !level[x, z].IsSolid && !HasMirrors(level, x, z))
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasMirrors(Level level, int x, int z)
    {
        for (var i = 0; i < level.Solids.Count; i++)
        {
            if (MirrorsCell(level.Solids[i]) == (x, z))
            {
                return true;
            }
        }

        return false;
    }

    // The cell of a solid one can go into (the mirrors of a teleporter), null for every other solid.
    private static (int X, int Z)? MirrorsCell(ILevelSolid solid) =>
        solid.Openings.Count > 0 && solid.WayRound is { } circle ? Level.ToGrid(circle.Centre.X, circle.Centre.Y) : null;

    // True at a teleporter (issue #1611: its cell or one next to it) for a target in the same cell or one around it: there
    // the grid search would lead to the middle of the target's cell - which may lie among the mirrors, so the walker would
    // stand there or step to and fro in front of it.
    private static bool IsByTheMirrors(Level level, Vector3 position, Vector3 target)
    {
        var (x, z) = Level.ToGrid(position.X, position.Z);
        var (targetX, targetZ) = Level.ToGrid(target.X, target.Z);
        if (Math.Abs(x - targetX) > 1 || Math.Abs(z - targetZ) > 1)
        {
            return false;
        }

        for (var i = 0; i < level.Solids.Count; i++)
        {
            if (MirrorsCell(level.Solids[i]) is { } mirrors
                && Math.Abs(mirrors.X - targetX) <= 1 && Math.Abs(mirrors.Z - targetZ) <= 1)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The next point of the smoothed way of the grid search from <paramref name="position"/> to
    /// <paramref name="target"/> - searched again every few ticks, when the target changed its cell or the way ran out.
    /// Waypoints it has reached (<see cref="WaypointReached"/>) and ones under a column are passed over. Null if there
    /// is no way. Where the next one lies in a prop or behind one, so that this body may never get there, it follows a
    /// way that fits it instead (<see cref="FittedWay"/>, issue #1510).
    /// </summary>
    public Vector3? NextWaypoint(Level ways, Level level, Vector3 position, Vector3 target)
    {
        _unfittedTicksLeft--;
        var goal = Level.ToGrid(target.X, target.Z);
        var followedFittedWay = _followsFittedWay;
        var isNew = (--_repathTicksLeft <= 0 || goal != _pathGoal || _waypoints.Count == 0)
            && !KeepsFittedWay(ways, level, position, target, goal);
        if (isNew)
        {
            var path = Pathfinder.FindPath(ways, Level.ToGrid(position.X, position.Z), goal, _stepHeight);
            _waypoints = path is null ? [] : Pathfinder.Smooth(ways, path, _radius, _stepHeight).ToList();
            _repathTicksLeft = _repathTicks;
            _pathGoal = goal;
            _followsFittedWay = false;
        }

        while (_waypoints.Count > 0 && FlatDistance(position, _waypoints[0]) < (_followsFittedWay ? FittedPointReached : WaypointReached))
        {
            _waypoints.RemoveAt(0);
            isNew = true;
        }

        if (!_followsFittedWay)
        {
            ColumnDetour.SkipUnreachable(_waypoints, level, _radius);
            if (isNew || _waitsForFittedWay)
            {
                FitWay(ways, level, position, target, followedFittedWay || _waitsForFittedWay);
            }
        }

        return _waypoints.Count > 0 ? _waypoints[0] : null;
    }

    // Whether nothing at all is in the straight way to the target, for a body as wide as this one. The grid's straight way
    // does not ask for the props: inside a gap between them the fitted way would end, and the way round them lead back out.
    private bool FitsStraight(Level ways, Level level, Vector3 position, Vector3 target)
    {
        if (RoundSolids(level, position, target) != target)
        {
            return false;
        }

        // The way round the solids is the straight one too where there is no room to pass them.
        var length = FlatDistance(position, target);
        return length <= _near
            || FittedWay.IsFree(GroundOf(ways, level), position, Vector3.Lerp(position, target, 1f - (_near / length)));
    }

    // A fitted way holds until its end, for the same target place, as long as it is free from here (pushed aside, or a prop
    // gone, it is searched anew). Searched as often as the one over the cells, the two would take turns: inside a gap the
    // grid search sees the next cell again, and the way round the props leads back out. And if no search is left in this tick
    // for a target that has moved on, it follows the old way until one is.
    private bool KeepsFittedWay(Level ways, Level level, Vector3 position, Vector3 target, (int X, int Z) goal)
    {
        if (!_followsFittedWay || _waypoints.Count == 0 || !FittedWay.IsFree(GroundOf(ways, level), position, _waypoints[0]))
        {
            return false;
        }

        if (goal != _pathGoal || _fittedFor is not { } place || FlatDistance(target, place) > FittedTargetMoved)
        {
            return !FittedWays.IsOneLeft;
        }

        _repathTicksLeft = _repathTicks;
        return true;
    }

    // Puts a way that fits the body in the place of the one just searched, if that leads into a prop or through one next -
    // or if it was on such a way before, or waits for one (needsOne): it leaves that only where the straight way is free
    // (NextPoint) or at its end. To the target, or if that is too far, to the farthest place on the way just searched where
    // it can stand. If no search is left in this tick, it follows the one just searched and asks again in the next.
    private void FitWay(Level ways, Level level, Vector3 position, Vector3 target, bool needsOne)
    {
        _waitsForFittedWay = false;
        if (_unfittedTicksLeft > 0 || _waypoints.Count == 0 || level.Props.Count == 0 || float.IsPositiveInfinity(_stepHeight))
        {
            return;
        }

        var ground = GroundOf(ways, level);
        if (!needsOne && !ground.IsKeptFrom(_waypoints[0], WaypointReached)
            && !ground.IsLedThroughProp(position, _waypoints[0], WaypointReached))
        {
            return;
        }

        if (!FittedWays.IsOneLeft)
        {
            _waitsForFittedWay = true;
            return;
        }

        var (to, near) = (target, _near);
        if (!FittedWay.IsInReach(position, target))
        {
            if (FarthestInReach(ground, position) is not { } place)
            {
                return;
            }

            (to, near) = (place, WaypointReached);
        }

        if (FittedWays.Find(ground, position, to, near) is not { } way)
        {
            _unfittedTicksLeft = SearchesWithoutFittedWay * _repathTicks;
            return;
        }

        _waypoints = way;
        _followsFittedWay = true;
        _fittedFor = target;
    }

    private Vector3? FarthestInReach(in FittedWay.Ground ground, Vector3 position)
    {
        Vector3? farthest = null;
        var from = position;
        foreach (var waypoint in _waypoints)
        {
            var pieces = Math.Max(1, (int)MathF.Ceiling(FlatDistance(from, waypoint) / WaypointReached));
            for (var i = 1; i <= pieces; i++)
            {
                var point = Vector3.Lerp(from, waypoint, (float)i / pieces);
                if (!FittedWay.IsInReach(position, point))
                {
                    return farthest;
                }

                farthest = ground.HasRoomAt(point) ? point : farthest;
            }

            from = waypoint;
        }

        return farthest;
    }

    private FittedWay.Ground GroundOf(Level ways, Level level) => new(ways, level, _radius, _height, _stepHeight);

    /// <summary>
    /// Where to head from <paramref name="position"/> to get to <paramref name="point"/> past the solids of
    /// <paramref name="level"/> that stand in the straight way: round props (<see cref="BoxDetour"/>), then round columns
    /// (<see cref="ColumnDetour"/>). On a way that fits the body and on the one round a column (<see cref="RoundWalk"/>) the
    /// point itself: that way is free.
    /// </summary>
    public Vector3 PastSolids(Level level, Vector3 position, Vector3 point) =>
        _followsFittedWay || _goesRound ? point : RoundSolids(level, position, point);

    /// <summary>
    /// True if nothing is in the straight way from <paramref name="from"/> to <paramref name="to"/>, no wall, column or prop,
    /// also where there is no room to go round one. Unlike <see cref="PastSolids"/> it gives the same answer whatever way it
    /// follows just now (issue #1816).
    /// </summary>
    public bool IsFreeWay(Level ways, Level level, Vector3 from, Vector3 to) =>
        CanGoStraight(ways, from, to) && RoundSolids(level, from, to) == to && FittedWay.IsFree(GroundOf(ways, level), from, to);

    private Vector3 RoundSolids(Level level, Vector3 position, Vector3 point) =>
        ColumnDetour.Around(level, position, BoxDetour.Around(level, position, point, _radius, _height, _stepHeight), _radius);

    /// <summary>
    /// True if a wall (issue #1681), a column or the staircase (issue #1731), a prop it can go round (<see cref="ILevelSolid.WayRoundBox"/>,
    /// issue #1007) or a solid it can go into (<see cref="ILevelSolid.Openings"/>: the mirrors of a teleporter, issue #1611)
    /// stops a blow from its <paramref name="eye"/> at <paramref name="player"/> (issue #1475: also a grille it sees
    /// through): a blow from here would only hit that, so it walks on instead of drawing back for one - else nobody behind
    /// the corner of a wall, a column, a chair or a mirror could ever be hit.
    /// It looks at the same points as the blow itself (<see cref="BlowReaches"/>), so the two never disagree about a corner the
    /// line only grazes.
    /// </summary>
    public bool MustGoRoundTo(Level level, Vector3 position, Vector3 eye, Player player)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(player);
        var steps = Math.Max(1, (int)MathF.Ceiling(Vector3.Distance(eye, player.EyePosition) / LineOfSight.StepLength));
        for (var step = 1; step <= steps; step++)
        {
            var point = Vector3.Lerp(eye, player.EyePosition, (float)step / steps);
            if (level.CellAt(point).IsSolid)
            {
                return true;
            }

            var solids = level.SolidsAt(point.X, point.Z);
            for (var i = 0; i < solids.Count; i++)
            {
                if (solids[i].StopsBlowAt(point) && CanBeGoneRound(solids[i], position.Y))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// True if nothing between its <paramref name="eye"/> and the eyes of <paramref name="player"/> stops its blow
    /// (<see cref="LineOfSight.IsClearForBlows"/>). Not a question of sight (issue #1475): a ghoul sees through a grille and
    /// does not strike through it.
    /// </summary>
    public static bool BlowReaches(Level level, Vector3 eye, Player player)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(player);
        return LineOfSight.IsClearForBlows(level, eye, player.EyePosition);
    }

    private bool CanBeGoneRound(ILevelSolid solid, float feet) =>
        solid.StraightWayCircle is not null || solid.Openings.Count > 0 || solid.WayRoundBox(feet, _height, _stepHeight) is not null;

    /// <summary>Drops the way it followed: it goes straight now. The count to the next search runs on.</summary>
    public void ForgetWay()
    {
        _waypoints.Clear();
        _followsFittedWay = false;
        _waitsForFittedWay = false;
    }

    /// <summary>
    /// The flat velocity of an enemy on the floor that waits for its turn to attack <paramref name="player"/>
    /// (<see cref="Prowling"/>). It stays where it needs not go round anything (<see cref="MustGoRoundTo"/>, in
    /// <paramref name="level"/>, <paramref name="eye"/> as in there): it could strike from there once it may.
    /// It follows no way meanwhile and searches none. One that fits its body it searches anew when it goes on: the old one
    /// begins where it was before and could lead it back there.
    /// </summary>
    public Vector3 Prowl(
        Level ways, Level level, Vector3 position, Vector3 eye, Vector3 velocity, Player player, ProwlRound round, IReadOnlyList<CylinderBody> obstacles, int id)
    {
        if (_followsFittedWay)
        {
            _fittedFor = null;
            _repathTicksLeft = 0;
        }

        return _prowling.Next(ways, position, velocity, round, obstacles, id, place => !MustGoRoundTo(level, place, eye + (place - position), player));
    }

    /// <summary>
    /// One tick of walking on the floor with <paramref name="flatVelocity"/> (zero: standing), with the same collision
    /// rules as a player: walls, steps, the bodies in <paramref name="obstacles"/>, gravity. <paramref name="velocity"/>
    /// is the one it had; only its fall is kept. Returns where it is afterwards and how fast.
    /// </summary>
    public (Vector3 Position, Vector3 Velocity) Walk(
        Level level, Vector3 position, Vector3 velocity, Vector3 flatVelocity, IReadOnlyList<CylinderBody> obstacles)
    {
        const float Dt = SimulationClock.SecondsPerTick;
        velocity = flatVelocity with { Y = velocity.Y };
        (position, velocity) = CharacterCollision.Move(level, position, velocity, _radius, Dt, _height, bodies: obstacles);
        (position, velocity, _) = CharacterCollision.MoveVertically(level, position, velocity, _radius, _height, _gravity, Dt);
        return (position, velocity);
    }

    /// <summary>
    /// One tick in the air on a set course (the leap of the stronger ghoul, issue #1581): along the ground as <see cref="Walk"/>, but its feet
    /// come to <paramref name="feet"/> instead of falling - no lower than the floor and no higher than the ceiling lets it.
    /// </summary>
    public (Vector3 Position, Vector3 Velocity) Glide(
        Level level, Vector3 position, Vector3 flatVelocity, float feet, IReadOnlyList<CylinderBody> obstacles)
    {
        const float Dt = SimulationClock.SecondsPerTick;
        var before = position.Y;
        (position, var velocity) = CharacterCollision.Move(
            level, position, flatVelocity with { Y = 0f }, _radius, Dt, _height, bodies: obstacles);
        var (floor, ceiling) = CharacterCollision.FloorAndCeiling(level, position, _radius, _height);
        position.Y = MathF.Max(floor, MathF.Min(feet, ceiling - _height));
        return (position, velocity with { Y = (position.Y - before) / Dt });
    }
}
