using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// The wall pieces with real depth (issue #1543): which piece stands where comes from the seed, never at a door or in
/// front of anything, the wall behind stays as solid as it was, and each model closes the hole cut for it.
/// </summary>
public class WallTileTests
{
    private const int Seeds = 100;

    private static readonly LevelZero Catacombs = new(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));

    private static readonly Lazy<(GeneratedLevel Level, IReadOnlyList<WallTile> Tiles)[]> Levels = new(() => Enumerable.Range(0, Seeds)
        .Select(seed => Catacombs.Build(seed, Balance.Default))
        .Select(level => (level, WallTilePlacement.Place(level)))
        .ToArray());

    // A closet of one cell with a wall on every side, under the standard ceiling.
    private static readonly Level Closet = LevelParser.Parse("""
        ###
        #P#
        ###
        """);

    [Fact]
    public void The_same_seed_gives_the_same_pieces()
    {
        foreach (var seed in new[] { 0, 7, 4711 })
        {
            var first = WallTilePlacement.Place(Catacombs.Build(seed, Balance.Default));
            var again = WallTilePlacement.Place(Catacombs.Build(seed, Balance.Default));
            var world = Catacombs.NewRun(seed, Balance.Default);

            Assert.NotEmpty(first);
            Assert.Equal(first, again);
            Assert.Equal(first, world.WallTiles);
        }
    }

    [Fact]
    public void The_pieces_stand_as_before_in_the_second_and_third_run_of_a_level()
    {
        // The level starts again with a new seed (GameWorld.Restarted), but its walls are the same walls.
        var world = Catacombs.NewRun(7, Balance.Default);
        var second = world.Restarted();
        var third = second.Restarted();

        Assert.NotEmpty(world.WallTiles);
        Assert.Equal(world.WallTiles, second.WallTiles);
        Assert.Equal(world.WallTiles, third.WallTiles);
    }

    [Fact]
    public void Another_seed_gives_other_pieces()
    {
        var different = Levels.Value.Take(20).Select(entry => string.Join(";", entry.Tiles)).Distinct().Count();

        Assert.Equal(20, different);
    }

    [Fact]
    public void Every_kind_turns_up_in_the_levels_of_the_game()
    {
        var seen = Levels.Value.SelectMany(entry => entry.Tiles).Select(tile => tile.Kind).ToHashSet();

        // All but the walled-up window, which no level sets any more (issue #1832).
        Assert.Equal(Enum.GetValues<WallTileKind>().Except([WallTileKind.BlindWindow]).Order(), seen.Order());
    }

    [Fact]
    public void No_level_has_a_walled_up_window()
    {
        // A window makes no sense under the ground (issue #1832).
        Assert.All(Enumerable.Range(0, 500), seed => Assert.DoesNotContain(
            WallTilePlacement.Place(Catacombs.Build(seed, Balance.Default)),
            tile => tile.Kind == WallTileKind.BlindWindow));
    }

    [Fact]
    public void Every_kind_has_its_own_line_in_the_table_of_shapes()
    {
        Assert.All(Enum.GetValues<WallTileKind>(), kind => Assert.Equal(kind, WallTileShape.Of(kind).Kind));
        Assert.Equal(Enum.GetValues<WallTileKind>().Length, WallTileShape.All.Count);
    }

    [Fact]
    public void A_piece_stands_in_a_wall_and_never_at_a_door()
    {
        Assert.All(Levels.Value, entry =>
        {
            var doorCells = entry.Level.Doors.SelectMany(door => door.Cells).ToHashSet();
            Assert.All(entry.Tiles, tile =>
            {
                var behind = WallTilePlacement.Behind(tile.X, tile.Z, tile.Side);
                Assert.False(entry.Level.Level[tile.X, tile.Z].IsSolid);
                Assert.True(entry.Level.Level[behind.X, behind.Z].IsSolid);
                Assert.All(doorCells, door => Assert.True(Math.Abs(door.X - tile.X) + Math.Abs(door.Z - tile.Z) > 1, $"{tile} at door {door}"));
            });
        });
    }

    [Fact]
    public void A_piece_stands_behind_nothing()
    {
        Assert.All(Levels.Value, entry =>
        {
            var things = (entry.Level.Chests ?? []).Select(chest => (chest.X, chest.Z))
                .Concat((entry.Level.Teleporters ?? []).Select(teleporter => (teleporter.X, teleporter.Z)))
                .Concat(entry.Level.Well is { } well ? [(well.X, well.Z)] : [])
                .ToHashSet();
            Assert.All(entry.Tiles, tile => Assert.DoesNotContain((tile.X, tile.Z), things));
        });
    }

    [Fact]
    public void A_piece_fits_under_the_ceiling_and_on_a_floor_of_whole_metres()
    {
        Assert.All(Levels.Value, entry => Assert.All(entry.Tiles, tile =>
        {
            var cell = entry.Level.Level[tile.X, tile.Z];
            Assert.True(tile.Shape.Top <= cell.CeilingHeight - cell.FloorHeight, $"{tile} is too high");
            Assert.Equal(MathF.Round(cell.FloorHeight), cell.FloorHeight);
        }));
    }

    [Fact]
    public void The_pieces_are_sparse_and_no_two_share_a_block_of_wall_or_stick_out_at_a_corner()
    {
        Assert.All(Levels.Value, entry =>
        {
            var tiles = entry.Tiles;
            var blocks = tiles.Select(tile => WallTilePlacement.Behind(tile.X, tile.Z, tile.Side)).ToList();
            Assert.Equal(blocks.Count, blocks.Distinct().Count());
            Assert.All(tiles, tile => Assert.All(tiles.Where(other => other != tile), other =>
                Assert.True(Math.Max(Math.Abs(other.X - tile.X), Math.Abs(other.Z - tile.Z)) >= WallTilePlacement.Spacing, $"{tile} beside {other}")));
            Assert.All(entry.Level.Rooms, room =>
            {
                // A room with fixed fittings rolls none (issue #1585): what hangs there are the pieces of its plan, and no more.
                var floor = room.FloorCells.ToHashSet();
                var here = tiles.Where(tile => floor.Contains((tile.X, tile.Z))).ToList();
                if (room.Fittings is { } plan)
                {
                    var planned = plan.Groups.SelectMany(group => group.Pieces).OfType<FittedTile>().Select(tile => tile.Kind).ToList();
                    Assert.All(here.GroupBy(tile => tile.Kind), kind => Assert.True(kind.Count() <= planned.Count(each => each == kind.Key), $"{kind.Key} is not in the plan."));
                    return;
                }

                Assert.True(here.Count <= WallTilePlacement.MostPerRoom);
                Assert.Equal(here.Count, here.Select(tile => tile.Kind).Distinct().Count());
            });
            Assert.All(tiles, tile =>
            {
                // The wall goes on behind the neighbours along it: no free corner of rock beside the piece.
                var along = tile.Side is RoomSide.North or RoomSide.South ? (X: 1, Z: 0) : (X: 0, Z: 1);
                var behind = WallTilePlacement.Behind(tile.X, tile.Z, tile.Side);
                Assert.True(entry.Level.Level[behind.X - along.X, behind.Z - along.Z].IsSolid, $"{tile} at a corner");
                Assert.True(entry.Level.Level[behind.X + along.X, behind.Z + along.Z].IsSolid, $"{tile} at a corner");
            });
        });
    }

    [Fact]
    public void A_flame_keeps_its_wall_plain()
    {
        var (generated, tiles) = Levels.Value[0];
        var chosen = tiles[0];
        var (position, facing) = WallTileLook.Place(generated.Level, chosen);
        var torch = new RoomLight(position + (facing * 0.2f) + new Vector3(0f, 2.4f, 0f), RoomLightKind.Torch);

        var withTorch = WallTilePlacement.Place(generated with { Level = generated.Level.WithLights([torch]) });

        Assert.DoesNotContain(withTorch, tile => (tile.X, tile.Z, tile.Side) == (chosen.X, chosen.Z, chosen.Side));
    }

    [Fact]
    public void The_holes_are_only_drawn_and_the_level_of_the_game_has_none()
    {
        var generated = Catacombs.Build(3, Balance.Default);
        var world = Catacombs.NewRun(3, Balance.Default);

        var drawn = WallTileLook.WithHoles(world.LevelAsBuilt, world.WallTiles);

        Assert.NotEmpty(world.WallTiles);
        Assert.Equal(generated.Level.WallCutouts, world.Level.WallCutouts);
        Assert.Equal(generated.Level.WallCutouts.Count + world.WallTiles.Count, drawn.WallCutouts.Count);
    }

    [Fact]
    public void A_wall_with_a_piece_stops_a_body_and_a_shot_as_before()
    {
        var holes = WallTileLook.WithHoles(Closet, Enum.GetValues<RoomSide>().Select(side => new WallTile(1, 1, side, WallTileKind.FanStack)));
        Assert.Equal(4, holes.WallCutouts.Count);
        var centre = Closet.CellCenter(1, 1);

        foreach (var direction in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitZ, -Vector3.UnitZ })
        {
            foreach (var height in new[] { 0.2f, 1.3f, 2.9f })
            {
                var from = centre + new Vector3(0f, height, 0f);
                Assert.Equal(Raycast.AgainstLevel(Closet, from, direction, 10f), Raycast.AgainstLevel(holes, from, direction, 10f));
                Assert.Equal(Level.CellSize / 2f, Raycast.AgainstLevel(holes, from, direction, 10f)!.Value.Distance, 3);
            }
        }

        foreach (var move in new[] { Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY })
        {
            var plain = new GameWorld(Closet);
            var carved = new GameWorld(holes);
            var start = plain.Player.Position;
            for (var tick = 0; tick < 60; tick++)
            {
                plain.Tick(new PlayerInput(move, Vector2.Zero, false));
                carved.Tick(new PlayerInput(move, Vector2.Zero, false));
                Assert.Equal(plain.Player.Position, carved.Player.Position);
            }

            Assert.NotEqual(start, plain.Player.Position);
            Assert.True(Vector3.Distance(centre, carved.Player.Position) < Level.CellSize / 2f);
        }
    }

    public static TheoryData<WallTileKind> Kinds() => [.. Enum.GetValues<WallTileKind>()];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void The_models_close_the_hole_of_their_piece_seen_from_any_place_in_front(WallTileKind kind)
    {
        var shape = WallTileShape.Of(kind);
        var triangles = shape.Modules.SelectMany(Triangles).ToList();

        var open = SeeThrough(triangles, shape.Bottom, shape.Top);

        Assert.True(open.Count == 0, $"{kind}: {open.Count} rays look past the piece, e.g. {open.FirstOrDefault()}");
    }

    [Fact]
    public void A_stack_without_its_upper_module_leaves_the_wall_open()
    {
        // Counter-proof of the check above.
        var tomb = WallTileShape.Of(WallTileKind.TombHigh);

        Assert.NotEmpty(SeeThrough(Triangles(tomb.Modules[0]).ToList(), tomb.Bottom, tomb.Top));
    }

    private static IEnumerable<(Vector3 A, Vector3 B, Vector3 C)> Triangles(string module)
    {
        var mesh = GlbMeshes.Read(File.ReadAllBytes(RepositoryFiles.Find("assets/models/" + WallTileLook.FileName(module))))[WallTileLook.Part];
        for (var i = 0; i < mesh.Triangles.Count; i += 3)
        {
            yield return (mesh.Corners[mesh.Triangles[i]], mesh.Corners[mesh.Triangles[i + 1]], mesh.Corners[mesh.Triangles[i + 2]]);
        }
    }

    // Rays from a few eyes through a grid over the hole. The graphics card draws only the front of a triangle: a ray
    // whose nearest triangle shows its back, or that meets none, looks into or past the wall.
    private static List<(Vector3 Eye, Vector2 Point)> SeeThrough(IReadOnlyList<(Vector3 A, Vector3 B, Vector3 C)> triangles, float bottom, float top)
    {
        Vector3[] eyes = [new(0.013f, 1.6f, 2f), new(-0.71f, 0.53f, 2f), new(0.69f, 2.9f, 2f), new(0.021f, 1.6f, 9f)];
        var open = new List<(Vector3, Vector2)>();
        const float step = 1f / 12f;
        foreach (var eye in eyes)
        {
            for (var x = -0.97f; x < 0.98f; x += step)
            {
                for (var y = bottom + 0.031f; y < top - 0.01f; y += step)
                {
                    var direction = Vector3.Normalize(new Vector3(x, y, 0f) - eye);
                    var nearest = float.MaxValue;
                    var front = false;
                    foreach (var (a, b, c) in triangles)
                    {
                        if (Hit(eye, direction, a, b, c) is { } distance && distance < nearest)
                        {
                            nearest = distance;
                            front = Vector3.Dot(Vector3.Cross(b - a, c - a), direction) < 0f;
                        }
                    }

                    if (!front)
                    {
                        open.Add((eye, new Vector2(x, y)));
                    }
                }
            }
        }

        return open;
    }

    // Moeller-Trumbore: the distance along the ray to the triangle, from either side.
    private static float? Hit(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c)
    {
        var ab = b - a;
        var ac = c - a;
        var p = Vector3.Cross(direction, ac);
        var determinant = Vector3.Dot(ab, p);
        if (MathF.Abs(determinant) < 1e-9f)
        {
            return null;
        }

        var s = origin - a;
        var u = Vector3.Dot(s, p) / determinant;
        var q = Vector3.Cross(s, ab);
        var v = Vector3.Dot(direction, q) / determinant;
        if (u < -1e-5f || v < -1e-5f || u + v > 1f + 1e-5f)
        {
            return null;
        }

        var distance = Vector3.Dot(ac, q) / determinant;
        return distance > 0f ? distance : null;
    }
}
