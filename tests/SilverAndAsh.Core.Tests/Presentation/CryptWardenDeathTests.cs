using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Tests.Logging;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1546: the crypt warden goes down as in the accepted probe #1264 (version B of round 2). Measured on the corners
/// of the real model, placed as the game places them.
/// </summary>
public class CryptWardenDeathTests
{
    private static readonly byte[] ModelBytes = File.ReadAllBytes(CryptWardenLookTests.Model(CryptWardenLook.FileName));

    // In the order of the rig, as the game loads them.
    private static readonly Vector3[] Pivots =
        [.. CryptWardenLook.Parts.Select(part => GlbScene.Read(ModelBytes).Single(read => read.Name == part.Name).Pivot)];

    // The corners of the triangles of each part around its pivot, in the order of the rig.
    private static readonly Vector3[][] Corners = ReadCorners();

    private static readonly CryptWardenDeathTable Table =
        CryptWardenDeathTable.TryLoad(RepositoryFiles.Find("assets/models/" + CryptWardenDeathTable.FileName), null)
        ?? throw new InvalidOperationException("The table of the warden's death is missing.");

    private static readonly int CorpseTicks = new CryptWarden(0, Vector3.Zero).CorpseTicks;

    // The poses he can die in: the guard (standing and walking), and through the blow.
    public static TheoryData<float> DiedAt => [0f, 24f, CryptWardenSwing.WidestTick, CryptWardenSwing.HitTick, 72f, 110f, 144f];

    private static int Parts => CryptWardenLook.Parts.Count;

    private static Vector3[][] ReadCorners()
    {
        var parts = GlbVertices.TrianglesOfParts(ModelBytes);
        return [.. CryptWardenLook.Parts.Select(part => parts[part.Name])];
    }

    private static Matrix4x4[] Swing(float tick)
    {
        var frames = new Matrix4x4[Parts];
        CryptWardenSwing.Pose(tick, Pivots, frames);
        return frames;
    }

    private static Matrix4x4[] Dying(float ticks, Matrix4x4[] died)
    {
        var frames = new Matrix4x4[Parts];
        CryptWardenDeathLook.Pose(Table, ticks, died, frames);
        return frames;
    }

    private static IEnumerable<Vector3> At(Matrix4x4[] frames, int part) => Corners[part].Select(corner => Vector3.Transform(corner, frames[part]));

    // The farthest any corner lies between two poses, in metres.
    private static float Apart(Matrix4x4[] one, Matrix4x4[] other) =>
        Enumerable.Range(0, Parts).Max(part => At(one, part).Zip(At(other, part)).Max(pair => Vector3.Distance(pair.First, pair.Second)));

    [Fact]
    public void The_table_holds_the_fall_tick_by_tick()
    {
        Assert.Equal(113, Table.Samples);
    }

    [Fact]
    public void The_table_starts_in_the_guard_of_the_living_warden()
    {
        var frames = new Matrix4x4[Parts];
        Table.Frames(0f, frames);

        var apart = Apart(frames, Swing(0f));

        // The probe bent the knees a little differently (up to 9 mm); the fade at the start takes it up.
        Assert.True(apart < 0.01f, $"{apart * 1000f} mm");
    }

    [Theory]
    [MemberData(nameof(DiedAt))]
    public void He_falls_out_of_the_pose_he_died_in_without_a_jump(float swingTick)
    {
        var died = Swing(swingTick);

        Assert.True(Apart(Dying(0f, died), died) < 0.001f, "the first tick shows another pose");
        var before = Dying(0f, died);
        var farthest = 0f;
        for (var tenth = 1; tenth <= (Table.Samples + 1) * 10; tenth++)
        {
            var now = Dying(tenth / 10f, died);
            farthest = MathF.Max(farthest, Apart(before, now));
            before = now;
        }

        // In a tenth of a tick even the staff's tip, the fastest, goes only a few centimetres; a jump from one pose into
        // another would show whole.
        Assert.True(farthest < 0.05f, $"{farthest * 1000f} mm in a tenth of a tick");
    }

    [Theory]
    [MemberData(nameof(DiedAt))]
    public void Nothing_sinks_into_the_floor(float swingTick)
    {
        var died = Swing(swingTick);
        var (deepest, when) = (0f, 0);
        for (var tick = 0; tick <= Table.Samples; tick++)
        {
            var frames = Dying(tick, died);
            var low = -Enumerable.Range(0, Parts).Min(part => At(frames, part).Min(corner => corner.Y));
            if (low > deepest)
            {
                (deepest, when) = (low, tick);
            }
        }

        Assert.True(deepest <= 0.005f, $"{deepest * 1000f} mm at tick {when}");
    }

