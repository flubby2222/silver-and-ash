using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>Where Sirius' Relief stands (issue #438): at most one per level, in a quiet room, from the seed.</summary>
public class WellPlacementTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static readonly WellBalance Standard = Balance.Default.Well;

    // As the game builds its levels (LevelZero.Build), the well last. Built once: generating is the slow part.
    private static readonly Lazy<GeneratedLevel[]> Levels = new(() => Enumerable.Range(0, 150)
        .Select(seed => new LevelZero(Templates).Build(seed, Balance.Default))
        .ToArray());

    [Fact]
    public void With_the_standard_values_nearly_every_level_has_its_well()
    {
        // levelChance is 1 for now: a level goes without only if no room it may stand in has a free block of 3 x 3 cells.
        Assert.All(Levels.Value, level => Assert.Equal(WellPlacement.Candidates(level, Standard).Count > 0, level.Well is not null));

        // Since issue #1571 the start room is out, and about one level in five goes without (185 of the seeds 0..999).
        var withWell = Levels.Value.Count(level => level.Well is not null);

        Assert.True(withWell >= Levels.Value.Length * 0.75, $"Only {withWell} of {Levels.Value.Length} levels have a well.");
    }

    [Fact]
    public void No_level_puts_its_well_into_the_start_room()
    {
        // Issue #1571, from the playtest of 0.14.0: "the well should not spawn in the start room".
        var levels = TeleporterSpotsTests.Levels.Value;
        Assert.True(levels.Length >= 200);

        foreach (var level in levels.Where(level => level.Well is not null))
        {
            Assert.True(level.Rooms[level.Well!.Room].Kind != RoomKind.Start, $"Seed {level.Seed}: the well stands in the start room.");
        }

        // Every place a well may get, not only the one the roll picked.
        foreach (var level in levels)
        {
            Assert.DoesNotContain(WellPlacement.Candidates(level, Standard), cell => level.Rooms[cell.Room].Kind == RoomKind.Start);
        }
    }

    [Fact]
    public void With_room_for_it_only_in_the_start_room_the_level_has_no_well()
    {
        var roomy = 0;
        foreach (var level in Levels.Value.Take(20))
        {
            var onlyStartQuiet = level with
            {
                Rooms = level.Rooms.Select(room => room.Kind == RoomKind.Start ? room : room with { Kind = RoomKind.Combat }).ToList(),
            };

            Assert.Null(WellPlacement.Place(onlyStartQuiet, Standard).Well);

            // Not empty: called a treasure room, the same start room would have a place for the well.
            var renamed = onlyStartQuiet with
            {
                Rooms = onlyStartQuiet.Rooms.Select(room => room.Kind == RoomKind.Start ? room with { Kind = RoomKind.Treasure } : room).ToList(),
            };
            roomy += WellPlacement.Candidates(renamed, Standard).Count > 0 ? 1 : 0;
        }

        Assert.True(roomy >= 10, $"Only {roomy} of 20 start rooms have room for a well - the test would prove nothing.");
    }

    [Fact]
    public void In_two_hundred_levels_the_well_and_the_teleporters_never_stand_in_each_others_way()
    {
        // Issues #979 and #1571: the start teleporter stands in a corner of the start room, the well in another room, and
        // the midway teleporter comes last and keeps clear of the well.
        var withWell = 0;
        var cornered = 0;
        foreach (var level in TeleporterSpotsTests.Levels.Value)
        {
            var start = level.Teleporters!.Single(teleporter => teleporter.Site == TeleporterSite.Start);
            cornered += start.Facing != default ? 1 : 0;
            if (level.Well is not { } well)
            {
                continue;
            }

            withWell++;
            Assert.True(level.Rooms[well.Room].Kind != RoomKind.Start, $"Seed {level.Seed}: the well stands in the start room.");
            Assert.All(level.Teleporters!, teleporter => Assert.True(
                Math.Max(Math.Abs(teleporter.X - well.X), Math.Abs(teleporter.Z - well.Z)) >= 2,
                $"Seed {level.Seed}: well at ({well.X}, {well.Z}), {teleporter.Site} teleporter at ({teleporter.X}, {teleporter.Z})."));
        }

        // Not empty: the case is the start teleporter in its corner in levels that have a well.
        Assert.True(withWell >= 140, $"Only {withWell} of 200 levels have a well.");
        Assert.True(cornered >= 180, $"Only {cornered} of 200 start teleporters stand in a corner.");
    }

    [Fact]
    public void The_well_stands_in_a_quiet_room_amid_eight_floor_cells_of_it_away_from_chests_and_the_start()
    {
        foreach (var level in Levels.Value.Where(level => level.Well is not null))
        {
            var well = level.Well!;
            var room = level.Rooms[well.Room];
            Assert.DoesNotContain(room.Kind, new[] { RoomKind.Combat, RoomKind.Boss });

            for (var dz = -1; dz <= 1; dz++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    var cell = (well.X + dx, well.Z + dz);
                    Assert.Contains(cell, room.FloorCells);
                    Assert.False(level.Level[cell.Item1, cell.Item2].IsSolid);
                    Assert.DoesNotContain(level.Chests!, chest => (chest.X, chest.Z) == cell);
                    Assert.NotEqual((level.Level.PlayerStartX, level.Level.PlayerStartZ), cell);
                    Assert.DoesNotContain(cell, room.ChestSlots ?? []);
                }
            }
        }
    }

    [Fact]
    public void The_well_keeps_its_block_of_three_by_three_cells_clear_of_every_teleporter()
    {
        // The well stands on no teleporter and does not reach into one. The start and boss-gate teleporters (issue #436)
        // are there before it; the midway one (issue #979) comes after it and keeps clear of it.
        var sharingARoom = 0;
        foreach (var level in Levels.Value.Where(level => level.Well is not null))
        {
            var well = level.Well!;
            Assert.NotEmpty(level.Teleporters!);
            foreach (var teleporter in level.Teleporters!)
            {
                Assert.True(
                    Math.Max(Math.Abs(teleporter.X - well.X), Math.Abs(teleporter.Z - well.Z)) >= 2,
                    $"Seed {level.Seed}: well at ({well.X}, {well.Z}), teleporter at ({teleporter.X}, {teleporter.Z}).");
                sharingARoom += teleporter.Room == well.Room ? 1 : 0;
            }

            // No teleporter that is there before the well stands in a room the well may take, so one is set next to the
            // well by hand: no cell that reaches it stays a candidate.
            var added = new TeleporterPlan(well.X + 1, well.Z, well.Room, TeleporterSite.Start);
            var crowded = level with { Teleporters = [.. level.Teleporters!, added] };
            Assert.DoesNotContain(
                WellPlacement.Candidates(crowded, Standard), cell => Math.Max(Math.Abs(cell.X - added.X), Math.Abs(cell.Z - added.Z)) < 2);
        }

        // Since issue #1809 the midway teleporter stands in a combat room on the way, where no well ever is: it meets the well
        // only when no such room has a place. So it is sent into the room of the well by filling every other one.
        foreach (var level in Levels.Value.Where(level => level.Well is not null))
        {
            var well = level.Well!;
            var forced = level with
            {
                Rooms = level.Rooms.Select(room => room.Index == well.Room ? room : room with { ChestSlots = room.FloorCells }).ToList(),
                Teleporters = level.Teleporters!.Where(teleporter => teleporter.Site != TeleporterSite.Midway).ToList(),
            };

            var midway = TeleporterPlacement.PlaceMidway(forced).Teleporters!.SingleOrDefault(plan => plan.Site == TeleporterSite.Midway);
            if (midway is not null)
            {
                sharingARoom++;
                Assert.True(
                    Math.Max(Math.Abs(midway.X - well.X), Math.Abs(midway.Z - well.Z)) >= 2,
                    $"Seed {level.Seed}: well at ({well.X}, {well.Z}), midway teleporter at ({midway.X}, {midway.Z}).");
            }
        }

        // Not empty: in enough levels the teleporter can stand in the room of the well at all.
        Assert.True(sharingARoom >= 10, $"Only {sharingARoom} levels have well and teleporter in one room.");
    }

    [Fact]
    public void The_well_keeps_its_block_of_three_by_three_cells_clear_of_every_place_of_a_prop()
    {
        // The well's block counts, not only its own cell - and every place of a prop, taken in this run or not (issue #1443).
        var kept = 0;
        foreach (var level in Levels.Value)
        {
            Assert.DoesNotContain(WellPlacement.Candidates(level, Standard), cell => ReachesAPropPlace(level, cell.X, cell.Z, cell.Room));
            if (level.Well is { } well)
            {
                Assert.False(ReachesAPropPlace(level, well.X, well.Z, well.Room), $"Seed {level.Seed}: a prop's place beside the well at ({well.X}, {well.Z}).");
            }

            // Not empty: without the places of the props, the same rooms would offer cells beside them.
            var bare = level with { Rooms = [.. level.Rooms.Select(room => room with { PropSlots = null })] };
            kept += WellPlacement.Candidates(bare, Standard).Count(cell => ReachesAPropPlace(level, cell.X, cell.Z, cell.Room)) > 0 ? 1 : 0;
        }

        Assert.True(kept >= 20, $"Only {kept} of {Levels.Value.Length} levels have a cell beside a prop's place - the test would prove too little.");
    }

    [Fact]
    public void No_place_of_a_well_is_within_the_asked_way_of_a_solid_fitting()
    {
        // Issue #1815: in a crypt the well stood 0.21 m beside a coffin. Measured on the built level, from the edge of the
        // circle, for every place a well may get, not only the one the roll picked.
        var kept = 0;
        foreach (var level in TeleporterSpotsTests.Levels.Value)
        {
            var solids = (level.Fittings?.Models ?? []).Select(FittingSolid.Of).OfType<FittingSolid>()
                .Select(solid => solid.Shape.Ground).ToList();
            bool IsBeside((int X, int Z, int Room) cell)
            {
                var spot = level.Level.CellCenter(cell.X, cell.Z);
                var middle = new Vector2(spot.X, spot.Z);
                return solids.Any(box => Vector2.Distance(middle, Vector2.Clamp(middle, box.Min, box.Max))
                    - Standard.CollisionRadius < Standard.FittingGap);
            }

            Assert.DoesNotContain(WellPlacement.Candidates(level, Standard), cell => IsBeside(cell));
            if (level.Well is { } well)
            {
                Assert.False(IsBeside((well.X, well.Z, well.Room)), $"Seed {level.Seed}: a solid fitting beside the well at ({well.X}, {well.Z}).");
            }

            // Not empty: without the fittings, the same rooms would offer cells beside them.
            var bare = level with { Rooms = [.. level.Rooms.Select(room => room with { Fittings = null })] };
            kept += WellPlacement.Candidates(bare, Standard).Any(IsBeside) ? 1 : 0;
        }

        Assert.True(kept >= 40, $"Only {kept} levels have a cell beside a solid fitting - the test would prove too little.");
    }

    private static bool ReachesAPropPlace(GeneratedLevel level, int x, int z, int room) =>
        (level.Rooms[room].PropSlots ?? []).Any(slot => Math.Max(Math.Abs(slot.X - x), Math.Abs(slot.Z - z)) < 2);

    [Fact]
    public void Placing_the_well_shifts_no_teleporter()
    {
        foreach (var level in Levels.Value.Take(30))
        {
            var without = level with { Well = null };

            Assert.Same(without.Teleporters, WellPlacement.Place(without, Standard).Teleporters);
        }
    }

    [Fact]
    public void The_same_seed_gives_the_same_well_and_different_seeds_different_places()
    {
        var again = Enumerable.Range(0, 20).Select(seed => new LevelZero(Templates).Build(seed, Balance.Default).Well);

        Assert.Equal(Levels.Value.Take(20).Select(level => level.Well), again);
        Assert.True(Levels.Value.Select(level => level.Well).Distinct().Count() > 10);
    }

    [Fact]
    public void Placing_the_well_shifts_no_room_enemy_or_chest()
    {
        foreach (var level in Levels.Value.Take(30))
        {
            var without = level with { Well = null };

            var placed = WellPlacement.Place(without, Standard);

            Assert.Same(without.Chests, placed.Chests);
            Assert.Same(without.Rooms, placed.Rooms);
            Assert.Same(without.Level, placed.Level);
            Assert.Same(without.Doors, placed.Doors);
        }
    }

    [Fact]
    public void With_level_chance_0_no_level_has_a_well()
    {
        var never = Standard with { LevelChance = 0f };

        Assert.All(Levels.Value.Take(50), level => Assert.Null(WellPlacement.Place(level, never).Well));
    }

    [Fact]
    public void With_a_level_chance_of_one_half_about_half_the_levels_have_one()
    {
        var half = Standard with { LevelChance = 0.5f };
        var fitting = Levels.Value.Where(level => level.Well is not null).ToList();

        var count = fitting.Count(level => WellPlacement.Place(level, half).Well is not null);

        Assert.InRange(count, fitting.Count * 0.3, fitting.Count * 0.7);
    }

    [Fact]
    public void Without_a_quiet_room_there_is_no_well()
    {
        foreach (var level in Levels.Value.Take(20))
        {
            var allFights = level with { Rooms = level.Rooms.Select(room => room with { Kind = RoomKind.Combat }).ToList() };

            Assert.Empty(WellPlacement.Candidates(allFights, Standard));
            Assert.Null(WellPlacement.Place(allFights, Standard).Well);
        }
    }

    [Fact]
    public void A_new_run_puts_the_well_of_its_level_into_the_world()
    {
        var seed = Enumerable.Range(0, 150).First(seed => Levels.Value[seed].Well is not null);

        var world = new LevelZero(Templates).NewRun(seed, Balance.Default);

        Assert.Equal(Levels.Value[seed].Well, world.Well!.Plan);
        Assert.False(world.Well.IsSpent);
        Assert.Equal(world.Level.CellCenter(world.Well.Plan.X, world.Well.Plan.Z), world.Well.Position);
    }
}
