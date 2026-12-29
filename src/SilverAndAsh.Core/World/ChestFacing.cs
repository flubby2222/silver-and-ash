namespace SilverAndAsh.Core.World;

/// <summary>
/// Which way each chest of a level looks (issue #990): towards the entrance of its room, in whichever of the four axis
/// directions points there best. Where a wall, rock or a ledge higher than a step stands right in front of it, it takes
/// the next best free direction. Worked out from the level alone - no random number, so places and contents of the
/// chests stay as the seed made them.
/// </summary>
internal static class ChestFacing
{
    // The order settles ties (a door exactly diagonal, or two directions across the way to it): Z before X.
    private static readonly IReadOnlyList<(ChestFront Front, int X, int Z)> Directions =
    [
        (ChestFront.PlusZ, 0, 1),
        (ChestFront.MinusZ, 0, -1),
        (ChestFront.PlusX, 1, 0),
        (ChestFront.MinusX, -1, 0),
    ];

    /// <summary>A copy of <paramref name="chests"/>, each turned as it should stand in <paramref name="generated"/>.</summary>
    public static List<ChestPlan> Turn(GeneratedLevel generated, IReadOnlyList<ChestPlan> chests)
    {
        var steps = WalkingSteps(generated.Level);
        return chests
            .Select(chest => chest with { Front = FrontTowards(generated.Level, chest.X, chest.Z, EntranceOf(generated, steps, chest.Room)) })
            .ToList();
    }

    /// <summary>
    /// The entrance of room <paramref name="room"/>: of the cells of its doors, the one reached first walking from the
    /// player start - so the door the shortest way leads into the room through. A room without a door that can be reached
    /// (a room preview, whose doorway is where the player starts) has the start itself as its entrance.
    /// </summary>
    internal static (int X, int Z) EntranceOf(GeneratedLevel generated, IReadOnlyDictionary<(int X, int Z), int> steps, int room) =>
        generated.Doors.Where(door => door.Joins(room))
            .SelectMany(door => door.Cells)
            .Where(steps.ContainsKey)
            .OrderBy(cell => steps[cell])
            .Append((generated.Level.PlayerStartX, generated.Level.PlayerStartZ))
            .First();

    /// <summary>
    /// The steps from the player start to every cell that can be walked to over cells that are not solid (every door
    /// counts as open, locked and cracked ones too).
    /// </summary>
    internal static Dictionary<(int X, int Z), int> WalkingSteps(Level level) =>
        WalkingSteps(level, (level.PlayerStartX, level.PlayerStartZ));

    /// <summary>Like <see cref="WalkingSteps(Level)"/>, but from cell <paramref name="start"/> (issue #979).</summary>
    internal static Dictionary<(int X, int Z), int> WalkingSteps(Level level, (int X, int Z) start)
    {
        var steps = new Dictionary<(int X, int Z), int> { [start] = 0 };
        var open = new Queue<(int X, int Z)>([start]);
        while (open.TryDequeue(out var cell))
        {
            foreach (var (_, x, z) in Directions)
            {
                var next = (X: cell.X + x, Z: cell.Z + z);
                if (!level[next.X, next.Z].IsSolid && steps.TryAdd(next, steps[cell] + 1))
                {
                    open.Enqueue(next);
                }
            }
        }

        return steps;
    }

    /// <summary>
    /// The front of a chest in cell (<paramref name="x"/>, <paramref name="z"/>) whose entrance is
    /// <paramref name="entrance"/>: the direction that points there best among those with room in front; a chest walled in
    /// on all four sides looks towards the entrance all the same.
    /// </summary>
    internal static ChestFront FrontTowards(Level level, int x, int z, (int X, int Z) entrance)
    {
        var ranked = Directions.OrderByDescending(way => (way.X * (entrance.X - x)) + (way.Z * (entrance.Z - z))).ToList();
        var floor = level[x, z].FloorHeight;
        bool HasRoom((ChestFront Front, int X, int Z) way)
        {
            var ahead = level[x + way.X, z + way.Z];
            return !ahead.IsSolid && MathF.Abs(ahead.FloorHeight - floor) <= BodySizes.Player.StepHeight;
        }

        return ranked.Where(HasRoom).Concat(ranked).First().Front;
    }
}
