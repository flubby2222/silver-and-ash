using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

public class SurfaceVariantsTests
{
    private const int ManySeeds = 200;

    private static readonly IReadOnlyList<RoomTemplate> Rooms = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly LayoutBalance Layout = Balance.Default.Layout;

    private static readonly Lazy<GeneratedLevel[]> ManyLevels =
        new(() => Enumerable.Range(0, ManySeeds).Select(seed => LevelGenerator.Generate(Rooms, seed, Layout)).ToArray());

    // The levels as a run builds them for the well: Sirius' Relief placed with the balancing values of the game.
    // Since issue #1571 the generator puts it into treasure rooms only, so the same levels follow once more with a well
    // set into the start room by hand (as the test course sets its well): the rule "the room of the well may have the
    // rich ceilings" holds for any kind of room.
    private static readonly Lazy<GeneratedLevel[]> ManyLevelsWithWell =
        new(() => ManyLevels.Value.Select(level => WellPlacement.Place(level, Balance.Default.Well))
            .Concat(ManyLevels.Value.Select(WithWellInTheStartRoom))
            .ToArray());

    private static GeneratedLevel WithWellInTheStartRoom(GeneratedLevel level)
    {
        var start = level.Rooms.First(room => room.Kind == RoomKind.Start);
        var (x, z) = start.FloorCells[0];
        return level with { Well = new WellPlan(x, z, start.Index) };
    }

    [Fact]
    public void The_same_seed_gives_the_same_choice()
    {
        var first = SurfaceVariants.For(LevelGenerator.Generate(Rooms, 77, Layout));
        var second = SurfaceVariants.For(LevelGenerator.Generate(Rooms, 77, Layout));

        Assert.Equal(first.Rooms, second.Rooms);
    }

    [Fact]
    public void Different_seeds_give_different_choices()
    {
        var choices = ManyLevels.Value.Select(level => string.Join(";", SurfaceVariants.For(level).Rooms)).Distinct().Count();

        Assert.True(choices > ManySeeds * 9 / 10, $"Only {choices} different choices from {ManySeeds} seeds.");
    }

    [Fact]
    public void Rooms_of_one_level_do_not_all_look_the_same()
    {
        // With five or more rooms, three variants and three kinds of surface, a level where every room looks the same
        // would mean the room number does not take part in the choice.
        var levels = ManyLevels.Value.Where(level => level.Rooms.Count(room => room.Kind != RoomKind.Corridor) >= 5).ToList();
        Assert.NotEmpty(levels);
        Assert.All(levels, level =>
        {
            var looks = SurfaceVariants.For(level);
            var distinct = level.Rooms.Where(room => room.Kind != RoomKind.Corridor).Select(room => looks.Rooms[room.Index]).Distinct().Count();
            Assert.True(distinct > 1, $"Seed {level.Seed}: every room looks the same.");
        });
    }

    [Theory]
    [InlineData(SurfaceKind.Wall)]
    [InlineData(SurfaceKind.Floor)]
    [InlineData(SurfaceKind.Ceiling)]
    public void Every_variant_of_every_surface_turns_up_and_none_is_rare(SurfaceKind kind)
    {
        // The rooms that may show every variant of the surface: treasure rooms for ceilings (D and F are for special
        // rooms), treasure, secret and start rooms for floors (C is cobbles). Walls: every room.
        // Only rolled looks can be spread evenly: a room whose fittings file names its look (issue #1585, Gorm's hall: always
        // ceiling D) rolls none. Treasure rooms roll all six ceilings still.
        var counts = ManyLevels.Value
            .SelectMany(level => level.Rooms.Where(room => MayShowEveryVariant(room.Kind, kind) && room.Fittings is not { Looks.Count: > 0 })
                .Select(room => SurfaceVariants.For(level).Rooms[room.Index].For(kind)))
            .GroupBy(variant => variant)
            .ToDictionary(group => group.Key, group => group.Count());
        var total = counts.Values.Sum();
        var variants = SurfaceVariants.VariantsOf(kind);

        Assert.All(variants, variant =>
            Assert.True(counts.GetValueOrDefault(variant) * variants.Count * 5 > total * 3, $"{kind} {variant}: {counts.GetValueOrDefault(variant)} of {total}."));
        Assert.Equal(variants.Order(), counts.Keys.Order());
    }

