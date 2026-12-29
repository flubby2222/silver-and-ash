using System.Numerics;

namespace SilverAndAsh.Core.World;

/// <summary>
/// Where the inside of a room lies, seen from its template (issue #1416): the generator turns, mirrors and shifts a room,
/// and what is laid out on its walls - the earth of a secret room - has to go along. Three points say all of that.
/// </summary>
/// <param name="Corner">The north-west corner of the inside as it was drawn, on the floor.</param>
/// <param name="East">The north-east corner as it was drawn.</param>
/// <param name="South">The south-west corner as it was drawn.</param>
public sealed record RoomPlan(Vector3 Corner, Vector3 East, Vector3 South)
{
    /// <summary>The plan of a template of so many cells, its outer wall one cell thick.</summary>
    public static RoomPlan Of(int width, int depth)
    {
        var corner = new Vector3(Level.CellSize, 0f, Level.CellSize);
        return new RoomPlan(
            corner,
            corner with { X = (width - 1) * Level.CellSize },
            corner with { Z = (depth - 1) * Level.CellSize });
    }

    /// <summary>Metres of the inside from west to east, as it was drawn.</summary>
    public float Width => Vector3.Distance(Corner, East);

    /// <summary>Metres of the inside from north to south, as it was drawn.</summary>
    public float Depth => Vector3.Distance(Corner, South);

    /// <summary>True if the room lies mirrored: from above, its south is on the other side of its east than as it was drawn.</summary>
    public bool IsMirrored => Vector3.Cross(East - Corner, South - Corner).Y > 0f;

    /// <summary>A place of the level in the metres of the plan: from the corner of the inside, height unchanged.</summary>
    public Vector3 PointInPlan(Vector3 point) => DirectionInPlan(point - Corner) with { Y = point.Y };

    /// <summary>A direction of the level as it was drawn.</summary>
    public Vector3 DirectionInPlan(Vector3 direction) => new(
        Vector3.Dot(direction, Vector3.Normalize(East - Corner)), direction.Y, Vector3.Dot(direction, Vector3.Normalize(South - Corner)));

    /// <summary>The other way round: where a place in the metres of the plan lies in the level.</summary>
    public Vector3 PointInLevel(Vector3 inPlan) =>
        Corner + (Vector3.Normalize(East - Corner) * inPlan.X) + (Vector3.Normalize(South - Corner) * inPlan.Z) + new Vector3(0f, inPlan.Y, 0f);

    internal RoomPlan Moved(FittingMove move) => new(move.Point(Corner), move.Point(East), move.Point(South));
}
