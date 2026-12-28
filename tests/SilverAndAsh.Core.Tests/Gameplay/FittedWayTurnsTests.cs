using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Physics;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1510: the enemies of a world take turns at the search for a way that fits their body, one in a tick, so that
/// a tick in which many of them need one is no longer than the others.
/// </summary>
public class FittedWayTurnsTests
{
    private const int Ticks = 5 * SimulationClock.TicksPerSecond;

    // A wall with one opening, and in it a prop that leaves room for the body beside it: every enemy on the left needs a way
    // that fits it to get to the player on the right.
    private const string Hall = "#########\n#....#P.#\n#.......#\n#....#..#\n#########";

    // The hall of EnemyFittedWayTests, wide enough for Gorm.
    private const string GormsHall = "#########\n#...t...#\n#.b.kb..#\n#....b..#\n#.k.P.up#\n#...p...#\n#.......#\n#...b...#\n#########";

    private static readonly (int X, int Z)[] None = [];

    // The hall with a prop that leaves so much of the opening free.
    private static Level HallWithGap(float gap) => LevelParser.Parse(Hall)
        .WithProps([new Prop(PropLibrary.Table with { Body = PropBody.Box(1f, 2f - gap, 2.4f) }, 11f, 5f + (gap / 2f))]);

    private static GameWorld WorldWith(string enemy, int count)
    {
        var radius = enemy switch
        {
            "warden" => BodySizes.CryptWarden.Radius,
            "skeleton" => BodySizes.CrossbowSkeleton.Radius,
            _ => BodySizes.Ghoul.Radius,
        };

        // A skeleton that sees the player shoots from where it is: it starts behind the wall.
        var line = enemy == "skeleton" ? 1 : 2;
        (int X, int Z)[] row = [.. Enumerable.Range(1, count).Select(place => (5 - place, line))];
        var level = enemy == "Gorm"
            ? LevelParser.Parse(GormsHall).WithEnemies(None, None, [(6, 2)])
            : HallWithGap((2f * radius) + 0.12f).WithEnemies(
                enemy == "ghoul" ? row : None, None, None, enemy == "warden" ? row : None, enemy == "skeleton" ? row : None);

        // Gorm only walks: his charge and his throw would hide whether he searches a way.
        var world = new GameWorld(level, balance: Balance.Default with
        {
            Player = Balance.Default.Player with { MaxHealth = 1_000_000 },
            Gorm = Balance.Default.Gorm with { NearRange = 0f, FarRange = 0f },
        });
        foreach (var target in world.Enemies)
        {
            target.TakeDamage(1, []);
        }

        return world;
    }

    private static List<int> SearchesPerTick(GameWorld world, bool playerRuns = false)
    {
        var searches = new List<int>();
        for (var tick = 0; tick < Ticks; tick++)
        {
            // To and fro, half a second each.
            var move = tick / 30 % 2 == 0 ? Vector2.UnitX : -Vector2.UnitX;
            world.Tick(PlayerInput.None with { Move = playerRuns ? move : Vector2.Zero });
            searches.Add(world.FittedWays.ThisTick);
        }

        return searches;
    }

    [Fact]
    public void Of_four_ghouls_that_need_a_way_at_once_one_searches_in_each_tick()
    {
        var searches = SearchesPerTick(WorldWith("ghoul", 4));

        Assert.Equal(1, searches.Max());

        // One after the other, and then each has its way: the count begins anew in every tick.
        Assert.Equal([1, 1, 1, 1, 0], searches.SkipWhile(count => count == 0).Take(5));
    }

    [Theory]
    [InlineData("ghoul")]
    [InlineData("warden")]
    [InlineData("skeleton")]
    [InlineData("Gorm")]
    public void Every_kind_that_walks_searches_with_the_ones_of_its_world(string enemy)
    {
        Assert.Contains(1, SearchesPerTick(WorldWith(enemy, 1)));
    }

