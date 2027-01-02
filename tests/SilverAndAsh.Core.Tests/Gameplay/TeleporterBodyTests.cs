using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.Tests.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>Issue #1611: the three mirrors of a teleporter are solid, the plate and the open sides between them are not.</summary>
public class TeleporterBodyTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;

    private static readonly LevelZero Catacombs = new(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));

    // 9 x 9 open cells: a dummy north, the player south, the teleporter in the middle cell between them.
    private const string Hall =
        ".........\n" +
        "....D....\n" +
        ".........\n" +
        ".........\n" +
        ".........\n" +
        ".........\n" +
        ".........\n" +
        ".........\n" +
        "....P....";

    private static readonly Vector3 Middle = new(9f, 0f, 9f);
    private static readonly Vector2 South = Vector2.UnitY;
    private static readonly Vector2 East = Vector2.UnitX;

    // From the middle to the three mirrors of a teleporter whose front looks south.
    private static readonly Vector3[] ToMirror = [new(0f, 0f, -1f), new(0.866f, 0f, 0.5f), new(-0.866f, 0f, 0.5f)];

    private static TeleporterPlan Plan(int x, int z, Vector2 front) => new(x, z, 0, TeleporterSite.Midway) { Facing = front };

    private static GameWorld World(Level level, Vector2 front, int x = 4, int z = 4, Balance? balance = null) =>
        new(level, 1, balance ?? Balance.Default, teleporters: [Plan(x, z, front)]);

    private static GameWorld HallWorld(Vector2 front) => World(LevelParser.Parse(Hall), front);

    private static TeleporterBody Mirrors(GameWorld world) => Assert.Single(world.Level.Solids.OfType<TeleporterBody>());

    // True if the body of that size at the feet reaches into a mirror of the level.
    private static bool InAMirror(Level level, Vector3 feet, float radius, float height) =>
        level.Solids.OfType<TeleporterBody>().Any(mirrors => mirrors.Overlaps(feet, radius, height, 0f));

    private static void Face(Player player, Vector3 point)
    {
        var direction = Vector3.Normalize(point - player.EyePosition);
        player.Look(PlayerInput.None with
        {
            Look = new Vector2(
                -(MathF.Atan2(direction.X, direction.Z) - player.View.YawRadians) / ControlSettings.MouseSensitivity,
                -(MathF.Asin(direction.Y) - player.View.PitchRadians) / ControlSettings.MouseSensitivity),
        });
    }

    private static readonly PlayerInput Forward = new(new Vector2(0f, 1f), Vector2.Zero, false);

    // Issue #1007: with props a level asks cell by cell for its solids - the mirrors have to be in the list of the
    // cell a prop shares with them, too, and they stay when the prop goes.
    [Fact]
    public void Next_to_a_prop_in_the_same_cell_the_mirrors_still_stop_sight_and_shots()
    {
        var bucket = new Prop(PropLibrary.Bucket, 8.2f, 8.2f);
        var world = World(LevelParser.Parse(Hall).WithProps([bucket]), South);
        var from = Middle + new Vector3(0f, 1.2f, 0f);
        var to = from + (ToMirror[0] * 2f);

        Assert.False(LineOfSight.IsClear(world.Level, from, to));
        Assert.False(LineOfSight.IsClearForShots(world.Level, from, to));
        Assert.True(world.RemoveProp(bucket));
        Assert.False(LineOfSight.IsClear(world.Level, from, to));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void No_walker_and_no_flier_goes_through_a_mirror(int mirror)
    {
        var level = HallWorld(South).Level;
        (float Radius, float Height, float Step, float Feet)[] figures =
        [
            (BodySizes.Player.Radius, BodySizes.Player.Height, BodySizes.Player.StepHeight, 0f),
            (BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, BodySizes.Player.StepHeight, 0f),
            (BodySizes.CryptWarden.Radius, BodySizes.CryptWarden.Height, BodySizes.Player.StepHeight, 0f),
            (BodySizes.Bat.Radius, BodySizes.Bat.Height, BodySizes.Bat.StepHeight, 1.2f),
        ];
        Assert.All(figures, figure =>
        {
            var position = Middle + (ToMirror[mirror] * 3f) + new Vector3(0f, figure.Feet, 0f);
            var velocity = -ToMirror[mirror] * 6f;
            for (var tick = 0; tick < Second; tick++)
            {
                (position, _) = CharacterCollision.Move(
                    level, position, velocity, figure.Radius, SimulationClock.SecondsPerTick, figure.Height, figure.Step);
                Assert.False(InAMirror(level, position, figure.Radius, figure.Height), $"In the mirror at {position}.");
            }

            Assert.Equal(TeleporterBody.OuterRadius + figure.Radius, FlatDistance(position, Middle), 2);
        });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void A_player_walking_at_a_mirror_from_outside_stays_outside(int mirror)
    {
        var world = HallWorld(South);
        world.Player.TeleportTo(Middle + (ToMirror[mirror] * 3f));
        Face(world.Player, Middle + new Vector3(0f, world.Player.EyePosition.Y, 0f));

        for (var tick = 0; tick < 2 * Second; tick++)
        {
            world.Tick(Forward);
            Assert.False(InAMirror(world.Level, world.Player.Position, BodySizes.Player.Radius, BodySizes.Player.Height));
        }

        Assert.Equal(TeleporterBody.OuterRadius + BodySizes.Player.Radius, FlatDistance(world.Player.Position, Middle), 2);
        Assert.False(world.Teleporters[0].IsUnlocked);
    }

    // The front of every teleporter of 40 runs: from the middle of the plate straight out, without a jump.
    [Fact]
    public void A_player_on_the_plate_walks_out_of_the_front_of_every_teleporter_without_a_jump()
    {
        var walked = new HashSet<TeleporterSite>();
        for (var seed = 0; seed < 40; seed++)
        {
            var world = Catacombs.NewRun(seed, Balance.Default);
            foreach (var teleporter in world.Teleporters)
            {
                var player = world.Player;
                player.TeleportTo(teleporter.Position);
                var front = teleporter.Facing == Vector3.Zero ? Vector3.UnitZ : Vector3.Normalize(teleporter.Facing);
                Face(player, player.EyePosition + front);
                Assert.False(InAMirror(world.Level, player.Position, BodySizes.Player.Radius, BodySizes.Player.Height));

                for (var tick = 0; tick < Second && FlatDistance(player.Position, teleporter.Position) < 1.5f; tick++)
                {
                    world.Tick(Forward);
                    Assert.True(player.Position.Y < teleporter.Position.Y + 0.01f, $"seed {seed}: climbed at {player.Position}");
                }

                Assert.True(
                    FlatDistance(player.Position, teleporter.Position) >= 1.5f,
                    $"seed {seed}, {teleporter.Plan.Site}: no way out, stopped at {player.Position} from {teleporter.Position}");
                walked.Add(teleporter.Plan.Site);
            }
        }

        // All four places, the far one of issue #1825 among them.
        Assert.Equal(4, walked.Count);
    }

    // No way through a room leads only over a teleporter's cell, and no ghoul of the levels starts in a mirror.
    [Fact]
    public void A_teleporter_blocks_no_way_and_shuts_nobody_in()
    {
        for (var seed = 0; seed < 60; seed++)
        {
            var generated = Catacombs.Build(seed, Balance.Default);
            var open = generated.Level;
            var mirrored = WorldBuilder.WithTeleporterBodies(open, generated.Teleporters!);
            var taken = generated.Teleporters!.Select(plan => (plan.X, plan.Z)).ToHashSet();
            var before = ChestFacing.WalkingSteps(open);
            var after = ChestFacing.WalkingSteps(open.WithEnemies([], []).WithCells(taken.Select(cell => (cell.X, cell.Z, Cell.Wall))));

            // Three teleporters, or four since issue #1825: each has its mirrors.
            Assert.InRange(generated.Teleporters!.Count, 3, 4);
            Assert.Equal(generated.Teleporters.Count, mirrored.Solids.OfType<TeleporterBody>().Count());
            Assert.All(before.Keys.Where(cell => !taken.Contains(cell)), cell =>
                Assert.True(after.ContainsKey(cell), $"seed {seed}: cell {cell} is only reached over a teleporter"));
            Assert.All(open.GhoulPositions, ghoul => Assert.False(
                InAMirror(mirrored, ghoul, BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height), $"seed {seed}: a ghoul starts in a mirror"));
            Assert.All(open.SkeletonPositions, skeleton => Assert.False(
                InAMirror(mirrored, skeleton, BodySizes.CrossbowSkeleton.Radius, BodySizes.CrossbowSkeleton.Height), $"seed {seed}: a skeleton starts in a mirror"));
        }
    }

    [Fact]
    public void A_second_world_on_the_level_of_the_first_has_the_same_mirrors_once()
    {
        var first = HallWorld(East);
        var second = World(first.LevelAsBuilt, East);

        Assert.Equal(Mirrors(first).Openings, Mirrors(second).Openings);
        Assert.Equal(Mirrors(first).Centre, Mirrors(second).Centre);
        Assert.Equal(East, Mirrors(second).Front);
    }

    // A ghoul or a warden comes at a player who stands on the plate, or beyond the teleporter: it gets there.
    [Theory]
    [InlineData(false, 4, 1, 4f, 4f)]     // behind the tall mirror, the player on the plate
    [InlineData(false, 7, 6, 4f, 4f)]     // behind a side mirror
    [InlineData(false, 1, 6, 4f, 4f)]     // behind the other one
    [InlineData(false, 4, 1, 4f, 7f)]     // the whole teleporter between them
    [InlineData(false, 4, 7, 4f, 1f)]
    [InlineData(false, 1, 4, 7f, 4f)]
    [InlineData(true, 4, 1, 4f, 4f)]
    [InlineData(true, 7, 6, 4f, 4f)]
    [InlineData(true, 1, 6, 4f, 4f)]
    [InlineData(true, 4, 1, 4f, 7f)]
    [InlineData(true, 4, 7, 4f, 1f)]
    [InlineData(true, 1, 4, 7f, 4f)]
    public void A_walking_enemy_reaches_the_player_round_or_into_the_mirrors(bool warden, int x, int z, float playerX, float playerZ)
    {
        var level = LevelParser.Parse(Hall.Replace('D', '.'));
        AssertReaches(level.WithEnemies(warden ? [] : [(x, z)], [], null, warden ? [(x, z)] : []), South, 4, 4, playerX, playerZ);
    }

    // Along the north wall there is no room to pass between the teleporter and the wall: round it on the free side.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_walking_enemy_is_not_caught_between_a_teleporter_and_a_wall(bool warden)
    {
        var level = LevelParser.Parse(Hall.Replace('D', '.'));
        AssertReaches(level.WithEnemies(warden ? [] : [(0, 0)], [], null, warden ? [(0, 0)] : []), South, 4, 0, 8f, 0f);
    }

    // A ghoul fits through an open side: one that stands on the plate gets out to a player behind a mirror.
    [Theory]
    [InlineData(4f, 2f)]
    [InlineData(6f, 5f)]
    [InlineData(2f, 5f)]
    public void A_ghoul_on_the_plate_gets_out_to_a_player_behind_a_mirror(float playerX, float playerZ)
    {
        var level = LevelParser.Parse(Hall.Replace('D', '.')).WithEnemies([(4, 4)], []);

        AssertReaches(level, South, 4, 4, playerX, playerZ);
    }

    // The levels may start an enemy on a teleporter's plate. One too wide for the open sides starts in front of it; one
    // that fits stays where it is.
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    public void An_enemy_too_wide_for_the_open_sides_does_not_start_among_the_mirrors(bool warden, bool variant, bool moved)
    {
        var level = LevelParser.Parse(Hall.Replace('D', '.')).WithEnemies(warden ? [] : [(4, 4)], [], null, warden ? [(4, 4)] : []);
        var balance = Balance.Default with
        {
            Variants = new VariantsBalance
            {
                Ghoul = Balance.Default.Variants.Ghoul with { MinDistance = variant ? 0 : 99, Chance = 1f, MaxChance = 1f },
            },
        };

        var world = new GameWorld(level, 1, balance, teleporters: [Plan(4, 4, South)]);

        var enemy = world.Enemies.Single();
        var expected = moved
            // The distance is summed first and then added to the middle: the same order of float additions as in the game.
            ? new Vector3(Middle.X, 0f, Middle.Z + (TeleporterBody.OuterRadius + enemy.Body.Radius + ColumnDetour.Margin))
            : Middle;
        Assert.Equal(expected, enemy.Body.Position);
        Assert.False(InAMirror(world.Level, enemy.Body.Position, enemy.Body.Radius, enemy.Body.Height));
    }

    // Issue #334: the crossbow skeleton is as wide as a ghoul and fits through the open sides. On the plate it stands in no
    // mirror, and when a player goes behind one it steps aside until its bolt gets past.
    [Fact]
    public void A_crossbow_skeleton_that_starts_on_the_plate_is_not_shut_in()
    {
        var level = LevelParser.Parse(Hall.Replace('D', '.')).WithEnemies([], [], skeletonCells: [(4, 4)]);

        var world = World(level, South);
        var skeleton = world.CrossbowSkeletons.Single();
        Assert.False(InAMirror(world.Level, skeleton.Position, skeleton.Body.Radius, skeleton.Body.Height));

        world.Player.PlaceAt(Middle + new Vector3(0f, 0f, 7f));
        Run(world, PlayerInput.None, 5);
        Assert.NotEqual(CrossbowSkeletonState.Lurking, skeleton.State);     // it has seen him
        world.Player.PlaceAt(Middle - new Vector3(0f, 0f, 7f));

        Assert.Contains(Run(world, PlayerInput.None, 5 * Second), e => e is ProjectileHitPlayer);
    }

    // Issue #1611, review of PR #1626: nobody is safe by a teleporter. On the plate, beside it, in front of a mirror and
    // behind one, from 16 sides: every enemy that fights at arm's length lands a blow - not only draws back at the glass.
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void From_every_side_an_enemy_hits_a_player_who_stands_by_a_teleporter(bool warden, bool big)
    {
        // Metres from the middle: a grid across the middle of the plate, the places at the mirrors and the corners beside it.
        var grid = from x in Enumerable.Range(-4, 9)
            from z in Enumerable.Range(-4, 9)
            let spot = new Vector2(x, z) * 0.15f
            where spot.Length() <= 0.6f
            select spot;
        Vector2[] beside = [new(0f, 0.8f), new(0.6f, -0.4f), new(-0.6f, -0.4f), new(0f, -1.25f), new(1f, -1f), new(-1f, 1f)];
        var level = LevelParser.Parse(Hall.Replace('D', '.')).WithEnemies(warden ? [] : [(0, 0)], [], null, warden ? [(0, 0)] : []);
        var balance = WithGhouls(big);
        var safe = new List<string>();

        // Those of the grid where a player can stand, clear of the mirrors.
        var open = WorldBuilder.WithTeleporterBodies(level, [Plan(4, 4, South)]);
        var places = grid.Concat(beside)
            .Where(spot => !InAMirror(open, Middle + new Vector3(spot.X, 0f, spot.Y), BodySizes.Player.Radius, BodySizes.Player.Height))
            .ToList();
        Assert.All(beside, spot => Assert.Contains(spot, places));
        Assert.True(places.Count >= 30, $"only {places.Count} places");

        foreach (var spot in places)
        {
            for (var side = 0; side < 16; side++)
            {
                var world = new GameWorld(level, 1, balance, teleporters: [Plan(4, 4, South)]);
                var player = Middle + new Vector3(spot.X, 0f, spot.Y);
                var (sin, cos) = MathF.SinCos(side * MathF.PI / 8f);
                if (!IsHit(world, player, Middle + (new Vector3(sin, 0f, cos) * 4f), 15))
                {
                    safe.Add($"{spot} against side {side}: enemy at {world.Enemies.First().Body.Position - Middle}");
                }
            }
        }

        Assert.Empty(safe);
    }

    // The places in the catacombs from here on moved to other seeds with the rooms of issue #1011. Every one has the same
    // surroundings as before, cell by cell, and the tests check them first (TeleporterPlaces).

    // Behind the tall mirror of a teleporter that stands near a wall: the enemy goes round on the side that is free.
    [Theory]
    [InlineData(86, 157.5f)]
    [InlineData(117, 90f)]
    [InlineData(10, 0f)]
    public void Round_a_teleporter_near_a_wall_the_enemy_takes_the_side_that_is_free(int seed, float degrees)
    {
        var generated = Catacombs.Build(seed, Balance.Default);
        var plan = FarthestMidway.Of(generated);
        TeleporterPlaces.AssertAsRecorded(generated, plan, seed);
        var level = generated.Level.WithEnemies([(plan.X, plan.Z)], []);
        var world = new GameWorld(level, seed, WithGhouls(false), teleporters: [plan]);
        var middle = generated.Level.CellCenter(plan.X, plan.Z);
        var front = Mirrors(world).Front;
        var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180f);

        var hit = IsHit(world, middle - (new Vector3(front.X, 0f, front.Y) * 1.25f), middle + (new Vector3(sin, 0f, cos) * 3.2f), 15);

        Assert.True(hit, $"Stuck at {world.Enemies.First().Body.Position - middle} from the middle.");
    }

    // Review of PR #1626: about a metre beside the middle of a teleporter walkers stopped outside a mirror - the side to
    // go round flipped with every step, or they caught on the edge of a mirror. Player and enemy in metres from the middle.
    [Theory]
    [InlineData(124, false, true, 0.40f, 0.94f, 0.06f, -3.35f)]
    [InlineData(124, true, false, 0.40f, 0.94f, 0.06f, -3.35f)]
    [InlineData(331, false, false, 0.89f, -0.61f, -2.07f, 2.44f)]
    [InlineData(4613, false, true, 0.81f, -0.40f, -3.42f, 0.45f)]
    [InlineData(4613, true, false, 0.81f, -0.40f, -3.42f, 0.45f)]
    // At the corner of the diagonal cell (hunts over 250 levels).
    [InlineData(1431, false, true, -0.699f, 0.514f, 0.896f, -3.867f)]
    [InlineData(3, false, true, 0.506f, 0.719f, -2.706f, -3.061f)]
    [InlineData(217, true, false, -0.686f, -0.601f, 2.151f, 3.419f)]
    [InlineData(22, false, true, -0.723f, 0.496f, -1.323f, -2.838f)]
    // Stuck farther out, two cells from the player.
    [InlineData(16, false, false, -0.56f, 0.72f, 3.32f, -1.62f)]
    [InlineData(16, true, false, -0.56f, 0.72f, 3.32f, -1.62f)]
    // Past the corner of a wall the square around the body touches and the body itself does not.
    [InlineData(200, false, false, 0.336853f, 0.996613f, 3.738792f, -2.181641f)]
    public void Beside_a_teleporter_no_walker_stops_outside_a_mirror(
        int seed, bool warden, bool big, float playerX, float playerZ, float fromX, float fromZ)
    {
        var generated = Catacombs.Build(seed, Balance.Default);
        var plan = FarthestMidway.Of(generated);
        TeleporterPlaces.AssertAsRecorded(generated, plan, seed);
        var level = generated.Level.WithEnemies(warden ? [] : [(plan.X, plan.Z)], [], null, warden ? [(plan.X, plan.Z)] : []);
        var world = new GameWorld(level, seed, WithGhouls(big), teleporters: [plan]);
        var middle = generated.Level.CellCenter(plan.X, plan.Z);

        var hit = IsHit(world, middle + new Vector3(playerX, 0f, playerZ), middle + new Vector3(fromX, 0f, fromZ), 15);

        Assert.True(hit, $"Stuck at {world.Enemies.First().Body.Position - middle} from the middle.");
    }

    // Test of PR #1626: by the mirrors a walker heads straight for the player only where its body fits past the walls -
    // else a big ghoul at the corner of a wall pushed into it for good.
    [Fact]
    public void At_a_wall_corner_by_the_start_teleporter_a_big_ghoul_walks_round_it()
    {
        const int Seed = 13;
        var generated = Catacombs.Build(Seed, Balance.Default);
        var plan = generated.Teleporters!.Single(teleporter => teleporter.Site == TeleporterSite.Start);
        TeleporterPlaces.AssertAsRecorded(generated, plan, Seed);
        var level = generated.Level.WithEnemies([(plan.X, plan.Z)], []);
        var world = new GameWorld(level, Seed, WithGhouls(big: true), teleporters: [plan]);
        var middle = generated.Level.CellCenter(plan.X, plan.Z);

        var hit = IsHit(world, middle + new Vector3(-1.36f, 0f, -0.44f), middle + new Vector3(-3.97f, 0f, -1.16f), 15);

        Assert.True(hit, $"Stuck at {world.Enemies.First().Body.Position - middle} from the middle.");
    }

    // Review of PR #1626: from the diagonal cell the grid search leads round the teleporter's cell, to the middle of the
    // cell between - at the corner the walker has to head for the player, or the rule flips there with every step.
    [Fact]
    public void At_the_corner_of_a_diagonal_cell_a_walker_heads_straight_for_the_player()
    {
        var level = HallWorld(South).Level;
        var ways = level.WithCells([(4, 4, Cell.Wall)]);
        var steering = new EnemySteering(0.4f, BodySizes.Player.Height, gravity: 20f, repathTicks: Second);
        var player = new Vector3(8.3f, 0f, 7.7f);

        var next = steering.NextPoint(ways, level, new Vector3(7.7f, 0f, 8.3f), player);

        Assert.Equal(player, next);
    }

    // Review of PR #1626: by the mirrors a walker must not head straight into a chest beside the teleporter - the map of
    // the ways closes its cell too.
    [Theory]
    [InlineData(498, -1.048f, -0.807f, -3.101f, -3.839f)]
    [InlineData(14, 1.092f, 0.84f, 1.347f, 3.624f)]
    public void Beside_a_teleporter_a_walker_goes_round_a_chest(int seed, float playerX, float playerZ, float fromX, float fromZ)
    {
        var generated = Catacombs.Build(seed, Balance.Default);
        var plan = FarthestMidway.Of(generated);
        TeleporterPlaces.AssertAsRecorded(generated, plan, seed);
        var level = generated.Level.WithEnemies([], [], null, [(plan.X, plan.Z)]);
        var world = new GameWorld(level, seed, WithGhouls(big: false), chests: generated.Chests, teleporters: [plan]);
        var middle = generated.Level.CellCenter(plan.X, plan.Z);

        var hit = IsHit(world, middle + new Vector3(playerX, 0f, playerZ), middle + new Vector3(fromX, 0f, fromZ), 15);

        Assert.True(hit, $"Stuck at {world.Enemies.First().Body.Position - middle} from the middle.");
    }

    // Review of PR #1626: the player stands between a mirror and the corner of a wall, where the walker itself would not
    // fit (1, 34), or its way runs past the corner by a hair (595) - it still has to get to them.
    [Theory]
    [InlineData(1, true, false, 0.919f, 0.647f, -3.3f, -0.644f)]
    [InlineData(34, false, true, -0.913f, 0.584f, 3.708f, 0.018f)]
    [InlineData(595, false, false, -0.496f, -1.053f, -1.443f, 0.694f)]
    public void A_player_in_the_corner_by_a_teleporter_is_reached(
        int seed, bool warden, bool big, float playerX, float playerZ, float fromX, float fromZ)
    {
        var generated = Catacombs.Build(seed, Balance.Default);
        var plan = FarthestMidway.Of(generated);
        TeleporterPlaces.AssertAsRecorded(generated, plan, seed);
        var level = generated.Level.WithEnemies(warden ? [] : [(plan.X, plan.Z)], [], null, warden ? [(plan.X, plan.Z)] : []);
        var world = new GameWorld(level, seed, WithGhouls(big), chests: generated.Chests, teleporters: [plan]);
        var middle = generated.Level.CellCenter(plan.X, plan.Z);

        var hit = IsHit(world, middle + new Vector3(playerX, 0f, playerZ), middle + new Vector3(fromX, 0f, fromZ), 15);

        Assert.True(hit, $"Stuck at {world.Enemies.First().Body.Position - middle} from the middle.");
    }

    // Issue #1655: with a chest in the cell diagonal to the teleporter's, the walker chose anew in every tick between
    // straight past the mirrors and the searched way round the chest - and stepped to and fro where the choice flipped.
    [Theory]
    [InlineData(215, false, -0.586f, -1.227f, 2.855f, -0.810f)]
    [InlineData(303, false, -0.5037327f, -1.2294846f, 2.885273f, -1.2340088f)]
    [InlineData(226, true, 1.1727695f, -0.6175723f, 0.81883144f, 2.9199915f)]
    [InlineData(538, false, 1.275f, -0.213f, 0.441f, 2.770f)]
    public void Between_a_teleporter_and_a_chest_no_walker_steps_to_and_fro(
        int seed, bool big, float playerX, float playerZ, float fromX, float fromZ)
    {
        var generated = Catacombs.Build(seed, Balance.Default);
        var plan = FarthestMidway.Of(generated);
        TeleporterPlaces.AssertAsRecorded(generated, plan, seed);
        var level = generated.Level.WithEnemies([(plan.X, plan.Z)], []);
        var world = new GameWorld(level, seed, WithGhouls(big), chests: generated.Chests, teleporters: [plan]);
        var middle = generated.Level.CellCenter(plan.X, plan.Z);

        var hit = IsHit(world, middle + new Vector3(playerX, 0f, playerZ), middle + new Vector3(fromX, 0f, fromZ), 15);

        Assert.True(hit, $"Stuck at {world.Enemies.First().Body.Position - middle} from the middle.");
    }

    // The two places the walker of the last case above stepped to and fro between, in the hall with a chest's cell closed in
    // the map of the ways.
    [Fact]
    public void Straight_past_the_mirrors_holds_until_the_next_search_is_due()
    {
        var (steering, ways, level) = SteeringBesideAChest();
        var player = Middle + new Vector3(1.275f, 0f, -0.213f);

        Assert.Equal(player, steering.NextPoint(ways, level, FreePastTheChest, player));
        for (var tick = 1; tick < Second; tick++)
        {
            Assert.Equal(player, steering.NextPoint(ways, level, TouchingTheChestCell, player));
        }

        Assert.NotEqual(player, steering.NextPoint(ways, level, TouchingTheChestCell, player));
    }

    [Fact]
    public void Straight_past_the_mirrors_ends_when_the_player_changes_the_cell()
    {
        var (steering, ways, level) = SteeringBesideAChest();
        var player = Middle + new Vector3(1.275f, 0f, -0.213f);
        var behindTheChest = Middle + new Vector3(1.5f, 0f, 3.3f);

        Assert.Equal(player, steering.NextPoint(ways, level, FreePastTheChest, player));

        Assert.NotEqual(behindTheChest, steering.NextPoint(ways, level, TouchingTheChestCell, behindTheChest));
    }

    private static readonly Vector3 FreePastTheChest = Middle + new Vector3(0.891f, 0f, 1.515f);
    private static readonly Vector3 TouchingTheChestCell = Middle + new Vector3(0.919f, 0f, 1.436f);

    private static (EnemySteering Steering, Level Ways, Level Level) SteeringBesideAChest()
    {
        var level = HallWorld(South).Level;
        var steering = new EnemySteering(BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, gravity: 20f, repathTicks: Second);
        return (steering, level.WithCells([(4, 4, Cell.Wall), (5, 5, Cell.Wall)]), level);
    }

    // Issue #1611, review of PR #1626: at a boss gate (and in the start room) a wall stands close behind a mirror and
    // pressed a player who slid along it into the thin edge - and out through it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_player_who_leaves_the_plate_is_never_pressed_into_a_mirror(bool dash)
    {
        for (var seed = 0; seed < 3; seed++)
        {
            var world = Catacombs.NewRun(seed, Balance.Default);
            foreach (var enemy in world.Enemies)
            {
                enemy.PlaceAt(new Vector3(-50f, 0f, -50f));
            }

            foreach (var teleporter in world.Teleporters)
            {
                for (var degrees = 0; degrees < 360; degrees += 15)
                {
                    var player = world.Player;
                    player.TeleportTo(teleporter.Position);
                    Run(world, PlayerInput.None, 3);
                    var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180f);
                    Face(player, player.EyePosition + new Vector3(sin, 0f, cos));

                    for (var tick = 0; tick < 2 * Second; tick++)
                    {
                        world.Tick(Forward with { Dash = dash && tick == 5 });
                        Assert.False(
                            InAMirror(world.Level, player.Position, BodySizes.Player.Radius - 0.02f, BodySizes.Player.Height),
                            $"seed {seed}, {teleporter.Plan.Site}, heading {degrees}: in a mirror at {player.Position}");
                    }
                }
            }
        }
    }

    // Review of PR #1626: a room that seals moves the enemies too near to a player - never among the mirrors, though the
    // teleporter stands on the very cell the enemy would take. Where that is, the room without a teleporter says - so the
    // case holds, whatever distance the sealing asks for.
    [Fact]
    public void A_room_that_seals_moves_no_enemy_onto_a_teleporter()
    {
        var taken = CellAfterSealing([]);
        // difficulty.spacing is kept from the teleporter's cell too: so many cells further on the ghoul comes out.
        var further = Math.Max(1, (int)MathF.Ceiling(Balance.Default.Difficulty.Spacing / Level.CellSize));
        Assert.True(taken.Z > SealedGhoulRow, $"the ghoul stays at {taken}: nothing to test");
        Assert.True(taken.Z + further < SealedPassageEnd, $"no cell far enough behind {taken}");

        var moved = CellAfterSealing([new(taken.X, taken.Z, 1, TeleporterSite.Midway)]);

        Assert.Equal((taken.X, taken.Z + further), moved);
    }

    private const int SealedGhoulRow = 3;
    private const int SealedPassageEnd = 13;

    // A passage of one cell: the player's room, the door, and a combat room with a ghoul near the door. The player walks in;
    // returns the ghoul's cell in the tick the room sealed.
    private static (int X, int Z) CellAfterSealing(TeleporterPlan[] teleporters)
    {
        var rows = Enumerable.Range(0, SealedPassageEnd + 1).Select(z => z == 0 ? "P" : z == SealedGhoulRow ? "G" : ".");
        var level = LevelParser.Parse(string.Join('\n', rows));
        var floor = Enumerable.Range(2, SealedPassageEnd - 1).Select(z => (0, z)).ToList();
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Antechamber, "antechamber", 0, 0, 1, 1, 0, [(0, 0)], [], []),
            new(1, RoomKind.Combat, "combat", 0, 2, 1, floor.Count, 1, floor, [(0, SealedGhoulRow)], []),
        ];
        LevelDoor[] doors = [new(0, 1, 0, 1, RoomSide.South, DoorKind.Normal)];
        var world = new GameWorld(level, 1, Balance.Default, doors, rooms, teleporters: teleporters);
        Face(world.Player, world.Player.EyePosition + Vector3.UnitZ);
        world.Tick(PlayerInput.None with { Interact = true });

        for (var tick = 0; tick < 10 * Second && !world.Rooms[1].IsSealed; tick++)
        {
            world.Tick(Forward);
        }

        Assert.True(world.Rooms[1].IsSealed);
        var ghoul = world.Enemies.Single().Body.Position;
        return Level.ToGrid(ghoul.X, ghoul.Z);
    }

    // Every ghoul of the level is a big one, or none.
    private static Balance WithGhouls(bool big) => Balance.Default with
    {
        Variants = new VariantsBalance
        {
            Ghoul = Balance.Default.Variants.Ghoul with { MinDistance = big ? 0 : 99, Chance = 1f, MaxChance = 1f },
        },
    };

    // The player stands still at that place, the first enemy comes from there, awake: true once a blow of it lands.
    private static bool IsHit(GameWorld world, Vector3 player, Vector3 from, int seconds)
    {
        world.Player.TeleportTo(player);
        var enemy = world.Enemies.First();
        enemy.PlaceAt(from);
        enemy.TakeDamage(1, []);
        for (var tick = 0; tick < seconds * Second; tick++)
        {
            world.Tick(PlayerInput.None);
            if (world.Events.Any(e => e is GhoulStruck { Hit: true } or CryptWardenStruck { Hit: true }))
            {
                return true;
            }
        }

        return false;
    }

    // The player stands (in cells) at playerX/playerZ; the first enemy is woken and has to land a blow within 12 s.
    private static void AssertReaches(Level level, Vector2 front, int x, int z, float playerX, float playerZ)
    {
        // The way counts here, not how long it holds back out of the player's sight (issue #1403).
        var atOnce = Balance.Default with { AttackTurns = Balance.Default.AttackTurns with { BehindDelay = 0f } };
        var world = World(level, front, x, z, atOnce);
        world.Player.TeleportTo(new Vector3((playerX + 0.5f) * Level.CellSize, 0f, (playerZ + 0.5f) * Level.CellSize));
        var enemy = world.Enemies.First();
        enemy.TakeDamage(1, []);
        var (radius, height) = (enemy.Body.Radius, enemy.Body.Height);

        var struck = false;
        for (var tick = 0; tick < 12 * Second && !struck; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.False(InAMirror(world.Level, enemy.Body.Position, radius, height), $"In a mirror at {enemy.Body.Position}.");
            struck = world.Events.Any(e => e is GhoulStruck { Hit: true } or CryptWardenStruck { Hit: true });
        }

        Assert.True(struck, $"Stuck at {enemy.Body.Position}, the player at {world.Player.Position}.");
    }

    [Fact]
    public void Bats_hunting_a_player_on_the_plate_never_reach_into_a_mirror()
    {
        var level = LevelParser.Parse(Hall.Replace('D', '.')).WithEnemies([], [(4, 1), (7, 6), (1, 6), (4, 7)]);
        var world = HallWorldWith(level);
        world.Player.TeleportTo(Middle);
        var dives = 0;

        for (var tick = 0; tick < 30 * Second && !world.Player.IsDead; tick++)
        {
            world.Tick(PlayerInput.None);
            dives += world.Events.OfType<BatScreeched>().Count();
            Assert.All(world.Bats, bat => Assert.False(
                InAMirror(world.Level, bat.Position, BodySizes.Bat.Radius, BodySizes.Bat.Height), $"Tick {tick}: {bat.Position}"));
        }

        Assert.True(dives > 0, "No bat ever dived.");
    }

    private static GameWorld HallWorldWith(Level level) => World(level, South);

    // Shot from the south at the dummy north of the teleporter: the back mirror takes the bullet, or - turned - the way is open.
    [Theory]
    [InlineData(0f, 1f, false)]
    [InlineData(1f, 0f, true)]
    public void A_bullet_ends_in_a_mirror(float frontX, float frontZ, bool hits)
    {
        var world = HallWorld(new Vector2(frontX, frontZ));
        var dummy = world.Dummies[0];
        var health = dummy.Health;
        world.Player.Equip(0, WeaponKind.Pistol);
        Run(world, PlayerInput.None, Second);
        Face(world.Player, dummy.Body.Position + new Vector3(0f, 1f, 0f));

        var events = Run(world, PlayerInput.None with { Shoot = true }, 1);

        Assert.Contains(events, e => e is ShotFired);
        Assert.Equal(hits, dummy.Health < health);
    }

    [Fact]
    public void A_thrown_knife_sticks_in_a_mirror()
    {
        var world = HallWorld(South);
        world.Player.Equip(0, WeaponKind.ThrowingKnives);
        Run(world, PlayerInput.None, Second);
        Face(world.Player, world.Dummies[0].Body.Position + new Vector3(0f, 1f, 0f));

        world.Tick(PlayerInput.None with { Shoot = true });
        for (var tick = 0; tick < 2 * Second && world.StuckKnives.Count == 0; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        var knife = Assert.Single(world.StuckKnives);
        Assert.Null(knife.TargetId);
        Assert.Equal(Middle.Z - TeleporterBody.MirrorDistance + TeleporterBody.CircleRadius, knife.Point.Z, 1);
    }

    // A blood bolt from the north at the player in the south: the back mirror takes it, or - turned - it reaches them.
    [Theory]
    [InlineData(0f, 1f, false)]
    [InlineData(1f, 0f, true)]
    public void A_bolt_ends_in_a_mirror(float frontX, float frontZ, bool hits)
    {
        var world = HallWorld(new Vector2(frontX, frontZ));
        var from = new Vector3(Middle.X, 1f, 5f);
        world.Fire(from, (world.Player.Position + new Vector3(0f, 1f, 0f)) - from);

        var events = Run(world, PlayerInput.None, 3 * Second);

        Assert.Equal(hits, events.Any(e => e is ProjectileHitPlayer));
        Assert.Equal(!hits, events.Any(e => e is ProjectileImpact));
    }

    // The mirrors reach to the top of their frame, the tall one at the back higher than the two others.
    [Theory]
    [InlineData(0, 2.60f, true)]
    [InlineData(0, 2.75f, false)]
    [InlineData(1, 2.30f, true)]
    [InlineData(1, 2.45f, false)]
    public void A_mirror_ends_at_the_top_of_its_frame(int mirror, float y, bool inside)
    {
        var level = HallWorld(South).Level;
        var point = Middle + (ToMirror[mirror] * TeleporterBody.MirrorDistance) + new Vector3(0f, y, 0f);

        Assert.Equal(inside, LineOfSight.IsInsideGeometry(level, point));
    }

    // The body against the model: the corners of each mirror (above its foot, up to 2.1 m) lie within 7 cm of the
    // body, and the body is not wider or thicker than the model is there.
    [Theory]
    [InlineData("teleporter_locked.glb")]
    [InlineData("teleporter_unlocked.glb")]
    [InlineData("teleporter_in_use.glb")]
    public void The_body_stands_where_the_model_has_its_mirrors(string file)
    {
        var path = RepositoryFiles.Find($"assets/models/{file}");
        var corners = GlbVertices.Read(File.ReadAllBytes(path)).SelectMany(part => part.Value)
            .Where(corner => corner.Y is > 0.35f and < 2.1f && new Vector2(corner.X, corner.Z).Length() > 0.5f)
            .ToList();
        var body = new TeleporterBody(0f, 0f, 0f, Vector2.UnitY);
        float[] degrees = [180f, 60f, 300f];

        Assert.All(degrees, angle =>
        {
            var out_ = new Vector2(MathF.Sin(angle * MathF.PI / 180f), MathF.Cos(angle * MathF.PI / 180f));
            var side = new Vector2(out_.Y, -out_.X);
            var mirror = corners.Where(c => Vector2.Dot(Vector2.Normalize(new Vector2(c.X, c.Z)), out_) > 0.766f).ToList();
            var across = mirror.Select(c => MathF.Abs(Vector2.Dot(new Vector2(c.X, c.Z), side))).Max();
            var nearest = mirror.Min(c => Vector2.Dot(new Vector2(c.X, c.Z), out_));
            var farthest = mirror.Max(c => Vector2.Dot(new Vector2(c.X, c.Z), out_));

            Assert.InRange(across, TeleporterBody.MirrorHalfWidth - 0.03f, TeleporterBody.MirrorHalfWidth + 0.03f);
            Assert.InRange(nearest, TeleporterBody.MirrorDistance - TeleporterBody.CircleRadius - 0.07f, TeleporterBody.MirrorDistance - TeleporterBody.CircleRadius + 0.07f);
            Assert.InRange(farthest, TeleporterBody.OuterRadius - 0.07f, TeleporterBody.OuterRadius + 0.07f);
            Assert.All(mirror, c => Assert.True(
                body.Covers(new Vector2(c.X, c.Z), 0f, 0.07f), $"{file}: {c} stands out of the body"));
        });
    }
}
