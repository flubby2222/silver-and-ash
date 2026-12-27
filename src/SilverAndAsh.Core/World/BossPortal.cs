using System.Numerics;
using SilverAndAsh.Core.Physics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// One block of stone of the boss portal that stands out of its wall or fills its doorway (issue #598), in the portal's
/// own measure: <see cref="AcrossFrom"/>..<see cref="AcrossTo"/> metres from the middle of the passage to either side,
/// <see cref="AlongFrom"/>..<see cref="AlongTo"/> metres from the door plane to either side (the walls lie at 1 m),
/// <see cref="Bottom"/>..<see cref="Top"/> metres above the floor. Every block stands mirrored four times - left and
/// right of the passage, in front of and behind the door.
/// </summary>
public readonly record struct PortalBlock(float AcrossFrom, float AcrossTo, float AlongFrom, float AlongTo, float Bottom, float Top);

/// <summary>
/// One block of a boss portal's stone, mirrored to one side of the passage and of the door: its rectangle on the ground
/// plane (world X and Z, smallest and largest corner) and its <see cref="Bottom"/> and <see cref="Top"/> (world height).
/// </summary>
public readonly record struct PortalStone(Vector2 Min, Vector2 Max, float Bottom, float Top)
{
    /// <summary>Only the rectangle on the ground plane.</summary>
    public void Deconstruct(out Vector2 min, out Vector2 max)
    {
        min = Min;
        max = Max;
    }
}

/// <summary>
/// The measure of the boss portal's stone (issue #568, tools/models/tuer_rahmen_schlank.py - the numbers are those of the
/// model script): the stepped jambs (Gewände), above them the pointed front arch and behind it a straight splay down to the
/// door plane, so the leaves have room to swing (issues #1335, #1574) - the buttresses and their cover plates. The model and <see cref="BossPortal"/> -
/// walking, sight, shots and way-finding - share these numbers (issues #598, #1342). Only the pinnacles on the cover
/// plates (above 5.45 m, out of everybody's reach) are left out.
/// </summary>
public static class BossPortalShape
{
    /// <summary>Half the width of the portal (and of the two door cells): it fills 2 m to either side of the passage.</summary>
    public const float HalfWidth = 2f;

    /// <summary>How many door cells side by side the portal fills: its width, 4 m, in cells (issue #568).</summary>
    public const int CellsWide = (int)(2f * HalfWidth / Level.CellSize);

    /// <summary>
    /// Whether the stone portal stands in a door of <paramref name="kind"/> that is <paramref name="cells"/> cells wide
    /// (issue #695, the rule of issue #598): only in a boss door exactly as wide as the portal. A boss door of one cell
    /// (the showroom, a hand-made level) would let the stone stick into the walls beside it - it has no portal, and the
    /// picture draws the placeholder there.
    /// </summary>
    public static bool StandsIn(DoorKind kind, int cells) => kind == DoorKind.Boss && cells == CellsWide;

    /// <summary>From the door plane to the wall face on either side - half a cell.</summary>
    public const float HalfDepth = Level.CellSize / 2f;

    /// <summary>The height of the portal: the ceiling of the boss door's cells and of the rooms it joins.</summary>
    public const float Height = 6f;

    /// <summary>Half the width of the opening at the door plane: the passage is 2 m wide there.</summary>
    public const float OpeningHalfWidth = 1f;

    /// <summary>Height of the springing: up to here the jambs stand straight, above it the arches begin.</summary>
    public const float Spring = 3.2f;

    /// <summary>
    /// All arches of one side are circles about the same point, <see cref="ArchCentre"/> metres across (on the far side
    /// of the middle, which makes the arch pointed) at the height of <see cref="Spring"/>.
    /// </summary>
    public const float ArchCentre = -1.5f;

    // The four runs (Läufe) of the stepped jambs, from the wall face inwards: each from this depth (metres from the door
    // plane) out to the one before it, with the radius of its arch. The opening of a run is its radius plus ArchCentre:
    // 1.6, 1.4, 1.2 and 1.0 m to either side. An array, like RunRadius: every step of a ray in the doorway reads both, and a
    // span of numbers would make a new object each time in the debug build (issue #661).
    private static readonly float[] RunFrom = [0.85f, 0.6f, 0.35f, 0f];