    [Fact]
    public void While_a_player_runs_about_everyone_has_a_new_way_to_them_soon()
    {
        // Eight at their places on the left, all within reach of a search; the player runs to and fro over two cells on the
        // right. Each looks at its way every 30 ticks at the latest and then waits for the others at most.
        const int RepathTicks = 30;
        const int Walkers = 8;
        var level = HallWithGap((2f * BodySizes.Ghoul.Radius) + 0.12f);
        var turns = new FittedWaySearches(mostPerTick: 1);
        var walkers = Enumerable.Range(0, Walkers).Select(place => (
            At: new Vector3(5.2f + (0.5f * place), 0f, 5f),
            Steering: new EnemySteering(BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, 0f, RepathTicks) { FittedWays = turns })).ToList();
        var oldFor = new int[Walkers];
        var searches = 0;

        for (var tick = 0; tick < 20 * RepathTicks; tick++)
        {
            var player = new Vector3(14f + MathF.Sin(tick * 0.1f), 0f, 3f);
            turns.BeginTick();
            for (var i = 0; i < Walkers; i++)
            {
                walkers[i].Steering.NextPoint(level, level, walkers[i].At, player);
                var isOld = EnemySteering.FlatDistance(walkers[i].Steering.Waypoints[^1], player) > 0.5f;
                oldFor[i] = isOld ? oldFor[i] + 1 : 0;
                Assert.True(oldFor[i] <= RepathTicks + Walkers, $"walker {i} has followed an old way for {oldFor[i]} ticks");
            }

            Assert.InRange(turns.ThisTick, 0, 1);
            searches += turns.ThisTick;
        }

        Assert.True(searches > 10 * Walkers, $"only {searches} searches: nobody had to wait");
    }

    [Fact]
    public void After_a_search_in_vain_it_walks_on_and_searches_again_only_after_a_pause()
    {
        // The opening is narrower than the body, but the only way there is: the grid search leads through it.
        const int RepathTicks = 30;
        const int Pause = 4 * RepathTicks;
        var level = HallWithGap((2f * BodySizes.Ghoul.Radius) - 0.1f);
        var ghoul = new EnemySteering(BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, 0f, RepathTicks);
        var searchedIn = new List<int>();

        for (var tick = 0; tick <= 2 * Pause; tick++)
        {
            ghoul.FittedWays.BeginTick();
            var next = ghoul.NextPoint(level, level, new Vector3(9f, 0f, 5f), new Vector3(13f, 0f, 3f));
            searchedIn.AddRange(Enumerable.Repeat(tick, ghoul.FittedWays.ThisTick));
            Assert.Equal(new Vector3(13f, 0f, 5f), next);
        }

        Assert.Equal([0, Pause, 2 * Pause], searchedIn);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Taking_turns_two_runs_are_still_the_same(bool playerRuns)
    {
        Assert.Equal(Places(), Places());

        List<Vector3> Places()
        {
            var world = WorldWith("ghoul", 4);
            Assert.Equal(1, SearchesPerTick(world, playerRuns).Max());
            return world.Enemies.Select(enemy => enemy.ShownPosition).ToList();
        }
    }

    [Fact]
    public void One_that_waits_for_its_turn_to_attack_does_not_follow_a_way_to_the_player()
    {
        // Issue #1403: four squeeze past the prop to one player. Whoever could strike but for its turn goes round at its pace
        // for waiting, never at that for coming on.
        var world = WorldWith("ghoul", 4);
        var pace = Balance.Default.Ghoul.Speed * Balance.Default.AttackTurns.WaitPace;
        var eyes = new EnemySteering(BodySizes.Ghoul.Radius, BodySizes.Ghoul.Height, 0f, 30);
        var waited = 0;
        for (var tick = 0; tick < 3 * Ticks; tick++)
        {
            var ready = world.Ghouls.Where(CouldStrike).Select(ghoul => (Ghoul: ghoul, From: ghoul.Position)).ToList();
            world.Tick(PlayerInput.None);
            foreach (var (ghoul, from) in ready.Where(each => each.Ghoul.State == GhoulState.Chasing))
            {
                waited++;
                var went = EnemySteering.FlatDistance(from, ghoul.Position) * SimulationClock.TicksPerSecond;
                Assert.True(went <= pace * 1.05f, $"ghoul {ghoul.Id} goes {went:0.00} m/s in tick {tick}, waiting it goes {pace:0.00}");
            }
        }

        Assert.True(waited > 2 * SimulationClock.TicksPerSecond, $"only {waited} ticks of waiting");

        bool CouldStrike(Ghoul ghoul) =>
            ghoul.State == GhoulState.Chasing
            && EnemySteering.FlatDistance(ghoul.Position, world.Player.Position) <= Balance.Default.Ghoul.AttackReach
            && !eyes.MustGoRoundTo(world.Level, ghoul.Position, ghoul.Position + new Vector3(0f, BodySizes.Ghoul.EyeHeight, 0f), world.Player);
    }
}
