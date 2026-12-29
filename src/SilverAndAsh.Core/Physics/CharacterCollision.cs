using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Physics;

/// <summary>
/// Moves an upright capsule (a character) through a level without passing through walls.
/// Walls are full-height cells, so from above the capsule is a circle and every wall is a square -
/// the whole problem becomes "circle against squares" on the ground plane.
/// <para>
/// The two steps of any collision code:
/// <b>detection</b> (does the circle overlap a wall?) and
/// <b>resolution</b> (push it out, and remove the part of the velocity that points into the wall,
/// so the character slides along instead of sticking).
/// </para>
/// </summary>
public static class CharacterCollision
{
    /// <summary>A move is split into steps of at most this fraction of the radius, so fast movement cannot skip walls.</summary>
    private const float MaxStepFraction = 0.5f;

    /// <summary>How often overlaps are resolved per step. Corners need more than one pass.</summary>
    internal const int ResolveIterations = 8;

    /// <summary>
    /// One pass over the standing bodies, the boxes and the solids of the level, as before issue #694: a second pass could
    /// push a body again and change where it ends up. A solid that needs more than one for itself makes them itself (the
    /// stepped jambs of a <see cref="BossPortal"/>).
    /// </summary>
    private const int SinglePass = 1;

    /// <summary>How deep in metres a body may be pressed into a solid with open sides before the step is taken back.</summary>
    private const float PressTolerance = 0.01f;

    /// <summary>Upper limit for steps per move, so absurd inputs cannot freeze the game.</summary>
    private const int MaxSteps = 1000;

    /// <summary>Distances below this are treated as zero (avoids dividing by zero).</summary>
    internal const float Epsilon = 1e-5f;

    /// <summary>How far in metres below a step without headroom the feet may still get, so rounding cannot let them onto it.</summary>
    private const float BelowTheStep = 1e-4f;

    /// <summary>
    /// True if <paramref name="cell"/> stops a character whose feet are at <paramref name="feetY"/>:
    /// solid walls, floors higher than one step, and gaps too low for the character to fit in.
    /// In version 1.0 all floors and ceilings are equal, so only walls block - the rest prepares stairs and pits.
    /// </summary>
    public static bool BlocksMovement(Cell cell, float feetY, float height, float stepHeight)
    {
        if (cell.IsSolid)
        {
            return true;
        }

        var tooHighToStepUp = cell.FloorHeight > feetY + stepHeight;
        var standingHeight = MathF.Max(cell.FloorHeight, feetY);
        var tooLowToFitIn = cell.CeilingHeight - standingHeight < height;
        return tooHighToStepUp || tooLowToFitIn;
    }

    /// <summary>
    /// Moves <paramref name="position"/> by <paramref name="velocity"/> for <paramref name="seconds"/> and resolves
    /// collisions with blocking cells (see <see cref="BlocksMovement"/>). The velocity that comes back has its "into the
    /// wall" part removed, which makes the character slide along walls.
    /// <para>
    /// Height (Y) is not touched, unless <paramref name="climbs"/> is true: then the feet go up every step the body
    /// reaches before the next part of a move that is split into several (issue #1420). A dash passes two edges of a
    /// staircase in one tick, and seen from the floor below the second one is too high. The step reached last is left to
    /// <see cref="MoveVertically"/>, so a move in one piece is the same either way.
    /// </para>
    /// <para>
    /// A step on which the head would be in a ceiling stops the body like a wall (issue #1709). A ducked body counts its ducked
    /// <paramref name="height"/>: it stays down until there is room (issue #1758), so it gets out the way it came in.
    /// </para>
    /// <para>
    /// <paramref name="ram"/> is asked in every part of the move, before the breakable props of the level stop the body, with
    /// where it would be then and its velocity over the ground; the move goes on in the level it gives back. So what breaks
    /// under a dash (issue #1737) costs it no speed. All else has stopped it before, a step without headroom too: it rams
    /// nothing behind that.
    /// </para>
    /// </summary>
    public static (Vector3 Position, Vector3 Velocity) Move(
        Level level, Vector3 position, Vector3 velocity, float radius, float seconds,
        float height = BodySizes.Player.Height, float stepHeight = BodySizes.Player.StepHeight,
        IReadOnlyList<CylinderBody>? bodies = null, IReadOnlyList<BoxBody>? boxes = null, bool climbs = false,
        Func<Vector3, Vector3, Level>? ram = null)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(radius);
        ArgumentOutOfRangeException.ThrowIfNegative(seconds);
        if (!float.IsFinite(velocity.X) || !float.IsFinite(velocity.Z) || !float.IsFinite(seconds))
        {
            throw new ArgumentException("Velocity and time must be finite numbers.");
        }