    private static bool MayShowEveryVariant(RoomKind room, SurfaceKind kind) => kind switch
    {
        SurfaceKind.Floor => SurfaceVariants.AllowsCobbles(room),
        SurfaceKind.Ceiling => room is RoomKind.Boss or RoomKind.Treasure,
        _ => room != RoomKind.Corridor,
    };

    [Fact]
    public void Cobbles_lie_only_in_start_treasure_and_secret_rooms()
    {
        var kindsWithCobbles = new HashSet<RoomKind>();
        foreach (var level in ManyLevels.Value)
        {
            var looks = SurfaceVariants.For(level);
            foreach (var room in level.Rooms.Where(room => looks.Rooms[room.Index].Floor == TextureVariant.C))
            {
                kindsWithCobbles.Add(room.Kind);
            }
        }

        Assert.Equal(new[] { RoomKind.Start, RoomKind.Treasure, RoomKind.Secret }.Order(), kindsWithCobbles.Order());
    }

    [Fact]
    public void Combat_boss_and_corridor_floors_still_show_both_other_variants()
    {
        var floors = ManyLevels.Value
            .SelectMany(level => level.Rooms.Where(room => room.Kind is RoomKind.Combat or RoomKind.Boss or RoomKind.Corridor)
                .Select(room => SurfaceVariants.For(level).Rooms[room.Index].Floor))
            .Distinct()
            .Order();

        Assert.Equal([TextureVariant.A, TextureVariant.B, TextureVariant.D, TextureVariant.E], floors);
    }

    [Fact]
    public void A_corridor_looks_like_the_room_it_begins_at_except_for_cobbles()
    {
        var corridors = 0;
        foreach (var level in ManyLevels.Value)
        {
            var looks = SurfaceVariants.For(level);
            foreach (var corridor in level.Rooms.Where(room => room.Kind == RoomKind.Corridor))
            {
                // The generator joins a corridor first to the room it was placed from.
                var first = level.Doors.First(door => door.RoomA == corridor.Index || door.RoomB == corridor.Index);
                var origin = first.RoomA == corridor.Index ? first.RoomB : first.RoomA;
                var room = looks.Rooms[origin];
                var own = looks.Rooms[corridor.Index];

                Assert.Equal(room.Wall, own.Wall);
                Assert.Equal(room.Ceiling, own.Ceiling);
                if (room.Floor != TextureVariant.C)
                {
                    Assert.Equal(room.Floor, own.Floor);
                }

                corridors++;
            }
        }

        Assert.True(corridors > ManySeeds, $"Only {corridors} corridors in {ManySeeds} levels.");
    }

    [Fact]
    public void All_surfaces_of_one_room_show_its_choice_and_door_cells_the_inner_room()
    {
        var level = ManyLevels.Value[3];
        var looks = SurfaceVariants.For(level);

        foreach (var room in level.Rooms)
        {
            Assert.All(room.FloorCells, cell => Assert.All(Enum.GetValues<SurfaceKind>(), kind =>
                Assert.Equal((LookOfPart(room, cell) ?? looks.Rooms[room.Index]).For(kind), looks.At(cell.X, cell.Z, kind))));
        }

        Assert.All(level.Doors, door => Assert.All(Enum.GetValues<SurfaceKind>(), kind =>
            Assert.Equal(looks.Rooms[door.RoomA].For(kind), looks.At(door.X, door.Z, kind))));
    }

