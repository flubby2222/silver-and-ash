using System.Globalization;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The place of several damage numbers over one enemy (issue #343), with the widths of the game's font: no two touch,
/// and what had room before stands where it stood.
/// </summary>
public class DamageNumbersSpreadTests
{
    // The column of the enemy in the small picture; any would do.
    private const int Column = 427;

    private static readonly PixelFont Font = PixelFont.Parse(File.ReadAllText(RepositoryFiles.Find("assets/fonts/kapitell.json")));

    private readonly record struct Strike(int Amount, bool Critical = false);

    // Three digits in white and gold, and two beside them.
    private static readonly Strike[] Wide =
        [new(100), new(150), new(270), new(100, true), new(150, true), new(270, true), new(88), new(88, true)];

    // A hall with one ghoul before the player.
    private static GameWorld Hall()
    {
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 9).Select(row => row == 1 ? "...P..." : ".......")))
            .WithEnemies([(3, 5)], []);
        return new GameWorld(level, 0, Balance.Default);
    }

    // The strikes follow each other 'delay' ticks apart; after every tick the picture is placed and looked at.
    private static IEnumerable<IReadOnlyList<DamageNumber>> Pictures(
        GameWorld world, IReadOnlyList<Strike> strikes, int delay, bool spread, Func<DamageNumber, int>? column = null)
    {
        var numbers = new DamageNumbers();
        var ghoul = world.Ghouls[0];
        for (var tick = 0; tick < (strikes.Count * delay) + DamageNumbers.LifeTicks; tick++)
        {
            var index = tick / delay;
            IReadOnlyList<GameEvent> events = tick % delay == 0 && index < strikes.Count
                ? [new GhoulHit(ghoul.Id, strikes[index].Amount, strikes[index].Critical)]
                : [];
            numbers.Tick(world, events);
            yield return spread ? numbers.Spread(numbers.Current, column ?? (_ => Column), Font.Width) : numbers.Current;
        }
    }

    // Two numbers touch when no free column is between their digits; with three digits less than four free columns, more
    // than between two digits of one number, count as touching too.
    private static bool Touches(IReadOnlyList<DamageNumber> picture, Func<DamageNumber, int>? column = null)
    {
        var boxes = picture.Select(number =>
        {
            var wide = Font.Width(number.Amount.ToString(CultureInfo.InvariantCulture), number.Scale);
            var left = (column?.Invoke(number) ?? Column) + number.SidePx - (wide / 2);
            return (number.Amount, Left: left, Right: left + wide);
        }).ToList();
        return boxes.SelectMany((box, i) => boxes.Skip(i + 1).Select(other =>
        {
            var gap = box.Amount >= 100 || other.Amount >= 100 ? 4 : 1;
            return box.Left < other.Right + gap && other.Left < box.Right + gap;
        })).Any(touching => touching);
    }

    private static IEnumerable<Strike[]> EveryOrderOf(Strike[] pool, int count) =>
        count == 0 ? [[]] : EveryOrderOf(pool, count - 1).SelectMany(order => pool.Select(next => order.Append(next).ToArray()));

    // Three fill every lane; the fourth takes the first one again.
    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    public void Wide_numbers_never_touch_in_any_lane(int delay)
    {
        var world = Hall();

        var touching = EveryOrderOf(Wide, 4)
            .Where(order => Pictures(world, order, delay, spread: true).Any(picture => Touches(picture)))
            .Select(order => string.Join(' ', order));

        Assert.Empty(touching);
    }

    // The counter-check of the test above: with the fixed spacing of the lanes alone these two do touch.
    [Fact]
    public void The_fixed_spacing_alone_would_let_them_touch()
    {
        Assert.Contains(Pictures(Hall(), [new(150, true), new(100)], 10, spread: false), picture => Touches(picture));
    }

    // One in each lane. Two born closer than the pop overlap, and a fourth comes onto the place of the first: both move.
    [Theory]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(40)]
    public void Plain_numbers_of_one_and_two_digits_stand_where_their_lane_puts_them(int delay)
    {
        var world = Hall();
        Strike[] pool = [new(8), new(11), new(34), new(88)];

        var moved = EveryOrderOf(pool, 3)
            .Where(order => Pictures(world, order, delay, spread: true)
                .Any(picture => picture.Any(number => number.SidePx != DamageNumbers.SideOf(number.Lane))))
            .Select(order => string.Join(' ', order));

        Assert.Empty(moved);
    }

    [Theory]
    [InlineData(34)]
    [InlineData(270)]
    public void A_single_number_stands_over_its_enemy(int amount)
    {
        Assert.All(Pictures(Hall(), [new(amount, true)], 10, spread: true), picture => Assert.All(picture, number => Assert.Equal(0, number.SidePx)));
    }

    // A number stands where its hit was: when the enemy moves on, the next one can come up closer than the lanes are apart.
    [Fact]
    public void Numbers_of_a_moving_enemy_do_not_touch_either()
    {
        static int column(DamageNumber number) => Column - (number.Lane * 20);

        Assert.All(
            Pictures(Hall(), [new(88), new(88), new(88)], 10, spread: true, column),
            picture => Assert.False(Touches(picture, column)));
    }
}