        var horizontalDistance = new Vector2(velocity.X, velocity.Z).Length() * seconds;
        var steps = Math.Clamp((int)MathF.Ceiling(horizontalDistance / (radius * MaxStepFraction)), 1, MaxSteps);
        var stepSeconds = seconds / steps;

        for (var step = 0; step < steps; step++)
        {
            if (climbs && step > 0)
            {
                position = StepUp(level, position, radius, height, stepHeight, boxes);
            }

            var before = position;
            position += new Vector3(velocity.X, 0f, velocity.Z) * stepSeconds;
            if (ram is not null)
            {
                var lasting = level.Solids.Where(solid => solid is not Prop { Kind.Breaks: true }).ToList();
                var (reached, _) = Resolve(level, lasting, position, velocity, radius, height, stepHeight, bodies, boxes);
                level = ram(reached, velocity with { Y = 0f });
            }

            (position, velocity) = Resolve(level, level.Solids, position, velocity, radius, height, stepHeight, bodies, boxes);
            if (PressedIntoOpenSolid(level, before, position, radius, height, stepHeight))
            {
                (position, velocity) = (before, new Vector3(0f, velocity.Y, 0f));
            }
        }

        return (position, velocity);
    }

    // Pushes the body out of everything, with these `solids` for those of the level.
    private static (Vector3 Position, Vector3 Velocity) Resolve(
        Level level, IReadOnlyList<ILevelSolid> solids, Vector3 position, Vector3 velocity, float radius, float height, float stepHeight,
        IReadOnlyList<CylinderBody>? bodies, IReadOnlyList<BoxBody>? boxes)
    {
        (position, velocity) = ResolveAll(level, solids, position, velocity, radius, height, stepHeight, bodies, boxes);

        // The same once more where a step without headroom is in the way: with the step the body can take there, the
        // higher ones push it out and it slides along them. A flier (unbounded step) does not step up.
        if (float.IsPositiveInfinity(stepHeight))
        {
            return (position, velocity);
        }

        var climbable = FindFooting(level, position, radius, height, stepHeight, boxes).StepHeight;
        return climbable < stepHeight
            ? ResolveAll(level, solids, position, velocity, radius, height, climbable, bodies, boxes)
            : (position, velocity);
    }

    // Bodies and boxes first, walls last: walls always win, so nobody is ever pushed into a wall.
    private static (Vector3 Position, Vector3 Velocity) ResolveAll(
        Level level, IReadOnlyList<ILevelSolid> solids, Vector3 position, Vector3 velocity, float radius, float height, float stepHeight,
        IReadOnlyList<CylinderBody>? bodies, IReadOnlyList<BoxBody>? boxes)
    {
        (position, velocity) = ResolveSolidOverlaps(bodies, position, velocity, radius, height, stepHeight, SinglePass);
        (position, velocity) = ResolveSolidOverlaps(boxes, position, velocity, radius, height, stepHeight, SinglePass);
        (position, velocity) = ResolveSolidOverlaps(solids, position, velocity, radius, height, stepHeight, SinglePass);
        return ResolveOverlaps(level, position, velocity, radius, height, stepHeight);
    }

    /// <summary>
    /// Puts the feet on the highest floor under the body that is above them by no more than
    /// <paramref name="stepHeight"/> and leaves room for <paramref name="height"/> below the
    /// ceiling. Without such a floor the position stays.
    /// </summary>
    public static Vector3 StepUp(
        Level level, Vector3 position, float radius, float height, float stepHeight, IReadOnlyList<BoxBody>? boxes = null)
    {
        ArgumentNullException.ThrowIfNull(level);
        var room = FindFooting(level, position, radius, height, stepHeight, boxes).Room;
        var isStep = room.Floor > position.Y && room.Floor <= position.Y + stepHeight;
        return isStep && Fits(room, height) ? position with { Y = room.Floor } : position;
    }

    // Walls win, so a wall can press a body into a solid with open sides that stands close to it - and out through the
    // thin edge of a mirror of a teleporter (issue #1611). Such a step is not taken.
    private static bool PressedIntoOpenSolid(
        Level level, Vector3 before, Vector3 after, float radius, float height, float stepHeight)
    {
        for (var i = 0; i < level.Solids.Count; i++)
        {
            var solid = level.Solids[i];
            if (solid.Openings.Count > 0
                && solid.Overlaps(after, radius - PressTolerance, height, stepHeight)
                && !solid.Overlaps(before, radius - PressTolerance, height, stepHeight))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Applies <paramref name="gravity"/> for <paramref name="seconds"/>, moves up or down and keeps the character
    /// between floor and ceiling. Floor and ceiling come from all walkable cells the circle stands on:
    /// the highest floor (so a character on the edge of a step stands on the step) and the lowest ceiling.
    /// A step on which there is no room for <paramref name="height"/> is no floor, just as it is a wall for <see cref="Move"/>.
    /// </summary>
    /// <returns>New position and velocity, and whether the character stands on the ground.</returns>
    public static (Vector3 Position, Vector3 Velocity, bool IsGrounded) MoveVertically(
        Level level, Vector3 position, Vector3 velocity, float radius, float height, float gravity, float seconds,
        IReadOnlyList<BoxBody>? boxes = null, float stepHeight = BodySizes.Player.StepHeight)
    {
        ArgumentNullException.ThrowIfNull(level);

        var ((floor, ceiling), _) = FindFooting(level, position, radius, height, stepHeight, boxes);

        // Move with the AVERAGE speed of this tick (start speed and end speed, halved).
        // Moving with only the start or only the end speed would make every jump slightly too high or too low;
        // with constant gravity the average is exact.
        var startSpeed = velocity.Y;
        var endSpeed = startSpeed - gravity * seconds;
        position.Y += (startSpeed + endSpeed) / 2f * seconds;
        velocity.Y = endSpeed;

        // Head hits the ceiling: stop rising.
        if (position.Y + height > ceiling)
        {
            position.Y = ceiling - height;
            velocity.Y = MathF.Min(velocity.Y, 0f);
        }

        // Feet reach the floor: stand on it.
        if (position.Y <= floor)
        {
            position.Y = floor;
            velocity.Y = MathF.Max(velocity.Y, 0f);
            return (position, velocity, true);
        }

        return (position, velocity, false);
    }

    /// <summary>
    /// Whether a ducked body there, <paramref name="duckedHeight"/> metres high, can stand up to <paramref name="height"/>
    /// (issue #1758): nothing over its head - neither the ceiling of a cell nor a solid - hangs lower than that. What the
    /// ducked body already leans against does not count, so standing beside a barrel keeps nobody down.
    /// </summary>
    public static bool HasRoomToStandUp(Level level, Vector3 position, float radius, float duckedHeight, float height)
    {
        ArgumentNullException.ThrowIfNull(level);
        const float Step = BodySizes.Player.StepHeight;
        var (floor, ceiling) = StandingRoom(level, position, radius, duckedHeight, Step, Step, boxes: null);
        return Fits((MathF.Max(floor, position.Y), ceiling), height);
    }

    /// <summary>
    /// Where a body there comes to stand, and the step it can take there: <paramref name="stepHeight"/>, or less where the
    /// highest step under it has no room for <paramref name="height"/> (issue #1709). Then that step is no floor.
    /// </summary>
    private static ((float Floor, float Ceiling) Room, float StepHeight) FindFooting(
        Level level, Vector3 position, float radius, float height, float stepHeight, IReadOnlyList<BoxBody>? boxes)
    {
        var room = StandingRoom(level, position, radius, height, stepHeight, BodySizes.Player.StepHeight, boxes);
        if (room.Floor <= position.Y || Fits(room, height))
        {
            return (room, stepHeight);
        }

        // Up to the highest floor with headroom - and in any case below the one without, however this is rounded.
        var highestFeet = MathF.Min(room.Ceiling - height, room.Floor - BelowTheStep);
        var climbable = MathF.Max(0f, highestFeet - position.Y);
        return (StandingRoom(level, position, radius, height, climbable, climbable, boxes), climbable);
    }

    // Reckoned as for a cell in BlocksMovement: a body it lets onto a step is not thrown out by the cell in the next tick.
    private static bool Fits((float Floor, float Ceiling) room, float height) => room.Ceiling - room.Floor >= height;

    // Highest floor and lowest ceiling for a body there: of the cells, the boxes and the solids of the level.
    private static (float Floor, float Ceiling) StandingRoom(
        Level level, Vector3 position, float radius, float height, float stepHeight, float cellStepHeight, IReadOnlyList<BoxBody>? boxes)
    {
        var (floor, ceiling) = FloorAndCeiling(level, position, radius, height, cellStepHeight);

        // A box the circle stands over, whose top is not above the feet (by more than a step), is floor too - so a
        // character lands on a chest, and a chest rising under someone lifts them up. By index: foreach over the interface
        // would make a new enumerator each time (issue #661).
        for (var i = 0; i < (boxes?.Count ?? 0); i++)
        {
            var box = boxes![i];
            if (box.Max.Y <= position.Y + stepHeight && BoxPenetration(position, radius, box, out _) > 0f)
            {
                floor = MathF.Max(floor, box.Max.Y);
            }
        }

        // The solids of the level the same way: a ledge a body in the air comes down on (issue #627), a cover plate it
        // bumps its head against (issue #635).
        // Only those of the cells the circle touches (issue #1443): everything that lies on the floor falls every tick, and a
        // level holds more than a hundred props. One solid may be asked twice, which changes nothing.
        foreach (var (x, z) in CellsAround(position, radius))
        {
            var solids = level.SolidsInCell(x, z);
            for (var i = 0; i < solids.Count; i++)
            {
                floor = MathF.Max(floor, solids[i].TopUnder(position, radius, stepHeight));
                ceiling = MathF.Min(ceiling, solids[i].BottomOver(position, radius, height));
            }
        }

        return (floor, ceiling);
    }

    /// <summary>Highest floor and lowest ceiling of all walkable (non-blocking) cells that the circle touches.</summary>
    public static (float Floor, float Ceiling) FloorAndCeiling(
        Level level, Vector3 position, float radius,
        float height = BodySizes.Player.Height, float stepHeight = BodySizes.Player.StepHeight)
    {
        var floor = float.NegativeInfinity;
        var ceiling = float.PositiveInfinity;

        foreach (var (x, z) in CellsAround(position, radius))
        {
            var cell = level[x, z];
            if (BlocksMovement(cell, position.Y, height, stepHeight) || PenetrationDepth(position, radius, x, z, out _) <= 0f)
            {
                continue;
            }

            floor = MathF.Max(floor, cell.FloorHeight);
            ceiling = MathF.Min(ceiling, cell.CeilingHeight);
        }

        if (float.IsNegativeInfinity(floor))
        {
            // Should not happen (the circle always touches at least the cell it stands in) - use that cell.
            var cell = level.CellAt(position);
            return (cell.FloorHeight, cell.CeilingHeight);
        }

        return (floor, ceiling);
    }

    /// <summary>True if a circle at <paramref name="position"/> overlaps any blocking cell or solid of the level.</summary>
    public static bool Overlaps(
        Level level, Vector3 position, float radius,
        float height = BodySizes.Player.Height, float stepHeight = BodySizes.Player.StepHeight)
    {
        ArgumentNullException.ThrowIfNull(level);
        for (var i = 0; i < level.Solids.Count; i++)
        {
            if (level.Solids[i].Overlaps(position, radius, height, stepHeight))
            {
                return true;
            }
        }

        return OverlapsCells(level, position, radius, height, stepHeight);
    }

    /// <summary>As <see cref="Overlaps"/>, for the blocking cells alone - the walls, without the solids standing in the level.</summary>
    public static bool OverlapsCells(Level level, Vector3 position, float radius, float height, float stepHeight)
    {
        ArgumentNullException.ThrowIfNull(level);
        foreach (var (x, z) in CellsAround(position, radius))
        {
            if (BlocksMovement(level[x, z], position.Y, height, stepHeight)
                && PenetrationDepth(position, radius, x, z, out _) > Epsilon)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True if a circle at <paramref name="position"/> reaches into something that stops it only at some heights:
    /// a solid like the stone of a boss portal, or a cell whose floor or ceiling leaves no room for it there. Columns
    /// (<see cref="ILevelSolid.StopsAtEveryHeight"/>) and solid walls stop a body at every height alike -
    /// <see cref="Move"/> keeps it out of them - so they do not count here: a flier pressed against a column may still
    /// climb or sink beside it (issue #635).
    /// </summary>
    public static bool BlockedAtHeight(Level level, Vector3 position, float radius, float height, float stepHeight)
    {
        ArgumentNullException.ThrowIfNull(level);
        for (var i = 0; i < level.Solids.Count; i++)
        {
            var solid = level.Solids[i];
            if (!solid.StopsAtEveryHeight && solid.Overlaps(position, radius, height, stepHeight))
            {
                return true;
            }
        }

        foreach (var (x, z) in CellsAround(position, radius))
        {
            var cell = level[x, z];
            if (!cell.IsSolid
                && BlocksMovement(cell, position.Y, height, stepHeight)
                && PenetrationDepth(position, radius, x, z, out _) > Epsilon)
            {
                return true;
            }
        }

        return false;
    }

    // The walls (blocking cells) are no ISolid (issue #694): they are the level's grid, not a list of solids, and their
    // sliding keeps the velocity's Y exactly, where Slide writes Y - 0 * into (a Y of -0 comes back as +0).
    private static (Vector3 Position, Vector3 Velocity) ResolveOverlaps(
        Level level, Vector3 position, Vector3 velocity, float radius, float height, float stepHeight)
    {
        for (var iteration = 0; iteration < ResolveIterations; iteration++)
        {
            var pushedOut = false;

            foreach (var (x, z) in CellsAround(position, radius))
            {
                if (!BlocksMovement(level[x, z], position.Y, height, stepHeight))
                {
                    continue;
                }

                var depth = PenetrationDepth(position, radius, x, z, out var normal);
                if (depth <= 0f)
                {
                    continue;
                }

                // Resolution, part 1: push the circle out of the wall along the wall's normal.
                position += new Vector3(normal.X, 0f, normal.Y) * depth;

                // Resolution, part 2: remove the velocity component that points into the wall.
                // What remains points along the wall - that is the "sliding".
                var horizontal = new Vector2(velocity.X, velocity.Z);
                var intoWall = Vector2.Dot(horizontal, normal);
                if (intoWall < 0f)
                {
                    horizontal -= normal * intoWall;
                    velocity = new Vector3(horizontal.X, velocity.Y, horizontal.Y);
                }

                pushedOut = true;
            }

            if (!pushedOut)
            {
                break;
            }
        }

        return (position, velocity);
    }

    /// <summary>
    /// Pushes the character out of <paramref name="solids"/> (issue #694: standing bodies, boxes, the solids of the level -
    /// each decides itself at which heights it is in the way) and removes the "into the solid" part of the velocity - the
    /// same sliding as along walls. Solid by solid in list order, in up to <paramref name="passes"/> passes; it stops after
    /// the first pass that pushed nothing.
    /// </summary>
    internal static (Vector3 Position, Vector3 Velocity) ResolveSolidOverlaps<TSolid>(
        IReadOnlyList<TSolid>? solids, Vector3 position, Vector3 velocity, float radius, float height, float stepHeight, int passes)
        where TSolid : ISolid
    {
        if (solids is null)
        {
            return (position, velocity);
        }

        for (var pass = 0; pass < passes; pass++)
        {
            var pushedOut = false;

            // By index, without an enumerator: Move runs every tick (issue #653).
            for (var i = 0; i < solids.Count; i++)
            {
                pushedOut |= solids[i].PushOut(ref position, ref velocity, radius, height, stepHeight);
            }

            if (!pushedOut)
            {
                break;
            }
        }

        return (position, velocity);
    }

    /// <summary>
    /// <see cref="ISolid.PushOut"/> for a solid that is a circle on the ground plane (a column, a standing body): out along
    /// the line from its <paramref name="centre"/>, with sliding.
    /// </summary>
    internal static bool PushOutOfCircle(ref Vector3 position, ref Vector3 velocity, float radius, Vector2 centre, float solidRadius)
    {
        var offset = new Vector2(position.X, position.Z) - centre;
        var distance = offset.Length();
        var penetration = radius + solidRadius - distance;
        if (penetration <= 0f)
        {
            return false;
        }

        // Exactly on the middle (should not happen): leave in any fixed direction.
        var normal = distance > Epsilon ? offset / distance : Vector2.UnitX;
        Slide(ref position, ref velocity, normal, penetration);
        return true;
    }

    /// <summary>
    /// <see cref="ISolid.PushOut"/> for a solid that is a rectangle on the ground plane (a box, a block of portal stone,
    /// from <paramref name="min"/> to <paramref name="max"/> in X and Z): out by the nearest way, with sliding.
    /// </summary>
    internal static bool PushOutOfRectangle(ref Vector3 position, ref Vector3 velocity, float radius, Vector2 min, Vector2 max)
    {
        var depth = RectanglePenetration(position, radius, min.X, min.Y, max.X, max.Y, out var normal);
        if (depth <= 0f)
        {
            return false;
        }

        Slide(ref position, ref velocity, normal, depth);
        return true;
    }

    // Resolution of a solid: push the circle out along the normal, then remove the velocity that points into the solid.
    private static void Slide(ref Vector3 position, ref Vector3 velocity, Vector2 normal, float depth)
    {
        position += new Vector3(normal.X, 0f, normal.Y) * depth;
        var into = (velocity.X * normal.X) + (velocity.Z * normal.Y);
        if (into < 0f)
        {
            velocity -= new Vector3(normal.X, 0f, normal.Y) * into;
        }
    }

    private static float BoxPenetration(Vector3 position, float radius, BoxBody box, out Vector2 normal) =>
        RectanglePenetration(position, radius, box.Min.X, box.Min.Z, box.Max.X, box.Max.Z, out normal);

    /// <summary>
    /// How deep the circle reaches into the square of cell (x, z), and in which direction (the normal)
    /// it has to be pushed to get out. Returns 0 or less if there is no overlap.
    /// </summary>
    private static float PenetrationDepth(Vector3 position, float radius, int x, int z, out Vector2 normal)
    {
        var minX = x * Level.CellSize;
        var minZ = z * Level.CellSize;
        return RectanglePenetration(position, radius, minX, minZ, minX + Level.CellSize, minZ + Level.CellSize, out normal);
    }

    /// <summary>The same for any rectangle on the ground plane.</summary>
    internal static float RectanglePenetration(
        Vector3 position, float radius, float minX, float minZ, float maxX, float maxZ, out Vector2 normal)
    {
        var centre = new Vector2(position.X, position.Z);

        // Detection: the point of the square that is closest to the circle's centre.
        var closest = new Vector2(Math.Clamp(centre.X, minX, maxX), Math.Clamp(centre.Y, minZ, maxZ));
        var offset = centre - closest;
        var distance = offset.Length();

        if (distance > Epsilon)
        {
            normal = offset / distance;
            return radius - distance;
        }

        // The centre is inside the square (should only happen in odd cases): leave by the nearest side.
        var toLeft = centre.X - minX;
        var toRight = maxX - centre.X;
        var toBottom = centre.Y - minZ;
        var toTop = maxZ - centre.Y;
        var nearest = MathF.Min(MathF.Min(toLeft, toRight), MathF.Min(toBottom, toTop));

        normal = nearest == toLeft ? -Vector2.UnitX
            : nearest == toRight ? Vector2.UnitX
            : nearest == toBottom ? -Vector2.UnitY
            : Vector2.UnitY;
        return nearest + radius;
    }

    /// <summary>All grid cells that a circle at <paramref name="position"/> could touch, row by row.</summary>
    private static CellWalk CellsAround(Vector3 position, float radius) =>
        new(Level.ToGrid(position.X - radius, position.Z - radius), Level.ToGrid(position.X + radius, position.Z + radius));

    /// <summary>
    /// The cells from one corner to the other, along X first. A struct that is its own enumerator: every body asks for it
    /// several times a tick, and an iterator would make a new object each time (issue #661). Only for <c>foreach</c>.
    /// </summary>
    private struct CellWalk
    {
        private readonly int _minX;
        private readonly int _maxX;
        private readonly int _maxZ;
        private int _x;
        private int _z;

        public CellWalk((int X, int Z) min, (int X, int Z) max)
        {
            (_minX, _maxX, _maxZ) = (min.X, max.X, max.Z);
            (_x, _z) = (min.X - 1, min.Z);
        }

        public readonly (int X, int Z) Current => (_x, _z);

        public readonly CellWalk GetEnumerator() => this;

        public bool MoveNext()
        {
            if (_x < _maxX)
            {
                _x++;
            }
            else
            {
                (_x, _z) = (_minX, _z + 1);
            }

            return _x <= _maxX && _z <= _maxZ;
        }
    }
}
