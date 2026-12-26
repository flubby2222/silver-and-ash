using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// One of the textures a kind of surface has (issue #244). A is the first one; B and C were added later, D to F with
/// issue #891. Not every kind has all six: see <see cref="SurfaceVariants.VariantsOf"/>.
/// </summary>
public enum TextureVariant
{
    /// <summary>The first texture (e.g. catacomb_wall.png). Also what every surface falls back to.</summary>
    A,

    /// <summary>The second texture (e.g. catacomb_wall_b.png).</summary>
    B,

    /// <summary>The third texture (e.g. catacomb_wall_c.png). On the floor these are cobbles - see <see cref="SurfaceVariants"/>.</summary>
    C,

    /// <summary>The fourth texture (catacomb_wall_d.png: ashlar; catacomb_floor_d.png: square slabs; catacomb_ceiling_d.png: groin vault ribs).</summary>
    D,

    /// <summary>The fifth texture (catacomb_floor_e.png: polygonal slabs; catacomb_ceiling_e.png: long vault courses).</summary>
    E,

    /// <summary>The sixth texture (catacomb_ceiling_f.png: coffers). Ceilings only.</summary>
    F,
}

/// <summary>The textures chosen for one room: one variant each for its walls, floor and ceiling.</summary>
public readonly record struct RoomLook(TextureVariant Wall, TextureVariant Floor, TextureVariant Ceiling)
{
    /// <summary>Variant A everywhere - the look of hand-made levels and of cells that belong to no room.</summary>
    public static RoomLook Plain => default;

    /// <summary>The variant of surfaces of kind <paramref name="kind"/>.</summary>
    public TextureVariant For(SurfaceKind kind) => kind switch
    {
        SurfaceKind.Floor => Floor,
        SurfaceKind.Ceiling => Ceiling,
        SurfaceKind.Wall => Wall,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind of surface."),
    };
}

/// <summary>
/// Which texture variant each surface of a generated level shows (issue #244). The rule:
/// <list type="bullet">
/// <item>Each room picks one variant for its walls, one for its floor and one for its ceiling, independently, from the
/// seed of the level and its room number. The same seed always gives the same picture.</item>
/// <item>Within one surface of a room nothing is mixed: all its walls show the same variant, and so on.</item>
/// <item>A corridor takes the choice of the room it begins at (the room it was joined to first).</item>
/// <item>Ceilings D and F (groin vault, coffers) are the rich ones and hang only in boss rooms, treasure rooms and the
/// room of the well (<see cref="AllowsSpecialCeilings"/>) - never in other rooms and never in corridors. Where the roll
/// says D or F and they are not allowed, a second roll from the same number picks one of the four others.</item>
/// <item>Floor C (cobbles) is the busiest picture: it only lies in start, treasure and secret rooms - never in combat
/// and boss rooms, where the floor is the background of the enemies, and never in corridors. Where the roll says C
/// but C is not allowed, a second roll from the same number picks A or B.</item>
/// <item>A room whose template brings fixed fittings (<see cref="RoomFittings.Looks"/>, issue #1585) has their looks
/// instead of rolled ones, for all of it or for single cells.</item>
/// <item>A door cell looks like the room on its inner side (<see cref="LevelDoor.RoomA"/>). Cells of no room, and every
/// cell of a hand-made level, show A.</item>
/// </list>
/// The choice is worked out from the seed with its own mixing function, not drawn from the level generator's random
/// numbers - so it never shifts the layouts that existing seeds give.
/// </summary>
public sealed class SurfaceVariants
{
    private readonly IReadOnlyList<RoomLook> _rooms;
    private readonly Dictionary<(int X, int Z), int> _roomOfCell;

    private SurfaceVariants(IReadOnlyList<RoomLook> rooms, Dictionary<(int X, int Z), int> roomOfCell)
    {
        _rooms = rooms;
        _roomOfCell = roomOfCell;
    }

    /// <summary>Variant A on every surface: for hand-made levels.</summary>
    public static SurfaceVariants Plain { get; } = new([], new());

    /// <summary>
    /// The look of each room, by room number (<see cref="PlacedRoom.Index"/>); behind them the looks of single parts of
    /// rooms with fixed fittings.
    /// </summary>
    public IReadOnlyList<RoomLook> Rooms => _rooms;

    /// <summary>The variants of <paramref name="generated"/>, by the rule above.</summary>
    public static SurfaceVariants For(GeneratedLevel generated)
    {
        ArgumentNullException.ThrowIfNull(generated);
        var rooms = generated.Rooms;
        var looks = new RoomLook[rooms.Count];
        for (var index = 0; index < rooms.Count; index++)
        {
            var room = rooms[index];
            if (room.Kind == RoomKind.Corridor)
            {
                var origin = Origin(generated, index);
                looks[index] = Roll(generated.Seed, origin, allowCobbles: false, allowSpecialCeilings: false);
            }
            else
            {
                var special = AllowsSpecialCeilings(room.Kind) || generated.Well?.Room == index;
                looks[index] = Roll(generated.Seed, index, AllowsCobbles(room.Kind), special);
            }
        }

        var roomOfCell = new Dictionary<(int X, int Z), int>();
        var all = new List<RoomLook>(looks);
        foreach (var room in rooms)
        {
            foreach (var cell in room.FloorCells)
            {
                roomOfCell[cell] = room.Index;
            }

            AddFixedLooks(room, all, roomOfCell);
        }

        foreach (var door in generated.Doors)
        {
            foreach (var cell in door.Cells)
            {
                roomOfCell.TryAdd(cell, door.RoomA);
            }
        }

        return new SurfaceVariants(all, roomOfCell);
    }

