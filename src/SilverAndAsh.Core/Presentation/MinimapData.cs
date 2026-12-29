using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Presentation;

/// <summary>The floor of a room on the minimap, by the kind of the room - the same kinds as on the big map.</summary>
public enum MinimapFloor
{
    Floor = 1,
    Cleared,
    Corridor,
    Start,
    Boss,
    Treasure,
    Secret,
}

/// <summary>What a single sign on the minimap stands for.</summary>
public enum MinimapSpotKind
{
    Chest,
    LockedChest,
    Vial,
    Teleporter,
    SealedTeleporter,
}

/// <summary>A known door: its cells, where its mark stands (in cells), the colour of its squares and its mark.</summary>
public sealed record MinimapDoor(IReadOnlyList<(int X, int Z)> Cells, Vector2 Middle, HudColor Colour, MapDoorMark Mark);

/// <summary>A known chest, blood vial or teleporter at <paramref name="Place"/> (in cells).</summary>
public readonly record struct MinimapSpot(MinimapSpotKind Kind, Vector2 Place);

/// <summary>
/// What the minimap of one player shows (issue #1463): the floors of the discovered rooms, the known doors, chests, blood
/// vials and unlocked teleporters, and where the player stands and looks. The same knowledge as the big map
/// (<see cref="GameWorld.IsKnown"/>), in cells of the level: +X is east, +Z is south.
/// </summary>
public sealed class MinimapData
{
    /// <summary>The code of <see cref="CodeAt"/> from which on a cell is a door; the door's colour is number (code - this).</summary>
    public const int FirstDoorCode = 8;

    // The door colours of the big map (MapView) beside those of the kinds (MapDoorSigns).
    private static readonly HudColor DoorOpen = new(210, 200, 180);
    private static readonly HudColor DoorBarred = new(150, 152, 165);

    private readonly byte[] _codes;
    private readonly int _minX;
    private readonly int _minZ;
    private readonly int _width;
    private readonly int _height;

