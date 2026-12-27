using System.Numerics;

namespace SilverAndAsh.Core.World;

/// <summary>What the decorations standing against a wall share (issue #554): the wall niche and the wall pillar.</summary>
internal static class WallDecor
{
    /// <summary>How far apart two heights may lie and still count as the same, in metres.</summary>
    public const float HeightTolerance = 1e-3f;

    /// <summary>
    /// Against the <paramref name="wall"/> side of a cell: the direction a piece looks (away from the wall into the cell)
    /// and the direction along the wall.
    /// </summary>
    public static (Vector3 Facing, Vector3 Along) Axes(RoomSide wall) => wall switch
    {
        RoomSide.North => (Vector3.UnitZ, Vector3.UnitX),
        RoomSide.South => (-Vector3.UnitZ, Vector3.UnitX),
        RoomSide.West => (Vector3.UnitX, Vector3.UnitZ),
        RoomSide.East => (-Vector3.UnitX, Vector3.UnitZ),
        _ => throw new ArgumentOutOfRangeException(nameof(wall), wall, null),
    };

    /// <summary>
    /// The point on the floor of the cell (<paramref name="x"/>, <paramref name="z"/>) in the middle of the wall a piece
    /// looking along <paramref name="facing"/> stands against.
    /// </summary>
    public static Vector3 Foot(Level level, int x, int z, Vector3 facing) =>
        level.CellCenter(x, z) - (facing * (Level.CellSize / 2f));

    /// <summary>
    /// The size <paramref name="sizes"/> builds for <paramref name="height"/> metres, within
    /// <see cref="HeightTolerance"/>, or null if it builds none.
    /// </summary>
    public static TSize? SizeFor<TSize>(ReadOnlySpan<(float Height, TSize Size)> sizes, float height)
        where TSize : struct
    {
        foreach (var (each, size) in sizes)
        {
            if (MathF.Abs(each - height) <= HeightTolerance)
            {
                return size;
            }
        }

        return null;
    }
}
