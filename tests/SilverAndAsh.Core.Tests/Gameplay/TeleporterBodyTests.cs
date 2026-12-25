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

    private static GameWorld World(Level level, Vector2 front, int x = 4, int z = 4) =>
        new(level, 1, Balance.Default, teleporters: [Plan(x, z, front)]);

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

        Assert.Equal(3, walked.Count);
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

            Assert.Equal(3, mirrored.Solids.OfType<TeleporterBody>().Count());
            Assert.All(before.Keys.Where(cell => !taken.Contains(cell)), cell =>
                Assert.True(after.ContainsKey(cell), $"seed {seed}: cell {cell} is only reached over a teleporter"));
            Assert.All(open.GhoulPositions, ghoul => Assert.False(
                InAMirror(mirrored, ghoul, BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height), $"seed {seed}: a ghoul starts in a mirror"));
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

    // The player stands (in cells) at playerX/playerZ; the first enemy is woken and has to start a blow within 12 s.
    private static void AssertReaches(Level level, Vector2 front, int x, int z, float playerX, float playerZ)
    {
        var world = World(level, front, x, z);
        world.Player.TeleportTo(new Vector3((playerX + 0.5f) * Level.CellSize, 0f, (playerZ + 0.5f) * Level.CellSize));
        var enemy = world.Enemies.First();
        enemy.TakeDamage(1, []);
        var (radius, height) = (enemy.Body.Radius, enemy.Body.Height);

        var struck = false;
        for (var tick = 0; tick < 12 * Second && !struck; tick++)
        {
            world.Tick(PlayerInput.None);
            Assert.False(InAMirror(world.Level, enemy.Body.Position, radius, height), $"In a mirror at {enemy.Body.Position}.");
            struck = world.Events.Any(e => e is GhoulWindUp or CryptWardenWindUp);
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
