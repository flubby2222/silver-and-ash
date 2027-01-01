using System.Numerics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// The fixed fittings a room template brings along (issue #1585): what its walls, floor and ceiling look like, which wall
/// pieces, niches, pillars and models stand where, its lights, flames and layers. Pure data, read from the file beside the
/// template (<see cref="RoomFittingsParser"/>, docs/level-format.md) and turned and mirrored with it. All places are those
/// of the template: cells from 0 including the outer wall, metres from its corner. What becomes of it in a level, with
/// doors where the level has them, is said by <see cref="RoomFittingsPlacement"/>.
/// </summary>
public sealed record RoomFittings
{
    /// <summary>The looks of the room: the first for all of it, each further one for its cells, over the ones before.</summary>
    public IReadOnlyList<FittedLook> Looks { get; init; } = [];

    /// <summary>The pieces, in groups: the pieces of one group stand together or not at all.</summary>
    public IReadOnlyList<FittingGroup> Groups { get; init; } = [];

    /// <summary>The door the pieces at the gate are laid out round, or null if there are none.</summary>
    public FittedGate? Gate { get; init; }

    /// <summary>
    /// Where the staircase rises once the boss is dead (issue #1813), in metres: the corner of four cells whose ceiling is
    /// open above it. Null: in the middle cell of the room, under a closed ceiling.
    /// </summary>
    public Vector2? Stairs { get; init; }

    /// <summary>Where the inside of the room as it was drawn lies now; null if nobody said (no file).</summary>
    public RoomPlan? Plan { get; init; }

    internal RoomFittings Moved(FittingMove move) => new()
    {
        Looks = [.. Looks.Select(look => look.Moved(move))],
        Groups = [.. Groups.Select(group => group.Moved(move))],
        Gate = Gate?.Moved(move),
        Stairs = Stairs is { } stairs ? OnGround(move.Point(new Vector3(stairs.X, 0f, stairs.Y))) : null,
        Plan = Plan?.Moved(move),
    };

    private static Vector2 OnGround(Vector3 point) => new(point.X, point.Z);
}

/// <summary>What the cells of a room, or a rectangle of them, look like.</summary>
/// <param name="Look">The variants of wall, floor and ceiling.</param>
/// <param name="From">The first cell of the rectangle, or null for the whole room.</param>
/// <param name="To">The last cell of the rectangle.</param>
public sealed record FittedLook(RoomLook Look, (int X, int Z)? From = null, (int X, int Z)? To = null)
{
    /// <summary>True if the cell (<paramref name="x"/>, <paramref name="z"/>) of the template has this look.</summary>
    public bool Covers(int x, int z) => From is not { } from || To is not { } to
        || (x >= from.X && x <= to.X && z >= from.Z && z <= to.Z);

    internal FittedLook Moved(FittingMove move)
    {
        if (From is not { } from || To is not { } to)
        {
            return this;
        }

        var (a, b) = (move.Cell(from), move.Cell(to));
        return this with { From = (Math.Min(a.X, b.X), Math.Min(a.Z, b.Z)), To = (Math.Max(a.X, b.X), Math.Max(a.Z, b.Z)) };
    }
}

/// <summary>
/// The door cells the pieces at the gate are laid out round. The door of a level may fill others: the boss door has a
/// second cell to the left or to the right of its slot. The pieces at the gate then move with it.
/// </summary>
/// <param name="First">One end of the door, a cell of the outer wall.</param>
/// <param name="Last">The other end; the same cell for a door of one.</param>
public sealed record FittedGate((int X, int Z) First, (int X, int Z) Last)
{
    /// <summary>How many cells the door fills.</summary>
    public int Cells => Math.Abs(Last.X - First.X) + Math.Abs(Last.Z - First.Z) + 1;

    internal FittedGate Moved(FittingMove move) => new(move.Cell(First), move.Cell(Last));
}

/// <summary>Pieces that belong together: a hole with the model in it, a bowl with its console, flames, light and soot.</summary>
/// <param name="Pieces">The pieces.</param>
/// <param name="AtGate">True if they move with the door (<see cref="FittedGate"/>).</param>
public sealed record FittingGroup(IReadOnlyList<Fitting> Pieces, bool AtGate = false)
{
    internal FittingGroup Moved(FittingMove move) => this with { Pieces = [.. Pieces.Select(piece => piece.Moved(move))] };
}

/// <summary>One piece of a room's fittings.</summary>
public abstract record Fitting
{
    internal abstract Fitting Moved(FittingMove move);
}

/// <summary>A wall piece of issue #1543 in the wall of a cell.</summary>
public sealed record FittedTile(int X, int Z, RoomSide Side, WallTileKind Kind) : Fitting
{
    internal override Fitting Moved(FittingMove move)
    {
        var (x, z) = move.Cell((X, Z));
        return this with { X = x, Z = z, Side = move.Side(Side) };
    }
}

/// <summary>A wall niche (issue #538) in the wall of a cell; a lit one has a light in front of it.</summary>
public sealed record FittedNiche(int X, int Z, RoomSide Side, WallNicheForm Form, WallNicheFilling Filling, bool IsLit) : Fitting
{
    internal override Fitting Moved(FittingMove move)
    {
        var (x, z) = move.Cell((X, Z));
        return this with { X = x, Z = z, Side = move.Side(Side) };
    }
}

/// <summary>A wall pillar (issue #536) with the middle of its foot at a place on a wall's face, in metres.</summary>
public sealed record FittedPillar(Vector3 Position, RoomSide Side) : Fitting
{
    internal override Fitting Moved(FittingMove move) => this with { Position = move.Point(Position), Side = move.Side(Side) };
}