    [Fact]
    public void Between_two_ticks_the_pose_is_between_them()
    {
        var (before, between, after) = (new Matrix4x4[Parts], new Matrix4x4[Parts], new Matrix4x4[Parts]);
        Table.Frames(30f, before);
        Table.Frames(30.5f, between);
        Table.Frames(31f, after);

        var whole = Apart(before, after);

        Assert.InRange(Apart(before, between), whole * 0.4f, whole * 0.6f);
    }

    [Fact]
    public void After_the_last_sample_he_holds_still()
    {
        var died = Swing(0f);

        Assert.Equal(Dying(Table.Samples - 1, died), Dying(CorpseTicks, died));
    }

    [Fact]
    public void The_lantern_flickers_and_goes_out_before_he_falls_apart()
    {
        var seen = Enumerable.Range(0, CorpseTicks + 1).Select(tick => CryptWardenDeathLook.Lantern(tick)).ToArray();

        var changes = Enumerable.Range(1, CorpseTicks).Where(tick => seen[tick] != seen[tick - 1]).Select(tick => (tick, seen[tick]));
        Assert.Equal(
            [
                (100, CryptWardenGlow.Glimmering), (104, CryptWardenGlow.Dark), (107, CryptWardenGlow.Lit),
                (110, CryptWardenGlow.Dark), (113, CryptWardenGlow.Glimmering), (117, CryptWardenGlow.Dark),
            ],
            changes);
        Assert.Equal(CryptWardenGlow.Glimmering, CryptWardenDeathLook.Eye(120f));
        Assert.Equal(CryptWardenGlow.Dark, CryptWardenDeathLook.Eye(121f));
        Assert.Equal(0f, CryptWardenDeathLook.Dissolve(121f, CorpseTicks, staff: false));
    }

    [Theory]
    [InlineData(false, 124)]
    [InlineData(true, 130)]
    public void He_falls_apart_within_the_time_he_lies(bool staff, int start)
    {
        Assert.Equal(150, CorpseTicks);
        Assert.Equal(0f, CryptWardenDeathLook.Dissolve(start, CorpseTicks, staff));
        Assert.InRange(CryptWardenDeathLook.Dissolve(start + 10f, CorpseTicks, staff), 0.49f, 0.51f);
        Assert.Equal(1f, CryptWardenDeathLook.Dissolve(start + 20f, CorpseTicks, staff));
        Assert.True(start + CryptWardenDeathLook.DissolveTicks <= CorpseTicks);
    }

    [Fact]
    public void The_announced_ring_flickers_out()
    {
        var light = new[] { 0f, 4f, 8f, 12f, 17f, 20f, 24f }.Select(CryptWardenDeathLook.RingLight);

        Assert.Equal([0.8f, 0f, 0.45f, 0f, 0.2f, 0f, 0f], light);
        Assert.True(CryptWardenDeathLook.RingTicks < CorpseTicks);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(37f)]
    public void Until_the_loot_comes_it_hangs_on_the_belt(float ticks)
    {
        var (belt, floor) = (new Vector3(1f, 0.45f, 1f), new Vector3(2f, 0f, 1f));

        Assert.Equal(belt, CryptWardenDeathLook.Fall(ticks, belt, floor));
    }

    [Fact]
    public void The_loot_drops_from_the_belt_in_an_arc_to_its_place()
    {
        var (belt, floor) = (new Vector3(1f, 0.45f, 1f), new Vector3(2f, 0f, 1f));

        var half = CryptWardenDeathLook.Fall(45f, belt, floor);

        Assert.Equal(new Vector3(1.5f, 0.425f, 1f), half);
        Assert.Equal(floor, CryptWardenDeathLook.Fall(52f, belt, floor));
        Assert.Equal(floor, CryptWardenDeathLook.Fall(150f, belt, floor));
    }

    [Fact]
    public void The_places_of_the_loot_are_free_of_his_body()
    {
        var died = Swing(0f);
        var low = new List<Vector2>();
        for (var tick = GameWorld.WardenLootDelayTicks; tick < Table.Samples; tick++)
        {
            var frames = Dying(tick, died);
            low.AddRange(Enumerable.Range(0, Parts).SelectMany(part => At(frames, part)).Where(corner => corner.Y < 0.5f).Select(corner => new Vector2(corner.X, corner.Z)));
        }

        foreach (var spot in CryptWardenLootPlacement.Spots)
        {
            foreach (var side in new[] { 1f, -1f })
            {
                var at = new Vector2(spot.X * side, spot.Z);
                var near = low.Min(corner => Vector2.Distance(corner, at));
                Assert.True(near > 0.25f, $"{at}: {near * 1000f} mm from the body");
            }
        }
    }

