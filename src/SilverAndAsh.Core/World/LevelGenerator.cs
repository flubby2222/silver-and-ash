namespace SilverAndAsh.Core.World;

/// <summary>
/// Builds a level from room templates with a seed (ADR 0005). The start room is placed first and gets exactly one
/// door (its other door slots stay wall, so the way out lies in another direction per seed); combat rooms are
/// joined to free door slots - directly through a shared wall or through a corridor - until the number from
/// <see cref="LayoutBalance"/> is reached; while loops are wanted, places are sought where a new room (or a room
/// and a corridor) joins two free door slots, so there is a second way round. Then the boss room, behind one of the
/// rooms farthest from the start, so it is always the farthest room and has one entrance - always behind the built-in
/// <see cref="Antechamber"/> (issue #565), which takes the place the boss room had before. Last the treasure rooms
/// (<see cref="LayoutBalance.TreasureRooms"/>): dead ends, never at the start room, never as far as the boss, each behind
/// an iron door (<see cref="DoorKind.Iron"/>), which the seed locks (<see cref="DoorKind.Locked"/>) with
/// <see cref="LayoutBalance.TreasureDoorLockedChance"/> (issue #1009) - so nothing important ever lies behind a lock.
/// Before them the secret rooms (<see cref="LayoutBalance.SecretRooms"/>): each sits directly at a combat room, behind
/// a <see cref="DoorKind.Cracked"/> wall.
/// <para>Two combat rooms joined directly or through a corridor never have the same <see cref="RoomTemplate.Concept"/>
/// (issue #1011). A room is drawn as if there were no such rule, and only a draw that breaks it is drawn again among the
/// rooms that keep it; so a try in which no concept follows itself is the same with and without the rule.</para>
/// <para>Every level has a second way round (issue #1013): a loop of rooms and corridors. The first try must bring all the
/// loops the layout allows (<see cref="LayoutBalance.MaxLoops"/>), each further one may bring one less, but never none
/// (<see cref="LoopsWanted"/>).</para>
/// <para>Same seed and same templates = same level. If a try gets stuck (no room fits anywhere) or brings too few loops,
/// the generator starts again with the next random numbers of the same seed.</para>
/// </summary>
public static class LevelGenerator
{
    /// <summary>Tries before giving up. With sensible templates the first or second try works.</summary>
    private const int MaxTries = 50;

    /// <summary>Corridors tried per door slot before giving up on reaching a room through a corridor there.</summary>
    private const int CorridorsPerSlot = 12;

    /// <summary>Door slots farther apart than this (in cells, along X plus along Z) are never joined by one corridor.</summary>
    private const int MaxCorridorSpan = 12;

    /// <summary>
    /// The cell of a doorway of <paramref name="kind"/>: floor with the low standard ceiling (a 3.5 m high doorway) -
    /// only the boss portal (issue #568) is as high as the antechamber and the boss room it joins
    /// (<see cref="RoomTemplate.RoomCeilingHeight"/>), so nothing of the level hides its arch.
    /// </summary>
    public static Cell DoorCell(DoorKind kind) =>
        kind == DoorKind.Boss ? Cell.Floor with { CeilingHeight = RoomTemplate.RoomCeilingHeight } : Cell.Floor;

    /// <summary>
    /// Builds a level from <paramref name="templates"/> (needs at least one start, combat and boss room).
    /// </summary>
    /// <exception cref="ArgumentException">If a needed kind of room is missing.</exception>
    /// <exception cref="InvalidOperationException">If no level could be built (templates too awkward).</exception>
    public static GeneratedLevel Generate(IReadOnlyList<RoomTemplate> templates, int seed, LayoutBalance layout)
    {
        ArgumentNullException.ThrowIfNull(templates);
        ArgumentNullException.ThrowIfNull(layout);

        foreach (var needed in new[] { RoomKind.Start, RoomKind.Combat, RoomKind.Boss })
        {
            if (!templates.Any(template => template.Kind == needed))
            {
                throw new ArgumentException($"The level generator needs at least one {needed.ToString().ToLowerInvariant()} room.", nameof(templates));
            }
        }

        var catalog = templates.GroupBy(template => template.Kind)
            .ToDictionary(group => group.Key, group => group.SelectMany(Variant.AllOf).ToList());

        // The antechamber is built in: its eight ways to lie, always in the same order.
        catalog[RoomKind.Antechamber] = Variant.AllOf(Antechamber.Template).ToList();
        var random = SeedStreams.Start(SeedStream.Level, seed);

        for (var attempt = 0; attempt < MaxTries; attempt++)
        {
            var builder = new Builder(catalog, random, layout, LoopsWanted(attempt, layout));
            if (builder.TryBuild())
            {
                builder.LockTreasureDoors(SeedStreams.Start(SeedStream.DoorLocks, seed));
                return builder.ToLevel(seed);
            }
        }

        throw new InvalidOperationException($"No level could be built from these rooms with seed {seed}.");
    }