    /// <summary>
    /// Above the springing the front arch (radius 3.1 m) reaches from the wall face to this depth (metres from the door
    /// plane); from there a straight splay narrows it to 2.5 m at the door plane (issue #1574, B_RUECK in the model script).
    /// </summary>
    public const float SplayDepth = 0.35f;

    /// <summary>The height of the crown at the door plane: the last piece of the arch lies flat there, below its circle.</summary>
    public const float InnerCrown = 5.075f;

    // How much that flat last piece falls per metre away from the middle: the last chord of the model's arch.
    private const float CrownFall = 0.447f;

    // Bodies meet blocks, no slope: each run stands in the splay as a step whose edge lies in the middle of it, so block
    // and stone are never more than 10 cm apart (across; 6 cm along the passage).
    private static ReadOnlySpan<float> ArchFrom => [SplayDepth * 5f / 6f, SplayDepth / 2f, SplayDepth / 6f, 0f];

    private static readonly float[] RunRadius = [3.1f, 2.9f, 2.7f, 2.5f];

    /// <summary>
    /// The runs of a jamb, the outermost first: from the floor to the springing, from their opening out to the side of
    /// the portal.
    /// </summary>
    public static IReadOnlyList<PortalBlock> Jambs { get; } = [Jamb(0), Jamb(1), Jamb(2), Jamb(3)];

    /// <summary>
    /// The runs above the springing, the outermost first: the rectangle each fills beside the foot of its arch, up to the
    /// top. That the arch closes above the passage and narrows in a slope, not in steps, only <see cref="IsStone"/> knows.
    /// </summary>
    public static IReadOnlyList<PortalBlock> Arches { get; } = [Arch(0), Arch(1), Arch(2), Arch(3)];

    /// <summary>The buttress (Strebepfeiler) before each wall face: from the floor up to its cover plate.</summary>
    public static PortalBlock Buttress { get; } = new(1.72f, HalfWidth, HalfDepth, 1.24f, 0f, 5.3f);

    /// <summary>The cover plate (Deckplatte) on the buttress; the model only paints it, its 6 cm overhang stays here (issue #1574).</summary>
    public static PortalBlock CoverPlate { get; } = new(1.66f, HalfWidth, HalfDepth, 1.3f, 5.3f, 5.45f);

    /// <summary>
    /// All blocks of stone: the runs of each jamb and of the arch above it, then before each wall face the buttress and
    /// its cover plate. Who needs a certain block asks for it by name; the order means nothing.
    /// </summary>
    public static IReadOnlyList<PortalBlock> Blocks { get; } = [.. Jambs, .. Arches, Buttress, CoverPlate];

    /// <summary>How far the stone reaches from the door plane to either side: to the front of the cover plates.</summary>
    public static float Reach { get; } = Blocks.Max(block => block.AlongTo);

    /// <summary>Number of runs of each jamb.</summary>
    public static int Runs => RunFrom.Length;

    /// <summary>
    /// The depth (metres from the door plane) where run <paramref name="run"/> (0 = the outermost) begins below the
    /// springing.
    /// </summary>
    public static float RunStart(int run) => RunFrom[run];

    /// <summary>The depth where run <paramref name="run"/> ends below the springing: the wall face for the outermost, else where the one before begins.</summary>
    public static float RunEnd(int run) => run == 0 ? HalfDepth : RunFrom[run - 1];

    /// <summary>The depth where the block of run <paramref name="run"/> begins above the springing, in the splay of the arch.</summary>
    public static float ArchStart(int run) => ArchFrom[run];

    /// <summary>The depth where the block of run <paramref name="run"/> ends above the springing.</summary>
    public static float ArchEnd(int run) => run == 0 ? HalfDepth : ArchFrom[run - 1];

    /// <summary>The radius of the arch of run <paramref name="run"/>.</summary>
    public static float RunArchRadius(int run) => RunRadius[run];

