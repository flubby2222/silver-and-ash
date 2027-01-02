using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.World;

/// <summary>A level built by the <see cref="LevelGenerator"/>: the cells plus which room and door is where.</summary>
/// <param name="Seed">The seed it was built from. The same seed and rooms always give the same level.</param>
/// <param name="Level">The cells, ready to play.</param>
/// <param name="Rooms">All rooms, the start room first (index 0). Corridors count as rooms.</param>
/// <param name="Doors">All doors; each joins two rooms.</param>
/// <param name="Chests">The chests, once <see cref="ChestPlacement"/> has placed them (none before).</param>
/// <param name="Teleporters">The teleporters, once <see cref="TeleporterPlacement"/> has placed them (none before).</param>
/// <param name="Well">Sirius' Relief, once <see cref="WellPlacement"/> has placed it - none if the level has none.</param>
public sealed record GeneratedLevel(
    int Seed, Level Level, IReadOnlyList<PlacedRoom> Rooms, IReadOnlyList<LevelDoor> Doors, IReadOnlyList<ChestPlan>? Chests = null,
    IReadOnlyList<TeleporterPlan>? Teleporters = null, WellPlan? Well = null)
{
    /// <summary>The fixed fittings of the rooms, once <see cref="RoomFittingsPlacement"/> has placed them (none before).</summary>
    public PlacedFittings Fittings { get; init; } = PlacedFittings.None;
}

/// <summary>Sirius' Relief of a generated level (issue #438): the cell it stands in the middle of.</summary>
/// <param name="X">Column of its cell.</param>
/// <param name="Z">Row of its cell.</param>
/// <param name="Room">The room it stands in (number in <see cref="GeneratedLevel.Rooms"/>).</param>
public sealed record WellPlan(int X, int Z, int Room);

/// <summary>A room template placed in a generated level. All cells are level cells.</summary>
/// <param name="Index">Position in <see cref="GeneratedLevel.Rooms"/>.</param>
/// <param name="Kind">What the room is for.</param>
/// <param name="TemplateName">The template it was made from, e.g. "combat/pillars.txt".</param>
/// <param name="X">Column of the template's top left corner (after turning).</param>
/// <param name="Z">Row of the template's top left corner.</param>
/// <param name="Width">Cells from west to east (after turning).</param>
/// <param name="Depth">Cells from north to south.</param>
/// <param name="DistanceFromStart">Rooms to go through on the shortest way from the start room (start = 0).</param>
/// <param name="FloorCells">The walkable cells of the room - not its walls, not its doors.</param>
/// <param name="GhoulSlots">The points for enemies on the ground ('G', issue #1012).</param>
/// <param name="BatSlots">The points above which a bat hovers ('B', issue #1012).</param>
/// <param name="ChestSlots">Places where a chest may stand ('C'); none if not given.</param>
/// <param name="BossSlots">The boss's place ('T'), only in the boss room; none if not given.</param>
/// <param name="PropSlots">The places for props (issue #1443, <see cref="PropScatter"/>); none if not given.</param>
public sealed record PlacedRoom(
    int Index,
    RoomKind Kind,
    string TemplateName,
    int X,
    int Z,
    int Width,
    int Depth,
    int DistanceFromStart,
    IReadOnlyList<(int X, int Z)> FloorCells,
    IReadOnlyList<(int X, int Z)> GhoulSlots,
    IReadOnlyList<(int X, int Z)> BatSlots,
    IReadOnlyList<(int X, int Z)>? ChestSlots = null,
    IReadOnlyList<(int X, int Z)>? BossSlots = null,
    IReadOnlyList<PropSlot>? PropSlots = null)
{
    /// <summary>True if the cell has a place for a prop, taken or not: nothing else is put there.</summary>
    public bool HasPropPlace((int X, int Z) cell) => PropSlots?.Any(slot => (slot.X, slot.Z) == cell) == true;

    /// <summary>The fixed fittings its template brings (issue #1585), in cells and metres of the template, or null.</summary>
    public RoomFittings? Fittings { get; init; }
}

