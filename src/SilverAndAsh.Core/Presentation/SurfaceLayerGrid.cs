using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Which moss, earth, soot and water can lie in which cell of a level (issue #1545), and what the shader has to know of
/// the cell's surroundings: its floor height, on which sides something higher stands and where columns stand. Sorted once
/// when the level is built, like the lights (<see cref="RoomLightGrid"/>): a pixel asks only the few layers of its own
/// cell, and in a cell without any it asks nothing. The choice depends on the level alone, never on a player.
/// </summary>
public sealed class SurfaceLayerGrid
{
    /// <summary>The most patches of moss, earth and damp that count in one cell of 2 x 2 m.</summary>
    public const int MostPatches = 8;

    /// <summary>The most streaks of soot and water that count in one cell.</summary>
    public const int MostStreaks = 4;

    /// <summary>A neighbour whose floor lies this many metres higher counts as a wall: earth heaps up at its foot.</summary>
    public const float WallFromHeight = 0.4f;

    /// <summary>The sides of a cell, in the order of the bits of <see cref="Surroundings.Walls"/>.</summary>
    private static readonly (int X, int Z)[] Sides = [(-1, 0), (1, 0), (0, -1), (0, 1)];

    private readonly Surroundings[] _cells;
    private readonly int[][] _patches;
    private readonly int[][] _streaks;

    private SurfaceLayerGrid(Level level)
    {
        Width = level.Width;
        Depth = level.Depth;
        Layers = level.Layers();
        _cells = new Surroundings[Width * Depth];
        _patches = new int[_cells.Length][];
        _streaks = new int[_cells.Length][];
        for (var i = 0; i < _cells.Length; i++)
        {
            var (x, z) = (i % Width, i / Width);
            _cells[i] = SurroundingsOf(level, x, z);
            _patches[i] = Strongest(x, z, streaks: false, MostPatches);
            _streaks[i] = Strongest(x, z, streaks: true, MostStreaks);
        }
    }

    /// <summary>Cells along X.</summary>
    public int Width { get; }

    /// <summary>Cells along Z.</summary>
    public int Depth { get; }

    /// <summary>The layers of the level, in its order; the numbers of <see cref="PatchesAt"/> and <see cref="StreaksAt"/> count in it.</summary>
    public IReadOnlyList<SurfaceLayer> Layers { get; }

    /// <summary>The grid of <paramref name="level"/> as it is now.</summary>
    public static SurfaceLayerGrid Of(Level level)
    {
        ArgumentNullException.ThrowIfNull(level);
        return new SurfaceLayerGrid(level);
    }

    /// <summary>True if (x, z) is a cell of the level.</summary>
    public bool IsInside(int x, int z) => x >= 0 && z >= 0 && x < Width && z < Depth;

    /// <summary>What stands round cell (x, z).</summary>
    public Surroundings At(int x, int z) => IsInside(x, z) ? _cells[(z * Width) + x] : default;

    /// <summary>The patches (moss, earth, damp) that reach cell (x, z), wall cells too (their faces and niches); at most <see cref="MostPatches"/>, the strongest there.</summary>
    public IReadOnlyList<int> PatchesAt(int x, int z) => IsInside(x, z) ? _patches[(z * Width) + x] : [];

    /// <summary>The streaks (soot, water on walls) that reach cell (x, z); at most <see cref="MostStreaks"/>, the nearest.</summary>
    public IReadOnlyList<int> StreaksAt(int x, int z) => IsInside(x, z) ? _streaks[(z * Width) + x] : [];

    private int[] Strongest(int x, int z, bool streaks, int most) =>
    [
        .. Enumerable.Range(0, Layers.Count)
            .Where(i => SurfaceLayer.IsStreak(Layers[i].Kind) == streaks)
            .Select(i => (Number: i, Strength: StrengthIn(Layers[i], x, z)))
            .Where(each => each.Strength > 0f)
            .OrderByDescending(each => each.Strength)
            .ThenBy(each => each.Number)
            .Take(most)
            .Select(each => each.Number),
    ];

    // The most a layer can be anywhere in the cell, at any height; 0: it does not reach it.
    private static float StrengthIn(SurfaceLayer layer, int x, int z)
    {
        var (lowX, lowZ) = (x * Level.CellSize, z * Level.CellSize);
        var nearest = new Vector2(
            Math.Clamp(layer.Position.X, lowX, lowX + Level.CellSize), Math.Clamp(layer.Position.Z, lowZ, lowZ + Level.CellSize));
        if (!SurfaceLayer.IsStreak(layer.Kind))
        {
            return layer.Strength * SurfaceLayerLook.Share(layer, new Vector3(nearest.X, layer.Position.Y, nearest.Y));
        }

        // A streak: a box along its wall. Its distances along and before the wall grow evenly over the cell, so the corners tell.
        var (front, along) = SurfaceLayerLook.Facing(layer.Side!.Value);
        var middle = new Vector2(layer.Position.X, layer.Position.Z);
        var corners = new[] { new Vector2(lowX, lowZ), new Vector2(lowX + Level.CellSize, lowZ), new Vector2(lowX, lowZ + Level.CellSize), new Vector2(lowX + Level.CellSize, lowZ + Level.CellSize) };
        float Gap(Vector2 axis, float from, float to)
        {
            var ways = corners.Select(corner => Vector2.Dot(corner - middle, axis)).ToList();
            return MathF.Max(MathF.Max(from - ways.Max(), ways.Min() - to), 0f);
        }

        var aside = SurfaceLayerLook.HalfWidth(layer);
        return Gap(front, SurfaceLayerLook.StreakBehind, SurfaceLayerLook.StreakBefore) > 0f || Gap(along, -aside, aside) > 0f
            ? 0f
            : layer.Strength / (1f + Vector2.Distance(middle, nearest));
    }

    private static Surroundings SurroundingsOf(Level level, int x, int z)
    {
        // A wall cell has no floor of its own: what lies in it (a niche, the foot of a broken wall) stands on the lowest floor beside it.
        var own = level[x, z];
        var beside = Sides.Select(side => level[x + side.X, z + side.Z]).ToList();
        var floor = own.IsSolid
            ? beside.Where(cell => !cell.IsSolid).Select(cell => cell.FloorHeight).DefaultIfEmpty(own.FloorHeight).Min()
            : own.FloorHeight;
        var walls = 0;
        for (var i = 0; i < beside.Count; i++)
        {
            if (beside[i].IsSolid || beside[i].FloorHeight > floor + WallFromHeight)
            {
                walls |= 1 << i;
            }
        }

        var columns = 0;
        for (var i = 0; i < Surroundings.ColumnPlaces.Count; i++)
        {
            var place = (new Vector2(x, z) + Surroundings.ColumnPlaces[i]) * Level.CellSize;
            if (level.Columns.Any(column => Vector2.Distance(column.Centre, place) < 0.1f))
            {
                columns |= 1 << i;
            }
        }

        return new Surroundings(floor, walls, columns);
    }

    /// <summary>What stands round a cell, as the shader gets it.</summary>
    /// <param name="Floor">The floor's height in metres.</param>
    /// <param name="Walls">Bits: a wall or a floor much higher toward -x (1), +x (2), -z (4), +z (8).</param>
    /// <param name="Columns">Bits: a column stands at that one of <see cref="ColumnPlaces"/>.</param>
    public readonly record struct Surroundings(float Floor, int Walls, int Columns)
    {
        /// <summary>Where a column of the level can stand, in cells from the cell's corner: on its corners (the boss halls) or in its middle.</summary>
        public static IReadOnlyList<Vector2> ColumnPlaces { get; } =
            [new(0f, 0f), new(1f, 0f), new(0f, 1f), new(1f, 1f), new(0.5f, 0.5f)];

        /// <summary>
        /// Metres from <paramref name="local"/> (from the cell's corner) to the nearest thing that stands there and, for
        /// the corners of a room, to the second-nearest wall.
        /// </summary>
        public (float First, float Second) Near(Vector2 local)
        {
            var (first, second) = (Far, Far);
            Span<float> away = [local.X, Level.CellSize - local.X, local.Y, Level.CellSize - local.Y];
            for (var i = 0; i < away.Length; i++)
            {
                if ((Walls & (1 << i)) != 0)
                {
                    var d = MathF.Max(away[i], 0f);
                    (first, second) = d < first ? (d, first) : (first, MathF.Min(second, d));
                }
            }

            for (var i = 0; i < ColumnPlaces.Count; i++)
            {
                if ((Columns & (1 << i)) != 0)
                {
                    first = MathF.Min(first, MathF.Max(Vector2.Distance(local, ColumnPlaces[i] * Level.CellSize) - Column.Radius, 0f));
                }
            }

            return (first, second);
        }

        /// <summary>Metres that stand for "nothing near".</summary>
        public const float Far = 9f;
    }
}
