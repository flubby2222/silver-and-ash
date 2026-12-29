using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Which lights can shine into which cell of a level (issue #1409): the shader asks only the lights of the cell a pixel
/// lies in, at most <see cref="MostPerCell"/>. The choice depends on the level alone, never on where a player stands or
/// looks - so no light ever comes or goes while walking, however many the level holds. Walls (solid cells) are kept here
/// too: the shader looks for them on the way to a light (<see cref="RoomLighting.IsHidden"/>).
/// </summary>
public sealed class RoomLightGrid
{
    /// <summary>The most lights that shine into one cell of 2 x 2 m.</summary>
    public const int MostPerCell = 8;

    private readonly bool[] _solid;
    private readonly int[][] _lights;

    private RoomLightGrid(int width, int depth, bool[] solid, int[][] lights)
    {
        Width = width;
        Depth = depth;
        _solid = solid;
        _lights = lights;
    }

    /// <summary>Cells along X.</summary>
    public int Width { get; }

    /// <summary>Cells along Z.</summary>
    public int Depth { get; }

    /// <summary>True for a wall and for everything outside the level.</summary>
    public bool IsSolid(int x, int z) => x < 0 || z < 0 || x >= Width || z >= Depth || _solid[(z * Width) + x];

    /// <summary>
    /// The numbers (in <see cref="Level.Lights"/>) of the lights that shine into cell (x, z): all that reach it, in the
    /// level's order; if more than <see cref="MostPerCell"/> do, those seen from it first, the strongest there before the rest.
    /// </summary>
    public IReadOnlyList<int> LightsAt(int x, int z) => x < 0 || z < 0 || x >= Width || z >= Depth ? [] : _lights[(z * Width) + x];

    /// <summary>The grid of <paramref name="level"/> as it is now (a door opening makes a new level, so a new grid).</summary>
    public static RoomLightGrid Of(Level level)
    {
        ArgumentNullException.ThrowIfNull(level);
        var (width, depth) = (level.Width, level.Depth);
        var solid = new bool[width * depth];
        for (var z = 0; z < depth; z++)
        {
            for (var x = 0; x < width; x++)
            {
                solid[(z * width) + x] = level[x, z].IsSolid;
            }
        }

        var grid = new RoomLightGrid(width, depth, solid, new int[width * depth][]);
        var reaching = Reaching(level);
        for (var i = 0; i < reaching.Length; i++)
        {
            grid._lights[i] = grid.Chosen(level.Lights(), reaching[i], i % width, i / width);
        }

        return grid;
    }

    /// <summary>
    /// True if the grid of <paramref name="built"/> is the grid of <paramref name="now"/> too: the same lights and the same
    /// cells. A prop that breaks, falls or lands makes a new level, often in the middle of a fight, but changes neither
    /// (unless it shines), so nothing has to be made anew.
    /// </summary>
    public static bool HoldsFor(Level built, Level now)
    {
        ArgumentNullException.ThrowIfNull(built);
        ArgumentNullException.ThrowIfNull(now);
        return built.Width == now.Width
            && built.Depth == now.Depth
            && (ReferenceEquals(built.Lights(), now.Lights()) || built.Lights().SequenceEqual(now.Lights()))
            && !built.CellsThatDiffer(now).Any();
    }

    // Per cell the lights whose reach (with the wander of a flame) touches the cell.
    private static List<int>[] Reaching(Level level)
    {
        var cells = new List<int>[level.Width * level.Depth];
        for (var i = 0; i < cells.Length; i++)
        {
            cells[i] = [];
        }

        var lights = level.Lights();
        for (var i = 0; i < lights.Count; i++)
        {
            var reach = RoomLightLooks.Of(lights[i].Kind).Reach + LightFlicker.FireSideMetres;
            var at = lights[i].Position;
            var (fromX, fromZ) = Level.ToGrid(at.X - reach, at.Z - reach);
            var (toX, toZ) = Level.ToGrid(at.X + reach, at.Z + reach);
            for (var z = Math.Max(0, fromZ); z <= Math.Min(level.Depth - 1, toZ); z++)
            {
                for (var x = Math.Max(0, fromX); x <= Math.Min(level.Width - 1, toX); x++)
                {
                    if (DistanceToCell(at.X, at.Z, x, z) < reach)
                    {
                        cells[(z * level.Width) + x].Add(i);
                    }
                }
            }
        }

        return cells;
    }

    // All of them if they fit. Else those the cell can be seen from go first, the strongest at the cell before the rest.
    private int[] Chosen(IReadOnlyList<RoomLight> lights, List<int> reaching, int x, int z)
    {
        if (reaching.Count <= MostPerCell)
        {
            return [.. reaching];
        }

        return
        [
            .. reaching
                .OrderByDescending(i => Sees(lights[i], x, z))
                .ThenByDescending(i => StrengthAt(lights[i], x, z))
                .ThenBy(i => i)
                .Take(MostPerCell),
        ];
    }

    private static float StrengthAt(RoomLight light, int x, int z)
    {
        var look = RoomLightLooks.Of(light.Kind);
        return look.Strength * RoomLighting.Fall(DistanceToCell(light.Position.X, light.Position.Z, x, z), look.Reach);
    }

    // Whether the light reaches any of 5 x 5 points spread over the cell.
    private bool Sees(RoomLight light, int x, int z)
    {
        const int Points = 5;
        const float Inset = 0.001f;
        var step = (Level.CellSize - (2f * Inset)) / (Points - 1);
        for (var i = 0; i < Points * Points; i++)
        {
            var px = (x * Level.CellSize) + Inset + (step * (i % Points));
            var pz = (z * Level.CellSize) + Inset + (step * (i / Points));
            if (!RoomLighting.IsHidden(IsSolid, px, pz, light.Position.X, light.Position.Z))
            {
                return true;
            }
        }

        return false;
    }

    private static float DistanceToCell(float worldX, float worldZ, int x, int z)
    {
        var dx = MathF.Max(0f, MathF.Max((x * Level.CellSize) - worldX, worldX - ((x + 1) * Level.CellSize)));
        var dz = MathF.Max(0f, MathF.Max((z * Level.CellSize) - worldZ, worldZ - ((z + 1) * Level.CellSize)));
        return MathF.Sqrt((dx * dx) + (dz * dz));
    }
}
