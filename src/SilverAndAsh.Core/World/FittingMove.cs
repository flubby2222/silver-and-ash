using System.Numerics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// How a room template is turned, mirrored or shifted, asked by every piece of its fittings (issue #1585) - so a piece says
/// once what of it moves, and the room and its fittings cannot turn differently.
/// </summary>
internal sealed record FittingMove(
    Func<(int X, int Z), (int X, int Z)> Cell, Func<Vector3, Vector3> Point, Func<RoomSide, RoomSide> Side,
    Func<float, float> Degrees, bool Mirrors)
{
    /// <summary>One clockwise quarter turn (seen from above) of a room of <paramref name="depth"/> cells from north to south.</summary>
    public static FittingMove Turn(int depth) => new(
        cell => (depth - 1 - cell.Z, cell.X),
        point => new Vector3((depth * Level.CellSize) - point.Z, point.Y, point.X),
        side => (RoomSide)(((int)side + 1) % 4),
        degrees => (degrees + 270f) % 360f,
        Mirrors: false);

    /// <summary>The mirror from west to east of a room of <paramref name="width"/> cells.</summary>
    public static FittingMove Mirror(int width) => new(
        cell => (width - 1 - cell.X, cell.Z),
        point => point with { X = (width * Level.CellSize) - point.X },
        side => side switch { RoomSide.East => RoomSide.West, RoomSide.West => RoomSide.East, _ => side },
        degrees => (360f - degrees) % 360f,
        Mirrors: true);

    /// <summary>A shift by whole cells.</summary>
    public static FittingMove By(int x, int z) => new(
        cell => (cell.X + x, cell.Z + z),
        point => point + (new Vector3(x, 0f, z) * Level.CellSize),
        side => side,
        degrees => degrees,
        Mirrors: false);
}
