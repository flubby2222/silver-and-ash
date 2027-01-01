using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1443: the props of the room templates. Large ones stand in every run, small ones as the seed says; every
/// arrangement, turned and mirrored, keeps its ways wide and lets every enemy through. Corridors have none: one cell wide,
/// they have no room for the 2 m that Gorm needs.
/// </summary>
public class PropRoomPlacementTests
{
    private const int Second = SimulationClock.TicksPerSecond;

    // The widest way beside a prop that may still be closed: it stands against the wall.
    private const float Closed = 0.05f;

    // Narrower than this a way beside a prop must not be (issue #1007).
    private const float Way = 1.2f;

    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    // Every place taken, so that a test sees the fullest arrangement.
    private static readonly Balance Full = Balance.Default with { Props = Balance.Default.Props with { SmallChance = 1f } };

    public static TheoryData<string, int, bool> Arrangements()
    {
        var data = new TheoryData<string, int, bool>();
        foreach (var template in Templates.Where(template => template.PropSlots.Count > 0))
        {
            for (var turns = 0; turns < 4; turns++)
            {
                data.Add(template.Name, turns, false);
                data.Add(template.Name, turns, true);
            }
        }

        return data;
    }

    [Fact]
    public void Every_accepted_prop_stands_in_some_room()
    {
        // Issue #1867, "Stand" of 2027-01-01: a piece the fittings of a room set down to break stands in a room too, as the
        // jug does in Gorm's hall. Read from the fittings files beside the templates.
        var fitted = Templates
            .SelectMany(template => template.Fittings?.Groups.SelectMany(group => group.Pieces).OfType<FittedProp>() ?? [])
            .Select(piece => PropLibrary.Sets.Single(set => set.Parts is [var part] && part.Kind == piece.Kind).Symbol);
        var used = Templates.SelectMany(template => template.PropSlots).Select(slot => slot.Symbol).Concat(fitted).ToHashSet();

        // Issue #1475, "Stand" of 2026-12-27: only the six new pieces from #1473 wait for a room of their own. The list holds
        // in both directions - each of them stands in the test room, and as soon as one stands in a room template this is red
        // until it is off the list. For every other prop the check is the same as before.
        (char Symbol, string Name)[] waitForTheirOwnRoom =
        [
            ('w', "chained wall"),
            ('f', "ball and chain"),
            ('r', "straw bed"),
            ('i', "iron cage"),
            ('h', "hanging chain"),
            ('g', "grille door"),

            // Issue #1531: Props Paket 4 waits for the new rooms.
            ('v', "pew"), ('y', "grave cross"), ('m', "rug"),

            // Issue #1544: so does what came of Props Paket 5 after the jug.
            ('l', "candle group"), ('q', "rubble heap"),
        ];
        var testRoom = File.ReadAllText(RepositoryFiles.Find("assets/levels/props.txt"));
        Assert.All(waitForTheirOwnRoom, waits => Assert.Contains(waits.Symbol, testRoom));
        Assert.All(waitForTheirOwnRoom, waits => Assert.DoesNotContain(waits.Symbol, used));
        Assert.All(waitForTheirOwnRoom, waits => Assert.Equal(waits.Name, Assert.Single(PropLibrary.SetFor(waits.Symbol)!.Parts).Kind.Name));

        Assert.Equal(PropLibrary.Sets.Select(set => set.Symbol).Except(waitForTheirOwnRoom.Select(waits => waits.Symbol)).Order(), used.Order());
    }