    // How many loops a try must bring. Rooms that allow none (a single combat room) still make a level: the last half of
    // the tries asks for none. With the rooms of the game a level without a loop is out after a few tries.
    private static int LoopsWanted(int attempt, LayoutBalance layout) =>
        attempt < MaxTries / 2 ? Math.Min(layout.MaxLoops, Math.Max(1, layout.MaxLoops - attempt)) : 0;

    private static RoomSide Opposite(RoomSide side) => (RoomSide)(((int)side + 2) % 4);

    // A cell of the level being built as one number: X in the upper half, Z in the lower. A level is a few dozen rooms
    // around its start room at 0/0, far inside the 32767 cells either way that fit.
    private static int CellKey(int x, int z) => (x << 16) | (z & 0xFFFF);

    private static int CellX(int key) => key >> 16;

    private static int CellZ(int key) => (short)key;

    /// <summary>One way a template can lie: turned 0-3 quarter turns, mirrored or not. Cells are template cells.</summary>
    private sealed class Variant
    {
        private Variant(RoomTemplate template)
        {
            Template = template;
            var floor = new List<(int X, int Z)>();
            for (var z = 0; z < template.Depth; z++)
            {
                for (var x = 0; x < template.Width; x++)
                {
                    if (!template.CellAt(x, z).IsSolid)
                    {
                        floor.Add((x, z));
                    }
                }
            }

            Floor = floor;
            FloorSet = floor.ToHashSet();

            // The room claims its floor and every cell around it, even outside the template: so two rooms
            // can share a wall, but floor never touches floor of another room (not even diagonally).
            Claimed = ClaimedBy(floor);

            // Fitting and CorridorsBetween ask for the door slots of one side over and over (issue #1620).
            DoorsBySide = Enum.GetValues<RoomSide>()
                .Select(side => template.DoorSlots.Where(door => door.Side == side).ToArray())
                .ToArray();
        }

        // Every floor cell and the cells around it, each once, in the order the floor cells are listed (plain loops:
        // every level builds every variant anew).
        private (int X, int Z, bool Floor)[] ClaimedBy(List<(int X, int Z)> floor)
        {
            var seen = new HashSet<(int X, int Z)>();
            var claimed = new List<(int X, int Z, bool Floor)>();
            foreach (var (x, z) in floor)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    for (var dz = -1; dz <= 1; dz++)
                    {
                        if (seen.Add((x + dx, z + dz)))
                        {
                            claimed.Add((x + dx, z + dz, FloorSet.Contains((x + dx, z + dz))));
                        }
                    }
                }
            }