    // A room with fixed fittings says itself what it looks like (issue #1585): its first look takes the place of the rolled
    // one, each further one is a look of its own behind those of the rooms, for its cells.
    private static void AddFixedLooks(PlacedRoom room, List<RoomLook> looks, Dictionary<(int X, int Z), int> lookOfCell)
    {
        foreach (var fixedLook in room.Fittings?.Looks ?? [])
        {
            if (fixedLook.From is null)
            {
                looks[room.Index] = fixedLook.Look;
                continue;
            }

            looks.Add(fixedLook.Look);
            foreach (var cell in room.FloorCells.Where(cell => fixedLook.Covers(cell.X - room.X, cell.Z - room.Z)))
            {
                lookOfCell[cell] = looks.Count - 1;
            }
        }
    }

    /// <summary>
    /// Chosen looks instead of rolled ones (the showroom, issue #283): cell (x, z) shows <paramref name="looks"/>[n] if
    /// <paramref name="lookOfCell"/> gives it n, otherwise variant A.
    /// </summary>
    public static SurfaceVariants Of(IReadOnlyList<RoomLook> looks, IReadOnlyDictionary<(int X, int Z), int> lookOfCell)
    {
        ArgumentNullException.ThrowIfNull(looks);
        ArgumentNullException.ThrowIfNull(lookOfCell);
        return new SurfaceVariants(looks.ToList(), new Dictionary<(int X, int Z), int>(lookOfCell));
    }

    /// <summary>True for the kinds of room whose floor may be cobbles (floor variant C).</summary>
    public static bool AllowsCobbles(RoomKind kind) => kind is RoomKind.Start or RoomKind.Treasure or RoomKind.Secret;

    /// <summary>True for the kinds of room that may have the rich ceilings D and F: boss and treasure rooms (the room of the well too, by its room number).</summary>
    public static bool AllowsSpecialCeilings(RoomKind kind) => kind is RoomKind.Boss or RoomKind.Treasure;

    // Per kind of surface: its variants in the order of the roll, and how many of them (from the front) are open to every
    // room; the rest are restricted (cobbles C on floors, ceilings D and F). One table, no branch per case.
    private static readonly TextureVariant[] WallOrder = [TextureVariant.A, TextureVariant.B, TextureVariant.C, TextureVariant.D];
    private static readonly TextureVariant[] FloorOrder = [TextureVariant.A, TextureVariant.B, TextureVariant.D, TextureVariant.E, TextureVariant.C];
    private static readonly TextureVariant[] CeilingOrder = [TextureVariant.A, TextureVariant.B, TextureVariant.C, TextureVariant.E, TextureVariant.D, TextureVariant.F];

    private static readonly TextureVariant[] FloorAll = [.. FloorOrder.Order()];
    private static readonly TextureVariant[] CeilingAll = [.. CeilingOrder.Order()];

    private const int OpenVariants = 4;

    /// <summary>The variants that exist for surfaces of kind <paramref name="kind"/>: walls A to D, floors A to E, ceilings A to F.</summary>
    public static IReadOnlyList<TextureVariant> VariantsOf(SurfaceKind kind) => kind switch
    {
        SurfaceKind.Wall => WallOrder,
        SurfaceKind.Floor => FloorAll,
        SurfaceKind.Ceiling => CeilingAll,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind of surface."),
    };

    /// <summary>The variant of the surface of kind <paramref name="kind"/> seen from walkable cell (x, z).</summary>
    public TextureVariant At(int x, int z, SurfaceKind kind) =>
        _roomOfCell.TryGetValue((x, z), out var room) && room < _rooms.Count ? _rooms[room].For(kind) : TextureVariant.A;

    // The room a corridor begins at: the other room of the first door that joins it. (The generator adds the door
    // to the room a corridor was placed from before any other door of it.) Corridors never begin at corridors; should
    // one ever do, the corridor rolls for itself.
    private static int Origin(GeneratedLevel generated, int corridor)
    {
        foreach (var door in generated.Doors)
        {
            var other = door.Beyond(corridor);
            if (other >= 0)
            {
                return generated.Rooms[other].Kind == RoomKind.Corridor ? corridor : other;
            }
        }

        return corridor;
    }

    private static RoomLook Roll(int seed, int room, bool allowCobbles, bool allowSpecialCeilings) => new(
        Pick(Mix(seed, room, SurfaceKind.Wall), WallOrder, WallOrder.Length),
        Pick(Mix(seed, room, SurfaceKind.Floor), FloorOrder, allowCobbles ? FloorOrder.Length : OpenVariants),
        Pick(Mix(seed, room, SurfaceKind.Ceiling), CeilingOrder, allowSpecialCeilings ? CeilingOrder.Length : OpenVariants));

    // One of all; if that is one of the restricted ones that this room may not have, the rest of the number decides among
    // the open ones. So a room and a corridor that begins there agree on every variant except the restricted ones.
    private static TextureVariant Pick(ulong number, TextureVariant[] order, int allowed)
    {
        var index = (int)(number % (ulong)order.Length);
        return index < allowed ? order[index] : order[(int)(number / (ulong)order.Length % OpenVariants)];
    }

    // SplitMix64's finaliser over seed, room and surface: well-spread numbers from neighbouring inputs, with no state.
    private static ulong Mix(int seed, int room, SurfaceKind kind)
    {
        var z = ((ulong)(uint)seed << 32) | ((uint)room * 4u) | (uint)kind;
        z += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}