/// <summary>A hole in the wall of a cell for a model set into it. Its edges are measured as in <see cref="WallCutout"/>.</summary>
public sealed record FittedHole(int X, int Z, RoomSide Side, float From, float To, float Bottom, float Top) : Fitting
{
    internal override Fitting Moved(FittingMove move)
    {
        var (a, b) = (move.Point(PointAt(From)), move.Point(PointAt(To)));
        var (x, z) = move.Cell((X, Z));
        var side = move.Side(Side);
        var (along, corner) = side is RoomSide.North or RoomSide.South ? (Vector3.UnitX, x) : (Vector3.UnitZ, z);
        var (first, second) = (Vector3.Dot(a, along) - (corner * Level.CellSize), Vector3.Dot(b, along) - (corner * Level.CellSize));
        return this with { X = x, Z = z, Side = side, From = MathF.Min(first, second), To = MathF.Max(first, second) };
    }

    private Vector3 PointAt(float along)
    {
        var corner = new Vector3(X, 0f, Z) * Level.CellSize;
        return corner + ((Side is RoomSide.North or RoomSide.South ? Vector3.UnitX : Vector3.UnitZ) * along);
    }
}

/// <summary>What a model of the fittings is to whoever draws it.</summary>
public enum FittedModelKind
{
    /// <summary>Part of the building: moss, earth, soot and water lie on it as on the walls.</summary>
    Stone,

    /// <summary>A thing somebody brought: the layers leave it alone.</summary>
    Prop,

    /// <summary>Flames: they shine themselves and move.</summary>
    Flame,
}

/// <summary>A model standing free or set into a wall.</summary>
/// <param name="Model">The .glb file in assets/models/ without the ending.</param>
/// <param name="Position">Where the origin of the model lies, in metres.</param>
/// <param name="Degrees">Turned about the upright axis: 0 looks along +Z, 90 along +X.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Body">What of it stands in the way, in the space of the model, or null for nothing.</param>
public sealed record FittedModel(string Model, Vector3 Position, float Degrees, FittedModelKind Kind, FittedBody? Body = null) : Fitting
{
    /// <summary>True in a mirrored room: the model is mirrored across its own X before it is turned.</summary>
    public bool IsMirrored { get; init; }

    /// <summary>
    /// True for the broken edge of a wall (issue #1416): it carries the picture of that wall on, so there is one file for each
    /// variant (<see cref="FileFor"/>), and it is never mirrored - the stones of a level are not, however a room lies.
    /// </summary>
    public bool FollowsMasonry { get; init; }

    /// <summary>The file of the model, without the ending, beside walls of variant <paramref name="wall"/>.</summary>
    public string FileFor(TextureVariant wall) => FollowsMasonry ? $"{Model}_{wall.ToString().ToLowerInvariant()}" : Model;

    /// <summary>From the space of the model to that of the room.</summary>
    public Matrix4x4 Placement =>
        (IsMirrored ? Matrix4x4.CreateScale(-1f, 1f, 1f) : Matrix4x4.Identity)
        * Matrix4x4.CreateRotationY(Degrees * MathF.PI / 180f)
        * Matrix4x4.CreateTranslation(Position);

    internal override Fitting Moved(FittingMove move) => this with
    {
        Position = move.Point(Position),
        Degrees = move.Degrees(Degrees),
        IsMirrored = !FollowsMasonry && IsMirrored != move.Mirrors,
    };
}

/// <summary>
/// The solid part of a model, in its own space: an upright box or cylinder. The solid itself stands square to the walls,
/// at the nearest quarter turn of the model (<see cref="FittingSolid"/>).
/// </summary>
/// <param name="Min">The corner with the smallest x and z on the ground plane.</param>
/// <param name="Max">The opposite corner.</param>
/// <param name="Bottom">How high above the model's origin it begins.</param>
/// <param name="Top">How high it reaches.</param>
/// <param name="IsRound">True for a cylinder.</param>
public sealed record FittedBody(Vector2 Min, Vector2 Max, float Bottom, float Top, bool IsRound);

/// <summary>
/// A prop the room always has at this place (issue #1855): unlike a model it breaks and holds silver like any of its kind,
/// and its body is the one of its kind (<see cref="PropKind.Body"/>, a round one).
/// </summary>
/// <param name="Kind">Its line in the table.</param>
/// <param name="Position">The middle of its foot, in metres.</param>
/// <param name="Degrees">Turned about the upright axis: 0 looks along +Z, 90 along +X.</param>
public sealed record FittedProp(PropKind Kind, Vector3 Position, float Degrees) : Fitting
{
    /// <summary>True in a mirrored room, as a <see cref="FittedModel"/> is.</summary>
    public bool IsMirrored { get; init; }

    /// <summary>The prop as it stands in the level, drawn as it was set.</summary>
    internal Prop ToProp() =>
        new(Kind, Position.X, Position.Z, Position.Y, (int)MathF.Round(Degrees / 90f) & 3) { Pose = new PropPose(Degrees, IsMirrored) };

    internal override Fitting Moved(FittingMove move) => this with
    {
        Position = move.Point(Position),
        Degrees = move.Degrees(Degrees),
        IsMirrored = IsMirrored != move.Mirrors,
    };
}

/// <summary>A light (issue #1409).</summary>
public sealed record FittedLight(RoomLightKind Kind, Vector3 Position) : Fitting
{
    internal override Fitting Moved(FittingMove move) => this with { Position = move.Point(Position) };
}

/// <summary>Moss, earth, soot or water on the stone.</summary>
public sealed record FittedLayer(SurfaceLayer Layer) : Fitting
{
    internal override Fitting Moved(FittingMove move) =>
        new FittedLayer(Layer.MovedTo(move.Point(Layer.Position), Layer.Side is { } side ? move.Side(side) : null));
}