    /// <summary>
    /// True if the point (<paramref name="across"/>, <paramref name="along"/>, <paramref name="up"/>) - metres from the
    /// middle of the passage, from the door plane and above the floor; signs do not matter - lies in the portal's stone.
    /// </summary>
    public static bool IsStone(float across, float along, float up)
    {
        across = MathF.Abs(across);
        along = MathF.Abs(along);
        if (across > HalfWidth || up < 0f || up > Height)
        {
            return false;
        }

        if (along <= HalfDepth)
        {
            return !IsOpen(across, along, up);
        }

        // A plain loop over the list: every short step of a ray near the portal asks here, and foreach over the interface
        // would make a new enumerator each time (issue #653).
        for (var i = 0; i < Blocks.Count; i++)
        {
            var block = Blocks[i];
            if (block.AlongFrom >= HalfDepth && Holds(block, across, along, up))
            {
                return true;
            }
        }

        return false;
    }

    // Inside the doorway: below the springing as wide as the opening of the jamb's run at that depth, above it under the
    // arch at that depth - further back than the jambs (issue #1342) - and under its flat crown (issue #1574).
    private static bool IsOpen(float across, float along, float up)
    {
        if (up < Spring)
        {
            return across < RunRadius[RunAt(along, RunFrom)] + ArchCentre;
        }

        var radius = ArchRadius(along);
        var fromCentre = new Vector2(across - ArchCentre, up - Spring);
        return fromCentre.LengthSquared() < radius * radius && up < CrownAt(along) - (CrownFall * across);
    }

    /// <summary>The radius of the arch <paramref name="along"/> metres (0 or more) from the door plane.</summary>
    public static float ArchRadius(float along) => float.Lerp(RunRadius[^1], RunRadius[0], OnSplay(along));

    // The height of the crown at a depth: at the door plane the flat one, at the front arch the tip of its two circles.
    private static float CrownAt(float along) =>
        float.Lerp(InnerCrown, Spring + MathF.Sqrt((RunRadius[0] * RunRadius[0]) - (ArchCentre * ArchCentre)), OnSplay(along));

    // How far up the splay a depth lies: 0 at the door plane, 1 from the front arch on.
    private static float OnSplay(float along) => MathF.Min(along / SplayDepth, 1f);

    /// <summary>
    /// The direction out of the stone at the underside of the arch, in the portal's measure (across, up, along) for a point
    /// with <paramref name="across"/> and <paramref name="along"/> &gt;= 0: towards the common centre of the arches, on the
    /// splay also away from the door plane. Null below the springing.
    /// </summary>
    public static Vector3? ArchNormal(float across, float along, float up)
    {
        var towardsCentre = new Vector2(ArchCentre - across, Spring - up);
        if (up < Spring || towardsCentre.LengthSquared() <= 1e-12f)
        {
            return null;
        }

        var slope = along is > 0f and < SplayDepth ? (RunRadius[0] - RunRadius[^1]) / SplayDepth : 0f;
        return Vector3.Normalize(new Vector3(Vector2.Normalize(towardsCentre), slope));
    }

    private static bool Holds(PortalBlock block, float across, float along, float up) =>
        across >= block.AcrossFrom && across <= block.AcrossTo && along >= block.AlongFrom && along <= block.AlongTo
        && up >= block.Bottom && up <= block.Top;

    // The run at a depth, by the depths the runs begin at (starts): the outermost whose start lies below it; where two
    // meet (and at the door plane), the inner one.
    private static int RunAt(float along, ReadOnlySpan<float> starts)
    {
        for (var run = 0; run < starts.Length - 1; run++)
        {
            if (along > starts[run])
            {
                return run;
            }
        }

        return starts.Length - 1;
    }

    private static PortalBlock Jamb(int run) =>
        new(RunRadius[run] + ArchCentre, HalfWidth, RunStart(run), RunEnd(run), 0f, Spring);

    private static PortalBlock Arch(int run) =>
        new(RunRadius[run] + ArchCentre, HalfWidth, ArchStart(run), ArchEnd(run), Spring, Height);
}