    // Rule of issue #1585, section "Neue Regel: eigener Look für Teile eines Raums": the fittings file of a template may name
    // a look of its own for a rectangle of cells; every other cell, and every room without such a line, shows the look of
    // its room. Taken from the data of the template, not from the looks of the level; that the rectangle turns and mirrors
    // with the room is measured against cells written down by hand in RoomFittingsPlacementTests.
    private static RoomLook? LookOfPart(PlacedRoom room, (int X, int Z) cell)
    {
        var (column, row) = (cell.X - room.X, cell.Z - room.Z);
        RoomLook? look = null;
        foreach (var line in room.Fittings?.Looks ?? [])
        {
            if (line is { From: { } first, To: { } last } && column >= first.X && column <= last.X && row >= first.Z && row <= last.Z)
            {
                look = line.Look;
            }
        }

        return look;
    }

    [Fact]
    public void Every_face_of_a_generated_level_takes_the_variant_of_its_own_room()
    {
        // Walls between two rooms belong to the room they face; so do floors and ceilings to the room they lie in.
        var level = ManyLevels.Value[5];
        var looks = SurfaceVariants.For(level);
        var roomOf = level.Rooms.SelectMany(room => room.FloorCells.Select(cell => (cell, room.Index)))
            .Concat(level.Doors.SelectMany(door => door.Cells.Select(cell => (cell, door.RoomA))))
            .GroupBy(pair => pair.Item1)
            .ToDictionary(group => group.Key, group => group.First().Item2);

        Assert.All(LevelGeometry.Build(level.Level), face =>
        {
            var cell = LevelGeometry.CellOf(face);
            Assert.True(roomOf.ContainsKey(cell), $"Face {face} belongs to cell {cell}, which is in no room.");
            // For parts of a room with a look of their own see LookOfPart (rule of issue #1585); a door cell has none.
            var room = level.Rooms[roomOf[cell]];
            var part = room.FloorCells.Contains(cell) ? LookOfPart(room, cell) : null;
            Assert.Equal((part ?? looks.Rooms[room.Index]).For(face.Kind), looks.At(cell.X, cell.Z, face.Kind));
        });
    }

    [Fact]
    public void Cells_of_no_room_and_hand_made_levels_show_variant_a()
    {
        var looks = SurfaceVariants.For(ManyLevels.Value[0]);

        Assert.All(Enum.GetValues<SurfaceKind>(), kind =>
        {
            Assert.Equal(TextureVariant.A, looks.At(-5, -5, kind));
            Assert.Equal(TextureVariant.A, SurfaceVariants.Plain.At(1, 1, kind));
        });
    }

    [Fact]
    public void The_choice_does_not_shift_the_level_a_seed_gives()
    {
        // The variants come from the seed alone, not from the generator's random numbers: building the level, then
        // the variants, then the level again gives the same level - and a run of level 0 gets the same rooms as the
        // generator alone.
        var before = LevelGenerator.Generate(Rooms, 4711, Layout);
        _ = SurfaceVariants.For(before);
        var after = LevelGenerator.Generate(Rooms, 4711, Layout);

        Assert.Equal(Describe(before), Describe(after));

        var run = new LevelZero(Rooms).NewRun(4711, Balance.Default);
        Assert.Equal(SurfaceVariants.For(before).Rooms, run.Surfaces.Rooms);
    }

    [Fact]
    public void A_restarted_run_keeps_its_look()
    {
        var run = new LevelZero(Rooms).NewRun(12, Balance.Default);

        Assert.Same(run.Surfaces, run.Restarted().Surfaces);
    }

    [Fact]
    public void A_hand_made_world_shows_variant_a()
    {
        var world = new GameWorld(LevelParser.Parse(
            """
            ####
            #P.#
            ####
            """));

        Assert.Same(SurfaceVariants.Plain, world.Surfaces);
    }