/// <summary>A door between two rooms of a generated level.</summary>
/// <param name="X">Column of the door cell.</param>
/// <param name="Z">Row of the door cell.</param>
/// <param name="RoomA">The room on the inner side of the door.</param>
/// <param name="RoomB">The room on the outer side.</param>
/// <param name="Side">The wall of room A the door sits in: room B lies in this direction.</param>
/// <param name="Kind">What kind of door it is (the door of the boss room is a boss door).</param>
public sealed record LevelDoor(int X, int Z, int RoomA, int RoomB, RoomSide Side, DoorKind Kind = DoorKind.Normal)
{
    /// <summary>
    /// True if a portcullis hangs in this door (issue #558, set by <see cref="GratePlacement"/>): when its arena seals,
    /// the door is barred at once, and the grate falls over <see cref="GratesBalance.FallTicks"/> - to be seen and heard.
    /// </summary>
    public bool HasGrate { get; init; }

    /// <summary>
    /// Further door cells beside (<see cref="X"/>, <see cref="Z"/>) in the same wall (issue #566): the boss door fills the
    /// two middle cells of the antechamber's short side. All cells of a door are one door - they bar, open and close
    /// together. None for an ordinary one-cell door.
    /// </summary>
    public IReadOnlyList<(int X, int Z)> MoreCells { get; init; } = [];

    /// <summary>All cells of the door: (<see cref="X"/>, <see cref="Z"/>) first, then <see cref="MoreCells"/>.</summary>
    public IReadOnlyList<(int X, int Z)> Cells => [(X, Z), .. MoreCells];

    /// <summary>True if this door is one of the doors of room <paramref name="room"/> (on either side, issue #484).</summary>
    public bool Joins(int room) => RoomA == room || RoomB == room;

    /// <summary>The room on the other side of this door, seen from room <paramref name="room"/> - or -1 if the door is not one of its doors.</summary>
    public int Beyond(int room) => RoomA == room ? RoomB : RoomB == room ? RoomA : -1;

    /// <summary>
    /// Equal if every property is equal - <see cref="MoreCells"/> by its cells, not by the list they sit in (issue #583),
    /// so two generations with the same seed give equal doors. A new property belongs in here and in
    /// <see cref="GetHashCode"/>.
    /// </summary>
    public bool Equals(LevelDoor? other) =>
        other is not null
        && (X, Z, RoomA, RoomB, Side, Kind, HasGrate) == (other.X, other.Z, other.RoomA, other.RoomB, other.Side, other.Kind, other.HasGrate)
        && MoreCells.SequenceEqual(other.MoreCells);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(X, Z, RoomA, RoomB, Side, Kind, HasGrate, MoreCells.Count);
}

/// <summary>
/// A chest of a generated level, decided completely when the level is made - place, tier of its contents, lock - so the
/// same seed always gives the same chests, however the run is played. There is one kind of chest (issue #1306): the tier
/// does not show, only the lock does.
/// </summary>
/// <param name="X">Column of its cell.</param>
/// <param name="Z">Row of its cell.</param>
/// <param name="Room">The room it stands in (number in <see cref="GeneratedLevel.Rooms"/>).</param>
/// <param name="Tier">The least tier of its contents, by its place and lock (<see cref="ChestPlaceBalance"/>).</param>
/// <param name="IsLocked">True if it needs a key.</param>
/// <param name="RisesWhenCleared">True for a chest that waits in the floor and rises once its room is cleared. None of level 0 does since issue #1568.</param>
/// <param name="Front">
/// Which way its front (lock) looks: towards the entrance of its room, as far as there is room (<see cref="ChestPlacement"/>,
/// issue #990). Its solid body and the box F aims at turn with it.
/// </param>
public sealed record ChestPlan(
    int X, int Z, int Room, ItemTier Tier, bool IsLocked, bool RisesWhenCleared,
    ChestFront Front = ChestFront.PlusZ)
{
    /// <summary>
    /// The highest tier its contents may ever have (issue #1306): Vampiric only for a chest made locked, Legendary for every
    /// other one - also when the pool's draw rises a tier or goes up because a tier is used up.
    /// </summary>
    public ItemTier HighestTier => HighestTierFor(IsLocked);

    /// <summary>The highest tier of the contents of a chest that is <paramref name="locked"/> or not.</summary>
    public static ItemTier HighestTierFor(bool locked) => locked ? ItemTier.Vampiric : ItemTier.Legendary;
}
