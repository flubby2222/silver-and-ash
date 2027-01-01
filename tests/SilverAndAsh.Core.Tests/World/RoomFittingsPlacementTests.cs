using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1585: the fixed fittings of a room stand in the level whichever way it is laid, make way for the doors it
/// really has, and change nothing else of the level. Most of it is measured on Gorm's hall as the game builds it.
/// </summary>
public class RoomFittingsPlacementTests
{
    private const string Hall = "boss/great-hall.txt";
    private const float Near = 0.001f;

    // The joints of floor D lie on every half metre; a patch ends inside one, at most this far from its middle.
    private const float Joint = 0.5f;
    private const float InJoint = 0.035f;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));
    private static readonly IReadOnlyList<RoomTemplate> PlainTemplates = TestKit.WithoutFittings(Templates);

    // Whole levels, as the game builds them. Generating is the slow part, so once.
    private static readonly Lazy<GeneratedLevel[]> Levels = new(() =>
        [.. Enumerable.Range(0, 40).Select(seed => new LevelZero(Templates).Build(seed, Balance.Default))]);

    // This close to where the plan says something lies there, in metres.
    private const float InPlace = 0.005f;

    // This close to a wick a flame burns on it, in metres.
    private const float OnWick = 0.06f;

    // The parts of the floor that carry its joints.
    private static readonly string[] Patches = ["weg_", "boden_bruch", "boden_nass", "boden_grab"];

    /// <summary>Every way a room can lie: not or once mirrored, then turned.</summary>
    public static TheoryData<bool, int> Ways => new()
    {
        { false, 0 }, { false, 1 }, { false, 2 }, { false, 3 }, { true, 0 }, { true, 1 }, { true, 2 }, { true, 3 },
    };

    [Theory]
    [MemberData(nameof(Ways))]
    public void The_hall_has_all_its_pieces_whichever_way_it_lies(bool mirrored, int turns)
    {
        var plan = Template(Hall).Fittings!.Groups.SelectMany(group => group.Pieces).ToList();
        var placed = HallLying(mirrored, turns);

        Assert.Equal(plan.OfType<FittedModel>().Count(), placed.Fittings.Models.Count);
        Assert.Equal(plan.OfType<FittedTile>().Count(), placed.Fittings.Tiles.Count);
        Assert.Equal(plan.OfType<FittedNiche>().Count(), placed.Fittings.Niches.Count);
        Assert.Equal(plan.OfType<FittedPillar>().Count(), placed.Fittings.Pillars.Count);
        Assert.Equal(plan.OfType<FittedLayer>().Count(), placed.Level.Layers().Count);
        Assert.Equal(plan.OfType<FittedLight>().Count() + plan.OfType<FittedNiche>().Count(niche => niche.IsLit), placed.Level.Lights().Count);
        Assert.Equal(plan.OfType<FittedModel>().Count(model => model.Body is not null), placed.Level.Solids.OfType<FittingSolid>().Count());
        Assert.Equal(plan.OfType<FittedProp>().Count(), placed.Level.Props.Count);
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void Every_model_keeps_its_place_to_gorm_and_its_front_to_the_room(bool mirrored, int turns)
    {
        // Straight: the plan itself. The distance to Gorm's place and to the four walls does not change by turning; where the
        // front looks is measured at the walls.
        var straight = HallLying(false, 0);
        var turned = HallLying(mirrored, turns);

        Assert.Equal(Measures(straight), Measures(turned));

        static List<string> Measures(GeneratedLevel hall)
        {
            var gorm = hall.Level.BossPositions.Single();
            var door = hall.Level.PlayerStartPosition;
            return [.. hall.Fittings.Models.Select(model =>
            {
                // The point one metre before the model and the one one metre to the side: to both of them it has a distance to
                // Gorm and to the door. Mirroring changes the side a model's right hand is on, so both sides count.
                var front = Vector3.Transform(Vector3.UnitZ, model.Placement);
                return $"{model.Model} {To(gorm, model.Position)} {To(door, model.Position)} {To(gorm, front)} {To(door, front)} {model.Position.Y:0.00}";
            })];

            static string To(Vector3 a, Vector3 b) => $"{MathF.Round(TestKit.FlatDistance(a, b), 2) + 0f:0.0}";
        }
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void Every_piece_of_a_wall_has_its_wall_behind_it(bool mirrored, int turns)
    {
        var hall = HallLying(mirrored, turns);
        var level = hall.Level;

        Assert.All(level.WallCutouts, hole => Assert.True(HasWall(level, hole.X, hole.Z, hole.Side), $"No wall behind {hole}."));
        Assert.All(hall.Fittings.Tiles, tile => Assert.True(HasWall(level, tile.X, tile.Z, tile.Side), $"No wall behind {tile}."));

        // The graves and the breach are models before a hole: they look into the room, and the wall is behind them.
        var wallPieces = hall.Fittings.Models.Where(model => model.Model.StartsWith("graeber_", StringComparison.Ordinal) || model.Model.StartsWith("einsturz_", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(wallPieces);
        Assert.All(wallPieces, model =>
        {
            var front = Vector3.Transform(new Vector3(0f, 0f, 0.2f), model.Placement);
            var back = Vector3.Transform(new Vector3(0f, 0f, -0.2f), model.Placement);
            Assert.False(level.CellAt(front).IsSolid, $"{model} looks into the wall.");
            Assert.True(level.CellAt(back).IsSolid, $"{model} has no wall behind it.");
        });
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void The_parts_of_the_hall_with_floor_D_turn_and_mirror_with_it(bool mirrored, int turns)
    {
        // Counted by hand on the plan, cells of the template as it is drawn: the middle aisle, the patches at the collapse and
        // at the drain, the graves. Everywhere else lies floor A.
        const int Size = 16;
        var slabs = new HashSet<(int X, int Z)>();
        foreach (var (left, top, right, bottom) in ((int, int, int, int)[])[(6, 1, 9, 14), (13, 8, 14, 12), (14, 2, 14, 2), (1, 5, 2, 6)])
        {
            for (var x = left; x <= right; x++)
            {
                for (var z = top; z <= bottom; z++)
                {
                    var cell = (X: mirrored ? Size - 1 - x : x, Z: z);
                    for (var turn = 0; turn < turns; turn++)
                    {
                        cell = (Size - 1 - cell.Z, cell.X); // a quarter turn clockwise
                    }

                    slabs.Add(cell);
                }
            }
        }

        var hall = HallLying(mirrored, turns);
        var surfaces = SurfaceVariants.For(hall);
        var room = Assert.Single(hall.Rooms);
        Assert.Equal((Size, Size), (room.Width, room.Depth));
        foreach (var (x, z) in room.FloorCells)
        {
            Assert.Equal(slabs.Contains((x - room.X, z - room.Z)) ? TextureVariant.D : TextureVariant.A, surfaces.At(x, z, SurfaceKind.Floor));
            Assert.Equal(TextureVariant.D, surfaces.At(x, z, SurfaceKind.Wall));
            Assert.Equal(TextureVariant.D, surfaces.At(x, z, SurfaceKind.Ceiling));
        }
    }

    [Fact]
    public void Fittings_without_a_look_leave_the_room_the_look_it_rolls()
    {
        var rolled = new HashSet<RoomLook>();
        for (var seed = 0; seed < 20; seed++)
        {
            var plain = SurfaceVariants.For(new RoomPreview(RoomTemplateParser.Parse(Small, RoomKind.Combat, "combat/small.txt")).Build(seed, Balance.Default));
            var level = Laid("model slab 7 0 7 0", seed);
            var fitted = SurfaceVariants.For(level);
            Assert.All(level.Rooms[0].FloorCells, cell => Assert.All(Enum.GetValues<SurfaceKind>(), kind =>
                Assert.Equal(plain.At(cell.X, cell.Z, kind), fitted.At(cell.X, cell.Z, kind))));
            rolled.Add(fitted.Rooms[0]);
        }

        Assert.True(rolled.Count > 5, "Hardly any different looks - the test would prove nothing.");
    }

    [Fact]
    public void A_look_for_some_cells_leaves_all_others_the_look_the_room_rolls()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var plain = SurfaceVariants.For(Laid("model slab 7 0 7 0", seed));
            var level = Laid("look B E C  2 2 3 3", seed);
            var fitted = SurfaceVariants.For(level);
            foreach (var (x, z) in level.Rooms[0].FloorCells)
            {
                var part = x is 3 or 4 && z is 3 or 4; // one further than in the plan: the preview has a ring of wall
                foreach (var kind in Enum.GetValues<SurfaceKind>())
                {
                    Assert.Equal(part ? new RoomLook(TextureVariant.B, TextureVariant.E, TextureVariant.C).For(kind) : plain.At(x, z, kind), fitted.At(x, z, kind));
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void The_patches_of_the_floor_end_in_its_joints_and_lie_on_floor_D_only(bool mirrored, int turns)
    {
        var hall = HallLying(mirrored, turns);
        var surfaces = SurfaceVariants.For(hall);
        var patches = hall.Fittings.Models.Where(model => Patches.Any(name => model.Model.StartsWith(name, StringComparison.Ordinal))).ToList();
        Assert.Equal(12, patches.Count); // The damp stains in the middle and at the collapse are layers now, no models (issue #1545).

        foreach (var patch in patches)
        {
            var (min, max) = GroundOf(patch);
            Assert.All((float[])[min.X, min.Y, max.X, max.Y], edge =>
                Assert.True(MathF.Abs(edge - (MathF.Round(edge / Joint) * Joint)) <= InJoint, $"{patch.Model} ends at {edge} m, beside the joints."));

            var (from, to) = (Level.ToGrid(min.X, min.Y), Level.ToGrid(max.X, max.Y));
            for (var x = from.X; x <= to.X; x++)
            {
                for (var z = from.Z; z <= to.Z; z++)
                {
                    Assert.False(hall.Level[x, z].IsSolid);
                    Assert.True(surfaces.At(x, z, SurfaceKind.Floor) == TextureVariant.D, $"{patch.Model} lies on floor {surfaces.At(x, z, SurfaceKind.Floor)} in cell {x}/{z}.");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void A_solid_piece_is_in_the_way_where_its_model_stands(bool mirrored, int turns)
    {
        var hall = HallLying(mirrored, turns);
        var solids = hall.Level.Solids.OfType<FittingSolid>().ToList();
        var models = hall.Fittings.Models.Where(model => model.Body is not null).ToList();
        Assert.Equal(models.Count, solids.Count);

        foreach (var (model, solid) in models.Zip(solids))
        {
            var body = model.Body!;
            var corners = (Vector3[])
            [
                new(body.Min.X, 0f, body.Min.Y), new(body.Max.X, 0f, body.Min.Y), new(body.Min.X, 0f, body.Max.Y), new(body.Max.X, 0f, body.Max.Y),
            ];

            // The solid stands square to the walls, a coffin a few degrees askew: at most a hand's breadth between the two.
            var placed = corners.Select(corner => Vector3.Transform(corner, model.Placement)).ToList();
            var ground = solid.Shape.Ground;
            Assert.InRange(MathF.Abs(placed.Min(corner => corner.X) - ground.Min.X), 0f, 0.15f);
            Assert.InRange(MathF.Abs(placed.Max(corner => corner.X) - ground.Max.X), 0f, 0.15f);
            Assert.InRange(MathF.Abs(placed.Min(corner => corner.Z) - ground.Min.Y), 0f, 0.15f);
            Assert.InRange(MathF.Abs(placed.Max(corner => corner.Z) - ground.Max.Y), 0f, 0.15f);
            Assert.Equal(model.Position.Y + body.Bottom, solid.Shape.Foot, Near);
            Assert.Equal(model.Position.Y + body.Top, solid.Shape.Foot + solid.Shape.Kind.Body.Height, Near);
        }

        // The pieces to break (issue #1855) are props: in the way where the plan sets them, however the room lies.
        var set = Template(Hall).Fittings!.Groups.SelectMany(group => group.Pieces).OfType<FittedProp>().ToList();
        Assert.Equal(set.Count, hall.Level.Props.Count);
        foreach (var (piece, prop) in set.Zip(hall.Level.Props))
        {
            var planned = Lying(piece.Position, hall.Rooms[0], mirrored, turns);
            Assert.Equal(piece.Kind, prop.Kind);
            Assert.InRange(Vector2.Distance(new Vector2(planned.X, planned.Z), prop.Centre), 0f, InPlace);
            Assert.Equal(piece.Position.Y, prop.Foot, Near);
        }
    }

    [Fact]
    public void In_every_level_the_two_bowls_at_the_gate_stand_on_both_sides_of_the_door_that_is_there()
    {
        var shifts = new HashSet<bool>();
        foreach (var level in Levels.Value)
        {
            var hall = level.Rooms.Single(room => room.TemplateName == Hall);
            var door = level.Doors.Single(each => each.Joins(hall.Index));
            var middle = door.Cells.Aggregate(Vector3.Zero, (sum, cell) => sum + level.Level.CellCenter(cell.X, cell.Z)) / door.Cells.Count;
            var bowls = level.Fittings.Models.Where(model => model.Model == "feuerschale").OrderBy(model => TestKit.FlatDistance(model.Position, middle)).ToList();

            Assert.Equal(4, bowls.Count);
            Assert.Equal(TestKit.FlatDistance(bowls[0].Position, middle), TestKit.FlatDistance(bowls[1].Position, middle), Near);
            Assert.InRange(TestKit.FlatDistance(bowls[0].Position, middle), 4f, 4.5f);
            Assert.True(TestKit.FlatDistance(bowls[2].Position, middle) > 8f);

            // Whether this door lies where the plan reckons with it: both must come up, or the test proves nothing.
            var chain = level.Fittings.Models.Single(model => model.Model == "wand_ketten_gorm_kurz");
            shifts.Add(Across(chain.Position - middle) < 1.5f);

            float Across(Vector3 way) => door.Side is RoomSide.North or RoomSide.South ? MathF.Abs(way.X) : MathF.Abs(way.Z);
        }

        Assert.Equal(2, shifts.Count);
    }

    [Fact]
    public void Nothing_solid_stands_at_a_door_a_column_a_chest_a_teleporter_or_where_gorm_and_the_stairs_come()
    {
        foreach (var level in Levels.Value)
        {
            var hall = level.Rooms.Single(room => room.TemplateName == Hall);
            var inHall = hall.FloorCells.ToHashSet();
            // The barrels, buckets and the urn are props since issue #1855, the jug since issue #1867: none may stand at any of
            // these places, as no solid of the fittings may.
            var props = level.Level.Props.Where(prop => inHall.Contains(Level.ToGrid(prop.Centre.X, prop.Centre.Y))).ToList();
            Assert.Equal(6, props.Count);
            var solids = level.Level.Solids.OfType<FittingSolid>().Select(solid => solid.Shape.Ground).Concat(props.Select(prop => prop.Ground)).ToList();
            Assert.NotEmpty(solids);
            (int X, int Z)[] doors = [.. level.Doors.Where(door => door.Joins(hall.Index)).SelectMany(door => door.Cells)];
            var free = BossRoomColumns.KeptClear(hall).Concat(doors)
                .Concat(doors.SelectMany(cell => ((int X, int Z)[])[(cell.X + 1, cell.Z), (cell.X - 1, cell.Z), (cell.X, cell.Z + 1), (cell.X, cell.Z - 1)]))
                .Concat((level.Chests ?? []).Select(chest => (chest.X, chest.Z)))
                .Concat((level.Teleporters ?? []).Select(teleporter => (teleporter.X, teleporter.Z)));

            Assert.All(free, cell => Assert.DoesNotContain(solids, solid =>
                solid.Min.X < (cell.X + 1) * Level.CellSize && solid.Max.X > cell.X * Level.CellSize
                && solid.Min.Y < (cell.Z + 1) * Level.CellSize && solid.Max.Y > cell.Z * Level.CellSize));
            Assert.All(level.Level.Columns, column => Assert.DoesNotContain(solids, solid =>
                Vector2.Distance(column.Centre, Vector2.Clamp(column.Centre, solid.Min, solid.Max)) < Column.Radius + (2f * BodySizes.Gorm.Radius)));
        }
    }

    [Fact]
    public void Fittings_change_nothing_of_the_other_rooms()
    {
        var throughWalls = 0;
        for (var seed = 0; seed < 40; seed++)
        {
            var fitted = Levels.Value[seed];
            var plain = new LevelZero(PlainTemplates).Build(seed, Balance.Default);
            var hall = fitted.Rooms.Single(room => room.TemplateName == Hall);
            var inHall = hall.FloorCells.ToHashSet();

            Assert.Equal(plain.Doors, fitted.Doors);
            Assert.Equal(plain.Chests, fitted.Chests);
            Assert.Equal(plain.Teleporters, fitted.Teleporters);
            Assert.Equal(plain.Level.Columns, fitted.Level.Columns);
            Assert.Equal(plain.Level.BossPositions, fitted.Level.BossPositions);
            Assert.Equal(plain.Level.GhoulPositions, fitted.Level.GhoulPositions);
            // The hall sets six props of its own (issues #1855, #1867): behind all others, and in the hall only.
            Assert.Equal(plain.Level.Props, fitted.Level.Props.Take(plain.Level.Props.Count));
            Assert.Equal(plain.Level.Props.Count + 6, fitted.Level.Props.Count);
            Assert.All(fitted.Level.Props.Skip(plain.Level.Props.Count), prop => Assert.Contains(Level.ToGrid(prop.Centre.X, prop.Centre.Y), inHall));
            Assert.Equal(plain.Level.Lights(), fitted.Level.Lights().Take(plain.Level.Lights().Count));
            Assert.Equal(plain.Level.WallCutouts, fitted.Level.WallCutouts.Where(hole => !inHall.Contains((hole.X, hole.Z))));

            // The rooms with fittings of their own: the hall, and in some levels the secret room of earth (issue #1416).
            var inFitted = fitted.Rooms.Where(room => room.Fittings is not null).SelectMany(room => room.FloorCells).ToHashSet();
            Assert.Equal(
                WallTilePlacement.Place(plain).Where(tile => !inFitted.Contains((tile.X, tile.Z))),
                WallTilePlacement.Place(fitted).Where(tile => !inFitted.Contains((tile.X, tile.Z))));
            throughWalls += CheckLayersStayInTheHall(fitted, new CellSet([.. inHall, .. fitted.Doors.Where(door => door.Joins(hall.Index)).SelectMany(door => door.Cells)]), seed);

            var (before, after) = (SurfaceVariants.For(plain), SurfaceVariants.For(fitted));
            for (var x = 0; x < plain.Level.Width; x++)
            {
                for (var z = 0; z < plain.Level.Depth; z++)
                {
                    Assert.Equal(plain.Level[x, z], fitted.Level[x, z]);
                    if (!inFitted.Contains((x, z)) && !fitted.Doors.Any(door => door.Cells.Contains((x, z))))
                    {
                        Assert.All(Enum.GetValues<SurfaceKind>(), kind => Assert.Equal(before.At(x, z, kind), after.At(x, z, kind)));
                    }
                }
            }
        }

        Assert.True(throughWalls > 10, "In hardly any level a layer reaches as far as another room - the test would prove nothing.");
    }

    [Fact]
    public void No_prop_that_goes_makes_the_grid_of_the_layers_anew_but_a_column_of_the_hall_does()
    {
        var (props, columns) = (0, 0);
        for (var seed = 0; seed < 5; seed++)
        {
            var built = Levels.Value[seed];
            var world = new GameWorld(built.Level, seed, Balance.Default, built.Doors, built.Rooms, built.Chests, built.Well, built.Teleporters);
            var grid = SurfaceLayerGrid.Of(world.LevelAsBuilt);
            foreach (var prop in world.LevelAsBuilt.Props)
            {
                var before = world.LevelAsBuilt;
                Assert.True(world.RemoveProp(prop));
                Assert.NotSame(before, world.LevelAsBuilt);
                Assert.True(grid.Fits(world.LevelAsBuilt), $"Seed {seed}: {prop} goes, and the grid is made anew.");
                props++;
            }

            var inHall = built.Rooms.Single(room => room.TemplateName == Hall).FloorCells.ToHashSet();
            var level = world.LevelAsBuilt;
            foreach (var column in level.Columns.Where(column => inHall.Contains(Level.ToGrid(column.X, column.Z))))
            {
                columns += grid.Fits(level.WithColumns(level.Columns.Where(other => other != column))) ? 0 : 1;
            }
        }

        Assert.True(props > 50 && columns > 0, $"{props} props and {columns} columns - the test would prove little.");
    }

    [Fact]
    public void A_run_carries_the_fittings_of_its_level_and_keeps_them_when_it_starts_again()
    {
        var world = new LevelZero(Templates).NewRun(0, Balance.Default);

        Assert.NotEmpty(world.Fittings.Models);
        Assert.Equal(Levels.Value[0].Fittings.Models.Count, world.Fittings.Models.Count);
        Assert.Same(world.Fittings, world.Restarted().Fittings);
    }

    // No moss, earth, soot or water on the stone of another room, neither on its floor and faces nor in its niches in a wall
    // it shares with the hall. Returns 1 if a layer would reach another room without that rule.
    private static int CheckLayersStayInTheHall(GeneratedLevel generated, CellSet hall, int seed)
    {
        var level = generated.Level;
        var grid = SurfaceLayerGrid.Of(level);
        var unbound = SurfaceLayerGrid.Of(level.WithLayers(level.Layers().Select(layer => layer.Within(null))));
        var throughWalls = 0;
        for (var cell = 0; cell < grid.Width * grid.Depth; cell++)
        {
            var (x, z) = (cell % grid.Width, cell / grid.Width);
            if (!level[x, z].IsSolid)
            {
                Assert.True(hall.Contains(x, z) || !grid.HasLayers(x, z), $"Seed {seed}: a layer of the hall lies in cell {x}/{z} of another room.");
                throughWalls = !hall.Contains(x, z) && unbound.HasLayers(x, z) ? 1 : throughWalls;
                continue;
            }

            foreach (var side in Enum.GetValues<RoomSide>().Where(_ => grid.HasLayers(x, z)))
            {
                // A hand's breadth behind the face this side shows to the cell before it.
                var (nextX, nextZ) = WallTilePlacement.Behind(x, z, side);
                var behind = new Vector2(Level.CellSize / 2f) + (new Vector2(nextX - x, nextZ - z) * ((Level.CellSize / 2f) - 0.1f));
                Assert.True(level[nextX, nextZ].IsSolid || hall.Contains(nextX, nextZ) != grid.At(x, z).IsOfAnother(behind),
                    $"Seed {seed}: whose the {side} side of the wall {x}/{z} is, is wrong.");
            }
        }

        return throughWalls;
    }

    [Fact]
    public void The_hall_shows_the_pieces_of_its_plan_and_no_rolled_ones()
    {
        var plan = Template(Hall).Fittings!.Groups.SelectMany(group => group.Pieces).OfType<FittedTile>().Select(tile => tile.Kind).Order().ToList();
        var rolledSomewhere = false;
        for (var seed = 0; seed < 40; seed++)
        {
            var level = Levels.Value[seed];
            var inHall = level.Rooms.Single(room => room.TemplateName == Hall).FloorCells.ToHashSet();

            Assert.Equal(plan, WallTilePlacement.Place(level).Where(tile => inHall.Contains((tile.X, tile.Z))).Select(tile => tile.Kind).Order());
            rolledSomewhere |= WallTilePlacement.Place(new LevelZero(PlainTemplates).Build(seed, Balance.Default)).Any(tile => inHall.Contains((tile.X, tile.Z)));
        }

        Assert.True(rolledSomewhere, "No seed rolls a piece for the hall - the test would prove nothing.");
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void Every_model_and_the_corner_of_rubble_with_its_body_lie_mirrored_and_turned_as_the_hall_does(bool mirrored, int turns)
    {
        var hall = HallLying(mirrored, turns);

        CheckModels(hall, Template(Hall).Fittings!.Groups, mirrored, turns);
    }

    [Fact]
    public void In_every_level_the_models_lie_mirrored_and_turned_as_its_hall_does()
    {
        // The door may lie a cell further on, and the pieces at the gate go with it; all others keep their place.
        var plan = Template(Hall).Fittings!.Groups.Where(group => !group.AtGate).ToList();
        var models = plan.SelectMany(group => group.Pieces).OfType<FittedModel>().ToList();
        var seen = new HashSet<(bool Mirrored, int Turns)>();
        foreach (var level in Levels.Value)
        {
            var room = level.Rooms.Single(each => each.TemplateName == Hall);

            // The places alone tell which way the hall lies: only one way fits.
            var (mirrored, turns) = Assert.Single(
                ((bool Mirrored, int Turns)[])[(false, 0), (false, 1), (false, 2), (false, 3), (true, 0), (true, 1), (true, 2), (true, 3)],
                way => models.All(model => level.Fittings.Models.Any(placed =>
                    placed.Model == model.Model && Vector3.Distance(placed.Position, Lying(model.Position, room, way.Mirrored, way.Turns)) < InPlace)));
            CheckModels(level, plan, mirrored, turns);
            seen.Add((mirrored, turns));
        }

        Assert.True(seen.Count(way => way.Mirrored) > 1 && seen.Count(way => !way.Mirrored) > 1, "The hall hardly turns - the test would prove little.");
    }

    // Every model of the plan lies where its place, its right hand and its front come to when the hall is mirrored and
    // turned - reckoned from the plan, not from how the model says it lies. So does the solid part of the corner of rubble,
    // which fills only one side of its place.
    private static void CheckModels(GeneratedLevel level, IEnumerable<FittingGroup> plan, bool mirrored, int turns)
    {
        const string Rubble = "truemmer_ecke";
        var room = level.Rooms.Single(each => each.TemplateName == Hall);
        var models = plan.SelectMany(group => group.Pieces).OfType<FittedModel>().ToList();
        Assert.Contains(models, model => model.Model == Rubble);
        foreach (var model in models)
        {
            // Flames in a niche look the same in a mirrored room, as the niche does: The_flames_in_a_niche_stand_on_its_candles.
            var points = (Vector3[])(model.Model == "flammen_nische" ? [Vector3.Zero, Vector3.UnitZ] : [Vector3.Zero, Vector3.UnitZ, Vector3.UnitX]);
            Assert.True(
                level.Fittings.Models.Any(placed => placed.Model == model.Model && points.All(point =>
                    Vector3.Distance(Vector3.Transform(point, placed.Placement), Lying(OnPlan(model, point), room, mirrored, turns)) < InPlace)),
                $"{model.Model} at {model.Position} of the plan does not lie as the hall does.");
        }

        // The same for the props it sets (issue #1855), read from how they are drawn: place, front and right hand.
        foreach (var piece in plan.SelectMany(group => group.Pieces).OfType<FittedProp>())
        {
            var (sin, cos) = MathF.SinCos(piece.Degrees * MathF.PI / 180f);
            var points = (Vector3[])[Vector3.Zero, Vector3.UnitZ, Vector3.UnitX];
            Vector3[] planned =
                [piece.Position, piece.Position + new Vector3(sin, 0f, cos), piece.Position + new Vector3(cos, 0f, -sin)];
            Assert.True(
                level.Level.Props.Any(prop => prop.Kind == piece.Kind && points.Zip(planned).All(point =>
                    Vector3.Distance(Vector3.Transform(point.First, Drawn(prop)), Lying(point.Second, room, mirrored, turns)) < InPlace)),
                $"{piece.Kind.Name} at {piece.Position} of the plan does not lie as the hall does.");
        }

        var rubble = models.Single(model => model.Model == Rubble);
        var body = rubble.Body!;
        Assert.NotEqual(-body.Min.X, body.Max.X, 0.5f); // Else a mirrored one would lie as the other does.
        var (a, b) = (Lying(OnPlan(rubble, new(body.Min.X, 0f, body.Min.Y)), room, mirrored, turns), Lying(OnPlan(rubble, new(body.Max.X, 0f, body.Max.Y)), room, mirrored, turns));
        var ground = level.Level.Solids.OfType<FittingSolid>().Single(solid => solid.Shape.Kind.Name == Rubble).Shape.Ground;
        Assert.Equal(MathF.Min(a.X, b.X), ground.Min.X, InPlace);
        Assert.Equal(MathF.Max(a.X, b.X), ground.Max.X, InPlace);
        Assert.Equal(MathF.Min(a.Z, b.Z), ground.Min.Y, InPlace);
        Assert.Equal(MathF.Max(a.Z, b.Z), ground.Max.Y, InPlace);
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void The_niches_and_pillars_of_the_hall_are_of_the_stone_of_its_walls(bool mirrored, int turns)
    {
        var hall = HallLying(mirrored, turns);
        var room = Assert.Single(hall.Rooms);
        var wall = SurfaceVariants.For(hall).At(room.FloorCells[0].X, room.FloorCells[0].Z, SurfaceKind.Wall);

        Assert.Equal(TextureVariant.D, wall);
        Assert.NotEmpty(hall.Fittings.Niches);
        Assert.NotEmpty(hall.Fittings.Pillars);
        Assert.All(hall.Fittings.Niches, niche => Assert.Equal(wall, niche.Variant));
        Assert.All(hall.Fittings.Pillars, pillar => Assert.Equal(wall, pillar.Variant));
    }

    [Fact]
    public void A_barrel_of_the_hall_is_round_to_whoever_walks_against_it()
    {
        const float Gap = 0.02f;
        var barrels = HallLying(false, 0).Level.Props.Where(prop => prop.Kind == PropLibrary.Barrel).ToList();

        Assert.Equal(2, barrels.Count);
        Assert.All(barrels, barrel =>
        {
            var radius = (barrel.Ground.Max.X - barrel.Ground.Min.X) / 2f;
            foreach (var way in (Vector3[])[Vector3.UnitX, Vector3.UnitZ, Vector3.Normalize(new(1f, 0f, 1f)), Vector3.Normalize(new(-1f, 0f, 1f))])
            {
                // As near from its corners as from its sides: a box would be in the way further out there.
                Assert.True(IsInTheWay(way, radius + BodySizes.Player.Radius - Gap), $"Not in the way from {way}.");
                Assert.False(IsInTheWay(way, radius + BodySizes.Player.Radius + Gap), $"In the way too early from {way}.");
            }

            bool IsInTheWay(Vector3 way, float distance) => barrel.Overlaps(
                new Vector3(barrel.Centre.X, 0f, barrel.Centre.Y) + (way * distance), BodySizes.Player.Radius, BodySizes.Player.Height, 0f);
        });
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void No_piece_stands_at_any_of_several_doors_or_with_its_frame_in_one(bool mirrored, int turns)
    {
        // A door of two cells in the north wall, 6 to 10 m along it, one of one cell in the south wall, 4 to 6 m along it.
        // What must go is at one of the doors only, never at both. Marks: the name of a model, the kind of a light, the
        // filling of a niche, and the height of a streak (1 m goes, 2 m stays).
        var level = LaidWithTwoDoors(
            """
            body goes_block  box -0.5 -0.3 0.5 0.3  0 0.8
            body stays_block box -0.5 -0.3 0.5 0.3  0 0.8

            prop goes_block 8 0 3 0
            prop goes_block 5 0 13 0
            prop goes_small 7 0 3 0
            prop goes_small 5 0 13 0
            model goes_wall 9 1 2 0
            model goes_wall 5 1 14 180
            light candelabrum 8 1 3
            light candelabrum 5 1 13
            soot 7 1 2 north 1.5 1
            soot 9 1 2 north 1.5 1
            water 5 1 14 south 1 0.6
            pillar 9.9 2 north
            pillar 4 14 south
            niche deepwithshelf bottles 2 1 north
            niche deepwithshelf bottles 5 1 north
            niche deepwithshelf bottles 1 6 south
            niche deepwithshelf bottles 3 6 south
            niche deepwithshelf bottles 1 1 west
            niche deepwithshelf bottles 6 6 east

            prop stays_block 12 0 3 0
            prop stays_block 9 0 13 0
            prop stays_small 3 0 7 0
            prop stays_small 11 0 13 0
            model stays_wall 12 1 2 0
            model stays_wall 9 1 14 180
            light brazier 12 1 3
            light brazier 9 1 13
            soot 12 2 2 north 1.5 1
            water 9 2 14 south 1 0.6
            pillar 12 2 north
            pillar 9 14 south
            niche deepwithshelf skulls 5 6 south
            niche deepwithshelf skulls 1 3 west
            niche deepwithshelf skulls 6 4 east
            """,
            mirrored,
            turns);

        Assert.Equal(["stays_block", "stays_block", "stays_small", "stays_small", "stays_wall", "stays_wall"], level.Fittings.Models.Select(model => model.Model));
        Assert.Equal([RoomLightKind.Brazier, RoomLightKind.Brazier], level.Level.Lights().Select(light => light.Kind));
        Assert.Equal([2f, 2f], level.Level.Layers().Select(layer => layer.Position.Y));
        Assert.Equal([WallNicheFilling.Skulls, WallNicheFilling.Skulls, WallNicheFilling.Skulls], level.Fittings.Niches.Select(niche => niche.Filling));
        var pillars = ((Vector3[])[new(12f, 0f, 2f), new(9f, 0f, 14f)]).Select(place => Lying(place, level.Rooms[0], mirrored, turns)).ToList();
        Assert.Equal(pillars, level.Fittings.Pillars.Select(pillar => pillar.Position));
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void No_prop_to_break_is_set_at_any_of_several_doors(bool mirrored, int turns)
    {
        // The same two doors as above. A barrel goes although its middle is beside the doorway: it reaches in with 16 cm.
        var level = LaidWithTwoDoors(
            """
            breakable urn    8    0 3  0
            breakable bucket 5    0 13 0
            breakable barrel 10.2 0 3  0

            breakable barrel 12   0 3  0
            breakable bucket 9    0 13 0
            """,
            mirrored,
            turns);

        Assert.Equal(["barrel", "bucket"], level.Level.Props.Select(prop => prop.Kind.Name));
        var stays = ((Vector3[])[new(12f, 0f, 3f), new(9f, 0f, 13f)]).Select(place => Lying(place, level.Rooms[0], mirrored, turns));
        Assert.All(
            stays.Zip(level.Level.Props),
            pair => Assert.InRange(Vector2.Distance(new Vector2(pair.First.X, pair.First.Z), pair.Second.Centre), 0f, InPlace));
    }

    // Six by six cells, the doorway of the preview is the first slot in the north wall: 6 to 8 m along it. The preview lays
    // the room one cell into the rock, so everything stands 2 m further on in the level than in the lines.
    private const string Small = "###+##\n#....#\n#....#\n#....#\n#.GG.#\n######";

    [Fact]
    public void Where_a_door_is_the_piece_is_left_out_with_its_whole_group()
    {
        // The hole in the wall lies where the doorway opens, its light one cell aside; the coffin alone stands before the
        // doorway; the other group stands at the west wall.
        var level = Laid(
            """
            group
            hole 3 1 north 0 1.5
            light candelabrum 5 1 7
            end
            model coffin 7 0 3 0
            group
            hole 1 2 west 0 1.5
            light brazier 3 1 5
            end
            model coffin 3 0 7 0
            """);

        Assert.Equal((2, 3), Assert.Single(level.Level.WallCutouts) is var hole ? (hole.X, hole.Z) : default);
        Assert.Equal(RoomLightKind.Brazier, Assert.Single(level.Level.Lights()).Kind);
        Assert.Equal(new Vector3(5f, 0f, 9f), Assert.Single(level.Fittings.Models).Position);
    }

    [Fact]
    public void Slabs_before_a_door_and_what_hangs_above_it_stay()
    {
        var level = Laid("model slab 7 0 3 0\nmodel slab 7 3 3 0");

        Assert.Equal(2, level.Fittings.Models.Count);
    }

    [Fact]
    public void A_pillar_whose_foot_would_reach_into_a_doorway_is_left_out()
    {
        // A pillar is 0.625 m wide.
        var level = Laid("pillar 5.6 2 north\npillar 5.8 2 north\npillar 7 2 north\npillar 8.4 2 north");

        Assert.Equal([7.6f, 10.4f], level.Fittings.Pillars.Select(pillar => MathF.Round(pillar.Position.X, 3)));
    }

    [Fact]
    public void A_niche_whose_frame_would_reach_into_a_doorway_or_a_corner_is_left_out()
    {
        // Before the doorway, beside it, in the corner - and in the middle of the wall opposite.
        var level = Laid(
            """
            niche deep none 3 1 north
            niche deep none 4 1 north
            niche deep none 2 1 north
            niche deep none 1 4 south
            niche deep none 3 4 south
            """);

        Assert.Equal(new Vector3(9f, 0f, 12f), Assert.Single(level.Fittings.Niches).Position);
        Assert.Equal((4, 5), Assert.Single(level.Level.WallCutouts) is var hole ? (hole.X, hole.Z) : default);
    }

    [Fact]
    public void Soot_and_water_on_the_wall_of_a_doorway_are_left_out()
    {
        var level = Laid("soot 7 1 2 north 1.5 1\nwater 6.5 3 2 north 2 0.6\nsoot 5 1 2 north 1.5 1\nwater 9 3 2 north 2 0.6\nmoss 7 0 2 1.5 0.8");

        // Moss lies round a place and may grow there.
        Assert.Equal(
            [(SurfaceLayerKind.Soot, 7f), (SurfaceLayerKind.Water, 11f), (SurfaceLayerKind.Moss, 9f)],
            level.Level.Layers().Select(layer => (layer.Kind, layer.Position.X)));
    }

    [Fact]
    public void A_model_set_into_the_wall_that_is_gone_at_a_door_is_left_out()
    {
        // The first two belong to the wall of the doorway and of the field beside it; the third lies on the floor before it.
        var level = Laid("model slab 7 1 2 0\nmodel slab 5 1 2 0\nmodel slab 7 0 2.25 0");

        Assert.Equal([new Vector3(7f, 1f, 4f), new Vector3(9f, 0f, 4.25f)], level.Fittings.Models.Select(model => model.Position));
    }

    [Fact]
    public void A_room_without_fittings_is_laid_as_ever()
    {
        var template = RoomTemplateParser.Parse(Small, RoomKind.Combat, "combat/small.txt");
        var level = new RoomPreview(template).Build(3, Balance.Default);

        Assert.Same(PlacedFittings.None, level.Fittings);
        Assert.Same(level, RoomFittingsPlacement.Place(level));
        Assert.Empty(level.Level.Solids.OfType<FittingSolid>());
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void The_flames_in_a_niche_stand_on_its_candles(bool mirrored, int turns)
    {
        // A niche looks the same in a mirrored room, so the flames of its candles must too: each burns on a wick.
        var hall = HallLying(mirrored, turns);
        var wicks = hall.Fittings.Niches.Where(niche => niche.Filling == WallNicheFilling.Candles).SelectMany(niche =>
        {
            var (position, facing) = WallNicheFillingLook.Place(niche.Form, niche.Filling, niche.Position, niche.Facing);
            var frame = Matrix4x4.CreateRotationY(MathF.Atan2(facing.X, facing.Z)) * Matrix4x4.CreateTranslation(position);
            return MeshOf("wall_niche_candles").Corners.Select(corner => Vector3.Transform(corner, frame));
        }).ToList();
        var flames = hall.Fittings.Models.Where(model => model.Model == "flammen_nische").ToList();

        Assert.Equal(3, flames.Count);
        Assert.All(flames, flame =>
        {
            var mesh = MeshOf(flame.Model);
            Assert.All(FlameMotion.Split(mesh.Corners, [.. mesh.Triangles.Select(corner => (ushort)corner)]), single =>
            {
                var foot = Vector3.Transform(single.Foot, flame.Placement);
                Assert.True(wicks.Min(wick => Vector3.Distance(wick, foot)) < OnWick, $"{foot} is on no candle");
            });
        });
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void A_streak_runs_on_a_wall_of_its_side_and_soot_above_its_flame(bool mirrored, int turns)
    {
        var hall = HallLying(mirrored, turns);
        var streaks = hall.Level.Layers().Where(layer => SurfaceLayer.IsStreak(layer.Kind)).ToList();
        var flames = hall.Fittings.Models.Where(model => model.Kind == FittedModelKind.Flame).ToList();

        Assert.Equal(8, streaks.Count(streak => streak.Kind == SurfaceLayerKind.Water));
        Assert.Equal(8, streaks.Count(streak => streak.Kind == SurfaceLayerKind.Soot));
        Assert.All(streaks, streak =>
        {
            // The way the picture reckons with, a hand's breadth to both sides of the wall's face.
            var (front, along) = SurfaceLayerLook.Facing(streak.Side!.Value);
            var out0 = new Vector3(front.X, 0f, front.Y) * 0.1f;
            Assert.False(hall.Level.CellAt(streak.Position + out0).IsSolid, $"{streak} looks into the wall.");
            Assert.True(hall.Level.CellAt(streak.Position - out0).IsSolid, $"{streak} has no wall behind it.");

            // Its flame burns below, in the same line up the wall.
            Assert.True(streak.Kind == SurfaceLayerKind.Water || flames.Any(flame =>
                    flame.Position.Y < streak.Position.Y && TestKit.FlatDistance(flame.Position, streak.Position) < 0.6f
                    && MathF.Abs(Vector2.Dot(new Vector2(flame.Position.X - streak.Position.X, flame.Position.Z - streak.Position.Z), along)) < Near),
                $"{streak} is above no flame.");
        });
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void Moss_earth_and_damp_lie_at_the_same_pieces_whichever_way_the_hall_lies(bool mirrored, int turns)
    {
        var straight = Measures(HallLying(false, 0));
        Assert.Equal(18 + 18, straight.Count); // The 18 places of moss and earth of the plan, and 18 stains.
        Assert.Equal(straight, Measures(HallLying(mirrored, turns)));

        // What stands nearest and how far off, and how far it is to the three nearest pieces on the floor together.
        static List<string> Measures(GeneratedLevel hall) =>
        [
            .. hall.Level.Layers().Where(layer => !SurfaceLayer.IsStreak(layer.Kind)).Select(layer =>
            {
                var near = hall.Fittings.Models.Select(model => (model.Model, Away: TestKit.FlatDistance(model.Position, layer.Position))).OrderBy(each => each.Away).ToList();
                return $"{layer.Kind} {layer.Position.Y:0.00} {layer.Reach} {layer.Strength} {layer.HeightWeight} {near[0].Away:0.0} {near.Take(12).Sum(each => each.Away):0}";
            }),
        ];
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void No_cell_of_the_hall_is_too_full_for_a_layer_that_reaches_it(bool mirrored, int turns)
    {
        // The picture takes only so many layers per cell (SurfaceLayerGrid) and lets the weakest go: a stain would end at
        // the edge of a cell. So each layer must reach the same cells among the others as it does alone.
        var level = HallLying(mirrored, turns).Level;
        var all = SurfaceLayerGrid.Of(level);
        var fullest = 0;

        for (var number = 0; number < all.Layers.Count; number++)
        {
            var layer = all.Layers[number];
            var alone = SurfaceLayerGrid.Of(level.WithLayers([layer]));
            var reached = 0;
            for (var cell = 0; cell < all.Width * all.Depth; cell++)
            {
                var (x, z) = (cell % all.Width, cell / all.Width);
                if (alone.PatchesAt(x, z).Count + alone.StreaksAt(x, z).Count > 0)
                {
                    var there = SurfaceLayer.IsStreak(layer.Kind) ? all.StreaksAt(x, z) : all.PatchesAt(x, z);
                    Assert.True(there.Contains(number), $"{layer} is left out in cell {x}/{z}.");
                    fullest = Math.Max(fullest, there.Count);
                    reached++;
                }
            }

            Assert.True(reached > 0, $"{layer} reaches no cell.");
        }

        Assert.True(fullest > 1, "No cell holds two layers - the test would prove nothing.");
    }

    // ---- Helpers ------------------------------------------------------------------------------------------------------

    private static RoomTemplate Template(string name) => Templates.Single(template => template.Name == name);

    private static GeneratedLevel HallLying(bool mirrored, int turns)
    {
        var template = Template(Hall);
        return new RoomPreview((mirrored ? template.Mirrored() : template).Rotated(turns)).Build(1, Balance.Default);
    }

    private static GeneratedLevel Laid(string fittings, int seed = 3)
    {
        var template = RoomTemplateParser.Parse(Small, RoomKind.Combat, "combat/small.txt");
        fittings = "body coffin box -0.9 -0.3 0.9 0.3 0 0.8\n" + fittings;
        return new RoomPreview(template.WithFittings(RoomFittingsParser.Parse(fittings, "combat/small.fittings", template, _ => true))).Build(seed, Balance.Default);
    }

    // Where a point of the plan lies in the level when its room - as wide as deep - is mirrored and then turned clockwise.
    private static Vector3 Lying(Vector3 point, PlacedRoom room, bool mirrored, int turns)
    {
        Assert.Equal(room.Width, room.Depth);
        var size = room.Width * Level.CellSize;
        point = mirrored ? point with { X = size - point.X } : point;
        for (var turn = 0; turn < turns; turn++)
        {
            point = new Vector3(size - point.Z, point.Y, point.X);
        }

        return point + (new Vector3(room.X, 0f, room.Z) * Level.CellSize);
    }

    // From the space of a prop's model to the level, by its pose: as the game draws it (PropView).
    private static Matrix4x4 Drawn(Prop prop) =>
        (prop.Pose.IsMirrored ? Matrix4x4.CreateScale(-1f, 1f, 1f) : Matrix4x4.Identity)
        * Matrix4x4.CreateRotationY(prop.Pose.Degrees * MathF.PI / 180f)
        * Matrix4x4.CreateTranslation(prop.Centre.X, prop.Foot, prop.Centre.Y);

    // Where a point of a model lies on the plan: at 0 degrees its front looks along +Z, at 90 along +X.
    private static Vector3 OnPlan(FittedModel model, Vector3 point)
    {
        var (sin, cos) = MathF.SinCos(model.Degrees * MathF.PI / 180f);
        return model.Position + (point.X * new Vector3(cos, 0f, -sin)) + (point.Y * Vector3.UnitY) + (point.Z * new Vector3(sin, 0f, cos));
    }

    // A room of eight by eight cells with two doors, a corridor behind each, laid as the generator does. The preview of a
    // room opens one door cell only.
    private static GeneratedLevel LaidWithTwoDoors(string fittings, bool mirrored, int turns)
    {
        const int Size = 8;
        const int Ring = 2;
        const string Plan = "###++###\n#......#\n#......#\n#..GG..#\n#......#\n#......#\n#......#\n##+#####";
        var plain = RoomTemplateParser.Parse(Plan, RoomKind.Combat, "combat/doors.txt");
        var template = plain.WithFittings(RoomFittingsParser.Parse(fittings, "combat/doors.fittings", plain, _ => true));
        template = (mirrored ? template.Mirrored() : template).Rotated(turns);

        var cells = new Cell[Size + (2 * Ring), Size + (2 * Ring)];
        var floor = new List<(int X, int Z)>();
        for (var x = 0; x < cells.GetLength(0); x++)
        {
            for (var z = 0; z < cells.GetLength(1); z++)
            {
                var inside = x >= Ring && x < Size + Ring && z >= Ring && z < Size + Ring;
                cells[x, z] = inside ? template.CellAt(x - Ring, z - Ring) : Cell.Wall;
                if (!cells[x, z].IsSolid)
                {
                    floor.Add((x, z));
                }
            }
        }

        var room = new PlacedRoom(0, RoomKind.Combat, template.Name, Ring, Ring, Size, Size, 0, floor, [], []) { Fittings = template.Fittings };
        var (left, right, beyondLeft, beyondRight) = (Open(3, 0), Open(4, 0), Open(3, -1), Open(4, -1));
        var (south, beyondSouth) = (Open(2, 7), Open(2, 8));
        Assert.Equal(6, new HashSet<(int X, int Z)> { left, right, beyondLeft, beyondRight, south, beyondSouth }.Count);
        LevelDoor[] doors =
        [
            new(left.X, left.Z, 0, 1, SideOf(RoomSide.North)) { MoreCells = [right] },
            new(south.X, south.Z, 0, 2, SideOf(RoomSide.South)),
        ];
        return RoomFittingsPlacement.Place(new GeneratedLevel(0, new Level(cells, south.X, south.Z), [room], doors));

        (int X, int Z) Open(int x, int z)
        {
            var middle = Lying(new Vector3(x + 0.5f, 0f, z + 0.5f) * Level.CellSize, room, mirrored, turns);
            var cell = Level.ToGrid(middle.X, middle.Z);
            cells[cell.X, cell.Z] = new Cell(false, 0f, Cell.DefaultCeilingHeight);
            return cell;
        }

        // North and south stay when mirrored; a quarter turn takes each side to the next.
        RoomSide SideOf(RoomSide side) => (RoomSide)(((int)side + turns) % 4);
    }

    private static bool HasWall(Level level, int x, int z, RoomSide side)
    {
        var behind = WallTilePlacement.Behind(x, z, side);
        return !level[x, z].IsSolid && level[behind.X, behind.Z].IsSolid;
    }

    private static GlbMesh MeshOf(string model) =>
        GlbMeshes.Read(File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{model}.glb"))).Values.Single();

    // The rectangle a model covers on the floor, from its file.
    private static (Vector2 Min, Vector2 Max) GroundOf(FittedModel model)
    {
        var parts = GlbScene.Read(File.ReadAllBytes(RepositoryFiles.Find($"assets/models/{model.Model}.glb")));
        var corners = parts.SelectMany(part => (Vector3[])
        [
            part.Pivot + part.PositionMin, part.Pivot + part.PositionMax,
            part.Pivot + new Vector3(part.PositionMin.X, 0f, part.PositionMax.Z), part.Pivot + new Vector3(part.PositionMax.X, 0f, part.PositionMin.Z),
        ]).Select(corner => Vector3.Transform(corner, model.Placement)).ToList();
        return (new(corners.Min(at => at.X), corners.Min(at => at.Z)), new(corners.Max(at => at.X), corners.Max(at => at.Z)));
    }
}
