using System.Numerics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// What lies on the stone of a level besides its textures (issue #1585). How each kind looks is the picture's business;
/// a new kind is one more value here.
/// </summary>
public enum SurfaceLayerKind
{
    /// <summary>Moss, growing round a place.</summary>
    Moss,

    /// <summary>Earth and dirt, lying round a place.</summary>
    Earth,

    /// <summary>Soot on a wall, rising from a flame.</summary>
    Soot,

    /// <summary>A trace of water on a wall, running down from a leak.</summary>
    Water,

    /// <summary>Damp stone round a place, on a floor or ceiling: water that dripped there or seeped in - a stain, never a puddle.</summary>
    Damp,
}

/// <summary>
/// One patch of moss, earth, soot, water or damp on the stone of a level (issue #1585), as plain data: <c>Core</c> says where
/// it is and how strong, the picture draws it. Part of the level like the lights (<see cref="Level.WithLayers"/>,
/// <see cref="Level.Layers"/>); it blocks and hurts nothing. There are two shapes: a patch round a place
/// (<see cref="Round"/>: moss, earth, damp) and a streak on a wall (<see cref="OnWall"/>: soot, water).
/// </summary>
public readonly record struct SurfaceLayer
{
    private SurfaceLayer(SurfaceLayerKind kind, Vector3 position, RoomSide? side, float reach, float width, float strength, float heightWeight)
    {
        Kind = kind;
        Position = position;
        Side = side;
        Reach = reach;
        Width = width;
        Strength = strength;
        HeightWeight = heightWeight;
    }

    /// <summary>What lies there.</summary>
    public SurfaceLayerKind Kind { get; }

    /// <summary>
    /// Where it starts, in metres: the middle of a round patch, the flame below a soot streak, the leak above a trace of
    /// water. Usually on the wall face itself, so it may lie on the border of a wall cell.
    /// </summary>
    public Vector3 Position { get; }

    /// <summary>The side of the room whose wall a streak is on (north = toward -z, west = toward -x); null for a round patch.</summary>
    public RoomSide? Side { get; }

    /// <summary>Metres from the middle to the edge of a round patch; the length of a streak: up for soot, down for water.</summary>
    public float Reach { get; }

    /// <summary>Metres a streak is wide along the wall; 0 for a round patch.</summary>
    public float Width { get; }

    /// <summary>How strong it is, above 0 and at most 1.</summary>
    public float Strength { get; }

    /// <summary>
    /// How much a metre of height counts against a metre along the floor when the distance to the middle of a round patch is
    /// measured: 1 = a ball, more = flatter (it stays near the floor), less = it climbs. Always 1 for a streak.
    /// </summary>
    public float HeightWeight { get; }

    /// <summary>
    /// The open cells of the room it belongs to, its doors with them: it lies on their stone and on what is set into their
    /// walls, never on that of a room behind a wall. Null: wherever it reaches.
    /// </summary>
    public CellSet? Room { get; private init; }

    /// <summary>True for the kinds that lie on a wall as a streak (<see cref="OnWall"/>), false for those round a place (<see cref="Round"/>).</summary>
    public static bool IsStreak(SurfaceLayerKind kind) => kind is SurfaceLayerKind.Soot or SurfaceLayerKind.Water;

    /// <summary>A patch round <paramref name="position"/>: moss, earth or damp.</summary>
    /// <exception cref="ArgumentException">If the kind lies on walls as a streak, or a number is out of its range.</exception>
    public static SurfaceLayer Round(SurfaceLayerKind kind, Vector3 position, float reach, float strength, float heightWeight = 1f)
    {
        if (IsStreak(kind))
        {
            throw new ArgumentException($"{kind} is a streak on a wall, not a patch round a place.", nameof(kind));
        }

        Check(position, reach, strength);
        RequirePositive(heightWeight, "weight per metre of height");
        return new SurfaceLayer(kind, position, null, reach, 0f, strength, heightWeight);
    }

    /// <summary>A streak on the wall on the <paramref name="side"/> of the room: soot or water.</summary>
    /// <exception cref="ArgumentException">If the kind lies round a place, or a number is out of its range.</exception>
    public static SurfaceLayer OnWall(SurfaceLayerKind kind, Vector3 position, RoomSide side, float length, float width, float strength = 1f)
    {
        if (!IsStreak(kind))
        {
            throw new ArgumentException($"{kind} lies round a place, not as a streak on a wall.", nameof(kind));
        }

        Check(position, length, strength);
        RequirePositive(width, "width");
        return new SurfaceLayer(kind, position, side, length, width, strength, 1f);
    }

    /// <summary>The same patch at another place and, for a streak, on another side.</summary>
    public SurfaceLayer MovedTo(Vector3 position, RoomSide? side) => new(Kind, position, Side is null ? null : side ?? Side, Reach, Width, Strength, HeightWeight) { Room = Room };

    /// <summary>The same patch, lying only in <paramref name="room"/> (<see cref="Room"/>), or wherever it reaches (null).</summary>
    public SurfaceLayer Within(CellSet? room) => this with { Room = room };

    private static void Check(Vector3 position, float reach, float strength)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z))
        {
            throw new ArgumentException("The place of a layer must be finite.", nameof(position));
        }

        RequirePositive(reach, "reach");
        if (!(strength is > 0f and <= 1f))
        {
            throw new ArgumentException($"The strength of a layer must be above 0 and at most 1, not {strength}.", nameof(strength));
        }
    }

    private static void RequirePositive(float value, string what)
    {
        if (!(value > 0f && float.IsFinite(value)))
        {
            throw new ArgumentException($"The {what} of a layer must be above 0, not {value}.", nameof(value));
        }
    }
}
