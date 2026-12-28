using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Bot;

/// <summary>Issue #1403: the bot's own measure of how far apart attacks land, held against what a player who stands still really takes.</summary>
public class AttackSpacingTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly Balance Together = Tough with { AttackTurns = new AttackTurnsBalance { Gap = 0f, BehindDelay = 0f } };

    private static (AttackSpacing Spacing, List<long> Hits) Stand(Balance balance, (int, int)[] ghouls, (int, int)[] bats, params (int, int)[] skeletons)
    {
        var hall = string.Join('\n', Enumerable.Range(0, 13).Select(z => new string('.', 6) + (z == 6 ? 'P' : '.') + new string('.', 6)));
        var world = new GameWorld(LevelParser.Parse(hall).WithEnemies(ghouls, bats, null, [], skeletons), 1, balance);
        var spacing = new AttackSpacing(balance);
        var hits = new List<long>();
        for (var i = 0; i < 40 * Second; i++)
        {
            world.Tick(PlayerInput.None);
            spacing.Add(world);
            hits.AddRange(world.Events.OfType<PlayerHit>().Select(_ => world.Ticks));
        }

        return (spacing, hits);
    }

    private static List<long> Gaps(List<long> ticks) => [.. ticks.Zip(ticks.Skip(1), (one, next) => next - one)];

    [Fact]
    public void What_hits_a_player_who_stands_still_lands_when_it_says()
    {
        // Every blow, bite and bolt hits here, so the predicted landings are the hits, a bolt at most a tick or two off.
        var (spacing, hits) = Stand(Together, [(6, 9), (9, 6)], [(3, 6), (6, 3)]);

        Assert.Equal(Gaps(hits), spacing.BetweenHurts);
        Assert.InRange(spacing.BetweenLandings.Count, hits.Count - 1, hits.Count + 1); // one may still be in the air at the end
        Assert.All(spacing.BetweenLandings.Zip(spacing.BetweenHurts), pair => Assert.InRange(pair.First - pair.Second, -3, 3));
    }

    [Fact]
    public void The_bolts_of_crossbow_skeletons_count_as_well()
    {
        // Two shoot at the same time. Where nobody holds them back they span as soon as their pause is over.
        var (spacing, hits) = Stand(Together, [], [], (5, 10), (7, 10));

        Assert.True(hits.Count >= 10);
        Assert.InRange(spacing.BetweenLandings.Count, hits.Count - 1, hits.Count + 1);
        Assert.All(spacing.BetweenLandings.Zip(spacing.BetweenHurts), pair => Assert.InRange(pair.First - pair.Second, -3, 3));
        Assert.True(spacing.SkeletonWaits.Count >= 8);
        Assert.InRange(spacing.SkeletonWaits.Max(), 0, 2);

        // With the rule one of the two begins later.
        Assert.True(Stand(Tough, [], [], (5, 10), (7, 10)).Spacing.BetweenLandings.Min() >= SimulationClock.SecondsToTicks(Balance.Default.AttackTurns.Gap));
    }

    [Fact]
    public void It_tells_the_rule_from_no_rule()
    {
        (int, int)[] ghouls = [(6, 9), (9, 6), (3, 6), (6, 3)];
        var gap = SimulationClock.SecondsToTicks(Balance.Default.AttackTurns.Gap);
        var without = Stand(Together, ghouls, []).Spacing;
        var with = Stand(Tough, ghouls, []).Spacing;

        Assert.True(without.BetweenLandings.Min() < gap);
        Assert.True(with.BetweenLandings.Min() >= gap);
        Assert.InRange(without.GhoulWaits.Max(), 0, 2);
        Assert.InRange(with.GhoulWaits.Max(), gap / 2, 4 * gap + SimulationClock.SecondsToTicks(Balance.Default.AttackTurns.BehindDelay));
    }

    [Fact]
    public void The_texts_name_the_least_the_mean_and_the_share_that_is_too_close()
    {
        Assert.Equal("0.10 / 0.55 / 50% of 2", AttackSpacing.Text([6L, 60L], 27));
        Assert.Equal("0.50 / 1.00 of 2", AttackSpacing.Text([0, 60]));
        Assert.Equal("-", AttackSpacing.Text(Array.Empty<long>(), 27));
        Assert.Equal("-", AttackSpacing.Text(Array.Empty<int>()));
    }
}