    [Fact]
    public void Each_variant_has_its_own_file_in_the_checked_in_list()
    {
        var set = LevelTextureSet.Catacombs;
        Assert.Equal("catacomb_wall.png", set.FileFor(SurfaceKind.Wall, TextureVariant.A));
        Assert.Equal("catacomb_floor_b.png", set.FileFor(SurfaceKind.Floor, TextureVariant.B));
        Assert.Equal("catacomb_ceiling_c.png", set.FileFor(SurfaceKind.Ceiling, TextureVariant.C));
        Assert.Equal("catacomb_wall_d.png", set.FileFor(SurfaceKind.Wall, TextureVariant.D));
        Assert.Equal("catacomb_floor_e.png", set.FileFor(SurfaceKind.Floor, TextureVariant.E));
        Assert.Equal("catacomb_ceiling_f.png", set.FileFor(SurfaceKind.Ceiling, TextureVariant.F));

        var folder = RepositoryFiles.Find("assets/textures");
        var list = ModelChecksums.Parse(File.ReadAllText(Path.Combine(folder, LevelTextureSet.ChecksumFileName)));
        foreach (var layer in Enum.GetValues<LevelLayer>())
        {
            foreach (var kind in Enum.GetValues<SurfaceKind>())
            {
                Assert.All(SurfaceVariants.VariantsOf(kind), variant => Assert.Contains(LevelTextureSet.For(layer).FileFor(kind, variant), list.Names));
            }
        }
    }

    // Written out here on purpose (issue #891), never read from SurfaceVariants: ceilings D and F hang only in boss and
    // treasure rooms (and in the room of the well, see below). Every other kind is named with "never", so a new kind
    // of room has to be decided here too.
    private static readonly IReadOnlyDictionary<RoomKind, bool> SpecialCeilingsAllowed = new Dictionary<RoomKind, bool>
    {
        [RoomKind.Boss] = true,
        [RoomKind.Treasure] = true,
        [RoomKind.Start] = false,
        [RoomKind.Combat] = false,
        [RoomKind.Corridor] = false,
        [RoomKind.Antechamber] = false,
        [RoomKind.Secret] = false,
    };

    // The two rich ceilings, written out (not taken from the code under test).
    private static readonly TextureVariant[] SpecialCeilings = [TextureVariant.D, TextureVariant.F];

    private static bool IsSpecialCeiling(TextureVariant variant) => SpecialCeilings.Contains(variant);

    [Fact]
    public void The_table_of_special_ceilings_in_the_test_names_every_kind_of_room()
    {
        Assert.Equal(Enum.GetValues<RoomKind>().Order(), SpecialCeilingsAllowed.Keys.Order());
    }

    [Fact]
    public void Ceilings_d_and_f_hang_only_in_boss_treasure_and_well_rooms()
    {
        var withSpecial = new Dictionary<RoomKind, int>();
        var roomsOfKind = new Dictionary<RoomKind, int>();
        var treasureWithoutWellWithSpecial = 0;
        var wellRoomsWithSpecial = 0;
        var wellRoomsOfOtherKindWithSpecial = 0;
        foreach (var level in ManyLevelsWithWell.Value)
        {
            var looks = SurfaceVariants.For(level);
            foreach (var room in level.Rooms)
            {
                var isWell = level.Well?.Room == room.Index;
                var special = IsSpecialCeiling(looks.Rooms[room.Index].Ceiling);
                if (!isWell)
                {
                    roomsOfKind[room.Kind] = roomsOfKind.GetValueOrDefault(room.Kind) + 1;
                    withSpecial[room.Kind] = withSpecial.GetValueOrDefault(room.Kind) + (special ? 1 : 0);
                }

                Assert.True(!special || SpecialCeilingsAllowed[room.Kind] || isWell,
                    $"Seed {level.Seed}: a {room.Kind} room (number {room.Index}) has ceiling {looks.Rooms[room.Index].Ceiling}.");
                if (special && isWell)
                {
                    wellRoomsWithSpecial++;
                    wellRoomsOfOtherKindWithSpecial += SpecialCeilingsAllowed[room.Kind] ? 0 : 1;
                }

                treasureWithoutWellWithSpecial += special && !isWell && room.Kind == RoomKind.Treasure ? 1 : 0;
            }
        }

        // The counter-test: the rule is what holds them back. The rooms of the table that say "never" exist in the
        // levels (and show no D or F), the rooms that say "yes" really do get them - treasure rooms without the well
        // too (the well often stands in one), and the well rooms that are neither boss nor treasure rooms.
        foreach (var (kind, allowed) in SpecialCeilingsAllowed)
        {
            Assert.True(roomsOfKind.GetValueOrDefault(kind) > 0, $"No {kind} room without the well in {ManySeeds} levels - the test would prove nothing.");
            if (allowed)
            {
                Assert.True(withSpecial.GetValueOrDefault(kind) > 0, $"No {kind} room without the well ever got ceiling D or F.");
            }
            else
            {
                Assert.Equal(0, withSpecial.GetValueOrDefault(kind));
            }
        }

        Assert.True(treasureWithoutWellWithSpecial > 0, "No treasure room without the well ever got ceiling D or F.");
        Assert.True(wellRoomsWithSpecial > 0, "No room of the well ever got ceiling D or F.");
        Assert.True(wellRoomsOfOtherKindWithSpecial > 0, "No room of the well that is neither boss nor treasure room ever got ceiling D or F.");
    }

