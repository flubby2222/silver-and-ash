using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.World;

/// <summary>
/// Issue #1007: what a prop stops - walking, shots, sight - and that one shoots over a low one, jumps onto it and stands
/// there. In the real run of the ticks, for every line of the table and for lines that are not in it.
/// </summary>
public class PropTests
{
    private const int Second = SimulationClock.TicksPerSecond;
    private const float Height = BodySizes.Player.Height;
    private const float Step = BodySizes.Player.StepHeight;
    private static readonly float Radius = BodySizes.Player.Radius;

    // The player starts at (5, 1) looking along +Z; the dummy stands 8 m before them.
    private static readonly Level Empty = LevelParser.Parse("..P..\n.....\n.....\n.....\n..D..\n.....");
    private static readonly PlayerInput Forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };

    // As high as a wall and nothing like it in the table: what it stops is said by its flags alone.
    private static readonly PropKind Tall = new("tall", "tall", PropBody.Box(2f, 0.4f, 3f), PropAlignment.Free, PropMaterial.Stone);

    public static TheoryData<string, int> KindsAndTurns
    {
        get
        {
            var data = new TheoryData<string, int>();
            foreach (var kind in PropLibrary.Kinds)
            {
                data.Add(kind.Name, 0);
                data.Add(kind.Name, 1);
            }

            return data;
        }
    }

    // Rule of issue #1475 (call of the human, 2026-12-27): the ball of the dungeon chain and the hanging chain cannot be
    // broken and let bodies and blows through, only shots end at them. Issue #1531: the rug lies flat and stops nothing at
    // all. Issue #1544, the same call for a second small piece that cannot be broken: the candle group is like the ball.
    // These by name, every other prop stops a player.
    private static readonly string[] OneGetsPast = ["ball and chain", "hanging chain", "rug", "candle group"];

    public static TheoryData<string, int> WhatStandsInTheWay
    {
        get
        {
            var data = new TheoryData<string, int>();
            foreach (var kind in PropLibrary.Kinds.Where(kind => !OneGetsPast.Contains(kind.Name)))
            {
                data.Add(kind.Name, 0);
                data.Add(kind.Name, 1);
            }

            return data;
        }
    }

    [Fact]
    public void Only_the_iron_ball_the_hanging_chain_the_rug_and_the_candle_group_let_a_player_past()
    {
        var past = PropLibrary.Kinds.Where(kind =>
        {
            var world = new GameWorld(Empty.WithProps([new Prop(kind, 5f, 5f)]));
            RunTicks(world, Forward, 2 * Second);
            return world.Player.Position.Z > 6f;
        });

        Assert.Equal(OneGetsPast, past.Select(kind => kind.Name));
    }

    [Theory]
    [InlineData("ball and chain")]
    [InlineData("hanging chain")]
    public void A_player_walks_through_it_as_if_it_was_not_there_and_a_shot_ends_at_it(string name)
    {
        // Rule of issue #1475: through the middle, without a stop, a step aside or a step up, tick by tick as in the empty hall.
        static List<Vector3> WayThrough(GameWorld world)
        {
            var way = new List<Vector3>();
            Assert.True(RunUntil(world, Forward, 2 * Second, w =>
            {
                way.Add(w.Player.Position);
                return w.Player.Position.Z > 6f;
            }), $"stopped at {world.Player.Position}");
            return way;
        }

        var world = new GameWorld(Empty.WithProps([new Prop(PropLibraryTests.Kind(name), 5f, 5f)]));
        var way = WayThrough(world);

        Assert.Equal(WayThrough(new GameWorld(Empty)), way);
        Assert.All(way, feet => Assert.Equal(0f, feet.Y, 0.001f));
        Assert.Contains(way, feet => Vector2.Distance(new Vector2(feet.X, feet.Z), new Vector2(5f, 5f)) < 0.05f);

        // From where the way ended, back at its middle: the same prop that let the body through stops the shot.
        var prop = world.Level.Props[0];
        PhotoStudio.Face(world.Player, new Vector3(5f, (prop.Foot + prop.Top) / 2f, 5f));
        var impact = Assert.Single(Run(world, PlayerInput.None with { Shoot = true }, 1).OfType<BulletImpact>());
        Assert.Equal(prop.Kind.Body.HalfSize.X, Vector2.Distance(new Vector2(impact.Point.X, impact.Point.Z), prop.Centre), 0.02f);
        Assert.InRange(impact.Point.Y, prop.Foot, prop.Top);
    }

    [Theory]
    [MemberData(nameof(WhatStandsInTheWay))]
    public void A_player_walking_at_it_stops_at_its_side_and_walks_on_once_it_is_gone(string name, int turns)
    {
        var prop = new Prop(PropLibraryTests.Kind(name), 5f, 5f, turns: turns);
        var world = new GameWorld(Empty.WithProps([prop]));

        RunTicks(world, Forward, 2 * Second);
        Assert.Equal(prop.Ground.Min.Y - Radius, world.Player.Position.Z, 0.001f);

        Assert.True(world.RemoveProp(prop));
        RunTicks(world, Forward, 2 * Second);
        Assert.True(world.Player.Position.Z > prop.Ground.Max.Y, $"stopped at {world.Player.Position} although nothing stands there");
    }

    [Theory]
    [MemberData(nameof(KindsAndTurns))]
    public void A_ray_ends_at_its_side_and_on_its_top_and_nobody_sees_through_it(string name, int turns)
    {
        var prop = new Prop(PropLibraryTests.Kind(name), 5f, 5f, turns: turns);
        var level = Empty.WithProps([prop]);
        var middle = prop.Top / 2f;
        var (ground, half) = (prop.Ground, (prop.Ground.Max - prop.Ground.Min) / 2f);
        if (name == "rug")
        {
            // Issue #1531: the rug stops nothing. Down through it a ray ends on the floor, along it none ends at all.
            Assert.Equal(3.4f, Raycast.AgainstLevel(level, new Vector3(5.05f, 3.4f, 5.05f), -Vector3.UnitY, 6f)!.Value.Distance, 0.001f);
            Assert.Null(Raycast.AgainstLevel(level, new Vector3(5f, middle, 2f), Vector3.UnitZ, 6f));
            Assert.True(LineOfSight.IsClearForShots(level, new Vector3(5f, middle, 2f), new Vector3(5f, middle, 8f)));
            return;
        }

        foreach (var (from, normal, distance) in new[]
        {
            (new Vector3(5f, middle, 2f), -Vector3.UnitZ, 3f - half.Y),
            (new Vector3(5f, middle, 8f), Vector3.UnitZ, 3f - half.Y),
            (new Vector3(2f, middle, 5f), -Vector3.UnitX, 3f - half.X),
            (new Vector3(8f, middle, 5f), Vector3.UnitX, 3f - half.X),
            (new Vector3(5.05f, 3.4f, 5.05f), Vector3.UnitY, 3.4f - prop.Top), // the grille door is 3.2 m high
        })
        {
            var hit = Raycast.AgainstLevel(level, from, -normal, 6f);
            Assert.True(hit is not null, $"the ray from {from} hit nothing");
            Assert.Equal(distance, hit.Value.Distance, 0.001f);
            Assert.True(Vector3.Distance(normal, hit.Value.Normal) < 0.001f, $"from {from}: the normal is {hit.Value.Normal}");
        }

        // Issue #1475: one sees through the bars of these three and past the chain, but no shot goes through them either.
        var isSeenThrough = name is "iron cage" or "grille door" or "hanging chain";
        Assert.Equal(isSeenThrough, LineOfSight.IsClear(level, new Vector3(5f, middle, 2f), new Vector3(5f, middle, 8f)));
        Assert.False(LineOfSight.IsClearForShots(level, new Vector3(5f, middle, 2f), new Vector3(5f, middle, 8f)));
        Assert.True(LineOfSight.IsClear(level, new Vector3(5f, prop.Top + 0.01f, 2f), new Vector3(5f, prop.Top + 0.01f, 8f)));
        Assert.True(LineOfSight.IsClear(level, new Vector3(ground.Max.X + 0.01f, middle, 2f), new Vector3(ground.Max.X + 0.01f, middle, 8f)));
    }

    [Fact]
    public void A_ray_from_below_gets_the_underside_of_a_hanging_one()
    {
        var level = Empty.WithProps([new Prop(PropLibrary.LargeCrate, 5f, 5f, foot: 2f)]);

        var hit = Raycast.AgainstLevel(level, new Vector3(5f, 1f, 5f), Vector3.UnitY, 5f);

        Assert.Equal(1f, hit!.Value.Distance, 0.001f);
        Assert.Equal(-Vector3.UnitY, hit.Value.Normal);
    }

    [Fact]
    public void A_shot_goes_over_a_low_one_and_ends_at_it_when_aimed_at_it()
    {
        var barrel = new Prop(PropLibrary.Barrel, 5f, 3f);
        var shoot = PlayerInput.None with { Shoot = true };
        var over = new GameWorld(Empty.WithProps([barrel]));
        var at = new GameWorld(Empty.WithProps([barrel]));

        Assert.Single(Run(over, shoot, 1).OfType<DummyHit>());

        // Look down at the middle of the barrel's side, 1.64 m ahead and 1.1 m below the eyes.
        var eye = at.Player.EyePosition;
        var down = Vector3.Normalize(new Vector3(5f, 0.5f, barrel.Ground.Min.Y) - eye);
        LookAlong(at, down);
        var events = Run(at, shoot, 1);
        var impact = Assert.Single(events.OfType<BulletImpact>());
        Assert.Empty(events.OfType<DummyHit>());
        Assert.Equal(barrel.Ground.Min.Y, impact.Point.Z, 0.02f);
        Assert.InRange(impact.Point.Y, 0.3f, 0.7f);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, true)]
    public void Way_shots_and_sight_are_stopped_each_on_its_own(bool way, bool shots, bool sight)
    {
        // A grille, a curtain, a heap of straw: a new line says what it stops.
        var level = Empty.WithProps([new Prop(Tall with { BlocksWay = way, BlocksShots = shots, BlocksSight = sight }, 5f, 5f)]);
        var walker = new GameWorld(level);
        var shooter = new GameWorld(level);

        RunTicks(walker, Forward, 2 * Second);
        var shot = Run(shooter, PlayerInput.None with { Shoot = true }, 1);

        Assert.Equal(way, walker.Player.Position.Z < 5f);
        Assert.Equal(shots, shot.OfType<BulletImpact>().Any());
        Assert.Equal(!shots, shot.OfType<DummyHit>().Any());
        Assert.Equal(!shots, LineOfSight.IsClearForShots(level, new Vector3(5f, 1f, 1f), new Vector3(5f, 1f, 9f)));
        Assert.Equal(!sight, LineOfSight.IsClear(level, new Vector3(5f, 1f, 1f), new Vector3(5f, 1f, 9f)));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void A_ghoul_notices_a_player_behind_what_does_not_block_sight_only(bool sight, bool notices)
    {
        var level = LevelParser.Parse("..P..\n.....\n.....\n..G..").WithProps(
            [.. new[] { 1f, 3f, 5f, 7f, 9f }.Select(x => new Prop(Tall with { BlocksSight = sight }, x, 4f))]);

        var events = Run(new GameWorld(level), PlayerInput.None, Second);

        Assert.Equal(notices, events.OfType<GhoulNoticed>().Any());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_blow_reaches_the_dummy_through_what_does_not_block_shots_only(bool shots)
    {
        // The dummy stands 2 m before the player, the prop between them.
        var thin = Tall with { Body = PropBody.Box(2f, 0.1f, 3f), BlocksShots = shots, BlocksSight = !shots };
        var world = new GameWorld(LevelParser.Parse(".P.\n.D.\n...").WithProps([new Prop(thin, 3f, 2f)]));

        List<GameEvent> events = [.. Run(world, PlayerInput.None with { Melee = true }, 1), .. Run(world, PlayerInput.None, Second)];

        Assert.Equal(!shots, events.OfType<DummyHit>().Any());
    }

    [Theory]
    [InlineData("barrel")]
    [InlineData("table")]
    [InlineData("large crate")]
    [InlineData("urn")]
    public void One_jumps_onto_a_low_one_stands_there_and_falls_when_it_is_gone(string name)
    {
        var prop = new Prop(PropLibraryTests.Kind(name), 5f, 3f);
        var world = new GameWorld(Empty.WithProps([prop]));

        JumpOnto(world, prop);
        RunTicks(world, PlayerInput.None, Second);
        Assert.Equal(prop.Top, world.Player.Position.Y);
        Assert.True(world.Player.IsGrounded);

        world.RemoveProp(prop);
        RunTicks(world, PlayerInput.None, Second);
        Assert.Equal(0f, world.Player.Position.Y);
    }

    [Fact]
    public void One_walks_off_its_edge_back_onto_the_floor()
    {
        var table = new Prop(PropLibrary.Table, 5f, 3f);
        var world = new GameWorld(Empty.WithProps([table]));
        JumpOnto(world, table);

        RunTicks(world, Forward, Second);

        Assert.Equal(0f, world.Player.Position.Y);
        Assert.True(world.Player.Position.Z > table.Ground.Max.Y + Radius - 0.01f, $"{world.Player.Position}");
    }

    [Fact]
    public void A_head_bumps_against_a_hanging_one_and_a_body_walks_under_it()
    {
        // Its foot a hand above the head: walking under it is free, jumping under it ends there.
        var crate = new Prop(PropLibrary.LargeCrate, 5f, 3f, foot: Height + 0.1f);
        var world = new GameWorld(Empty.WithProps([crate]));
        Assert.True(RunUntil(world, Forward, 2 * Second, w => w.Player.Position.Z >= 3f), "it could not walk under the crate");

        var highest = 0f;
        for (var tick = 0; tick < Second; tick++)
        {
            world.Tick(PlayerInput.None with { Jump = true });
            highest = MathF.Max(highest, world.Player.Position.Y);
        }

        Assert.Equal(0.1f, highest, 0.001f);
    }

    [Fact]
    public void One_walks_past_a_round_one_where_the_corner_of_a_box_would_be()
    {
        // Diagonally past the barrel, 0.75 m from its middle: free for a body of 0.35 m beside a circle of 0.36 m - the
        // corner of a box as wide would be in the way.
        var diagonal = Vector2.Normalize(Vector2.One);
        Vector3 EndOfTheWalk(params PropKind[] kinds)
        {
            var middle = new Vector2(5f, 5f);
            var world = new GameWorld(Empty.WithProps(kinds.Select(kind => new Prop(kind, middle.X, middle.Y))));
            var start = middle + (new Vector2(diagonal.X, -diagonal.Y) * 0.75f) - (diagonal * 1.5f);
            world.Player.PlaceAt(new Vector3(start.X, 0f, start.Y));
            RunTicks(world, PlayerInput.None with { Move = new Vector2(-1f, 1f) }, Second / 2);
            return world.Player.Position;
        }

        var free = EndOfTheWalk();

        Assert.True(free.X - 5f > 0.6f && free.Z - 5f > -0.4f, $"it did not get past the place of the barrel: {free}");
        Assert.Equal(free, EndOfTheWalk(PropLibrary.Barrel));
        Assert.NotEqual(free, EndOfTheWalk(AsABox(PropLibrary.Barrel)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_round_one_has_no_corners_to_stand_on_shoot_at_or_bump_against(bool asABox)
    {
        var barrel = asABox ? AsABox(PropLibrary.Barrel) : PropLibrary.Barrel;
        var world = new GameWorld(Empty.WithProps([new Prop(barrel, 5f, 5f)]));
        var level = world.Level;

        // Over the corner of the box around it: one falls down beside a barrel, and stays on a box.
        var corner = new Vector3(5.55f, barrel.Body.Height, 5.55f);
        world.Player.PlaceAt(corner);
        RunTicks(world, PlayerInput.None, Second);
        Assert.Equal(asABox ? barrel.Body.Height : 0f, world.Player.Position.Y, 0.001f);

        // A shot through that corner, and one from under it when it hangs.
        var (from, to) = (new Vector3(4.4f, 0.5f, 6.25f), new Vector3(6.25f, 0.5f, 4.4f));
        Assert.Equal(!asABox, LineOfSight.IsClearForShots(level, from, to));
        var hanging = new Prop(barrel, 5f, 5f, foot: Height + 0.1f);
        Assert.Equal(asABox ? Height + 0.1f : float.PositiveInfinity, hanging.BottomOver(corner with { Y = 0f }, Radius, Height));

        // A shot at its side bounces off straight out of the circle - or out of the box's side.
        var normal = level.Props[0].SideNormal(new Vector3(5.4f, 0.5f, 5.25f), new Vector3(5.28f, 0.5f, 5.17f));
        var outwards = asABox ? Vector3.UnitX : Vector3.Normalize(new Vector3(0.4f, 0f, 0.25f));
        Assert.True(Vector3.Distance(outwards, normal!.Value) < 0.001f, $"{normal}");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gorms_hook_ends_at_one_that_stops_shots_only(bool stopsShots)
    {
        // He throws only with a free line from his hand down to the player's middle. The prop hangs just above that line, but
        // in the level flight of the hook.
        var level = LevelParser.Parse("#######\n#..T..#\n#.....#\n#.....#\n#.....#\n#.....#\n#..P..#\n#######")
            .WithProps([new Prop(Tall with { BlocksShots = stopsShots, BlocksSight = false, Body = PropBody.Box(2f, 0.4f, 1f) }, 7f, 11.4f, foot: 1.4f)]);
        var world = new GameWorld(level, balance: Tough);
        world.Gorm!.TakeDamage(1, []);

        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, w => w.Events.Any(e => e is HookHit or HookStopped)), "He threw no hook.");

        Assert.Equal(stopsShots, world.Events.Any(e => e is HookStopped));
        Assert.True(!stopsShots || Assert.Single(world.Events.OfType<HookStopped>()).At.Z < 11.7f, "It ended behind the prop.");
    }

    [Fact]
    public void One_that_blocks_no_way_is_no_floor_and_no_ceiling_either()
    {
        var level = Empty.WithProps([new Prop(Tall with { BlocksWay = false }, 5f, 5f, foot: 0f)]);
        var above = new Vector3(5f, 3f, 5f);

        Assert.Equal(float.NegativeInfinity, level.Props[0].TopUnder(above, Radius, Step));
        Assert.Equal(float.PositiveInfinity, new Prop(Tall with { BlocksWay = false }, 5f, 5f, foot: 2f).BottomOver(new Vector3(5f, 0f, 5f), Radius, Height));
        Assert.False(CharacterCollision.Overlaps(level, new Vector3(5f, 0f, 5f), Radius, Height, Step));
    }

    [Theory]
    [InlineData(Step)]
    [InlineData(float.PositiveInfinity)]   // a flier
    public void A_body_over_it_is_free_and_one_beside_its_side_is_stopped_only_up_to_its_top(float stepHeight)
    {
        var barrel = new Prop(PropLibrary.Barrel, 5f, 5f);
        var level = Empty.WithProps([barrel]);
        bool BlockedAt(float y) => CharacterCollision.BlockedAtHeight(level, new Vector3(5f, y, 5f), Radius, Height, stepHeight);

        Assert.True(BlockedAt(0f));
        Assert.False(BlockedAt(barrel.Top));
        Assert.Equal(float.IsPositiveInfinity(stepHeight), BlockedAt(barrel.Top - 0.1f)); // a walker steps up, a flier does not
    }

    [Fact]
    public void Nothing_is_put_down_in_it_and_the_gap_counts_from_its_side()
    {
        var table = new Prop(PropLibrary.Table, 5f, 5f, turns: 1);  // 0.77 wide, 1.5 deep
        var barrel = new Prop(PropLibrary.Barrel, 5f, 5f);

        Assert.True(table.Covers(new Vector2(5.48f, 5f), 0.1f, 0f));
        Assert.False(table.Covers(new Vector2(5.49f, 5f), 0.1f, 0f));
        Assert.True(table.Covers(new Vector2(5.49f, 5f), 0.1f, 0.1f));
        Assert.False(table.Covers(new Vector2(5.6f, 5f), 0.1f, 0.1f));
        Assert.True(barrel.Covers(new Vector2(5.45f, 5f), 0.1f, 0f));
        Assert.False(barrel.Covers(new Vector2(5.47f, 5f), 0.1f, 0f));
    }

    [Fact]
    public void One_reaching_into_a_wall_the_floor_or_out_of_the_level_is_refused()
    {
        var level = LevelParser.Parse("P.#\n.1.");
        var barrel = PropLibrary.Barrel;

        Assert.Throws<ArgumentNullException>(() => level.WithProps(null!));
        Assert.Throws<ArgumentNullException>(() => new Prop(null!, 1f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Prop(barrel, 1f, 1f, turns: 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Prop(barrel, 1f, 1f, turns: -1));
        Assert.Throws<ArgumentException>(() => level.WithProps([new Prop(barrel, 3.7f, 1f)]));          // into the wall
        Assert.Throws<ArgumentException>(() => level.WithProps([new Prop(barrel, 0.3f, 1f)]));          // out of the level
        Assert.Throws<ArgumentException>(() => level.WithProps([new Prop(barrel, float.NaN, 1f)]));
        Assert.Throws<ArgumentException>(() => level.WithProps([new Prop(barrel, 1f, 1f, float.NaN)]));
        Assert.Throws<ArgumentException>(() => level.WithProps([new Prop(barrel, 1f, 1f, -0.1f)]));     // below the floor
        Assert.Throws<ArgumentException>(() => level.WithProps([new Prop(barrel, 3f, 3f)]));            // in the platform
        Assert.Single(level.WithProps([new Prop(barrel, 3f, 3f, LevelParser.PlatformStep)]).Props);
        Assert.Single(level.WithProps([new Prop(barrel, 3.64f, 1f)]).Props);                            // right at the wall
    }

    [Fact]
    public void Every_copy_of_the_level_keeps_the_props_and_new_ones_replace_only_props()
    {
        var column = new Column(1f, 5f);
        var portal = new BossPortal(5f, 7f, 0f, PassesAlongZ: true);
        var (barrel, urn) = (new Prop(PropLibrary.Barrel, 3f, 5f), new Prop(PropLibrary.Urn, 7f, 5f));
        var level = Empty.WithSolids([portal, barrel, column]).WithProps([urn]);

        Assert.Equal([column, urn, portal], level.Solids);
        Assert.Equal([urn], level.Props);
        Assert.Equal([urn], level.WithCells([(0, 0, Cell.Wall)]).Props);
        Assert.Equal([urn], level.WithEnemies([], []).Props);
        Assert.Equal([urn], level.WithColumns([]).Props);
        Assert.Empty(level.WithProps([]).Props);
    }

    [Fact]
    public void Rays_ask_a_prop_in_every_cell_it_reaches_into_and_nowhere_else()
    {
        // Where four cells meet, and a column, which says of no cell that it is not there.
        var table = new Prop(PropLibrary.Table, 4f, 4f);
        var column = new Column(8f, 8f);
        var level = Empty.WithSolids([table, column]);

        foreach (var (x, z) in new[] { (3.9f, 3.9f), (4.1f, 3.9f), (3.9f, 4.1f), (4.1f, 4.1f) })
        {
            Assert.Equal([column, table], level.SolidsAt(x, z));
            Assert.False(LineOfSight.IsClear(level, new Vector3(x, 2f, z), new Vector3(x, 0.5f, z)));
            Assert.True(LineOfSight.IsInsideGeometry(level, new Vector3(x, 0.5f, z)));
        }

        Assert.Equal([column], level.SolidsAt(9f, 9f));
        Assert.Equal([column], level.SolidsAt(-5f, 500f));
        Assert.Empty(Empty.SolidsAt(1f, 1f));
    }

    [Fact]
    public void Turned_props_face_the_side_their_turns_say()
    {
        Assert.Equal([new Vector2(0f, 1f), new Vector2(1f, 0f), new Vector2(0f, -1f), new Vector2(-1f, 0f)],
            Enumerable.Range(0, 4).Select(turns => Prop.Turn(Vector2.UnitY, turns)));
        Assert.Equal(new Vector2(0.77f, 1.5f), new Prop(PropLibrary.Table, 5f, 5f, turns: 3).Ground is var box ? box.Max - box.Min : default, new Near());
    }

    private static PropKind AsABox(PropKind kind) =>
        kind with { Body = PropBody.Box(2f * kind.Body.HalfSize.X, 2f * kind.Body.HalfSize.Y, kind.Body.Height) };

    // Walks up to the prop, jumps, and lets go of the stick over its middle.
    private static void JumpOnto(GameWorld world, Prop prop)
    {
        RunTicks(world, Forward, Second);
        Assert.Equal(prop.Ground.Min.Y - Radius, world.Player.Position.Z, 0.001f);
        world.Tick(Forward with { Jump = true });
        for (var tick = 0; tick < Second; tick++)
        {
            world.Tick(world.Player.Position.Z < prop.Ground.Min.Y ? Forward : PlayerInput.None);
        }

        Assert.True(world.Player.IsGrounded);
        Assert.True(world.Player.Position.Y == prop.Top, $"it does not stand on the {prop.Kind.Name} but at {world.Player.Position}");
    }

    // Turns the player's view down until it looks along the direction.
    private static void LookAlong(GameWorld world, Vector3 direction)
    {
        world.Player.Look(PlayerInput.None with { Look = new Vector2(0f, -MathF.Asin(direction.Y) / ControlSettings.MouseSensitivity) });
        Assert.Equal(direction.Y, world.Player.View.Forward.Y, 0.001f);
    }

    private sealed class Near : IEqualityComparer<Vector2>
    {
        public bool Equals(Vector2 a, Vector2 b) => Vector2.Distance(a, b) < 0.0001f;

        public int GetHashCode(Vector2 value) => 0;
    }
}