    [Theory]
    [MemberData(nameof(Arrangements))]
    public void Beside_every_prop_there_is_either_no_gap_or_a_way_of_1_2_metres(string name, int turns, bool mirrored)
    {
        var level = Preview(name, turns, mirrored).Build(seed: 1, Full).Level;
        var walls = (from x in Enumerable.Range(0, level.Width)
                     from z in Enumerable.Range(0, level.Depth)
                     where level[x, z].IsSolid
                     select new GroundBox(new Vector2(x, z) * Level.CellSize, new Vector2(x + 1, z + 1) * Level.CellSize)).ToList();

        Assert.NotEmpty(level.Props);

        // What stands in one cell is one obstacle: between the crates of a stack no way is meant.
        var outlines = level.Props
            .GroupBy(prop => Level.ToGrid(prop.Centre.X, prop.Centre.Y), prop => prop.Ground)
            .ToDictionary(cell => cell.Key, cell => cell.Aggregate((a, b) => a.Around(b)));
        foreach (var (cell, outline) in outlines)
        {
            var others = walls.Concat(outlines.Where(other => other.Key != cell).Select(other => other.Value)).ToList();
            foreach (var side in new[] { Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY })
            {
                var gap = others.Min(other => GapTowards(outline, other, side));
                Assert.True(gap <= Closed || gap >= Way - 0.001f, $"{gap:0.00} m beside the prop in cell {cell} of {name}, towards {side}");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Arrangements))]
    public void No_prop_stands_at_a_door_or_by_a_chest(string name, int turns, bool mirrored)
    {
        var template = Turned(name, turns, mirrored);

        foreach (var slot in template.PropSlots)
        {
            Assert.All(template.DoorSlots, door => Assert.True(
                Math.Max(Math.Abs(door.X - slot.X), Math.Abs(door.Z - slot.Z)) > 1, $"a prop at the door ({door.X}, {door.Z}) of {name}"));
            Assert.All(template.ChestSlots, chest => Assert.True(
                Math.Abs(chest.X - slot.X) + Math.Abs(chest.Z - slot.Z) > 1, $"a prop by the chest ({chest.X}, {chest.Z}) of {name}"));
            Assert.NotEqual((slot.X, slot.Z), template.PlayerStart ?? (-1, -1));
        }
    }

    [Theory]
    [MemberData(nameof(Arrangements))]
    public void Every_enemy_that_reaches_the_player_in_the_empty_room_reaches_them_past_the_props(string name, int turns, bool mirrored)
    {
        var preview = Preview(name, turns, mirrored);
        var furnished = preview.Build(seed: 1, Full).Level;
        var bare = Bare(furnished);
        var slots = preview.Template.PropSlots.Select(slot => (slot.X + 1, slot.Z + 1)).ToHashSet();

        // From the two floor cells farthest from the doorway.
        var starts = (from x in Enumerable.Range(0, furnished.Width)
                      from z in Enumerable.Range(0, furnished.Depth)
                      where !furnished[x, z].IsSolid && !slots.Contains((x, z))
                      let away = Math.Abs(x - preview.Entrance.X) + Math.Abs(z - preview.Entrance.Z)
                      orderby away descending, x, z
                      select (X: x, Z: z)).Take(2).ToList();

        foreach (var start in starts)
        {
            foreach (var enemy in new[] { "ghoul", "bat", "warden", "Gorm" })
            {
                if (!Arrives(bare, enemy, start))
                {
                    // Gorm does not fit everywhere in the empty room either.
                    Assert.Equal("Gorm", enemy);
                    continue;
                }

                Assert.True(Arrives(furnished, enemy, start), $"the {enemy} from {start} is stuck in {name}, turned {turns}, mirrored {mirrored}");
            }
        }
    }

    [Fact]
    public void Turning_and_mirroring_a_room_takes_the_places_of_its_props_along()
    {
        foreach (var template in Templates.Where(template => template.PropSlots.Count > 0))
        {
            foreach (var turned in new[] { template.Rotated(1), template.Mirrored() })
            {
                // Each place keeps its prop and the walls round it, only their sides change.
                Assert.Equal(
                    template.PropSlots.Select(slot => (slot.Symbol, WallsRound(template, slot))),
                    turned.PropSlots.Select(slot => (slot.Symbol, WallsRound(turned, slot))));
            }
        }
    }

    [Fact]
    public void Large_props_stand_in_every_run_and_small_ones_as_the_seed_says()
    {
        var zero = new LevelZero(Templates);
        var (places, taken) = (0, 0);
        for (var seed = 0; seed < 40; seed++)
        {
            var generated = zero.Build(seed, Balance.Default);
            var filled = generated.Level.Props.Select(prop => Level.ToGrid(prop.Centre.X, prop.Centre.Y)).ToHashSet();
            foreach (var slot in generated.Rooms.SelectMany(room => room.PropSlots ?? []))
            {
                var here = filled.Contains((slot.X, slot.Z));
                if (PropLibrary.SetFor(slot.Symbol)!.ChangesPerRun)
                {
                    places++;
                    taken += here ? 1 : 0;
                }
                else
                {
                    Assert.True(here, $"the large prop '{slot.Symbol}' at ({slot.X}, {slot.Z}) is missing with seed {seed}");
                }
            }

            Assert.Equal(generated.Level.Props, zero.Build(seed, Balance.Default).Level.Props);
        }

        Assert.InRange(taken / (float)places, Balance.Default.Props.SmallChance - 0.15f, Balance.Default.Props.SmallChance + 0.15f);
    }