    [Fact]
    public void Corridors_never_get_a_special_ceiling_even_when_their_room_has_one()
    {
        var corridorsOfSpecialRooms = 0;
        foreach (var level in ManyLevelsWithWell.Value)
        {
            var looks = SurfaceVariants.For(level);
            foreach (var corridor in level.Rooms.Where(room => room.Kind == RoomKind.Corridor))
            {
                Assert.False(IsSpecialCeiling(looks.Rooms[corridor.Index].Ceiling), $"Seed {level.Seed}: corridor {corridor.Index}.");
                var first = level.Doors.First(door => door.RoomA == corridor.Index || door.RoomB == corridor.Index);
                var origin = first.RoomA == corridor.Index ? first.RoomB : first.RoomA;
                corridorsOfSpecialRooms += IsSpecialCeiling(looks.Rooms[origin].Ceiling) ? 1 : 0;
            }
        }

        Assert.True(corridorsOfSpecialRooms > 0, "No corridor began at a room with a special ceiling - the test would prove nothing.");
    }

    [Fact]
    public void The_same_seed_gives_the_same_distribution_of_variants()
    {
        static string Tally(IEnumerable<GeneratedLevel> levels) => string.Join(
            ",",
            levels.SelectMany(level => SurfaceVariants.For(level).Rooms.SelectMany(look => new[] { look.Wall, look.Floor, look.Ceiling }))
                .GroupBy(variant => variant).OrderBy(group => group.Key).Select(group => $"{group.Key}={group.Count()}"));

        var first = Tally(Enumerable.Range(0, 60).Select(seed => LevelGenerator.Generate(Rooms, seed, Layout)));
        var second = Tally(Enumerable.Range(0, 60).Select(seed => LevelGenerator.Generate(Rooms, seed, Layout)));

        Assert.Equal(first, second);
        Assert.Contains("D=", first);
    }

    [Fact]
    public void Walls_d_and_floors_d_and_e_turn_up_in_ordinary_rooms()
    {
        var combat = ManyLevels.Value.SelectMany(level => level.Rooms.Where(room => room.Kind == RoomKind.Combat)
            .Select(room => SurfaceVariants.For(level).Rooms[room.Index])).ToList();

        Assert.Contains(combat, look => look.Wall == TextureVariant.D);
        Assert.Contains(combat, look => look.Floor == TextureVariant.D);
        Assert.Contains(combat, look => look.Floor == TextureVariant.E);
        Assert.Contains(combat, look => look.Ceiling == TextureVariant.E);
        Assert.DoesNotContain(combat, look => IsSpecialCeiling(look.Ceiling));
    }

    private static string Describe(GeneratedLevel generated) =>
        string.Join("|", generated.Rooms.Select(room => $"{room.Kind}:{room.TemplateName}@{room.X},{room.Z}"))
        + "/" + string.Join("|", generated.Doors.Select(door => $"{door.X},{door.Z}:{door.RoomA}-{door.RoomB}"));
}
