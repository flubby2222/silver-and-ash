using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>How the earth lies on the walls of its room (issue #1416). Floor and ceiling are the same in both.</summary>
public enum EarthLayout
{
    /// <summary>
    /// As accepted: a tile is 8 m wide on every wall, measured along the wall - so walls across from each other show the
    /// same piece, one as in a mirror of the other.
    /// </summary>
    Mirrored,

    /// <summary>
    /// For comparison: the tile goes once round the room without a seam, about <see cref="EarthTexturing.NarrowTile"/> wide,
    /// so that it closes at the corner where it began.
    /// </summary>
    Around,
}

/// <summary>
/// Texture coordinates of the earth of a secret room (issue #1416). Unlike the stones (<see cref="SurfaceTexturing"/>) they
/// belong to the room and not to the level: a tile is as large as a wall, so where it begins decides which roots and stones
/// one sees. The room shows the accepted picture wherever it lies, however it is turned or mirrored.
/// </summary>
public static class EarthTexturing
{
    /// <summary>The width a tile has at most about, in metres, when it goes round the room.</summary>
    public const float NarrowTile = 6.4f;

    /// <summary>
    /// The texture coordinate of the corner at <paramref name="position"/> of a face of kind <paramref name="kind"/> facing
    /// <paramref name="normal"/> in the room of <paramref name="plan"/>. As everywhere v falls with the height.
    /// </summary>
    public static Vector2 TexCoord(Vector3 position, Vector3 normal, SurfaceKind kind, RoomPlan plan, EarthLayout layout)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var at = plan.PointInPlan(position);
        var tile = LevelTextureSet.Earth.TileSize;
        if (kind != SurfaceKind.Wall)
        {
            return new Vector2(at.X, -at.Z) / tile;
        }

        var facing = plan.DirectionInPlan(normal);
        var alongZ = MathF.Abs(facing.X) > MathF.Abs(facing.Z);
        var u = layout == EarthLayout.Around ? Round(at, facing, alongZ, plan) : (alongZ ? at.Z : at.X) / tile;
        return new Vector2(u, -at.Y / tile);
    }

    // Tiles from the south-east corner on along the south, west, north and east wall, always to the right of whoever looks
    // at the wall. A whole number of tiles fits, so the last one ends where the first begins.
    private static float Round(Vector3 at, Vector3 facing, bool alongZ, RoomPlan plan)
    {
        var (width, depth) = (plan.Width, plan.Depth);
        var way = (alongZ, facing.X > 0f, facing.Z > 0f) switch
        {
            (true, true, _) => width + depth - at.Z,
            (true, false, _) => (2f * width) + depth + at.Z,
            (false, _, true) => width + depth + at.X,
            _ => width - at.X,
        };
        var all = 2f * (width + depth);
        return way * MathF.Max(1f, MathF.Round(all / NarrowTile)) / all;
    }
}
