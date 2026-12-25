using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The fixed lights of a room (issue #1409): formula, walls, the choice per cell, flicker and the shader's copy.</summary>
public class RoomLightingTests
{
    // Two rooms of 4 x 6 m side by side, one wall between them (column 3: x = 6..8 m).
    private static readonly Level TwoRooms = LevelParser.Parse("""
        #######
        #..#..#
        #P.#..#
        #..#..#
        #######
        """);

    // The same two rooms with x and z swapped: the wall runs along x (row 3: z = 6..8 m).
    private static readonly Level TwoRoomsTurned = LevelParser.Parse("""
        #####
        #.P.#
        #...#
        #####
        #...#
        #...#
        #####
        """);

    private const float WallFrom = 6f;
    private const float WallTo = 8f;

    private static readonly Vector3 LeftOfTheWall = new(WallFrom - 0.3f, 2f, 5f);
    private static readonly Vector3 RightOfTheWall = new(WallTo + 0.3f, 2f, 5f);

    private static Vector3 Lit(Level level, Vector3 point, Vector3 normal, long tick = 0) =>
        RoomLighting.At(level, RoomLightGrid.Of(level), point, normal, tick);

    [Theory]
    [InlineData(RoomLightKind.Torch)]
    [InlineData(RoomLightKind.Candelabrum)]
    [InlineData(RoomLightKind.Brazier)]
    [InlineData(RoomLightKind.Fireplace)]
    public void No_light_of_any_kind_goes_through_a_wall_from_either_side(RoomLightKind kind)
    {
        foreach (var (lamp, own, other, towardOwn) in new[]
        {
            (LeftOfTheWall, WallFrom, WallTo, -1f),
            (RightOfTheWall, WallTo, WallFrom, 1f),
        })
        {
            var level = TwoRooms.WithLights([new RoomLight(lamp, kind)]);
            var away = -towardOwn;

            // The wall's face in the light's room is lit, its face in the other room is not - and no floor behind it.
            Assert.True(Lit(level, new Vector3(own, 2f, 5f), new Vector3(towardOwn, 0f, 0f)).X > 0.1f);
            for (var z = 2.05f; z < 8f; z += 0.35f)
            {
                for (var far = 0.01f; far < 4f; far += 0.3f)
                {
                    Assert.Equal(Vector3.Zero, Lit(level, new Vector3(other + (away * far), 0f, z), Vector3.UnitY));
                }

                for (var y = 0.1f; y < 3.5f; y += 0.4f)
                {
                    Assert.Equal(Vector3.Zero, Lit(level, new Vector3(other, y, z), new Vector3(away, 0f, 0f)));
                }
            }
        }
    }

    [Fact]
    public void Without_the_wall_the_same_points_are_lit()
    {
        // The counter-check of the test above: the points behind the wall are within reach of the light.
        var open = TwoRooms.WithCells([(3, 1, Cell.Floor), (3, 2, Cell.Floor), (3, 3, Cell.Floor)])
            .WithLights([new RoomLight(LeftOfTheWall, RoomLightKind.Torch)]);

        Assert.True(Lit(open, new Vector3(WallTo + 0.1f, 0f, 5f), Vector3.UnitY).X > 0.05f);
    }

    [Fact]
    public void A_wall_that_stands_and_later_opens_lets_the_light_through()
    {
        var closed = TwoRooms.WithLights([new RoomLight(LeftOfTheWall, RoomLightKind.Torch)]);
        var behind = new Vector3(WallTo + 0.1f, 0f, 5f);
        var opened = closed.WithCells([(3, 2, Cell.Floor)]);

        Assert.Equal(Vector3.Zero, Lit(closed, behind, Vector3.UnitY));
        Assert.True(Lit(opened, behind, Vector3.UnitY).X > 0.05f);
    }

    [Fact]
    public void A_closed_door_stops_the_light_as_a_wall_does()
    {
        // A door in the way between the two rooms: closed it is wall, open it is floor (GameWorld.Level).
        var doorway = TwoRooms.WithCells([(3, 2, Cell.Floor)]).WithLights([new RoomLight(LeftOfTheWall, RoomLightKind.Torch)]);
        var closed = doorway.WithCells([(3, 2, Cell.Wall)]);
        var behind = new Vector3(WallTo + 0.1f, 0f, 5f);

        Assert.True(Lit(doorway, behind, Vector3.UnitY).X > 0.05f);
        Assert.Equal(Vector3.Zero, Lit(closed, behind, Vector3.UnitY));
    }

    [Fact]
    public void A_panel_inside_the_wall_cell_is_lit_only_from_its_near_half()
    {
        var level = TwoRooms.WithLights([new RoomLight(LeftOfTheWall, RoomLightKind.Torch)]);

        // Points inside the wall cell, as the leaf of a door has them.
        Assert.True(Lit(level, new Vector3(WallFrom + 0.4f, 2f, 5f), -Vector3.UnitX).X > 0f);
        Assert.Equal(Vector3.Zero, Lit(level, new Vector3(WallTo - 0.4f, 2f, 5f), -Vector3.UnitX));
    }

    // The leaf of a closed door stands in the middle of its wall cell (x = 7 m here, the wall cell is x 6..8, z 4..6).
    // Lights off to the side: in front of the door's own cell, and so far that the straight way would cross the jamb.
    [Theory]
    [InlineData(false, 4.15f, false)]
    [InlineData(false, 2.5f, false)]
    [InlineData(true, 4.15f, false)]
    [InlineData(true, 2.5f, false)]
    [InlineData(false, 4.15f, true)]
    [InlineData(false, 2.5f, true)]
    [InlineData(true, 4.15f, true)]
    [InlineData(true, 2.5f, true)]
    public void A_door_leaf_is_lit_all_over_on_the_side_of_the_light_and_not_at_all_on_the_other(bool farSide, float along, bool turned)
    {
        Vector3 Turn(float x, float y, float z) => turned ? new Vector3(z, y, x) : new Vector3(x, y, z);
        var room = turned ? TwoRoomsTurned : TwoRooms;
        var level = room.WithLights([new RoomLight(Turn(farSide ? WallTo + 0.3f : WallFrom - 0.3f, 2f, along), RoomLightKind.Fireplace)]);
        var toLight = farSide ? 1f : -1f;

        for (var across = 4.05f; across < 6f; across += 0.19f)
        {
            var lit = Lit(level, Turn(7f + (0.05f * toLight), 1.5f, across), Turn(toLight, 0f, 0f));
            var dark = Lit(level, Turn(7f - (0.05f * toLight), 1.5f, across), Turn(-toLight, 0f, 0f));

            Assert.True(lit.X > 0f, $"the leaf is dark on the light's side at {across}");
            Assert.Equal(Vector3.Zero, dark);
        }
    }

    [Fact]
    public void A_point_inside_a_pillar_is_lit_from_the_half_toward_the_light()
    {
        // Open on both axes: there is no way through to take an axis from.
        var hall = LevelParser.Parse("""
            #######
            #.....#
            #..#..#
            #P....#
            #######
            """);
        var level = hall.WithLights([new RoomLight(new Vector3(5f, 2f, 3f), RoomLightKind.Torch)]);

        // Each point is on the light's half by one axis alone and on the other half by the other.
        Assert.True(Lit(level, new Vector3(7.7f, 2f, 4.1f), -Vector3.UnitZ).X > 0f);
        Assert.Equal(Vector3.Zero, Lit(level, new Vector3(6.3f, 2f, 5.9f), -Vector3.UnitX));
    }

    [Fact]
    public void Of_more_than_eight_lights_in_sight_the_strongest_at_the_cell_shine_into_it()
    {
        // A long hall seen from cell (1, 1), x = 2..4 m: every light is in sight and in reach. The two weak ones stand
        // first in the level: a candle stand (nearer than three of the torches, but weaker) and the farthest torch.
        var hall = LevelParser.Parse("""
            ############
            #P.........#
            #..........#
            ############
            """);
        static RoomLight At(float distance, RoomLightKind kind = RoomLightKind.Torch) => new(new Vector3(4f + distance, 2f, 3f), kind);
        var level = hall.WithLights([
            At(2f, RoomLightKind.Candelabrum), At(3.4f),
            At(2.8f), At(0f), At(2.4f), At(0.4f), At(2.6f), At(0.8f), At(1.6f), At(1.2f),
        ]);

        var chosen = RoomLightGrid.Of(level).LightsAt(1, 1);

        Assert.Equal(Enumerable.Range(2, RoomLightGrid.MostPerCell), chosen.Order());
    }

    [Fact]
    public void The_way_to_a_light_finds_every_wall_a_fine_walk_finds()
    {
        // A crooked room with single walls: the cell-by-cell walk against small steps along the way.
        var level = LevelParser.Parse("""
            ########
            #..#...#
            #.P..#.#
            ##..#..#
            #......#
            ########
            """);
        var grid = RoomLightGrid.Of(level);
        var lamps = new[] { new Vector2(3.1f, 3.3f), new Vector2(12.6f, 9.2f), new Vector2(9.7f, 2.4f) };
        var (hidden, seen) = (0, 0);
        foreach (var lamp in lamps)
        {
            for (var x = 2.03f; x < 14f; x += 0.47f)
            {
                for (var z = 2.07f; z < 10f; z += 0.43f)
                {
                    var (cellX, cellZ) = Level.ToGrid(x, z);
                    if (level[cellX, cellZ].IsSolid)
                    {
                        continue;
                    }

                    var from = new Vector2(x, z);
                    var walked = false;
                    for (var i = 0; i <= 4000; i++)
                    {
                        var at = Vector2.Lerp(from, lamp, i / 4000f);
                        var (cx, cz) = Level.ToGrid(at.X, at.Y);
                        walked |= level[cx, cz].IsSolid;
                    }

                    // A way that only grazes a corner may differ; the fine walk misses it, so it never says more.
                    var found = RoomLighting.IsHidden(grid.IsSolid, x, z, lamp.X, lamp.Y);
                    Assert.False(walked && !found, $"a wall between {from} and {lamp} was missed");
                    hidden += found ? 1 : 0;
                    seen += found ? 0 : 1;
                }
            }
        }

        Assert.True(hidden > 100 && seen > 100, $"hidden {hidden}, seen {seen}");
    }

    [Fact]
    public void The_light_falls_off_softly_to_nothing_at_its_reach()
    {
        Assert.Equal(1f, RoomLighting.Fall(0f, 4f));
        Assert.Equal(0.5f, RoomLighting.Fall(2f, 4f), 5);
        Assert.Equal(0f, RoomLighting.Fall(4f, 4f));
        Assert.Equal(0f, RoomLighting.Fall(9f, 4f));
        var before = 1f;
        for (var d = 0.1f; d <= 4f; d += 0.1f)
        {
            var now = RoomLighting.Fall(d, 4f);
            Assert.True(now <= before && before - now < 0.05f, $"a step at {d} m");
            before = now;
        }
    }

    [Fact]
    public void A_surface_turned_away_gets_only_the_wrap()
    {
        Assert.Equal(0f, RoomLighting.Facing(-1f, 0f));
        Assert.Equal(0.35f, RoomLighting.Facing(-1f, 0.35f), 5);
        Assert.Equal(1f, RoomLighting.Facing(1f, 0f));
        Assert.Equal(1f, RoomLighting.Facing(1f, 0.35f), 5);
    }

    [Fact]
    public void Many_lights_together_never_add_more_than_the_cap()
    {
        var lights = Enumerable.Range(0, 8).Select(i => new RoomLight(new Vector3(3f + (i * 0.1f), 1f, 5f), RoomLightKind.Fireplace));
        var level = TwoRooms.WithLights(lights);

        var lit = Lit(level, new Vector3(3.3f, 0f, 5f), Vector3.UnitY);

        Assert.Equal(RoomLighting.MostLight, lit.X, 4);
        Assert.Equal(RoomLightLooks.FireColour.Y * RoomLighting.MostLight, lit.Y, 4);
    }

    [Fact]
    public void No_cell_holds_more_lights_than_the_cap_however_many_the_level_has()
    {
        var lights = Enumerable.Range(0, 40).Select(i => new RoomLight(new Vector3(2.2f + (i * 0.09f), 2f, 3f + (i % 5)), RoomLightKind.Torch));
        var level = TwoRooms.WithLights(lights);

        var grid = RoomLightGrid.Of(level);

        var most = 0;
        for (var z = 0; z < grid.Depth; z++)
        {
            for (var x = 0; x < grid.Width; x++)
            {
                most = Math.Max(most, grid.LightsAt(x, z).Count);
                Assert.Equal(grid.LightsAt(x, z).Count, grid.LightsAt(x, z).Distinct().Count());
            }
        }

        Assert.Equal(RoomLightGrid.MostPerCell, most);
    }

    [Fact]
    public void Lights_behind_a_wall_take_no_place_from_the_light_of_the_room()
    {
        // Eight fireplaces next door, each stronger at cell (2, 2) than the one candle stand in this room's far corner.
        var next = Enumerable.Range(0, 8).Select(i => new RoomLight(new Vector3(WallTo + 0.2f + (i * 0.05f), 2f, 5f), RoomLightKind.Fireplace));
        var candles = new RoomLight(new Vector3(2.5f, 1f, 2.5f), RoomLightKind.Candelabrum);
        var level = TwoRooms.WithLights([.. next, candles]);

        var grid = RoomLightGrid.Of(level);

        Assert.Contains(8, grid.LightsAt(2, 2));
        Assert.True(Lit(level, new Vector3(4.1f, 0f, 4.1f), Vector3.UnitY).X > 0f);
    }

    [Fact]
    public void Every_light_that_reaches_a_point_is_in_the_list_of_its_cell()
    {
        var level = TwoRooms.WithLights([
            new RoomLight(new Vector3(2.5f, 2f, 2.5f), RoomLightKind.Candelabrum),
            new RoomLight(new Vector3(11f, 2f, 7f), RoomLightKind.Torch),
        ]);
        var grid = RoomLightGrid.Of(level);
        for (var x = 2.01f; x < 12f; x += 0.21f)
        {
            for (var z = 2.01f; z < 8f; z += 0.23f)
            {
                var (cellX, cellZ) = Level.ToGrid(x, z);
                for (var i = 0; i < 2; i++)
                {
                    var light = level.Lights()[i];
                    var reaches = !level[cellX, cellZ].IsSolid
                        && Vector2.Distance(new Vector2(x, z), new Vector2(light.Position.X, light.Position.Z)) < RoomLightLooks.Of(light.Kind).Reach;
                    Assert.True(!reaches || grid.LightsAt(cellX, cellZ).Contains(i), $"light {i} missing at {x}/{z}");
                }
            }
        }
    }

    [Theory]
    [InlineData(LightFlickerKind.Fire, 0.75f, 1.25f, 0.035f, 0.027f)]
    [InlineData(LightFlickerKind.Candles, 0.86f, 1.07f, 0f, 0.015f)]
    public void A_flame_flickers_within_its_bounds(LightFlickerKind kind, float least, float most, float side, float up)
    {
        var (low, high) = (float.MaxValue, float.MinValue);
        for (var tick = 0L; tick < 3600; tick++)
        {
            var sample = LightFlicker.At(kind, tick, 12345);
            Assert.InRange(sample.Factor, least, most);
            Assert.True(new Vector2(sample.Offset.X, sample.Offset.Z).Length() <= side + 1e-5f);
            Assert.InRange(sample.Offset.Y, -up, up + 1e-5f);
            (low, high) = (MathF.Min(low, sample.Factor), MathF.Max(high, sample.Factor));
        }

        Assert.True(high - low > 0.05f, $"the flame does not move: {low}..{high}");
    }

    [Theory]
    [InlineData(LightFlickerKind.Fire, 0.25f)]
    [InlineData(LightFlickerKind.Candles, 0.03f)]
    public void The_brightness_never_jumps_from_one_tick_to_the_next(LightFlickerKind kind, float mostStep)
    {
        for (var tick = 0L; tick < 3600; tick++)
        {
            var step = LightFlicker.At(kind, tick + 1, 7).Factor - LightFlicker.At(kind, tick, 7).Factor;
            Assert.True(MathF.Abs(step) <= mostStep, $"a jump of {step} at tick {tick}");
        }
    }

    [Fact]
    public void The_same_tick_looks_the_same_and_two_lights_flicker_apart()
    {
        var torch = new RoomLight(new Vector3(3f, 2f, 3f), RoomLightKind.Torch);
        var next = torch with { Position = new Vector3(5f, 2f, 3f) };
        var shifted = torch with { Phase = 1 };

        Assert.Equal(RoomLighting.Source(torch, 500), RoomLighting.Source(torch, 500));
        Assert.NotEqual(RoomLighting.Source(torch, 500).Colour, RoomLighting.Source(next, 500).Colour);
        Assert.NotEqual(RoomLighting.Source(torch, 500).Colour, RoomLighting.Source(shifted, 500).Colour);
    }

    [Fact]
    public void The_flames_drawn_by_the_flame_tick_move_with_the_light()
    {
        // Two stands at two places: at the same flame tick (within the loop) their light is the same.
        var one = new RoomLight(new Vector3(3f, 1f, 3f), RoomLightKind.Candelabrum);
        var other = one with { Position = new Vector3(5f, 1f, 3f) };
        var apart = RoomLighting.FlameTick(one, 0) - RoomLighting.FlameTick(other, 0);
        Assert.NotEqual(0, apart % CandleFlame.LoopTicks);

        for (var tick = (long)CandleFlame.LoopTicks; tick < 3 * CandleFlame.LoopTicks; tick++)
        {
            Assert.Equal(RoomLighting.Source(one, tick).Colour, RoomLighting.Source(other, tick + apart).Colour);
        }
    }

    [Fact]
    public void Every_kind_of_light_has_a_look_within_the_farthest_reach()
    {
        foreach (var kind in Enum.GetValues<RoomLightKind>())
        {
            var look = RoomLightLooks.Of(kind);
            Assert.InRange(look.Reach, 1f, RoomLightLooks.FarthestReach);
            Assert.InRange(look.Strength, 0.1f, RoomLighting.MostLight);
        }
    }

    [Fact]
    public void Each_candle_is_caught_by_the_draught_once_per_loop()
    {
        for (var candle = 0; candle < CandleFlame.PerStand; candle++)
        {
            var draught = Enumerable.Range(0, CandleFlame.LoopTicks).Count(t => CandleFlame.PoseAt(candle, t) == CandlePose.Draft);
            Assert.Equal(CandleFlame.PoseTicks, draught);
            Assert.Equal(CandleFlame.PoseAt(candle, 5), CandleFlame.PoseAt(candle, 5 + CandleFlame.LoopTicks));
        }
    }

    [Fact]
    public void The_shader_has_the_same_numbers()
    {
        var shader = Regex.Replace(File.ReadAllText(RepositoryFiles.Find("assets/shaders/level.fs")), @"\s+", string.Empty);
        static string N(float value) => value.ToString("0.0##", CultureInfo.InvariantCulture);

        Assert.Contains($"constfloatcellSize={N(Level.CellSize)};", shader, StringComparison.Ordinal);
        Assert.Contains($"i<{RoomLightGrid.MostPerCell};i++)", shader, StringComparison.Ordinal);
        Assert.Contains($"normal.xz*{N(RoomLighting.Lift)};", shader, StringComparison.Ordinal);
        Assert.Contains($"(0.5*cellSize-{N(RoomLighting.FaceInset)})", shader, StringComparison.Ordinal);
        Assert.Contains($"if(most>{N(RoomLighting.MostLight)})", shader, StringComparison.Ordinal);
        Assert.Contains($"sum*={N(RoomLighting.MostLight)}/most;", shader, StringComparison.Ordinal);
        Assert.Contains("smoothstep(-0.02,0.45,dot(normal,toLight/d))", shader, StringComparison.Ordinal);
        Assert.Contains("left*left*(3.0-2.0*left)", shader, StringComparison.Ordinal);
    }
}