            return [.. claimed];
        }

        public RoomTemplate Template { get; }

        public RoomKind Kind => Template.Kind;

        public IReadOnlyList<(int X, int Z)> Floor { get; }

        public HashSet<(int X, int Z)> FloorSet { get; }

        /// <summary>The claimed cells (template cells), each with whether it is floor of this room.</summary>
        public (int X, int Z, bool Floor)[] Claimed { get; }

        /// <summary>The door slots of the template by side (index = <see cref="RoomSide"/>), in template order.</summary>
        public DoorSlot[][] DoorsBySide { get; }

        public static IEnumerable<Variant> AllOf(RoomTemplate template)
        {
            for (var turns = 0; turns < 4; turns++)
            {
                var turned = template.Rotated(turns);
                yield return new Variant(turned);
                yield return new Variant(turned.Mirrored());
            }
        }
    }

    /// <summary>A variant at a place in the level being built (offset = level cell of the template's corner).</summary>
    private sealed record Placement(Variant Variant, int OffsetX, int OffsetZ)
    {
        private DoorSlot[]? _slots;

        public bool IsFloorAt(int x, int z) => Variant.FloorSet.Contains((x - OffsetX, z - OffsetZ));

        /// <summary>The door slots in level cells; built on the first request, as most placements are only tried.</summary>
        public DoorSlot[] Slots => _slots ??= Variant.Template.DoorSlots
            .Select(slot => slot with { X = slot.X + OffsetX, Z = slot.Z + OffsetZ })
            .ToArray();
    }

    /// <summary>A free door slot of a placed room: here another room may be joined.</summary>
    private sealed record OpenSlot(int Room, int X, int Z, RoomSide Side);

    private sealed class Builder(Dictionary<RoomKind, List<Variant>> catalog, Random random, LayoutBalance layout, int loopsWanted)
    {
        private readonly List<Placement> _rooms = [];
        // By cell, packed into one number (CellKey): asked a hundred thousand times per level (issue #1620).
        private readonly Dictionary<int, (int Room, bool Floor)> _claimed = [];
        private readonly List<OpenSlot> _open = [];
        private readonly List<LevelDoor> _doors = [];
        private int _loops;

        // Corridors are used only if there are corridor templates and the layout allows them (chance above 0).
        private bool UsesCorridors => catalog.ContainsKey(RoomKind.Corridor) && layout.CorridorChance > 0;

        public bool TryBuild()
        {
            var starts = catalog[RoomKind.Start];
            Place(new Placement(starts[random.Next(starts.Count)], 0, 0), entrance: null);

            var combatRooms = random.Next(layout.CombatRoomsMin, layout.CombatRoomsMax + 1);
            for (var placed = 0; placed < combatRooms; placed++)
            {
                if (!TryJoinSomewhere(RoomKind.Combat))
                {
                    return false;
                }
            }

            while (_loops < layout.MaxLoops && TryCloseLoopWithCorridor())
            {
            }

            // Nothing that follows closes a loop.
            return _loops >= loopsWanted && TryJoinBoss() && TryJoinSecrets() && TryJoinTreasures();
        }

        public GeneratedLevel ToLevel(int seed)
        {
            // Shift everything so the level starts at 0/0 with a ring of wall around it.
            var minX = _claimed.Keys.Min(CellX) - 1;
            var minZ = _claimed.Keys.Min(CellZ) - 1;
            var width = _claimed.Keys.Max(CellX) - minX + 2;
            var depth = _claimed.Keys.Max(CellZ) - minZ + 2;

            var cells = new Cell[width, depth];
            for (var x = 0; x < width; x++)
            {
                for (var z = 0; z < depth; z++)
                {
                    cells[x, z] = Cell.Wall;
                }
            }

            var distances = Distances();
            var rooms = new List<PlacedRoom>();
            for (var index = 0; index < _rooms.Count; index++)
            {
                var (variant, offsetX, offsetZ) = _rooms[index];
                var template = variant.Template;
                foreach (var (x, z) in variant.Floor)
                {
                    cells[x + offsetX - minX, z + offsetZ - minZ] = template.CellAt(x, z);
                }

                (int X, int Z) ToLevelCell((int X, int Z) cell) => (cell.X + offsetX - minX, cell.Z + offsetZ - minZ);

                rooms.Add(new PlacedRoom(
                    index,
                    template.Kind,
                    template.Name,
                    offsetX - minX,
                    offsetZ - minZ,
                    template.Width,
                    template.Depth,
                    distances[index],
                    variant.Floor.Select(ToLevelCell).ToList(),
                    template.GhoulSlots.Select(ToLevelCell).ToList(),
                    template.BatSlots.Select(ToLevelCell).ToList(),
                    template.ChestSlots.Select(ToLevelCell).ToList(),
                    template.BossSlots.Select(ToLevelCell).ToList(),
                    template.PropSlots.Select(slot => slot with { X = slot.X + offsetX - minX, Z = slot.Z + offsetZ - minZ }).ToList())
                {
                    Fittings = template.Fittings,
                });
            }

            var doors = _doors.Select(door => door with
            {
                X = door.X - minX,
                Z = door.Z - minZ,
                MoreCells = door.MoreCells.Select(cell => (cell.X - minX, cell.Z - minZ)).ToList(),
            }).ToList();
            foreach (var door in doors)
            {
                foreach (var (x, z) in door.Cells)
                {
                    cells[x, z] = DoorCell(door.Kind);
                }
            }

            var (startX, startZ) = _rooms[0].Variant.Template.PlayerStart
                ?? throw new InvalidOperationException("The start room has no player start.");
            var level = new Level(cells, startX + _rooms[0].OffsetX - minX, startZ + _rooms[0].OffsetZ - minZ);

            return new GeneratedLevel(seed, level, rooms, doors);
        }

        // Joins a room of 'kind' to a random free door slot; slots where nothing fits are given up.
        private bool TryJoinSomewhere(RoomKind kind)
        {
            if (_loops < layout.MaxLoops && (TryCloseLoopWithRoom(kind) || TryCloseLoopWithRoomAndCorridor(kind)))
            {
                return true;
            }

            while (_open.Count > 0)
            {
                var slot = _open[random.Next(_open.Count)];
                if (TryJoin(kind, slot))
                {
                    return true;
                }

                _open.Remove(slot);
            }

            return false;
        }

        // The boss must end up farther from the start than every other room. The antechamber in front of it takes the
        // place the boss room would have had (same slots, same random numbers), so it is farther than every other room, too.
        private bool TryJoinBoss()
        {
            var distances = Distances();
            var farthest = distances.Max();
            var slots = _open.OrderByDescending(slot => distances[slot.Room]).ThenBy(_ => random.Next()).ToList();

            // The antechamber joins a slot (directly or through a corridor) with its entrance, the boss room joins the
            // antechamber's other door slot. If there is no room for both, nothing is placed.
            return TryJoinAtFirst(
                slots,
                (slot, steps) => distances[slot.Room] + steps > farthest,
                corridorFirst: () => random.NextDouble() < layout.CorridorChance,
                (slot, useCorridor) => TryJoin(slot, useCorridor, AntechamberAndBossAt));
        }

        // What can be joined with its entrance on the door cell (x, z): how to place it at a free slot there, or null if
        // nothing fits. 'from' is the room the way comes from; 'corridor' is about to be placed between the two (null if
        // it joins directly).
        private delegate Action<OpenSlot>? JoinAt(int from, int x, int z, RoomSide side, Placement? corridor);

        // Issue #580: the one walk over the slots that the boss room and the treasure rooms share. For each slot in order
        // it tries the direct way and the way through a corridor - the corridor first if 'corridorFirst' says so (one
        // random draw per slot) - wherever 'farEnough' allows a room that many steps (1 directly, 2 through a corridor)
        // beyond the slot's room. The first way that joins ends the walk.
        private bool TryJoinAtFirst(
            List<OpenSlot> slots,
            Func<OpenSlot, int, bool> farEnough,
            Func<bool> corridorFirst,
            Func<OpenSlot, bool, bool> tryJoin)
        {
            foreach (var slot in slots)
            {
                var direct = farEnough(slot, 1);
                var throughCorridor = UsesCorridors && farEnough(slot, 2);

                foreach (var useCorridor in corridorFirst() ? new[] { true, false } : [false, true])
                {
                    if ((useCorridor ? throughCorridor : direct) && tryJoin(slot, useCorridor))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // Issue #580: the one place that joins something at a slot, directly or through a corridor. Through a corridor:
        // the first of up to CorridorsPerSlot fitting corridors (in random order) with an exit behind which 'joinAt'
        // finds a fit; then the corridor is placed, and behind it what fits.
        private bool TryJoin(OpenSlot slot, bool useCorridor, JoinAt joinAt)
        {
            if (!useCorridor)
            {
                if (joinAt(slot.Room, slot.X, slot.Z, slot.Side, corridor: null) is not { } place)
                {
                    return false;
                }

                place(slot);
                return true;
            }

            if (!UsesCorridors)
            {
                return false;
            }

            var corridors = Fitting(RoomKind.Corridor, slot.X, slot.Z, slot.Side)
                .OrderBy(_ => random.Next()).Take(CorridorsPerSlot);
            foreach (var corridor in corridors)
            {
                foreach (var exit in corridor.Slots.Where(exit => (exit.X, exit.Z) != (slot.X, slot.Z)))
                {
                    if (joinAt(slot.Room, exit.X, exit.Z, exit.Side, corridor) is { } place)
                    {
                        var corridorIndex = Place(corridor, slot);
                        place(new OpenSlot(corridorIndex, exit.X, exit.Z, exit.Side));
                        return true;
                    }
                }
            }

            return false;
        }

        // An antechamber with its entrance on (x, z) and a boss room behind it (see AntechamberAndBosses).
        private Action<OpenSlot>? AntechamberAndBossAt(int from, int x, int z, RoomSide side, Placement? corridor) =>
            AntechamberAndBosses(x, z, side, corridor) is { } fit ? entrance => PlaceAntechamberAndBoss(fit, entrance) : null;

        // A room of 'kind' (one of those that fit and do not repeat the concept of the room before, chosen at random once
        // it is placed).
        private JoinAt RoomOf(RoomKind kind) => (from, x, z, side, _) =>
        {
            var rooms = Fitting(kind, x, z, side);
            bool IsNew(Placement room) => !RepeatsConcept(room, from);
            return rooms.Any(IsNew) ? at => { Place(Draw(rooms, IsNew), at); } : null;
        };

        // Issue #1011: true if both rooms have the same concept, so they may not follow each other. Only rooms with a fight
        // have one (RoomTemplateParser), and the boss room never touches a combat room: the antechamber lies between them.
        private bool RepeatsConcept(Placement room, int other) =>
            room.Variant.Template.Concept is { } concept && concept == _rooms[other].Variant.Template.Concept;

        // One of 'choices' at random, and if that one is not allowed one of those that are (there must be one). The second
        // number is drawn only then: see the class comment.
        private T Draw<T>(List<T> choices, Func<T, bool> isAllowed)
        {
            var choice = choices[random.Next(choices.Count)];
            if (isAllowed(choice))
            {
                return choice;
            }

            var allowed = choices.Where(isAllowed).ToList();
            return allowed[random.Next(allowed.Count)];
        }

        // The first antechamber (in the fixed order of its variants - no random number) that fits with its entrance on
        // the door cell (x, z) and leaves room for a boss room at its other door slot, with every boss room that fits
        // there. 'corridor' is about to be placed in front of it: the boss room must not run into it either.
        private (Placement Antechamber, List<Placement> Bosses)? AntechamberAndBosses(int x, int z, RoomSide side, Placement? corridor)
        {
            foreach (var antechamber in Fitting(RoomKind.Antechamber, x, z, side))
            {
                var template = antechamber.Variant.Template;
                if (!Antechamber.IsEntrance(template, antechamber.Slots.Single(door => (door.X, door.Z) == (x, z))))
                {
                    continue;
                }

                var bossDoor = antechamber.Slots.Single(door => !Antechamber.IsEntrance(template, door));
                var bosses = Fitting(RoomKind.Boss, bossDoor.X, bossDoor.Z, bossDoor.Side)
                    .Where(boss => corridor is null || !Overlaps(boss, corridor))
                    .ToList();
                if (bosses.Count > 0)
                {
                    return (antechamber, bosses);
                }
            }

            return null;
        }

        private void PlaceAntechamberAndBoss((Placement Antechamber, List<Placement> Bosses) fit, OpenSlot entrance)
        {
            var antechamber = Place(fit.Antechamber, entrance);
            var bossDoor = _open.Single(open => open.Room == antechamber);
            Place(fit.Bosses[random.Next(fit.Bosses.Count)], bossDoor);
            WidenBossDoor(fit.Antechamber);
        }

        // Issue #566: the boss door fills the two middle cells of the antechamber's short side - its slot (the middle cell
        // nearer the entrance) and the one beside it. It is the door just added, between antechamber and boss room. Every
        // boss room has floor beyond the second cell, too: a room template needs floor beside the floor behind each door
        // slot (RoomTemplateParser - "a door may not sit flush with a side wall").
        private void WidenBossDoor(Placement antechamber)
        {
            var door = _doors[^1];
            var slot = antechamber.Slots.Single(slot => (slot.X, slot.Z) == (door.X, door.Z));
            _doors[^1] = door with { MoreCells = [SecondBossDoorCell(antechamber, slot)] };
        }

        // The other middle cell of the side the boss door slot lies on: one step along that wall towards its middle.
        private static (int X, int Z) SecondBossDoorCell(Placement antechamber, DoorSlot slot)
        {
            var floor = antechamber.Variant.Floor.Select(cell => (X: cell.X + antechamber.OffsetX, Z: cell.Z + antechamber.OffsetZ)).ToList();
            return slot.Side is RoomSide.North or RoomSide.South
                ? (slot.X + Math.Sign(floor.Average(cell => cell.X) - slot.X), slot.Z)
                : (slot.X, slot.Z + Math.Sign(floor.Average(cell => cell.Z) - slot.Z));
        }

        // Like Collides, but between two rooms not placed yet: floor of one on a cell the other claims.
        private static bool Overlaps(Placement a, Placement b)
        {
            var claimedByB = b.Variant.Claimed.Select(cell => (cell.X + b.OffsetX, cell.Z + b.OffsetZ)).ToHashSet();
            return a.Variant.Claimed
                .Select(cell => (X: cell.X + a.OffsetX, Z: cell.Z + a.OffsetZ))
                .Any(cell => claimedByB.Contains(cell) && (a.IsFloorAt(cell.X, cell.Z) || b.IsFloorAt(cell.X, cell.Z)));
        }

        // A secret room lies directly at a combat room (never through a corridor), nearer to the start than the boss;
        // its only way in is a cracked wall.
        private bool TryJoinSecrets()
        {
            if (!catalog.ContainsKey(RoomKind.Secret))
            {
                return true;
            }

            for (var i = 0; i < layout.SecretRooms; i++)
            {
                var distances = Distances();
                var boss = distances[_rooms.FindIndex(room => room.Variant.Kind == RoomKind.Boss)];
                var slots = _open
                    .Where(slot => _rooms[slot.Room].Variant.Kind == RoomKind.Combat && distances[slot.Room] + 1 < boss)
                    .OrderBy(_ => random.Next())
                    .ToList();
                if (!slots.Any(slot => TryJoin(RoomKind.Secret, slot, useCorridor: false)))
                {
                    return false;
                }

                SetEntranceOfLastRoom(DoorKind.Cracked);
            }

            return true;
        }

        // The only door of the room placed last - the one leading into it - becomes of 'kind' (a secret room's cracked
        // wall, a treasure room's iron door).
        private void SetEntranceOfLastRoom(DoorKind kind)
        {
            var entrance = _doors.FindIndex(door => door.RoomB == _rooms.Count - 1);
            _doors[entrance] = _doors[entrance] with { Kind = kind };
        }

        // Treasure rooms come after the boss: they must stay nearer to the start than the boss room.
        private bool TryJoinTreasures()
        {
            if (!catalog.ContainsKey(RoomKind.Treasure))
            {
                return true;
            }

            for (var i = 0; i < layout.TreasureRooms; i++)
            {
                if (!TryJoinTreasure())
                {
                    return false;
                }
            }

            return true;
        }

        // A dead end at a free slot of any room but the start room, closer to the start than the boss room.
        private bool TryJoinTreasure()
        {
            var distances = Distances();
            var boss = distances[_rooms.FindIndex(room => room.Variant.Kind == RoomKind.Boss)];
            var slots = _open.Where(slot => slot.Room != 0).OrderBy(_ => random.Next()).ToList();

            // With corridors always (chance 1) a treasure room is never joined through a shared wall. Unlike the boss
            // room, a treasure room draws "corridor first" only when corridors are used at all.
            var joined = TryJoinAtFirst(
                slots,
                (slot, steps) => distances[slot.Room] + steps < boss && (steps == 2 || layout.CorridorChance < 1f),
                corridorFirst: () => UsesCorridors && random.NextDouble() < layout.CorridorChance,
                (slot, useCorridor) => TryJoin(RoomKind.Treasure, slot, useCorridor));
            if (joined)
            {
                SetEntranceOfLastRoom(DoorKind.Iron);
            }

            return joined;
        }

        /// <summary>
        /// One roll per iron door of a finished layout: with <see cref="LayoutBalance.TreasureDoorLockedChance"/> it gets
        /// a padlock. The rolls come from <paramref name="locks"/>, not from the generator's numbers, so the chance never
        /// moves a room.
        /// </summary>
        public void LockTreasureDoors(Random locks)
        {
            for (var index = 0; index < _doors.Count; index++)
            {
                if (_doors[index].Kind == DoorKind.Iron && locks.NextDouble() < layout.TreasureDoorLockedChance)
                {
                    _doors[index] = _doors[index] with { Kind = DoorKind.Locked };
                }
            }
        }

        private bool TryJoin(RoomKind kind, OpenSlot slot)
        {
            var corridorFirst = UsesCorridors && random.NextDouble() < layout.CorridorChance;
            return corridorFirst
                ? TryJoin(kind, slot, useCorridor: true) || TryJoin(kind, slot, useCorridor: false)
                : TryJoin(kind, slot, useCorridor: false) || (UsesCorridors && TryJoin(kind, slot, useCorridor: true));
        }

        private bool TryJoin(RoomKind kind, OpenSlot slot, bool useCorridor) => TryJoin(slot, useCorridor, RoomOf(kind));

        // A room that fits at one free door slot and with another of its door slots meets a second free slot.
        private bool TryCloseLoopWithRoom(RoomKind kind)
        {
            var closingLoops = _open
                .SelectMany(slot => Fitting(kind, slot.X, slot.Z, slot.Side)
                    .Where(room => LoopSlots(room, (slot.X, slot.Z)).Any(other => other.Room != slot.Room))
                    .Select(room => (Room: room, Slot: slot)))
                .ToList();

            // New to the room it is entered from and to one it closes the loop with; to any further one the wall stays (Place).
            bool IsNew((Placement Room, OpenSlot Slot) way) => !RepeatsConcept(way.Room, way.Slot.Room)
                && LoopSlots(way.Room, (way.Slot.X, way.Slot.Z))
                    .Any(other => other.Room != way.Slot.Room && !RepeatsConcept(way.Room, other.Room));
            if (!closingLoops.Any(IsNew))
            {
                return false;
            }

            var (placement, entrance) = Draw(closingLoops, IsNew);
            Place(placement, entrance);
            return true;
        }

        // A room joined directly to one free door slot, and a corridor from a second free slot (of another room)
        // to one of the new room's other door slots.
        private bool TryCloseLoopWithRoomAndCorridor(RoomKind kind)
        {
            if (!UsesCorridors)
            {
                return false;
            }

            var options = new List<(Placement Room, OpenSlot Entrance, Placement Corridor, OpenSlot Start)>();
            foreach (var entrance in _open)
            {
                foreach (var room in Fitting(kind, entrance.X, entrance.Z, entrance.Side))
                {
                    foreach (var end in room.Slots.Where(door => (door.X, door.Z) != (entrance.X, entrance.Z)))
                    {
                        foreach (var start in _open.Where(start => start.Room != entrance.Room
                                     && Math.Abs(start.X - end.X) + Math.Abs(start.Z - end.Z) <= MaxCorridorSpan))
                        {
                            foreach (var corridor in CorridorsBetween(start, end))
                            {
                                if (!Collides(corridor))
                                {
                                    options.Add((room, entrance, corridor, start));
                                }
                            }
                        }
                    }
                }
            }

            bool IsNew((Placement Room, OpenSlot Entrance, Placement Corridor, OpenSlot Start) way) =>
                !RepeatsConcept(way.Room, way.Entrance.Room) && !RepeatsConcept(way.Room, way.Start.Room);
            if (!options.Any(IsNew))
            {
                return false;
            }

            var (chosenRoom, chosenEntrance, chosenCorridor, chosenStart) = Draw(options, IsNew);
            var roomIndex = Place(chosenRoom, chosenEntrance);
            var corridorIndex = Place(chosenCorridor, chosenStart);
            var roomEnd = _open.First(open => open.Room == roomIndex
                && chosenCorridor.Slots.Any(door => (door.X, door.Z) == (open.X, open.Z)));
            AddDoor(roomEnd, corridorIndex);
            _loops++;
            return true;
        }

        // Corridor placements with one door slot on 'start' and another on 'end', both facing the right way.
        private IEnumerable<Placement> CorridorsBetween(OpenSlot start, DoorSlot end)
        {
            foreach (var variant in catalog[RoomKind.Corridor])
            {
                foreach (var first in variant.DoorsBySide[(int)Opposite(start.Side)])
                {
                    var offsetX = start.X - first.X;
                    var offsetZ = start.Z - first.Z;
                    if (HasDoor(variant, end.X - offsetX, end.Z - offsetZ, Opposite(end.Side)))
                    {
                        yield return new Placement(variant, offsetX, offsetZ);
                    }
                }
            }
        }

        // True if the template of 'variant' has a door slot on its cell (x, z) facing 'side'.
        private static bool HasDoor(Variant variant, int x, int z, RoomSide side)
        {
            foreach (var door in variant.DoorsBySide[(int)side])
            {
                if (door.X == x && door.Z == z)
                {
                    return true;
                }
            }

            return false;
        }

        // A corridor whose two ends meet free door slots of two different rooms.
        private bool TryCloseLoopWithCorridor()
        {
            if (!UsesCorridors)
            {
                return false;
            }

            foreach (var slot in _open.OrderBy(_ => random.Next()).ToList())
            {
                foreach (var corridor in Fitting(RoomKind.Corridor, slot.X, slot.Z, slot.Side))
                {
                    foreach (var exit in corridor.Slots.Where(exit => (exit.X, exit.Z) != (slot.X, slot.Z)))
                    {
                        var other = _open.FirstOrDefault(open =>
                            open.X == exit.X && open.Z == exit.Z && open.Side == Opposite(exit.Side)
                            && open.Room != slot.Room && !AreLinked(open.Room, slot.Room)
                            && !RepeatsConcept(_rooms[open.Room], slot.Room));
                        if (other is not null)
                        {
                            var corridorIndex = Place(corridor, slot);
                            AddDoor(other, corridorIndex);
                            _loops++;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        // Every place where a variant of 'kind' fits with one of its door slots on the door cell (x, z).
        private List<Placement> Fitting(RoomKind kind, int x, int z, RoomSide side)
        {
            var result = new List<Placement>();
            foreach (var variant in catalog[kind])
            {
                foreach (var entrance in variant.DoorsBySide[(int)Opposite(side)])
                {
                    var placement = new Placement(variant, x - entrance.X, z - entrance.Z);
                    if (!Collides(placement))
                    {
                        result.Add(placement);
                    }
                }
            }

            return result;
        }

        // Free door slots of other rooms that lie on a door slot of 'placement' (not its entrance), facing it.
        private IEnumerable<OpenSlot> LoopSlots(Placement placement, (int X, int Z) entrance)
        {
            if (placement.Variant.Kind == RoomKind.Corridor)
            {
                return [];
            }

            return placement.Slots
                .Where(door => (door.X, door.Z) != entrance)
                .SelectMany(door => _open.Where(open =>
                    open.X == door.X && open.Z == door.Z && open.Side == Opposite(door.Side)));
        }

        // Two rooms that are about to be joined at a door slot (a corridor and the room behind it) need not be
        // checked against each other: every template has walls all round, so they lie on the two sides of the
        // door's wall line and only meet there - wall on wall.
        private bool Collides(Placement placement)
        {
            foreach (var (cellX, cellZ, floor) in placement.Variant.Claimed)
            {
                var x = cellX + placement.OffsetX;
                var z = cellZ + placement.OffsetZ;

                // Sharing a wall is fine; floor on a cell another room claims is not.
                if (_claimed.TryGetValue(CellKey(x, z), out var other) && (floor || other.Floor))
                {
                    return true;
                }
            }

            return false;
        }

        // Puts the room into the level, joined through 'entrance' (null for the start room). Returns its index.
        private int Place(Placement placement, OpenSlot? entrance)
        {
            var index = _rooms.Count;
            var entranceCell = entrance is null ? (int.MinValue, int.MinValue) : (entrance.X, entrance.Z);
            var loopSlots = LoopSlots(placement, entranceCell).ToList();
            _rooms.Add(placement);

            foreach (var (cellX, cellZ, floor) in placement.Variant.Claimed)
            {
                _claimed.TryAdd(CellKey(cellX + placement.OffsetX, cellZ + placement.OffsetZ), (index, floor));
            }

            if (entrance is not null)
            {
                AddDoor(entrance, index);
            }

            var kind = placement.Variant.Kind;
            foreach (var door in placement.Slots)
            {
                if (entrance is not null && (door.X, door.Z) == (entrance.X, entrance.Z))
                {
                    continue;
                }

                var loop = loopSlots.FirstOrDefault(open => (open.X, open.Z) == (door.X, door.Z));
                if (loop is not null && _loops < layout.MaxLoops && !AreLinked(loop.Room, index) && !RepeatsConcept(placement, loop.Room))
                {
                    AddDoor(loop, index);
                    _loops++;
                }
                else if (kind != RoomKind.Corridor)
                {
                    _open.Add(new OpenSlot(index, door.X, door.Z, door.Side));
                }
            }

            return index;
        }

        private void AddDoor(OpenSlot from, int toRoom)
        {
            _open.Remove(from);
            var kind = _rooms[from.Room].Variant.Kind == RoomKind.Boss || _rooms[toRoom].Variant.Kind == RoomKind.Boss
                ? DoorKind.Boss
                : DoorKind.Normal;
            _doors.Add(new LevelDoor(from.X, from.Z, from.Room, toRoom, from.Side, kind));

            // The start room has one way out: once its first door is set, its other door slots stay wall.
            if (_rooms[from.Room].Variant.Kind == RoomKind.Start || _rooms[toRoom].Variant.Kind == RoomKind.Start)
            {
                _open.RemoveAll(slot => _rooms[slot.Room].Variant.Kind == RoomKind.Start);
            }
        }

        // True if two rooms share a door or are both joined to the same corridor.
        private bool AreLinked(int a, int b)
        {
            var nearA = Neighbours(a);
            var nearB = Neighbours(b);
            return nearA.Contains(b)
                || nearA.Any(room => _rooms[room].Variant.Kind == RoomKind.Corridor && nearB.Contains(room));
        }

        private List<int> Neighbours(int room) => _doors
            .Where(door => door.Joins(room))
            .Select(door => door.Beyond(room))
            .ToList();

        // Shortest number of doors from the start room to every room (breadth-first search).
        private int[] Distances()
        {
            var distances = Enumerable.Repeat(int.MaxValue, _rooms.Count).ToArray();
            distances[0] = 0;
            var open = new Queue<int>([0]);
            while (open.TryDequeue(out var room))
            {
                foreach (var door in _doors.Where(door => door.Joins(room)))
                {
                    var other = door.Beyond(room);
                    if (distances[other] == int.MaxValue)
                    {
                        distances[other] = distances[room] + 1;
                        open.Enqueue(other);
                    }
                }
            }

            return distances;
        }
    }
}