    private MinimapData(
        IReadOnlyList<(IReadOnlyCollection<(int X, int Z)> Cells, MinimapFloor Floor)> rooms,
        IReadOnlyList<MinimapDoor> doors,
        IReadOnlyList<MinimapSpot> spots,
        Vector2 player,
        float yawRadians)
    {
        Doors = doors;
        Spots = spots;
        Player = player;
        YawRadians = yawRadians;

        // The box around everything known. Without a list of the cells: this runs for every picture.
        var (minX, minZ, maxX, maxZ) = (int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
        void Take(IEnumerable<(int X, int Z)> cells)
        {
            foreach (var (x, z) in cells)
            {
                (minX, minZ, maxX, maxZ) = (Math.Min(minX, x), Math.Min(minZ, z), Math.Max(maxX, x), Math.Max(maxZ, z));
            }
        }

        foreach (var (roomCells, _) in rooms)
        {
            Take(roomCells);
        }

        foreach (var door in doors)
        {
            Take(door.Cells);
        }

        if (minX > maxX)
        {
            _codes = [];
            return;
        }

        (_minX, _minZ, _width, _height) = (minX, minZ, maxX - minX + 1, maxZ - minZ + 1);
        _codes = new byte[_width * _height];
        foreach (var (roomCells, floor) in rooms)
        {
            foreach (var cell in roomCells)
            {
                _codes[IndexOf(cell.X, cell.Z)] = (byte)floor;
            }
        }

        // Doors lie over the floors; a level has far fewer than the 248 the codes leave room for.
        for (var i = 0; i < doors.Count; i++)
        {
            foreach (var cell in doors[i].Cells)
            {
                _codes[IndexOf(cell.X, cell.Z)] = (byte)(FirstDoorCode + i);
            }
        }
    }

    public IReadOnlyList<MinimapDoor> Doors { get; }

    public IReadOnlyList<MinimapSpot> Spots { get; }

    /// <summary>Where the player stands, in cells.</summary>
    public Vector2 Player { get; }

    /// <summary>Where the player looks: 0 is +Z (south).</summary>
    public float YawRadians { get; }

    /// <summary>
    /// What is in the cell (<paramref name="x"/>, <paramref name="z"/>): 0 nothing known, a <see cref="MinimapFloor"/>, or
    /// <see cref="FirstDoorCode"/> plus the number of its door in <see cref="Doors"/>.
    /// </summary>
    public int CodeAt(int x, int z) =>
        x >= _minX && z >= _minZ && x < _minX + _width && z < _minZ + _height ? _codes[IndexOf(x, z)] : 0;

    /// <summary>
    /// Whether <paramref name="other"/> knows the same map: floors, doors and spots. Where the player stands and looks
    /// does not count. Whatever else <see cref="MinimapRaster"/> comes to paint has to be compared here, or
    /// <see cref="MinimapPicture"/> keeps the old picture.
    /// </summary>
    public bool ShowsTheSameMapAs(MinimapData other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if ((_minX, _minZ, _width) != (other._minX, other._minZ, other._width)
            || !_codes.AsSpan().SequenceEqual(other._codes)
            || Doors.Count != other.Doors.Count || Spots.Count != other.Spots.Count)
        {
            return false;
        }

        // A door's cells are in the codes already.
        for (var i = 0; i < Doors.Count; i++)
        {
            var (door, theirs) = (Doors[i], other.Doors[i]);
            if (door.Middle != theirs.Middle || door.Colour != theirs.Colour || door.Mark != theirs.Mark)
            {
                return false;
            }
        }

        for (var i = 0; i < Spots.Count; i++)
        {
            if (Spots[i] != other.Spots[i])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>A minimap of the given things - <see cref="Of"/> takes them from the world.</summary>
    public static MinimapData From(
        IReadOnlyList<(IReadOnlyCollection<(int X, int Z)> Cells, MinimapFloor Floor)> rooms,
        IReadOnlyList<MinimapDoor> doors,
        IReadOnlyList<MinimapSpot> spots,
        Vector2 player,
        float yawRadians) => new(rooms, doors, spots, player, yawRadians);

    /// <summary>
    /// The minimap of <paramref name="player"/>. Null - nothing to draw - while they have the inventory or a menu page
    /// open (the big map stands there), and while no room is discovered (a level without rooms).
    /// </summary>
    public static MinimapData? Of(GameWorld world, Player player)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(player);
        if (player.IsInventoryOpen || player.Menu.IsOpen)
        {
            return null;
        }

        var rooms = world.Rooms
            .Where(room => room.IsDiscovered)
            .Select(room => ((IReadOnlyCollection<(int X, int Z)>)room.Cells, FloorOf(room)))
            .ToList();
        if (rooms.Count == 0)
        {
            return null;
        }

        var doors = world.Doors.Where(world.IsKnown).Select(DoorOf).ToList();
        var spots = world.KnownChests
            .Select(chest => new MinimapSpot(
                chest.IsLocked ? MinimapSpotKind.LockedChest : MinimapSpotKind.Chest, InCells(chest.Position)))
            .Concat(world.KnownBloodVials.Select(vial => new MinimapSpot(MinimapSpotKind.Vial, InCells(vial.Position))))
            .Concat(world.MapTravelChoices(player).Select(choice => new MinimapSpot(
                choice.State == TravelState.Sealed ? MinimapSpotKind.SealedTeleporter : MinimapSpotKind.Teleporter,
                new Vector2(choice.Teleporter.Plan.X + 0.5f, choice.Teleporter.Plan.Z + 0.5f))))
            .ToList();
        return new MinimapData(rooms, doors, spots, InCells(player.Position), player.View.YawRadians);
    }

    private static MinimapFloor FloorOf(RoomState room) => room.Kind switch
    {
        RoomKind.Start => MinimapFloor.Start,
        RoomKind.Corridor => MinimapFloor.Corridor,
        RoomKind.Boss => MinimapFloor.Boss,
        RoomKind.Treasure => MinimapFloor.Treasure,
        RoomKind.Secret => MinimapFloor.Secret,
        _ when room.IsCleared => MinimapFloor.Cleared,
        _ => MinimapFloor.Floor,
    };

    // Colour and mark as on the big map: barred and open doors have their own colour, the mark follows MapDoorSigns.
    private static MinimapDoor DoorOf(Door door)
    {
        var sign = MapDoorSigns.Of(door.Kind);
        var colour = door.IsBarred ? DoorBarred : door.IsOpen ? DoorOpen : sign.Colour;
        return new MinimapDoor(door.Cells, new Vector2(door.X + 0.5f, door.Z + 0.5f), colour, sign.MarkFor(door.IsOpen));
    }

    private static Vector2 InCells(Vector3 position) => new(position.X / Level.CellSize, position.Z / Level.CellSize);

    private int IndexOf(int x, int z) => ((z - _minZ) * _width) + (x - _minX);
}
