using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1731: a column or the staircase is no safe place to lean on. An enemy whose blow it would stop goes on round it
/// (<see cref="RoundWalk"/>), one way round, and draws back only where the blow lands. What a player still has of it: they can
/// get behind it while a blow is already on its way.
/// </summary>
public class RoundWalkTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;

    public enum Walker
    {
        Ghoul,
        BigGhoul,
        CryptWarden,
    }

    public enum Solid
    {
        ColumnOnACorner,
        ColumnInACell,
        Staircase,
    }

    // 11 x 11 open cells, the solid about in the middle.
    private static readonly Level Hall = LevelParser.Parse(
        "P..........\n" + string.Join('\n', Enumerable.Repeat("...........", 10)));

    [Theory]
    [MemberData(nameof(StrikersAtSolids))]
    public void A_player_leaning_on_it_is_hit_by_the_first_blow_from_wherever_the_enemy_starts(Walker walker, Solid solid)
    {
        for (var player = 0; player < 360; player += 45)
        {
            foreach (var enemy in new[] { 90, 135, 180, 225, 270 })
            {
                var scene = new Scene(walker, solid, player, player + enemy);

                var blows = scene.Blows(15 * Second);
                Assert.True(blows is [true], $"Player at {player}, enemy {enemy} degrees further round: {string.Join(' ', blows)}.");
            }
        }
    }

    // The player keeps right behind it, as fast as the enemy goes round. It used to change its way round up to every tick.
    [Theory]
    [MemberData(nameof(WalkersAtSolids))]
    public void Behind_a_player_who_keeps_on_the_far_side_it_goes_round_one_way(Walker walker, Solid solid)
    {
        var scene = new Scene(walker, solid, 0, 180);
        var (turns, metres, heading) = (0, 0f, Vector3.Zero);

        for (var tick = 0; tick < 10 * Second; tick++)
        {
            scene.PlayerStandsAt(scene.EnemyAngle + 180f);
            var before = scene.Enemy.Body.Position;
            scene.World.Tick(PlayerInput.None);
            var step = (scene.Enemy.Body.Position - before) with { Y = 0f };
            if (step.Length() > 0.001f)
            {
                metres += step.Length();
                turns += Vector3.Dot(Vector3.Normalize(step), heading) < -0.5f ? 1 : 0;
                heading = Vector3.Normalize(step);
            }
        }

        Assert.InRange(turns, 0, 1);
        Assert.True(metres > 5f, $"It only went {metres} m - standing still proves nothing.");
    }

    [Theory]
    [InlineData(Walker.Ghoul)]
    [InlineData(Walker.CryptWarden)]
    public void Getting_behind_the_column_during_the_wind_up_still_saves_the_player(Walker walker)
    {
        var scene = new Scene(walker, Solid.ColumnOnACorner, 0, 90);
        for (var tick = 0; tick < 5 * Second && !scene.World.Events.Any(each => each is GhoulWindUp or CryptWardenWindUp); tick++)
        {
            scene.World.Tick(PlayerInput.None);
        }

        Assert.Contains(scene.World.Events, each => each is GhoulWindUp or CryptWardenWindUp);
        scene.PlayerStandsAt(scene.EnemyAngle + 180f);

        Assert.Equal([false], scene.Blows(15 * Second, most: 1));
    }

    // It keeps its distance, so it does not go close round the column like the others: it came upon the player that way, ran off
    // again and stood with its back to the wall for good. A place of the catacombs, the player a metre from the column. Going
    // round like the others it does not hit there; the place is another one since the rooms of issue #1011.
    [Fact]
    public void The_crossbow_skeleton_keeps_away_and_hits_a_player_behind_a_column()
    {
        const int Seed = 109;
        var generated = new LevelZero(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"))).Build(Seed, Balance.Default);
        var column = new Vector2(46f, 182f);
        Assert.Contains(generated.Level.Columns, each => each.Centre == column);
        var level = generated.Level.WithEnemies([], [], null, null, [(generated.Level.PlayerStartX, generated.Level.PlayerStartZ)]);
        var world = new GameWorld(level, Seed, chests: generated.Chests, teleporters: generated.Teleporters);
        var skeleton = world.Enemies.OfType<CrossbowSkeleton>().Single();
        var floor = level.CellAt(new Vector3(column.X, 0f, column.Y)).FloorHeight;
        world.Player.PlaceAt(At(column, 135f, Column.Radius + BodySizes.Player.Radius + 1f) with { Y = floor });
        skeleton.PlaceAt(At(column, 315f, Column.Radius + BodySizes.CrossbowSkeleton.Radius + 0.005f) with { Y = floor });
        skeleton.TakeDamage(1, []);
        var health = world.Player.Health;

        for (var tick = 0; tick < 10 * Second && world.Player.Health == health; tick++)
        {
            world.Tick(PlayerInput.None);
        }

        Assert.True(world.Player.Health < health, $"Not hit within 10 s; the skeleton is {skeleton.State}.");
    }

    // The question before the blow and the one when it lands look at the same line, also where it only grazes the column.
    [Theory]
    [InlineData(Solid.ColumnOnACorner)]
    [InlineData(Solid.Staircase)]
    public void It_goes_on_exactly_where_the_solid_would_stop_the_blow(Solid solid)
    {
        var scene = new Scene(Walker.Ghoul, solid, 0, 180);
        var steering = Steering();
        var answers = new List<bool>();

        for (var angle = 40f; angle <= 180f; angle += 0.5f)
        {
            var feet = scene.At(angle, BodySizes.Ghoul.Radius + 0.1f);
            var eye = feet + new Vector3(0f, BodySizes.Ghoul.EyeHeight, 0f);
            var goesOn = steering.MustGoRoundTo(scene.World.Level, feet, eye, scene.World.Player);

            Assert.Equal(!LineOfSight.IsClearForBlows(scene.World.Level, eye, scene.World.Player.EyePosition), goesOn);
            answers.Add(goesOn);
        }

        Assert.Contains(true, answers);
        Assert.Contains(false, answers);
    }

    // ------------------------------------------------------------------ the way itself

    private static readonly Vector2 Middle = new(10f, 10f);
    private static readonly Level WithColumn = Hall.WithColumns([new Column(Middle.X, Middle.Y)]);

    private static readonly int LooksEvery = Second / 2;

    [Theory]
    [InlineData(170f, -1)]
    [InlineData(190f, 1)]
    public void It_takes_the_shorter_way_round(float walkerAngle, int side)
    {
        Assert.Equal(side, SideTaken(Walk(), WithColumn, walkerAngle, 0f));
    }

    [Theory]
    [InlineData(-50f, -1)]    // 230 degrees left the way it goes, 130 the other way
    [InlineData(-70f, 1)]     // 250 and 110
    public void It_turns_back_only_if_the_other_way_is_much_shorter(float targetGoesOnTo, int side)
    {
        var walk = Walk();
        Assert.Equal(-1, SideTaken(walk, WithColumn, 180f, 1f));

        for (var tick = 0; tick < LooksEvery; tick++)
        {
            SideTaken(walk, WithColumn, 180f, targetGoesOnTo);
        }

        Assert.Equal(side, SideTaken(walk, WithColumn, 180f, targetGoesOnTo));
    }

    // Whether its way is free costs a look at every piece of it, so it looks only now and then - and keeps to its way until then.
    [Fact]
    public void It_looks_anew_only_every_so_often()
    {
        var walk = Walk();
        Assert.Equal(-1, SideTaken(walk, WithColumn, 180f, 1f));

        var sides = Enumerable.Range(0, LooksEvery).Select(_ => SideTaken(walk, WithColumn, 180f, -70f)).ToList();

        Assert.Equal([.. Enumerable.Repeat(-1, LooksEvery - 1), 1], sides);
    }

    // The line between the two is free for a moment and barred again: still the same walk. After a longer time it is a new one.
    [Theory]
    [InlineData(1, -1)]
    [InlineData(31, 1)]
    public void It_keeps_to_its_side_when_the_line_is_free_for_a_moment(int ticks, int side)
    {
        var walk = Walk();
        Assert.Equal(-1, SideTaken(walk, WithColumn, 180f, 1f));

        for (var tick = 0; tick < ticks; tick++)
        {
            Assert.Null(walk.Next(WithColumn, WithColumn, Place(180f), Place(180f, 2f)));
        }

        Assert.Equal(side, SideTaken(walk, WithColumn, 180f, -20f));
    }

    // The way from 140 degrees to -30 is shorter over 90 - where something stands. Closed only on the map of the search: a chest.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void It_goes_the_longer_way_round_if_the_shorter_one_is_blocked(bool onlyOnTheMap)
    {
        var blocked = WithColumn.WithCells([(5, 5, Cell.Wall)]);

        Assert.Equal(-1, SideTaken(Walk(), WithColumn, 140f, -30f));
        Assert.Equal(1, SideTaken(Walk(), blocked, 140f, -30f, onlyOnTheMap ? WithColumn : blocked));
    }

    // The target stands 1.4 m from the circle. Beside that last stretch, over 90 degrees, there is a second column.
    [Fact]
    public void It_looks_at_the_last_stretch_to_the_target_too()
    {
        var blocked = Hall.WithColumns([new Column(Middle.X, Middle.Y), new Column(Middle.X + 1.6f, Middle.Y + 1.2f)]);
        var target = Place(0f, 2.4f);

        Assert.True(Walk().Next(WithColumn, WithColumn, Place(180f), target)!.Value.Z > Middle.Y);
        Assert.True(Walk().Next(blocked, blocked, Place(180f), target)!.Value.Z < Middle.Y);
    }

    // It need not get farther than to the target: a second column right behind that does not bar its way.
    [Fact]
    public void What_stands_behind_the_target_does_not_matter()
    {
        var target = Place(0f, 2.4f);
        var closed = Hall.WithColumns([new Column(Middle.X, Middle.Y), new Column(Middle.X + 3.9f, Middle.Y)]);

        var open = Walk().Next(WithColumn, WithColumn, Place(180f), target);

        Assert.NotNull(open);
        Assert.Equal(open, Walk().Next(closed, closed, Place(180f), target));
    }

    // The way it followed before begins and ends somewhere else by the time it is round.
    [Fact]
    public void The_steering_drops_the_way_it_followed_before()
    {
        var level = WithColumn.WithCells([(2, 4, Cell.Wall), (2, 5, Cell.Wall), (2, 6, Cell.Wall)]);
        var steering = Steering();
        steering.NextPoint(level, level, Place(180f), level.CellCenter(1, 5));
        Assert.NotEmpty(steering.Waypoints);

        steering.NextPoint(level, level, Place(180f), Place(0f));

        Assert.Empty(steering.Waypoints);
    }

    [Fact]
    public void With_both_ways_blocked_it_leaves_the_way_to_the_search()
    {
        var blocked = WithColumn.WithCells([(5, 5, Cell.Wall), (4, 4, Cell.Wall)]);

        Assert.Null(Walk().Next(blocked, blocked, Place(140f), Place(-30f)));
    }

    [Theory]
    [InlineData(1f, 1f, true)]
    [InlineData(3.7f, 1f, true)]
    [InlineData(4.1f, 1f, false)]     // the walker is far away
    [InlineData(1f, 2.3f, true)]
    [InlineData(1f, 2.6f, false)]     // the target is
    public void It_only_walks_round_with_both_near(float walker, float target, bool walks)
    {
        Assert.Equal(walks, Walk().Next(WithColumn, WithColumn, Place(180f, walker), Place(0f, target)) is not null);
    }

    [Fact]
    public void Who_flies_does_not_walk_round()
    {
        var walk = new RoundWalk(BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, float.PositiveInfinity, 0.85f, LooksEvery);

        Assert.Null(walk.Next(WithColumn, WithColumn, Place(180f), Place(0f)));
    }

    // Two columns bar the straight way: it goes round the one the target stands at, in whatever order the level lists them.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Of_two_columns_it_goes_round_the_one_next_to_the_target(bool otherLast)
    {
        var (near, other) = (new Column(Middle.X, Middle.Y), new Column(Middle.X - 1f, Middle.Y + 0.8f));
        var both = Hall.WithColumns(otherLast ? [near, other] : [other, near]);

        var alone = Walk().Next(WithColumn, WithColumn, Place(180f, 3f), Place(-1f));

        Assert.NotNull(alone);
        Assert.Equal(alone, Walk().Next(both, both, Place(180f, 3f), Place(-1f)));
    }

    // Its way round is free, so nothing may bend it again - as ColumnDetour would here, for the point to head for lies behind a
    // second column, long after it has left that line.
    [Fact]
    public void The_steering_heads_for_the_point_itself_on_the_way_round()
    {
        var level = Hall.WithColumns([new Column(Middle.X, Middle.Y), new Column(Middle.X + 1f, Middle.Y + 2f)]);
        var steering = Steering();
        var walker = Place(180f, 3f);
        var point = steering.NextPoint(level, level, walker, Place(0f, 2.2f))!.Value;
        Assert.NotEqual(point, ColumnDetour.Around(level, walker, point, BodySizes.Ghoul.Radius));

        Assert.Equal(point, steering.PastSolids(level, walker, point));
    }

    private static RoundWalk Walk() => new(BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, 0.3f, 0.85f, LooksEvery);

    private static EnemySteering Steering() =>
        new(BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, gravity: 20f, repathTicks: LooksEvery);

    private static Vector3 Place(float degrees, float metres = 1f) => At(Middle, degrees, metres);

    private static Vector3 At(Vector2 middle, float degrees, float metres)
    {
        var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180f);
        return new Vector3(middle.X + (cos * metres), 0f, middle.Y + (sin * metres));
    }

    // 1 if it heads the way the angle grows, else -1. ways: the map of the search, if it is not the level.
    private static int SideTaken(RoundWalk walk, Level ways, float from, float to, Level? level = null)
    {
        var point = walk.Next(ways, level ?? ways, Place(from), Place(to));
        Assert.NotNull(point);
        var (heading, outward) = (point.Value - Place(from), Place(from) - new Vector3(Middle.X, 0f, Middle.Y));
        return MathF.Sign((outward.X * heading.Z) - (outward.Z * heading.X));
    }

    public static TheoryData<Walker, Solid> StrikersAtSolids => Pairs(Walker.Ghoul, Walker.BigGhoul, Walker.CryptWarden);

    // Not the crossbow skeleton: it keeps its distance and does not walk round like that (the lead's decision on issue #1731).
    public static TheoryData<Walker, Solid> WalkersAtSolids => Pairs(Walker.Ghoul, Walker.CryptWarden);

    private static TheoryData<Walker, Solid> Pairs(params Walker[] walkers)
    {
        var pairs = new TheoryData<Walker, Solid>();
        foreach (var walker in walkers)
        {
            foreach (var solid in Enum.GetValues<Solid>())
            {
                pairs.Add(walker, solid);
            }
        }

        return pairs;
    }

    // One awake enemy and a player, both leaning on the solid.
    private sealed class Scene
    {
        private readonly Vector2 _middle;
        private readonly float _radius;

        public Scene(Walker walker, Solid solid, float playerAngle, float enemyAngle)
        {
            World = solid == Solid.Staircase ? AfterGorm(walker) : WithColumnAt(walker, solid == Solid.ColumnInACell ? 11f : 10f);
            (_middle, _radius) = World.Stairs is { Position: var stairs }
                ? (new Vector2(stairs.X, stairs.Z), StairsBody.Radius)
                : (World.Level.Columns.Single().Centre, Column.Radius);
            Enemy = World.Enemies.Single(each => each is not Gorm);
            PlayerStandsAt(playerAngle);
            Enemy.PlaceAt(At(enemyAngle, Enemy.Body.Radius));
            Enemy.TakeDamage(1, []);
        }

        private static GameWorld WithColumnAt(Walker walker, float place) =>
            new(With(walker, Hall.WithColumns([new Column(place, place)]), (2, 2)), 1, BalanceFor(walker));

        // The hall Gorm died in: the staircase stands in its middle. While it rises the two are kept in opposite corners, so
        // that no blow from before is still on its way.
        private static GameWorld AfterGorm(Walker walker)
        {
            var world = GormHallWorld(
                With(walker, LevelParser.Parse(GormHallMap), (1, 3), [(3, 10)]), balance: BalanceFor(walker), inHall: cell => cell != (1, 3));
            EnterGormHall(world);
            world.Gorm!.TakeDamage(world.Gorm.Health, []);
            for (var tick = 0; tick < 5 * Second; tick++)
            {
                world.Player.PlaceAt(world.Level.CellCenter(1, 2));
                world.Enemies.Single(each => each is not Gorm).PlaceAt(world.Level.CellCenter(5, 11));
                world.Tick(PlayerInput.None);
            }

            Assert.True(world.Stairs is { CanInteract: true }, "The stairs do not stand - the test would prove nothing.");
            Assert.False(world.Player.IsDead);
            return world;
        }

        private static Level With(Walker walker, Level level, (int X, int Z) cell, (int X, int Z)[]? gorm = null) => walker switch
        {
            Walker.CryptWarden => level.WithEnemies([], [], gorm, [cell]),
            _ => level.WithEnemies([cell], [], gorm),
        };

        public GameWorld World { get; }

        public IEnemy Enemy { get; }

        public float EnemyAngle =>
            MathF.Atan2(Enemy.Body.Position.Z - _middle.Y, Enemy.Body.Position.X - _middle.X) * 180f / MathF.PI;

        public void PlayerStandsAt(float degrees) => World.Player.PlaceAt(At(degrees, BodySizes.Player.Radius));

        /// <summary>The place of a body as wide as that leaning on the solid.</summary>
        public Vector3 At(float degrees, float radius) => RoundWalkTests.At(_middle, degrees, _radius + radius + 0.005f);

        /// <summary>Whether each blow landed, up to the first that did.</summary>
        public List<bool> Blows(int ticks, int most = int.MaxValue)
        {
            var blows = new List<bool>();
            for (var tick = 0; tick < ticks && !blows.Contains(true) && blows.Count < most; tick++)
            {
                World.Tick(PlayerInput.None);
                blows.AddRange(World.Events.OfType<GhoulStruck>().Select(blow => blow.Hit));
                blows.AddRange(World.Events.OfType<CryptWardenStruck>().Select(blow => blow.Hit));
            }

            return blows;
        }
    }

    // Every ghoul is a big one, or none.
    private static Balance BalanceFor(Walker walker) => Balance.Default with
    {
        Variants = new VariantsBalance
        {
            Ghoul = Balance.Default.Variants.Ghoul with { MinDistance = walker == Walker.BigGhoul ? 0 : 99, Chance = 1f, MaxChance = 1f },
        },
    };
}