/// <summary>
/// The stone portal of a boss door (issue #598): the jambs left and right of the opening, the buttresses in
/// front of the walls (<see cref="BossPortalShape"/>). Its middle lies at (<paramref name="X"/>, <paramref name="Z"/>) on
/// the floor at <paramref name="Floor"/> - the middle of the two door cells - and the passage runs along Z
/// (<paramref name="PassesAlongZ"/>, a door in a north or south wall) or along X. Like a column it is part of the level:
/// walking (<see cref="Physics.CharacterCollision"/>), sight and shots (<see cref="Physics.LineOfSight.IsInsideGeometry"/>)
/// and way-finding (<see cref="Pathfinder"/>) stop at its stone, at every height; the door's cells stay open.
/// </summary>
public readonly record struct BossPortal(float X, float Z, float Floor, bool PassesAlongZ) : ILevelSolid
{
    /// <summary>The middle of the passage on the ground plane (X, Z).</summary>
    public Vector2 Middle => new(X, Z);

    /// <summary>True if <paramref name="point"/> lies in its stone.</summary>
    public bool Contains(Vector3 point)
    {
        var (across, along) = Local(point.X, point.Z);
        return BossPortalShape.IsStone(across, along, point.Y - Floor);
    }

    /// <summary>
    /// True if <paramref name="point"/> lies at most <paramref name="margin"/> metres (along each axis) from the box
    /// around all of its stone.
    /// </summary>
    public bool IsNear(Vector3 point, float margin)
    {
        var (across, along) = Local(point.X, point.Z);
        var up = point.Y - Floor;
        return MathF.Abs(across) <= BossPortalShape.HalfWidth + margin && MathF.Abs(along) <= BossPortalShape.Reach + margin
            && up >= -margin && up <= BossPortalShape.Height + margin;
    }

    /// <summary>Its arches have edges thinner than a ray's step (issue #628).</summary>
    public bool HasThinEdgesNear(Vector3 point, float distance) => IsNear(point, distance);

    /// <summary>
    /// The blocks (each mirrored, as <see cref="PortalStone"/>) that stand in the way of a body from <paramref name="from"/>
    /// to <paramref name="to"/> (world heights).
    /// </summary>
    internal Stones Footprint(float from, float to) => new(this, Pick.InTheWay, from, to);

    /// <summary>
    /// Pushes a body out of its stone - the jambs beside the opening, the buttresses in front of the walls -
    /// like walls, with sliding, block by block (issue #598). A block whose top is at most a step above the feet does not
    /// stop it, nor does one above its head (the same rule as for boxes). The jambs are stepped and stand on both sides:
    /// a body between them touches several blocks, so more than one pass.
    /// </summary>
    public bool PushOut(ref Vector3 position, ref Vector3 velocity, float radius, float height, float stepHeight)
    {
        var stones = InTheWay(position, height, stepHeight);
        for (var pass = 0; pass < CharacterCollision.ResolveIterations; pass++)
        {
            var pushedOut = false;
            foreach (var (min, max) in stones)
            {
                pushedOut |= CharacterCollision.PushOutOfRectangle(ref position, ref velocity, radius, min, max);
            }

            if (!pushedOut)
            {
                return pass > 0;
            }
        }

        return true;
    }

    /// <summary>True if a body reaches into the stone that <see cref="PushOut"/> pushes it out of.</summary>
    public bool Overlaps(Vector3 position, float radius, float height, float stepHeight)
    {
        foreach (var stone in InTheWay(position, height, stepHeight))
        {
            if (Reaches(position, radius, stone))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>False: a body passes over a ledge and under a cover plate.</summary>
    bool ILevelSolid.StopsAtEveryHeight => false;

    /// <summary>None: the ways lead through the middle of its opening (<see cref="PassagePoint"/>).</summary>
    GroundCircle? ILevelSolid.WayRound => null;

    /// <summary>
    /// The highest top of its stone under the circle that is not above the feet by more than a step - a ledge or cover
    /// plate a body in the air comes down on (issue #627), the same rule as for boxes. Minus infinity if there is none.
    /// </summary>
    public float TopUnder(Vector3 position, float radius, float stepHeight)
    {
        var top = float.NegativeInfinity;
        if (!CanReach(position, radius))
        {
            return top;
        }

        foreach (var stone in Tops(position.Y + stepHeight))
        {
            if (Reaches(position, radius, stone))
            {
                top = MathF.Max(top, stone.Top);
            }
        }

        return top;
    }

    /// <summary>
    /// The lowest bottom of its stone over the circle that is not below the head - a ceiling, like the cover plate of a
    /// buttress (issue #635): a body jumping under it bumps its head and stops rising instead of being pushed aside by
    /// <see cref="PushOut"/> once its head is in the stone. Plus infinity if there is none. A head touching the bottom
    /// (to rounding) still counts, so the stone stays a ceiling for a body that is held right below it.
    /// </summary>
    public float BottomOver(Vector3 position, float radius, float height)
    {
        var bottom = float.PositiveInfinity;
        if (!CanReach(position, radius))
        {
            return bottom;
        }

        foreach (var stone in Bottoms(position.Y + height - HeadTouch))
        {
            if (Reaches(position, radius, stone))
            {
                bottom = MathF.Min(bottom, stone.Bottom);
            }
        }

        return bottom;
    }

    /// <summary>
    /// How far (metres) a head may reach past the bottom of the stone and still only touch it: the rounding of "ceiling
    /// minus height plus height". Within it the stone is a ceiling (<see cref="BottomOver"/>), not in the way
    /// (<see cref="InTheWay"/>).
    /// </summary>
    private const float HeadTouch = 1e-4f;

    // The blocks a body standing at position meets: from a step above its feet to its head (a head that only touches a
    // block's bottom does not meet it: there the block is a ceiling).
    private Stones InTheWay(Vector3 position, float height, float stepHeight) =>
        Footprint(position.Y + StepOntoStone(stepHeight), position.Y + height - HeadTouch);

    // How high a body steps up onto the stone. A walking body climbs a block up to its step height. A flying body
    // (unbounded step: it passes any floor height, see Bat) does not climb stone - it flies over the floors, but meets
    // every block from its feet up, so a bat in the passage still bumps into the jambs.
    private static float StepOntoStone(float stepHeight) => float.IsPositiveInfinity(stepHeight) ? 0f : stepHeight;

    private static bool Reaches(Vector3 position, float radius, PortalStone stone) =>
        CharacterCollision.RectanglePenetration(position, radius, stone.Min.X, stone.Min.Y, stone.Max.X, stone.Max.Y, out _)
            > CharacterCollision.Epsilon;

    // True if the circle can overlap the ground plan of any block: its middle lies at most a radius from the box around
    // all of the stone (on the ground plane; the height does not matter here). A body further off meets none of the
    // blocks, so MoveVertically does not go through them all every tick (issue #642).
    private bool CanReach(Vector3 position, float radius) => IsNear(position with { Y = Floor }, radius);

    /// <summary>
    /// The blocks (as in <see cref="Footprint"/>) whose top lies at most at <paramref name="height"/>: what a falling body
    /// can come to lie on (issue #627).
    /// </summary>
    internal Stones Tops(float height) => new(this, Pick.TopUpTo, height, height);

    /// <summary>
    /// The blocks (as in <see cref="Footprint"/>) whose bottom lies at least at <paramref name="height"/>: what a rising
    /// body can bump its head against, as the cover plate of a buttress (issue #635).
    /// </summary>
    internal Stones Bottoms(float height) => new(this, Pick.BottomFrom, height, height);

    /// <summary>
    /// True if the square of half-width <paramref name="halfWidth"/> around <paramref name="point"/> (on the ground plane),
    /// widened by <paramref name="gap"/>, overlaps the ground plan of any block, at any height: no piece of loot lies there
    /// and no stone falls there - it would lie in the stone or fall through it (issue #627).
    /// </summary>
    public bool Covers(Vector2 point, float halfWidth, float gap = 0f)
    {
        var reach = halfWidth + gap;
        foreach (var (min, max) in Footprint(float.NegativeInfinity, float.PositiveInfinity))
        {
            if (point.X + reach > min.X && point.X - reach < max.X && point.Y + reach > min.Y && point.Y - reach < max.Y)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True if <paramref name="point"/> (any height) lies on the ground plan of a block that stands on the floor or
    /// reaches down below the springing - where nobody walks: the jambs and the buttresses.
    /// </summary>
    public bool StandsOn(Vector2 point)
    {
        foreach (var (min, max) in Footprint(Floor, Floor + BossPortalShape.Spring))
        {
            if (point.X >= min.X && point.X <= max.X && point.Y >= min.Y && point.Y <= max.Y)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Where it stands on the floor (<see cref="StandsOn"/>) no way leads.</summary>
    public bool BlocksStraightWay(Vector2 point) => StandsOn(point);

    /// <summary>
    /// True if the middle of cell (<paramref name="x"/>, <paramref name="z"/>) lies in the doorway this portal frames
    /// (one of the door's two cells).
    /// </summary>
    public bool Frames(int x, int z)
    {
        var (across, along) = Local((x + 0.5f) * Level.CellSize, (z + 0.5f) * Level.CellSize);
        return MathF.Abs(across) < BossPortalShape.HalfWidth && MathF.Abs(along) < BossPortalShape.HalfDepth;
    }

    /// <summary>
    /// Where a way through cell (<paramref name="x"/>, <paramref name="z"/>) of the doorway goes: through the middle of
    /// the opening, at the depth of the cell's middle (the middles of the door cells lie on the faces of the jambs).
    /// </summary>
    public Vector3 PassagePoint(int x, int z)
    {
        var centre = new Vector3((x + 0.5f) * Level.CellSize, Floor, (z + 0.5f) * Level.CellSize);
        return PassesAlongZ ? centre with { X = X } : centre with { Z = Z };
    }

    /// <summary>
    /// Where across the passage (world X for a passage along Z, else world Z) a body of <paramref name="radius"/> comes
    /// to stand that the shutting door pushes out of its doorway, just past the wall face: inside the opening at the door
    /// plane. The buttresses stand out of the wall into the room beside the opening - a body pushed out next to them
    /// would stand in their stone. A body as wide as the opening or wider goes to its middle.
    /// </summary>
    public float PushedAcross(float across, float radius)
    {
        var middle = PassesAlongZ ? X : Z;
        var half = MathF.Max(0f, BossPortalShape.OpeningHalfWidth - radius);
        return Math.Clamp(across, middle - half, middle + half);
    }

    /// <summary>
    /// The outward direction of the stone between a free point and a blocked point right next to it: the face of a jamb
    /// or block the line went through, the underside of an arch, or the ledge on a jamb (up). Null if
    /// <paramref name="blocked"/> is no stone of this portal.
    /// </summary>
    public Vector3? SideNormal(Vector3 free, Vector3 blocked)
    {
        if (!Contains(blocked))
        {
            return null;
        }

        // The underside of the arch: on the splay from every side (issue #1574), under the front arch only if the stone
        // lies above or beside the free point at its own depth - a ray along the passage hits the wall face. Not if the
        // stone lies below the springing: a ray down through the arch comes down on the ledge the jamb leaves before it
        // (issue #1342).
        var (across, along) = Local(free.X, free.Z);
        var (_, stoneAlong) = Local(blocked.X, blocked.Z);
        var depth = MathF.Abs(stoneAlong);
        var atFreeDepth = PassesAlongZ ? blocked with { Z = free.Z } : blocked with { X = free.X };
        if (MathF.Abs(along) <= BossPortalShape.HalfDepth && blocked.Y - Floor >= BossPortalShape.Spring
            && (depth < BossPortalShape.SplayDepth || Contains(atFreeDepth))
            && BossPortalShape.ArchNormal(MathF.Abs(across), depth, free.Y - Floor) is { } arch)
        {
            var outward = arch.X * MathF.Sign(across);
            var back = arch.Z * MathF.Sign(along);
            return PassesAlongZ ? new Vector3(outward, arch.Y, back) : new Vector3(back, arch.Y, outward);
        }

        if (Contains(new Vector3(blocked.X, free.Y, free.Z)))
        {
            return new Vector3(-MathF.Sign(blocked.X - free.X), 0f, 0f);
        }

        if (Contains(new Vector3(free.X, free.Y, blocked.Z)))
        {
            return new Vector3(0f, 0f, -MathF.Sign(blocked.Z - free.Z));
        }

        return new Vector3(0f, -MathF.Sign(blocked.Y - free.Y), 0f);
    }

    // Which blocks a walk of Stones picks: those in the way between two heights, those with their top at most at a
    // height, or those with their bottom at least at one (all world heights).
    internal enum Pick
    {
        InTheWay,
        TopUpTo,
        BottomFrom,
    }

    /// <summary>
    /// The blocks a <see cref="Footprint"/>, <see cref="Tops"/> or <see cref="Bottoms"/> picks, each mirrored four times
    /// (left and right of the passage, in front of and behind the door), block by block. A struct that is its own
    /// enumerator: walking and every falling body ask for it every tick, and an iterator would make a new object each
    /// time (issue #653). Only for <c>foreach</c>, and only from those three: a <c>default</c> one walks wrong blocks.
    /// </summary>
    internal struct Stones
    {
        private readonly BossPortal _portal;
        private readonly Pick _pick;
        private readonly float _from;
        private readonly float _to;
        private int _block;
        private int _mirror;

        internal Stones(BossPortal portal, Pick pick, float from, float to)
        {
            _portal = portal;
            _pick = pick;
            _from = from;
            _to = to;
            _block = -1;
            _mirror = Mirrors - 1;
        }

        /// <summary>The block (mirrored) the walk stands at.</summary>
        public PortalStone Current { get; private set; }

        /// <summary>The walk itself, for <c>foreach</c>.</summary>
        public readonly Stones GetEnumerator() => this;

        /// <summary>Goes on to the next mirror of the block, or to the first of the next block picked; false at the end.</summary>
        public bool MoveNext()
        {
            var blocks = BossPortalShape.Blocks;
            if (_mirror < Mirrors - 1)
            {
                _mirror++;
            }
            else
            {
                do
                {
                    if (_block >= blocks.Count - 1)
                    {
                        _block = blocks.Count;
                        return false;
                    }

                    _block++;
                }
                while (!Picks(blocks[_block]));

                _mirror = 0;
            }

            // In the order of before: side 1 then -1, within each side face 1 then -1.
            var block = blocks[_block];
            var (min, max) = _portal.Rectangle(block, _mirror < 2 ? 1f : -1f, _mirror % 2 == 0 ? 1f : -1f);
            Current = new PortalStone(min, max, _portal.Floor + block.Bottom, _portal.Floor + block.Top);
            return true;
        }

        private const int Mirrors = 4;

        private readonly bool Picks(PortalBlock block) => _pick switch
        {
            Pick.InTheWay => !(block.Top <= _from - _portal.Floor || block.Bottom >= _to - _portal.Floor),
            Pick.TopUpTo => !(_portal.Floor + block.Top > _from),
            _ => !(_portal.Floor + block.Bottom < _from),
        };
    }

    // Across = metres from the middle of the passage, along = metres from the door plane.
    private (float Across, float Along) Local(float worldX, float worldZ) =>
        PassesAlongZ ? (worldX - X, worldZ - Z) : (worldZ - Z, worldX - X);

    private (Vector2 Min, Vector2 Max) Rectangle(PortalBlock block, float side, float face)
    {
        var across = (Math.Min(side * block.AcrossFrom, side * block.AcrossTo), Math.Max(side * block.AcrossFrom, side * block.AcrossTo));
        var along = (Math.Min(face * block.AlongFrom, face * block.AlongTo), Math.Max(face * block.AlongFrom, face * block.AlongTo));
        return PassesAlongZ
            ? (new Vector2(X + across.Item1, Z + along.Item1), new Vector2(X + across.Item2, Z + along.Item2))
            : (new Vector2(X + along.Item1, Z + across.Item1), new Vector2(X + along.Item2, Z + across.Item2));
    }
}