    public static TheoryData<string, int> Places => new()
    {
        { "wall", 0 }, { "wall", 2 }, { "wall", 4 }, { "wall", 8 }, { "wall", 12 }, { "wall", 14 },
        { "column", 0 }, { "column", 2 }, { "column", 4 }, { "column", 6 }, { "column", 8 }, { "column", 12 },
    };

    // A room with a wall or a column as close to him as he can stand (his body against it); turn: in 16ths of a full turn.
    private static (Level Level, Matrix4x4 Place) Tight(string what, int turn)
    {
        var rows = Enumerable.Range(0, 9).Select(row => row == 1 ? "....P...." : ".........").ToArray();
        var level = LevelParser.Parse(string.Join('\n', rows));
        var angle = turn * MathF.Tau / 16f;
        var facing = new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle));
        var feet = new Vector3(4.5f, 0f, 4.5f) * Level.CellSize;
        if (what == "column")
        {
            var column = Column.AtCell(5, 4);
            level = level.WithColumns([column]);
            (feet.X, feet.Z) = (column.Centre.X - Column.Radius - BodySizes.CryptWarden.Radius, column.Centre.Y);
        }
        else
        {
            level = LevelParser.Parse(string.Join('\n', rows.Select((row, z) => z == 6 ? "#########" : row)));
            feet.Z = (6f * Level.CellSize) - BodySizes.CryptWarden.Radius;
        }

        return (level, Matrix4x4.CreateRotationY(MathF.Atan2(facing.X, facing.Z)) * Matrix4x4.CreateTranslation(feet));
    }

    // The deepest he gets into the stone from the tick on the push is through, at the corners and half way along the edges.
    private static float DepthInStone(Level level, Matrix4x4 place)
    {
        var deepest = 0f;
        var frames = new Matrix4x4[Parts];
        for (var tick = (int)GhoulDeathRoom.PushTicks; tick < Table.Samples; tick += 2)
        {
            Table.Frames(tick, frames);
            for (var part = 0; part < Parts; part++)
            {
                var (corners, toWorld) = (Corners[part], frames[part] * place);
                for (var i = 0; i < corners.Length; i++)
                {
                    var next = corners[i % 3 == 2 ? i - 2 : i + 1];
                    deepest = MathF.Max(deepest, DyingGhoul.Depth(level, Vector3.Transform(corners[i], toWorld)));
                    deepest = MathF.Max(deepest, DyingGhoul.Depth(level, Vector3.Transform((corners[i] + next) / 2f, toWorld)));
                }
            }
        }

        return deepest;
    }

    [Theory]
    [MemberData(nameof(Places))]
    public void At_a_wall_and_at_a_column_nothing_of_him_stays_in_the_stone(string what, int turn)
    {
        var (level, place) = Tight(what, turn);

        var way = CryptWardenDeathLook.WayOut(level, Table, Corners, place);

        var depth = DepthInStone(level, place * Matrix4x4.CreateTranslation(way));
        Assert.True(depth <= 0.005f, $"{depth * 1000f} mm in the {what}, pushed {way}");
    }

    [Theory]
    [InlineData("wall", 0)]
    [InlineData("column", 4)]
    public void Without_the_push_he_would_lie_in_the_stone(string what, int turn)
    {
        var (level, place) = Tight(what, turn);

        var depth = DepthInStone(level, place);

        Assert.True(depth > 0.1f, $"{depth * 1000f} mm");
    }

    [Fact]
    public void In_the_open_he_is_not_pushed()
    {
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 9).Select(row => row == 1 ? "....P...." : ".........")));

        var way = CryptWardenDeathLook.WayOut(level, Table, Corners, Matrix4x4.CreateTranslation(9f, 0f, 9f));

        Assert.Equal(Vector3.Zero, way);
    }

    [Fact]
    public void The_picture_counts_the_ticks_since_his_death_and_stands_while_he_is_held()
    {
        var reactions = new CryptWardenReactions();
        var hold = new HitStop(0, HitStopSettings.Default);
        Assert.Null(reactions.SinceDeath(7));

        reactions.OnEvent(new CryptWardenDied(7));
        hold.Step(SimulationClock.SecondsPerTick);
        reactions.Update(hold);
        hold.Step(2f * SimulationClock.SecondsPerTick);
        reactions.Update(hold);

        Assert.Equal(3f, reactions.SinceDeath(7)!.Value, 3);
    }

    [Fact]
    public void In_a_fight_the_picture_and_the_loot_go_together()
    {
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 14).Select(row => row == 4 ? "...P..." : ".......")))
            .WithEnemies([], [], null, [(3, 8)]);
        var world = new GameWorld(level, 0, Balance.Default);
        var reactions = new CryptWardenReactions();
        var hold = new HitStop(world.Player.Id, HitStopSettings.Default);
        var warden = world.CryptWardens[0];
        warden.TakeDamage(warden.Health, new List<GameEvent>());
        reactions.OnEvent(new CryptWardenDied(warden.Id));
        var fell = false;
        for (var tick = 0; tick < GameWorld.WardenLootDelayTicks + 1 && !fell; tick++)
        {
            world.Tick(PlayerInput.None);
            foreach (var gameEvent in world.Events)
            {
                reactions.OnEvent(gameEvent);
                fell |= gameEvent is CryptWardenLootFell;
            }

            hold.Step(SimulationClock.SecondsPerTick);
            reactions.Update(hold);
        }

        Assert.True(fell, "no loot fell");
        var silver = world.SilverPiles[0];
        var drawn = reactions.LootAt(silver.Id, silver.Position);
        Assert.InRange(Vector3.Distance(drawn, CryptWardenLootPlacement.ToWorld(CryptWardenDeathLook.Belt, warden.Position, warden.Facing)), 0f, 0.2f);
        for (var tick = 0; tick < CryptWardenDeathLook.FallTicks; tick++)
        {
            hold.Step(SimulationClock.SecondsPerTick);
            reactions.Update(hold);
        }

        Assert.Equal(silver.Position, reactions.LootAt(silver.Id, silver.Position));
        var vial = world.Pickups[0];
        Assert.Equal(vial.Position, reactions.PickupAt(vial.Id, vial.Position));
    }

    [Fact]
    public void Other_loot_is_drawn_where_it_lies()
    {
        var reactions = new CryptWardenReactions();
        var at = new Vector3(1f, 0f, 2f);

        Assert.Equal(at, reactions.LootAt(0, at));
        Assert.Equal(at, reactions.PickupAt(0, at));
    }

    [Fact]
    public void The_way_out_is_worked_out_once()
    {
        var reactions = new CryptWardenReactions();
        var asked = 0;
        Vector3 Work() => new(++asked, 0f, 0f);

        Assert.Equal(reactions.WayOf(3, Work), reactions.WayOf(3, Work));
        Assert.Equal(1, asked);
    }

    // A file of the format with the warden's parts and one tick.
    private static byte[] TableFile(string magic = "WDT1", string? firstPart = null, int samples = 1)
    {
        using var file = new MemoryStream();
        using var writer = new BinaryWriter(file);
        writer.Write(magic.ToCharArray());
        writer.Write(Parts);
        writer.Write(samples);
        foreach (var (part, i) in CryptWardenLook.Parts.Select((part, i) => (part, i)))
        {
            var name = i == 0 ? firstPart ?? part.Name : part.Name;
            writer.Write((byte)name.Length);
            writer.Write(name.ToCharArray());
        }

        for (var i = 0; i < Parts * samples * 7; i++)
        {
            writer.Write(i % 7 == 6 ? 1f : 0f);
        }

        writer.Flush();
        return file.ToArray();
    }

    [Fact]
    public void A_table_of_the_format_is_read()
    {
        Assert.Equal(1, CryptWardenDeathTable.Read(new MemoryStream(TableFile())).Samples);
    }

    [Theory]
    [InlineData("magic")]
    [InlineData("part")]
    [InlineData("empty")]
    [InlineData("left over")]
    [InlineData("too short")]
    public void A_broken_table_is_refused(string what)
    {
        var file = what switch
        {
            "magic" => TableFile("WDT0"),
            "part" => TableFile(firstPart: "tail"),
            "empty" => TableFile(samples: 0),
            "left over" => [.. TableFile(), 0],
            _ => TableFile()[..^1],
        };

        var refused = Record.Exception(() => CryptWardenDeathTable.Read(new MemoryStream(file)));

        Assert.True(refused is InvalidDataException or EndOfStreamException, refused?.ToString() ?? "read");
    }

    [Fact]
    public void A_table_that_is_not_in_the_checksum_list_is_not_loaded()
    {
        using var folder = new TemporaryDirectory();
        var path = Path.Combine(folder.Path, CryptWardenDeathTable.FileName);
        File.WriteAllBytes(path, TableFile());
        File.WriteAllText(Path.Combine(folder.Path, ModelChecksums.FileName), $"{new string('0', 64)} 1 {CryptWardenDeathTable.FileName}\n");

        Assert.Null(CryptWardenDeathTable.TryLoad(path, null));
        Assert.Null(CryptWardenDeathTable.TryLoad(path + ".gone", null));
    }
}
