using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Several ghouls after one player come from different sides, not one behind the other (<see cref="Surrounding"/>,
/// issue #1816) - without going round for good, trembling or being held up by walls.
/// </summary>
public class SurroundingTests
{
    private const float Reach = 1.6f;
    private const float Rad = MathF.PI / 180f;
    private const int StraightTicks = 30;
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly SurroundBalance Values = Balance.Default.Surround;
    private static readonly Balance On = Tough;
    private static readonly Balance Off = Tough with { Surround = Values with { Angle = 0f } };

    // ----- In the world -----

    // All of them are awake from the start, also those who do not see the player yet.
    private static GameWorld World(string map, Balance balance, params (int, int)[] ghouls)
    {
        var world = new GameWorld(LevelParser.Parse(map).WithEnemies(ghouls, []), 1, balance);
        foreach (var ghoul in world.Ghouls)
        {
            ghoul.TakeDamage(1, []);
        }

        return world;
    }

    private static string Open(int width, int depth, int z) =>
        string.Join('\n', Enumerable.Range(0, depth).Select(row => row == z ? new string('.', width / 2) + 'P' + new string('.', width - 1 - (width / 2)) : new string('.', width)));

    // The widest angle (degrees) round the player without a ghoul: 360 for one alone or all in a row.
    private static float WidestGap(GameWorld world)
    {
        var angles = world.Ghouls
            .Select(ghoul => ghoul.Position - world.Player.Position)
            .Select(offset => MathF.Atan2(offset.Z, offset.X) / Rad).Order().ToList();
        return angles.Zip(angles.Skip(1).Append(angles[0] + 360f), (one, next) => next - one).Max();
    }

    private static float WidestGapWhenAllAreNear(Balance balance)
    {
        // One behind the other, 10 to 16 m away, the player stands.
        var world = World(Open(21, 21, 10), balance, (10, 15), (10, 16), (10, 17), (10, 18));
        Assert.True(RunUntil(world, PlayerInput.None, 10 * Second, now => now.Ghouls.All(ghoul => FlatDistance(ghoul.Position, now.Player.Position) < 4f)));
        return WidestGap(world);
    }

    [Fact]
    public void A_row_of_ghouls_arrives_from_different_sides()
    {
        var (off, on) = (WidestGapWhenAllAreNear(Off), WidestGapWhenAllAreNear(On));
        Assert.True(off > 270f, $"without the rule {off:0} degrees: this test shows nothing");
        Assert.True(on < off - 90f, $"{off:0} degrees without a ghoul before, {on:0} now");
    }

    [Fact]
    public void A_player_who_backs_away_has_them_at_its_sides_too()
    {
        // The one who runs is what the playtest was about: faster than the ghouls, which all ended up in its wake.
        static double Mean(Balance balance)
        {
            var world = World(Open(21, 41, 30), balance, (10, 34), (10, 35), (10, 36), (10, 37));
            var back = new PlayerInput { Move = new Vector2(0f, -0.7f) };
            PhotoStudio.Face(world.Player, world.Player.EyePosition + Vector3.UnitZ);
            var gaps = new List<float>();
            for (var tick = 0; tick < 8 * Second; tick++)
            {
                world.Tick(back);
                gaps.Add(tick > 3 * Second ? WidestGap(world) : 0f);
            }

            return gaps.Where(gap => gap > 0f).Average();
        }

        var (off, on) = (Mean(Off), Mean(On));
        Assert.True(off > 300f, $"without the rule {off:0} degrees: this test shows nothing");
        Assert.True(on < off - 60f, $"{off:0} degrees without a ghoul before, {on:0} now");
    }

    [Theory]
    [InlineData("passage one cell wide")]
    [InlineData("columns")]
    [InlineData("doorway")]
    public void Where_walls_are_near_nobody_is_held_up(string place)
    {
        string[] rows = place switch
        {
            "passage one cell wide" => ["#####", .. Enumerable.Repeat("##.##", 7), "##P##", "#####"],
            "columns" => ["###########", "#.........#", "#.#.#.#.#.#", "#.........#", "#.#.#.#.#.#", "#.........#", "#.#.#.#.#.#", "#....P....#", "###########"],
            _ => ["###########", "#.........#", "#.........#", "#####.#####", "#.........#", "#.........#", "#....P....#", "#.........#", "###########"],
        };
        (int, int)[] ghouls = place == "passage one cell wide" ? [(2, 1), (2, 2), (2, 3)] : [(4, 1), (5, 1), (6, 1), (3, 1)];

        // The ticks at which one after the other came within 4 m of the player; in the passage the last one stands behind two others.
        List<long> Arrivals(Balance balance)
        {
            var world = World(string.Join('\n', rows), balance, ghouls);
            var arrived = new Dictionary<int, long>();
            for (var tick = 0; tick < 12 * Second; tick++)
            {
                world.Tick(PlayerInput.None);
                foreach (var ghoul in world.Ghouls.Where(ghoul => FlatDistance(ghoul.Position, world.Player.Position) < 4f))
                {
                    arrived.TryAdd(ghoul.Id, world.Ticks);
                }
            }

            return [.. arrived.Values.Order()];
        }

        var (off, on) = (Arrivals(Off), Arrivals(On));
        Assert.Equal(ghouls.Length, off.Count);
        Assert.Equal(ghouls.Length, on.Count);
        Assert.All(on.Zip(off), pair => Assert.True(pair.First - pair.Second <= Second, $"arrived {pair.First - pair.Second} ticks later"));
    }

    // ----- How far the others push one aside -----

    // The player stands in the middle; a ghoul at that angle (degrees, from +X to +Z) and distance has noticed it.
    private static readonly Level Hall = LevelParser.Parse(Open(21, 21, 10));
    private static Player NewPlayer() => new(Hall, new Random(1));

    private static Ghoul At(int id, Player player, float degrees, float distance = 6f, bool noticed = true)
    {
        var (sin, cos) = MathF.SinCos(degrees * Rad);
        var ghoul = new Ghoul(id, player.Position + (new Vector3(cos, 0f, sin) * distance));
        if (noticed)
        {
            ghoul.TakeDamage(1, []);
        }

        return ghoul;
    }

    // In degrees, for one at 0 degrees among the others.
    private static float Push(Func<Player, IEnemy[]> others)
    {
        var player = NewPlayer();
        var self = At(5, player, 0f);
        return new Surrounding(Values, Reach, StraightTicks).Push(self, player, [self, .. others(player)]) / Rad;
    }

    [Fact]
    public void Another_at_its_side_pushes_it_to_the_other_one_by_half_of_what_is_missing()
    {
        Assert.Equal(-(Values.Angle - 30f) / 2f, Push(player => [At(1, player, 30f)]), 0.01f);
        Assert.Equal((Values.Angle - 30f) / 2f, Push(player => [At(1, player, -30f)]), 0.01f);
        Assert.Equal(0f, Push(player => [At(1, player, 30f), At(2, player, -30f)]), 0.01f);   // the one in the middle
        Assert.Equal(0f, Push(player => [At(1, player, Values.Angle + 1f)]));
        Assert.Equal(0f, Push(_ => []));
    }

    [Fact]
    public void Right_behind_one_another_they_part_by_their_numbers()
    {
        var behind = Push(player => [At(1, player, 0f, 7f)]);
        var before = Push(player => [At(9, player, 0f, 7f)]);

        Assert.Equal(Values.Angle / 2f, MathF.Abs(behind), 0.1f);
        Assert.Equal(-behind, before, 0.01f);
    }

    [Fact]
    public void Many_want_no_more_room_than_there_is_all_round()
    {
        // Eight: 45 degrees for each.
        float[] places = [45f, 90f, 135f, 180f, 225f, 270f, 315f];

        Assert.Equal(0f, Push(player => [.. places.Select((place, i) => At(i + 10, player, place))]), 0.1f);
    }

    [Fact]
    public void Only_those_who_are_after_the_same_player_on_the_floor_and_near_count()
    {
        Assert.Equal(0f, Push(player => [At(1, player, 30f, noticed: false)]));
        Assert.Equal(0f, Push(player => [At(1, player, 30f, Values.Within + 1f)]));
        Assert.Equal(0f, Push(player =>
        {
            var dead = At(1, player, 30f);
            dead.TakeDamage(dead.Health, []);
            return [dead];
        }));
        Assert.Equal(0f, Push(player =>
        {
            var bat = new Bat(1, player.Position + new Vector3(5f, 2f, 3f), new Random(1));
            bat.TakeDamage(1, []);
            Assert.True(((IEnemy)bat).HasNoticed(player));
            return [bat];
        }));
    }

    // ----- The way of one of them -----

    [Theory]
    [InlineData(1.5f)]
    [InlineData(-1.5f)]
    [InlineData(0.3f)]
    public void It_goes_round_the_way_it_is_pushed_and_comes_nearer_with_every_step(float push)
    {
        var player = NewPlayer();
        var surrounding = new Surrounding(Values, Reach, StraightTicks);
        var position = player.Position + new Vector3(10f, 0f, 0f);
        var before = 10f;
        for (var tick = 0; before > Reach; tick++)
        {
            // As long as it is pushed it goes round, and still there is an end to it.
            Assert.True(tick < 6 * Second, $"still {before:0.0} m away");
            position += Vector3.Normalize(surrounding.Next(position, player, push, _ => true) - position) * (5f * SimulationClock.SecondsPerTick);
            var now = FlatDistance(position, player.Position);
            Assert.True(now < before, $"{before} m, then {now} m");
            before = now;
        }

        var round = MathF.Atan2(position.Z - player.Position.Z, position.X - player.Position.X);
        Assert.Equal(MathF.Sign(push), MathF.Sign(round));
        Assert.True(MathF.Abs(round) > MathF.Abs(push) / 2f, $"went round by {round / Rad:0} degrees");
    }

    [Fact]
    public void A_push_that_jumps_to_and_fro_does_not_make_it_tremble()
    {
        var player = NewPlayer();
        var surrounding = new Surrounding(Values, Reach, StraightTicks);
        var position = player.Position + new Vector3(6f, 0f, 0f);
        var before = 0f;
        for (var tick = 0; tick < 2 * Second; tick++)
        {
            var way = surrounding.Next(position, player, tick % 2 == 0 ? 1.5f : -1.5f, _ => true) - position;
            var angle = MathF.Atan2(way.Z, -way.X) / Rad;
            Assert.True(MathF.Abs(angle - before) < 4.1f, $"{before:0.0}, then {angle:0.0} degrees");
            Assert.InRange(angle, -5f, 5f);
            before = angle;
        }
    }

    [Fact]
    public void Without_room_beside_it_goes_straight_and_does_not_try_again_at_once()
    {
        var player = NewPlayer();
        var surrounding = new Surrounding(Values, Reach, StraightTicks);
        var position = player.Position + new Vector3(6f, 0f, 0f);

        Vector3 Next(bool free) => surrounding.Next(position, player, 1.5f, _ => free);
        for (var tick = 0; tick < 10; tick++)
        {
            Next(true);
        }

        Assert.NotEqual(player.Position, Next(true));
        Assert.Equal(player.Position, Next(false));
        for (var tick = 1; tick < StraightTicks; tick++)
        {
            Assert.Equal(player.Position, Next(true));
        }

        Assert.NotEqual(player.Position, Next(true));
    }

    [Fact]
    public void With_little_room_it_turns_aside_by_half()
    {
        var player = NewPlayer();
        var surrounding = new Surrounding(Values, Reach, StraightTicks);
        var position = player.Position + new Vector3(6f, 0f, 0f);
        var aside = 0f;
        for (var tick = 0; tick < Second; tick++)
        {
            // Free is what lies less than 0.7 m beside the straight way: 45 degrees on a step of a metre.
            var place = surrounding.Next(position, player, 3f, place => MathF.Abs(place.Z - player.Position.Z) < 0.7f);
            Assert.NotEqual(player.Position, place);
            Assert.True(MathF.Abs(place.Z - player.Position.Z) < 0.7f);
            aside = MathF.Max(aside, MathF.Abs(place.Z - player.Position.Z));
        }

        Assert.True(aside > 0.3f);
    }

    // For so many ticks it asks for its next step from the same place, `distance` metres away: how far beside the straight way it ends.
    private static float Aside(Surrounding surrounding, Player player, float distance, float push, int ticks)
    {
        var place = Vector3.Zero;
        for (var tick = 0; tick < ticks; tick++)
        {
            place = surrounding.Next(player.Position + new Vector3(distance, 0f, 0f), player, push, _ => true);
        }

        return place.Z - player.Position.Z;
    }

    [Fact]
    public void The_last_metres_it_comes_straight()
    {
        var player = NewPlayer();
        var surrounding = new Surrounding(Values, Reach, StraightTicks);

        Assert.True(Aside(surrounding, player, Values.Straight + 0.1f, 1.5f, Second / 2) > 0.3f);
        Assert.Equal(0f, Aside(surrounding, player, Values.Straight - 0.1f, 1.5f, Second / 2));
    }

    [Fact]
    public void Who_does_not_get_into_reach_comes_straight_in_the_end_and_has_its_patience_anew_once_it_did()
    {
        // As beside a player who walks: always 3 m away.
        var patience = SimulationClock.SecondsToTicks(Values.Patience);
        var player = NewPlayer();
        var surrounding = new Surrounding(Values, Reach, StraightTicks);

        Assert.True(Aside(surrounding, player, 3f, 1.5f, patience) > 0.3f);
        Assert.Equal(0f, Aside(surrounding, player, 3f, 1.5f, Second / 2));
        Assert.Equal(0f, Aside(surrounding, player, 3f, 1.5f, 5 * Second));
        surrounding.Arrive();
        Assert.True(Aside(surrounding, player, 3f, 1.5f, patience) > 0.3f);
        Assert.Equal(0f, Aside(surrounding, player, 3f, 1.5f, Second / 2));
        Assert.True(Aside(surrounding, player, 6f, 1.5f, 10 * Second) > 0.3f);   // farther away it has all the time
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void Near_by_it_keeps_to_one_side(float side)
    {
        var player = NewPlayer();
        var surrounding = new Surrounding(Values, Reach, StraightTicks);

        Assert.True(side * Aside(surrounding, player, 6f, side * 1.5f, Second / 2) > 0.3f);
        Assert.Equal(0, surrounding.Side);                                                      // far away it may still change
        Assert.True(side * Aside(surrounding, player, 3f, side * 1.5f, 5) > 0.3f);
        Assert.Equal(side, surrounding.Side);
        Assert.Equal(0f, Aside(surrounding, player, 3f, side * -1.5f, Second / 2));             // pushed back: straight on
        Assert.Equal(side, surrounding.Side);
        Assert.True(side * Aside(surrounding, player, 6f, side * -1.5f, Second / 2) < -0.3f);   // lost the player: anew
        Assert.Equal(0, surrounding.Side);
    }

    [Fact]
    public void In_reach_and_far_away_nobody_turns_aside()
    {
        var player = NewPlayer();
        foreach (var distance in new[] { Reach - 0.1f, Values.Within + 0.1f })
        {
            var surrounding = new Surrounding(Values, Reach, StraightTicks);
            for (var tick = 0; tick < Second; tick++)
            {
                Assert.Equal(player.Position, surrounding.Next(player.Position + new Vector3(distance, 0f, 0f), player, 1.5f, _ => true));
            }
        }
    }

    [Fact]
    public void Who_goes_aside_leads_a_player_that_runs()
    {
        static Vector3 Place(float lead)
        {
            var player = NewPlayer();
            var surrounding = new Surrounding(Values with { Lead = lead }, Reach, StraightTicks);
            var place = Vector3.Zero;
            for (var tick = 0; tick < Second; tick++)
            {
                player.Tick(new PlayerInput { Move = new Vector2(0f, 1f) });   // along +Z
                place = surrounding.Next(player.Position + new Vector3(8f, 0f, 0f), player, 1.5f, _ => true) - player.Position;
            }

            Assert.True(player.Velocity.Z > 4f);
            return place;
        }

        Assert.True(Place(0.5f).Z > Place(0f).Z + 0.05f, $"{Place(0.5f)} instead of {Place(0f)}");
    }
}
