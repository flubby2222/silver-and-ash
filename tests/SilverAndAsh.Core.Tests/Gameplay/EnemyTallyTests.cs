using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>Every kind of enemy killed shows in the statistics, the end screen and the run log (issue #1690).</summary>
public sealed class EnemyTallyTests
{
    private static readonly PixelFont Font =
        PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    // A crypt warden two cells ahead of the player; blows with the blade until it is dead.
    [Fact]
    public void A_warden_cut_down_tick_by_tick_is_counted_once()
    {
        var world = new GameWorld(Room(), 1, Balance.Default)
        {
            PlayersCannotDie = true,
        };
        var player = world.Player;
        var deaths = 0;
        for (var tick = 0; tick < 60 * 120 && world.Statistics.WardensKilled == 0; tick++)
        {
            var warden = Assert.Single(world.CryptWardens);
            world.Tick(new PlayerInput { Melee = tick % 30 == 0, Move = Distance(player, warden) > 1.5f ? Vector2.UnitY : Vector2.Zero });
            deaths += world.Events.OfType<CryptWardenDied>().Count();
        }

        for (var tick = 0; tick < 120; tick++)
        {
            world.Tick(new PlayerInput { Melee = tick % 30 == 0 });
            deaths += world.Events.OfType<CryptWardenDied>().Count();
        }

        Assert.Equal(1, deaths);
        Assert.Equal(1, world.Statistics.WardensKilled);
        Assert.Equal(1, world.Summary().WardensKilled);
        Assert.Contains(" | wardens 1", world.Summary().ToLogLine(DateTimeOffset.UnixEpoch), StringComparison.Ordinal);
    }

    private static Level Room() =>
        LevelParser.Parse("#####\n#.P.#\n#...#\n#...#\n#####").WithEnemies([], [], null, [(2, 3)]);

    private static float Distance(Player player, CryptWarden warden) => Vector3.Distance(player.Position, warden.Position);

    [Fact]
    public void Each_death_counts_for_its_own_kind_only()
    {
        var statistics = new RunStatistics();

        statistics.Count(
        [
            new GhoulDied(1), new BatDied(2), new BatDied(3), new CrossbowSkeletonDied(4), new CrossbowSkeletonDied(5),
            new CrossbowSkeletonDied(6), new CryptWardenDied(7), new CryptWardenDied(8), new CryptWardenDied(9),
            new CryptWardenDied(10), new GormDied(11),
        ]);

        Assert.Equal(1, statistics.GhoulsKilled);
        Assert.Equal(2, statistics.BatsKilled);
        Assert.Equal(3, statistics.SkeletonsKilled);
        Assert.Equal(4, statistics.WardensKilled);
        Assert.True(statistics.GormSlain);
    }

    // A new kind of enemy without a row would be missing on the end screen and in the run log. Gorm has lines of his own.
    [Fact]
    public void Every_kind_of_enemy_but_Gorm_has_a_row()
    {
        var enemy = typeof(GameWorld).Assembly.GetType("SilverAndAsh.Core.Gameplay.IEnemy", throwOnError: true)!;
        var kinds = typeof(GameWorld).Assembly.GetTypes().Where(type => type.IsClass && !type.IsAbstract && enemy.IsAssignableFrom(type));

        Assert.Equal(
            kinds.Where(type => type != typeof(Gorm)).Select(type => type.Name).Order(),
            EnemyTally.All.Select(kind => kind.Enemy.Name).Order());
    }

    [Fact]
    public void The_log_line_names_skeletons_and_wardens_at_its_end()
    {
        var line = Summary(3, 4).ToLogLine(DateTimeOffset.UnixEpoch);

        Assert.Contains("| ghouls 1 | bats 2 |", line, StringComparison.Ordinal);
        Assert.EndsWith(" | room - | skeletons 3 | wardens 4", line, StringComparison.Ordinal);
    }

    [Fact]
    public void A_run_without_skeletons_and_wardens_writes_the_line_it_always_wrote() =>
        Assert.EndsWith(" | room -", Summary(0, 0).ToLogLine(DateTimeOffset.UnixEpoch), StringComparison.Ordinal);

    [Fact]
    public void The_end_screen_shows_every_kind_two_to_a_row()
    {
        var rows = EndScreenRows.For(Summary(3, 4));

        Assert.Equal(11, rows.Count);
        Assert.Equal(["Ghouls slain 1", "Bats slain 2"], rows[1].Select(cell => $"{cell.Label} {cell.Value}"));
        Assert.Equal(["Skeletons slain 3", "Wardens slain 4"], rows[2].Select(cell => $"{cell.Label} {cell.Value}"));
    }

    // The letters keep their size in every window, so what fits in the columns fits at 854x480 and at 1920x1080.
    [Theory]
    [InlineData(999)]
    [InlineData(9999)]
    public void No_number_of_the_end_screen_runs_into_its_label_or_its_neighbour(int count)
    {
        var scale = PixelFont.ScaleFor(EndScreenLayout.FontSize);
        var summary = Summary(count, count) with { GhoulsKilled = count, BatsKilled = count };

        foreach (var row in EndScreenRows.For(summary))
        {
            var taken = int.MinValue;
            foreach (var cell in row)
            {
                Assert.True(cell.Left > taken, $"{cell.Label}: on its neighbour");
                Assert.True(
                    cell.Left + Font.Width(cell.Label, scale) < cell.Right - Font.Width(cell.Value, scale),
                    $"{cell.Label}: the value runs into the label");
                taken = cell.Right;
            }
        }
    }

    [Theory]
    [InlineData(854, 480)]
    [InlineData(1920, 1080)]
    public void With_every_line_the_buttons_stay_in_the_window(int width, int height)
    {
        var place = EndScreenLayout.For(width, height, EndScreenRows.For(Summary(999, 999)).Count);

        Assert.True(place.Buttons[^1].Bottom <= height);
    }

    private static RunSummary Summary(int skeletons, int wardens) => new(
        Seed: 1234567890, RunOutcome.Lost, Seconds: 754f, GhoulsKilled: 1, BatsKilled: 2, DamageDealt: 4210,
        DamageTaken: 180, Level: 6, RoomsCleared: 8, ArenaRooms: 9, Silver: 240, SkeletonsKilled: skeletons,
        WardensKilled: wardens);
}
