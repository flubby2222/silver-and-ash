using System.Numerics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// Which moss, earth, soot and water can lie in which cell of a level (issue #1545), and what the shader has to know of
/// the cell's surroundings: its floor height, on which sides something higher stands and where columns stand. Sorted once
/// for each level, like the lights (<see cref="RoomLightGrid"/>): a pixel asks only the few layers of its own
/// cell, and in a cell without any it asks nothing. The choice depends on the level alone, never on a player. A layer lies
/// only on the stone of its own room (<see cref="SurfaceLayer.Room"/>), however far it reaches.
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

    private readonly Level _level;
    private readonly int[][] _patches;
    private readonly int[][] _streaks;
    private readonly bool[] _asked;

    private SurfaceLayerGrid(Level level)
    {
        _level = level;
        Width = level.Width;
        Depth = level.Depth;
        Layers = level.Layers();
        _patches = new int[Width * Depth][];
        _streaks = new int[Width * Depth][];
        _asked = new bool[Width * Depth];
        Array.Fill(_patches, []);
        Array.Fill(_streaks, []);
        foreach (var (cell, here) in Reaching(level))
        {
            _patches[cell] = Strongest(here, streaks: false, MostPatches);
            _streaks[cell] = Strongest(here, streaks: true, MostStreaks);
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

    /// <summary>
    /// True if <see cref="Of"/> would give the same for every cell with layers in <paramref name="level"/>: it has the same
    /// layers, and round them the same cells and columns. What breaks or falls elsewhere changes nothing here, and a prop
    /// never does, so in the middle of a fight the grid need not be made again.
    /// </summary>
    public bool Fits(Level level)
    {
        ArgumentNullException.ThrowIfNull(level);
        if (!ReferenceEquals(level.Layers(), Layers) || level.Width != Width || level.Depth != Depth)
        {
            return false;
        }

        for (var cell = 0; cell < _asked.Length; cell++)
        {
            if (_asked[cell] && level[cell % Width, cell / Width] != _level[cell % Width, cell / Width])
            {
                return false;
            }
        }

        return level.Columns.Where(IsAsked).SequenceEqual(_level.Columns.Where(IsAsked));
    }

    /// <summary>True if (x, z) is a cell of the level.</summary>
    public bool IsInside(int x, int z) => x >= 0 && z >= 0 && x < Width && z < Depth;

    /// <summary>What stands round cell (x, z). Worked out when asked: the picture needs it only where layers are.</summary>
    public Surroundings At(int x, int z) => IsInside(x, z) ? SurroundingsOf(_level, x, z, RoomAt(x, z)) : default;

    /// <summary>True if anything lies in cell (x, z).</summary>
    public bool HasLayers(int x, int z) => PatchesAt(x, z).Count + StreaksAt(x, z).Count > 0;

    /// <summary>The patches (moss, earth, damp) that reach cell (x, z), wall cells too (their faces and niches); at most <see cref="MostPatches"/>, the strongest there.</summary>
    public IReadOnlyList<int> PatchesAt(int x, int z) => IsInside(x, z) ? _patches[(z * Width) + x] : [];

    /// <summary>The streaks (soot, water on walls) that reach cell (x, z); at most <see cref="MostStreaks"/>, the nearest.</summary>
    public IReadOnlyList<int> StreaksAt(int x, int z) => IsInside(x, z) ? _streaks[(z * Width) + x] : [];

    // The layers of each cell with how strong they can be there. Each one asks only the cells round it, not the whole level:
    // the grid is made anew when a column breaks, in the middle of a fight.
    private Dictionary<int, List<(int Number, float Strength)>> Reaching(Level level)
    {
        var reaching = new Dictionary<int, List<(int Number, float Strength)>>();
        for (var number = 0; number < Layers.Count; number++)
        {
            var layer = Layers[number];
            var aside = layer.Side is null ? 0f : SurfaceLayerLook.HalfWidth(layer);
            var far = layer.Side is null ? layer.Reach : MathF.Max(aside, SurfaceLayerLook.StreakBefore);
            var (first, last) = (Level.ToGrid(layer.Position.X - far, layer.Position.Z - far), Level.ToGrid(layer.Position.X + far, layer.Position.Z + far));
            Ask(first, last);
            for (var z = Math.Max(first.Z, 0); z <= Math.Min(last.Z, Depth - 1); z++)
            {
                for (var x = Math.Max(first.X, 0); x <= Math.Min(last.X, Width - 1); x++)
                {
                    if (StrengthIn(layer, aside, x, z) is > 0f and var strength && IsOfRoom(level, layer.Room, x, z))
                    {
                        var cell = (z * Width) + x;
                        (reaching.TryGetValue(cell, out var here) ? here : reaching[cell] = []).Add((number, strength));
                    }
                }
            }
        }

        return reaching;
    }

    // Marks the cells a layer looks at, with those round them: they tell what stands beside (SurroundingsOf).
    private void Ask((int X, int Z) first, (int X, int Z) last)
    {
        var (left, right) = (Math.Max(first.X - 1, 0), Math.Min(last.X + 1, Width - 1));
        for (var z = Math.Max(first.Z - 1, 0); z <= Math.Min(last.Z + 1, Depth - 1); z++)
        {
            Array.Fill(_asked, true, (z * Width) + left, right - left + 1);
        }
    }

    private bool IsAsked(Column column)
    {
        var (x, z) = Level.ToGrid(column.X, column.Z);
        return IsInside(x, z) && _asked[(z * Width) + x];
    }

    // Whether stone of the room can be in the cell: it is one of its open cells or a wall beside one, with what is set into it.
    private static bool IsOfRoom(Level level, CellSet? room, int x, int z) =>
        room is null || room.Contains(x, z) || (level[x, z].IsSolid && Array.Exists(Sides, side => room.Contains(x + side.X, z + side.Z)));

    // The strongest of each shape. A wall between two rooms that both have layers takes none: it cannot tell whose they are.
    private int[] Strongest(List<(int Number, float Strength)> here, bool streaks, int most) =>
        here.Exists(each => !Equals(Layers[each.Number].Room, Layers[here[0].Number].Room))
            ? []
            : [.. here
                .Where(each => SurfaceLayer.IsStreak(Layers[each.Number].Kind) == streaks)
                .OrderByDescending(each => each.Strength)
                .ThenBy(each => each.Number)
                .Take(most)
                .Select(each => each.Number)];

    // The room whose layers lie in a cell, or null.
    private CellSet? RoomAt(int x, int z)
    {
        var cell = (z * Width) + x;
        return _patches[cell].Length > 0 ? Layers[_patches[cell][0]].Room : _streaks[cell].Length > 0 ? Layers[_streaks[cell][0]].Room : null;
    }

    // The most a layer can be anywhere in the cell, at any height; 0: it does not reach it.
    private static float StrengthIn(SurfaceLayer layer, float aside, int x, int z)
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

        return Gap(front, SurfaceLayerLook.StreakBehind, SurfaceLayerLook.StreakBefore) > 0f || Gap(along, -aside, aside) > 0f
            ? 0f
            : layer.Strength / (1f + Vector2.Distance(middle, nearest));
    }

    private static Surroundings SurroundingsOf(Level level, int x, int z, CellSet? room)
    {
        // A wall cell has no floor of its own: what lies in it (a niche, the foot of a broken wall) stands on the lowest floor beside it.
        var cell = level[x, z];
        var beside = Sides.Select(side => level[x + side.X, z + side.Z]).ToList();
        var floor = cell.IsSolid
            ? beside.Where(next => !next.IsSolid).Select(next => next.FloorHeight).DefaultIfEmpty(cell.FloorHeight).Min()
            : cell.FloorHeight;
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

        var (ofRoom, others) = cell.IsSolid && room is not null ? OpenSides(level, x, z, room) : (0, 0);
        return new Surroundings(floor, walls, columns, ofRoom, others);
    }

    // On which sides of a wall cell the room lies and on which another one, as bits like those of the walls.
    private static (int OfRoom, int Others) OpenSides(Level level, int x, int z, CellSet room)
    {
        var (ofRoom, others) = (0, 0);
        for (var i = 0; i < Sides.Length; i++)
        {
            var (nextX, nextZ) = (x + Sides[i].X, z + Sides[i].Z);
            if (room.Contains(nextX, nextZ))
            {
                ofRoom |= 1 << i;
            }
            else if (!level[nextX, nextZ].IsSolid)
            {
                others |= 1 << i;
            }
        }

        return (ofRoom, others);
    }

    /// <summary>What stands round a cell, as the shader gets it.</summary>
    /// <param name="Floor">The floor's height in metres.</param>
    /// <param name="Walls">Bits: a wall or a floor much higher toward -x (1), +x (2), -z (4), +z (8).</param>
    /// <param name="Columns">Bits: a column stands at that one of <see cref="ColumnPlaces"/>.</param>
    /// <param name="OfRoom">Bits as for the walls, in a wall cell only: the room its layers belong to lies there.</param>
    /// <param name="Others">Bits, in a wall cell only: another room lies there, and may have a niche in the same block.</param>
    public readonly record struct Surroundings(float Floor, int Walls, int Columns, int OfRoom = 0, int Others = 0)
    {
        /// <summary>All the bits in one number, as the shader takes them apart: walls (4 bits), columns (5), <see cref="OfRoom"/> (4), <see cref="Others"/> (4).</summary>
        public int Packed => Walls | (Columns << 4) | (OfRoom << 9) | (Others << 13);

        /// <summary>
        /// True if what is set into a wall cell at <paramref name="local"/> (from the cell's corner) belongs to another room
        /// than the layers there: that room's side is the nearer one. No layer lies on it.
        /// </summary>
        public bool IsOfAnother(Vector2 local) => Others != 0 && Nearest(local, Others) < Nearest(local, OfRoom);

        private static float Nearest(Vector2 local, int sides)
        {
            ReadOnlySpan<float> away = [local.X, Level.CellSize - local.X, local.Y, Level.CellSize - local.Y];
            var nearest = Far;
            for (var i = 0; i < away.Length; i++)
            {
                nearest = (sides & (1 << i)) != 0 ? MathF.Min(nearest, away[i]) : nearest;
            }

            return nearest;
        }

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
