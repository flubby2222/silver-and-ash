using System.Numerics;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// The crossbow skeleton is an elite (issue #334, verdict of 2026-12-25: "it should be elite") and takes part in what the
/// game does with every enemy: life bar, key, experience, damage numbers, effects, statistics. Real worlds, tick by tick.
/// </summary>
public class CrossbowSkeletonEliteTests
{
    private static readonly CrossbowSkeletonBalance Values = Balance.Default.CrossbowSkeleton;

    // The player at the start of a hall, the skeleton straight ahead of him.
    private static GameWorld World(Balance? balance = null, int seed = 0, int cellsAhead = 4) =>
        new(
            LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 12).Select(z => z == 0 ? "...P..." : ".......")))
                .WithEnemies([], [], skeletonCells: [(3, cellsAhead)]),
            seed, balance ?? Balance.Default) { PlayersCannotDie = true };

    // Does not walk or shoot: a target that stands.
    private static Balance Still(int health) => Balance.Default with
    {
        CrossbowSkeleton = Values with { MaxHealth = health, SightRange = 0f, EvadeRange = 0f, EvadeEndRange = 0f },
    };

    [Fact]
    public void It_is_an_elite_with_the_golden_bar_and_much_more_life_than_a_ghoul()
    {
        var skeleton = World().CrossbowSkeletons[0];

        Assert.Equal(EnemyClass.Elite, skeleton.Class);
        Assert.Equal(EnemyLifeBarLayout.EliteGem, EnemyLifeBarLayout.GemColour(skeleton.Class));
        Assert.Equal(Values.MaxHealth, skeleton.MaxHealth);
        Assert.True(skeleton.MaxHealth > Balance.Default.Ghoul.MaxHealth);
    }

    [Theory]
    [InlineData(0f, 0)]
    [InlineData(1f, 1)]
    public void Its_key_has_a_chance_of_its_own(float chance, int keys)
    {
        // The chance of the common enemies says nothing about it.
        var balance = Balance.Default with { Keys = Balance.Default.Keys with { EnemyChance = 1f - chance, CrossbowSkeletonChance = chance } };
        for (var seed = 0; seed < 10; seed++)
        {
            var world = World(balance, seed);
            world.CrossbowSkeletons[0].TakeDamage(world.CrossbowSkeletons[0].Health, []);

            Assert.Equal(keys, Run(world, PlayerInput.None, 5).Count(e => e is KeyDropped));
        }
    }

    [Fact]
    public void Its_kill_gives_its_experience()
    {
        var world = World(Still(1));
        var before = world.Player.Experience;

        ShootAt(world, 1.2f, 1);

        Assert.True(world.CrossbowSkeletons[0].IsDead);
        Assert.Equal(before + Balance.Default.Experience.CrossbowSkeleton, world.Player.Experience);
    }

    [Theory]
    [InlineData(1.2f, DamageNumberKind.Normal)]
    [InlineData(1.72f, DamageNumberKind.Critical)]
    public void A_shot_shows_its_damage_and_only_the_skull_is_critical(float height, DamageNumberKind kind)
    {
        var world = World(Still(1000));
        var numbers = new DamageNumbers();

        var events = ShootAt(world, height, 1, () => numbers.Tick(world, world.Events));

        var hit = Assert.Single(events.OfType<CrossbowSkeletonHit>());
        Assert.Equal(kind == DamageNumberKind.Critical, hit.Critical);
        var number = Assert.Single(numbers.Current);
        Assert.Equal(hit.Damage, number.Amount);
        Assert.Equal(kind, number.Kind);
        Assert.Equal(hit.Damage, world.Statistics.DamageDealt);
    }

    [Fact]
    public void Its_kill_and_the_damage_to_it_are_in_the_statistics_and_the_log_line()
    {
        var world = World(Still(60));

        var events = ShootAt(world, 1.2f, 5);

        Assert.Single(events, e => e is CrossbowSkeletonDied);
        Assert.Equal(1, world.Statistics.SkeletonsKilled);
        Assert.Equal(0, world.Statistics.GhoulsKilled);
        Assert.Equal(events.OfType<CrossbowSkeletonHit>().Sum(hit => hit.Damage), world.Statistics.DamageDealt);
        Assert.Equal(1, world.Summary().SkeletonsKilled);
        Assert.EndsWith(" | skeletons 1", world.Summary().ToLogLine(default), StringComparison.Ordinal);
    }

    [Fact]
    public void The_cleansing_flame_burns_it_and_its_damage_is_shown_and_counted()
    {
        var world = World(Still(1000));
        var skeleton = world.CrossbowSkeletons[0];
        var numbers = new DamageNumbers();
        Assert.True(world.ApplyStatus(skeleton, StatusKind.CleansingFlame, world.Player));

        var events = new List<GameEvent>();
        var kinds = new HashSet<DamageNumberKind>();
        for (var tick = 0; tick < 240; tick++)
        {
            world.Tick(PlayerInput.None);
            events.AddRange(world.Events);
            numbers.Tick(world, world.Events);
            kinds.UnionWith(numbers.Current.Select(number => number.Kind));
        }

        var burnt = events.OfType<CrossbowSkeletonHit>().ToList();
        Assert.NotEmpty(burnt);
        Assert.All(burnt, hit => Assert.Equal(DamageKind.Burn, hit.Kind));
        Assert.Equal(1000 - skeleton.Health, burnt.Sum(hit => hit.Damage));
        Assert.Equal(burnt.Sum(hit => hit.Damage), world.Statistics.DamageDealt);
        Assert.Equal([DamageNumberKind.Burn], kinds);
    }

    [Fact]
    public void Grave_chill_makes_its_flight_slower()
    {
        Assert.True(Fled(chilled: true) < 0.9f * Fled(chilled: false));

        static float Fled(bool chilled)
        {
            var world = World(cellsAhead: 2);
            var skeleton = world.CrossbowSkeletons[0];
            var from = skeleton.Position;
            if (chilled)
            {
                Assert.True(world.ApplyStatus(skeleton, StatusKind.GraveChill, world.Player));
            }

            RunTicks(world, PlayerInput.None, 60);
            return FlatDistance(from, skeleton.Position);
        }
    }

    [Fact]
    public void The_fight_bot_sees_it_and_its_kill_log_counts_its_experience()
    {
        var level = World().Level;
        var cells = Enumerable.Range(0, level.Width).SelectMany(x => Enumerable.Range(0, level.Depth).Select(z => (x, z))).ToList();
        var world = new GameWorld(level, 0, Still(1000), [], [new PlacedRoom(0, RoomKind.Start, "t", 0, 0, level.Width, level.Depth, 0, cells, [], [])]);
        var memory = new FightMemory(world);
        memory.Look(world.Player, world.Rooms[0]);
        Assert.Same(world.CrossbowSkeletons[0], Assert.Single(memory.Seen));

        var log = new KillLog(Balance.Default);
        log.Add([new CrossbowSkeletonDied(1)], 0);
        Assert.Equal(Balance.Default.Experience.CrossbowSkeleton, log.Result.Base);
    }

    // Aims at that height of the skeleton and presses the trigger that many times, with time for the pistol in between.
    private static List<GameEvent> ShootAt(GameWorld world, float height, int shots, Action? afterTick = null)
    {
        var events = new List<GameEvent>();
        for (var tick = 0; tick < shots * 40; tick++)
        {
            PhotoStudio.Face(world.Player, world.CrossbowSkeletons[0].Position + new Vector3(0f, height, 0f));
            world.Tick(PlayerInput.None with { Shoot = tick % 40 == 0 });
            events.AddRange(world.Events);
            afterTick?.Invoke();
        }

        return events;
    }
}