    [Fact]
    public void Nothing_else_is_put_on_the_place_of_a_prop()
    {
        var zero = new LevelZero(Templates);
        for (var seed = 0; seed < 100; seed++)
        {
            var generated = zero.Build(seed, Balance.Default);
            var places = generated.Rooms.SelectMany(room => room.PropSlots ?? []).Select(slot => (slot.X, slot.Z)).ToHashSet();
            var level = generated.Level;
            var others = level.GhoulPositions.Concat(level.BatPositions).Concat(level.WardenPositions).Concat(level.BossPositions)
                .Select(position => Level.ToGrid(position.X, position.Z))
                .Concat((generated.Teleporters ?? []).Select(teleporter => (teleporter.X, teleporter.Z)))
                .Concat((generated.Chests ?? []).Select(chest => (chest.X, chest.Z)));
            if (generated.Well is { } well)
            {
                others = others.Append((well.X, well.Z));
            }

            Assert.All(others.ToList(), cell => Assert.DoesNotContain(cell, places));
        }
    }

    [Fact]
    public void A_corridor_has_no_prop()
    {
        Assert.All(Templates.Where(template => template.Kind == RoomKind.Corridor), template => Assert.Empty(template.PropSlots));
    }

    [Fact]
    public void The_boss_room_takes_no_prop()
    {
        var text = "###+###\n#.....#\n#..T..#\n#.b...#\n#.....#\n#######";

        Assert.Throws<LevelFormatException>(() => RoomTemplateParser.Parse(text, RoomKind.Boss, "boss/with-barrel.txt"));
    }

    // The template turned and mirrored, as the level generator does it.
    private static RoomTemplate Turned(string name, int turns, bool mirrored)
    {
        var template = Templates.Single(template => template.Name == name);
        return (mirrored ? template.Mirrored() : template).Rotated(turns);
    }

    private static RoomPreview Preview(string name, int turns, bool mirrored) => new(Turned(name, turns, mirrored), withEnemies: false);

    private static int WallsRound(RoomTemplate template, PropSlot slot) =>
        new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Count(step => template.CellAt(slot.X + step.Item1, slot.Z + step.Item2).IsSolid);

    // The same cells with nothing standing on them.
    private static Level Bare(Level level)
    {
        var cells = new Cell[level.Width, level.Depth];
        for (var x = 0; x < level.Width; x++)
        {
            for (var z = 0; z < level.Depth; z++)
            {
                cells[x, z] = level[x, z];
            }
        }

        return new Level(cells, level.PlayerStartX, level.PlayerStartZ);
    }

    // How far the face of the prop on this side is from the obstacle, or no end if the obstacle does not lie before it.
    private static float GapTowards(GroundBox prop, GroundBox obstacle, Vector2 side)
    {
        var overlap = side.X != 0f
            ? MathF.Min(prop.Max.Y, obstacle.Max.Y) - MathF.Max(prop.Min.Y, obstacle.Min.Y)
            : MathF.Min(prop.Max.X, obstacle.Max.X) - MathF.Max(prop.Min.X, obstacle.Min.X);
        var gap = side.X > 0f ? obstacle.Min.X - prop.Max.X
            : side.X < 0f ? prop.Min.X - obstacle.Max.X
            : side.Y > 0f ? obstacle.Min.Y - prop.Max.Y
            : prop.Min.Y - obstacle.Max.Y;
        return overlap > 0.001f && gap > -0.001f ? gap : float.PositiveInfinity;
    }

    // One enemy on the start cell, woken by a hit; true once it has hit the player in the doorway (Gorm: stands before them).
    private static bool Arrives(Level level, string enemy, (int X, int Z) start)
    {
        (int X, int Z)[] here = [start];
        (int X, int Z)[] none = [];
        var one = level.WithEnemies(
            enemy == "ghoul" ? here : none, enemy == "bat" ? here : none, enemy == "Gorm" ? here : none, enemy == "warden" ? here : none);
        var balance = Tough with { Gorm = Tough.Gorm with { NearRange = 0f, FarRange = 0f } };
        var world = new GameWorld(one, seed: 1, balance);
        Assert.Single(world.Enemies).TakeDamage(1, []);
        var health = world.Player.Health;
        return RunUntil(world, PlayerInput.None, 60 * Second, w => enemy == "Gorm"
            ? FlatDistance(Assert.Single(w.Enemies).ShownPosition, w.Player.Position) <= w.Balance.Gorm.StopDistance + 0.1f
            : w.Player.Health < health);
    }
}
