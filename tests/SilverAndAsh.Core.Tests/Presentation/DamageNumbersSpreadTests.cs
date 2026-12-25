using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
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

    // The wide number beside a gold one is pushed out; it stays there when the gold one is gone.
    [Fact]
    public void A_number_that_has_moved_stays_there_when_its_neighbour_is_gone()
    {
        var places = Pictures(Hall(), [new(150, true), new(100)], 10, spread: true)
            .SelectMany(picture => picture)
            .Where(number => number.Amount == 100)
            .Select(number => number.SidePx)
            .ToList();

        Assert.Equal(DamageNumbers.LifeTicks, places.Count);
        Assert.True(places[0] > DamageNumbers.SideOf(1));
        Assert.All(places, place => Assert.Equal(places[0], place));
    }

    [Fact]
    public void Numbers_of_another_enemy_push_nothing()
    {
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 9).Select(row => row == 1 ? "...P..." : ".......")))
            .WithEnemies([(2, 5), (4, 5)], []);
        var world = new GameWorld(level, 0, Balance.Default);
        var numbers = new DamageNumbers();

        numbers.Tick(world, world.Ghouls.Select(ghoul => (GameEvent)new GhoulHit(ghoul.Id, 150)).ToList());

        // Both anchors in one column of the picture: they would touch, were they of one enemy.
        var picture = numbers.Spread(numbers.Current, _ => Column, Font.Width);
        Assert.Equal(2, picture.Count);
        Assert.All(picture, number => Assert.Equal(0, number.SidePx));
    }

    [Fact]
    public void A_wide_number_of_the_third_lane_moves_to_the_left()
    {
        var last = Pictures(Hall(), [new(150), new(150), new(150)], 10, spread: true).ElementAt(20);

        var third = last.Single(number => number.Lane == 2);
        Assert.True(third.SidePx < DamageNumbers.SideOf(2), $"{third.SidePx}");
    }

    // The player walks sideways and back while the ghoul comes after them: what was drawn once keeps its place beside its
    // anchor. The columns are those of a camera at the player's eye.
    [Fact]
    public void No_number_jumps_sideways_while_player_and_enemy_move()
    {
        var world = Hall();
        var ghoul = world.Ghouls[0];
        var numbers = new DamageNumbers();
        var places = new Dictionary<(int Born, DamageNumberKind Kind), List<int>>();
        var crowded = 0;
        var start = world.Player.Position;
        var ghoulStart = ghoul.Position;

        for (var tick = 0; tick < 240; tick++)
        {
            PhotoStudio.Face(world.Player, ghoul.Position + new Vector3(0f, 1f, 0f));
            var sideways = (tick / 45) % 2 == 0 ? 1f : -1f;
            world.Tick(new PlayerInput(new Vector2(sideways, -0.5f), Vector2.Zero, false));
            IReadOnlyList<GameEvent> events = tick % 8 == 0 ? [new GhoulHit(ghoul.Id, 100, tick % 24 == 0)] : [];
            numbers.Tick(world, events);

            var eye = world.Player.EyePosition;
            var forward = world.Player.View.Forward;
            var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
            int column(DamageNumber number)
            {
                var to = number.Anchor - eye;
                return Column + (int)MathF.Round(343f * Vector3.Dot(to, right) / Vector3.Dot(to, forward));
            }

            var picture = numbers.Spread(numbers.Current, column, Font.Width);
            crowded += Touches(picture, column) ? 1 : 0;
            foreach (var number in picture)
            {
                var key = (tick - number.Age, number.Kind);
                if (!places.TryGetValue(key, out var seen))
                {
                    places[key] = seen = [];
                }

                seen.Add(number.SidePx);
            }
        }

        Assert.NotEqual(start, world.Player.Position);
        Assert.NotEqual(ghoulStart, ghoul.Position);
        // The walk does bring numbers together - otherwise this would show nothing.
        Assert.True(crowded > 0);
        Assert.All(places.Values, seen => Assert.Single(seen.Distinct()));
    }
}
