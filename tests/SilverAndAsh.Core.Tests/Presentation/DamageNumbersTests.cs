using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The damage numbers (issue #343), read from real ticks: the clips of <see cref="DamageNumberScenes"/> run tick by tick
/// and the numbers are read as the game reads them.
/// </summary>
public class DamageNumbersTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private static PhotoStudio Studio() => new(Templates, Balance.Default);

    // Every number at the tick it appears, with the events of that tick.
    private sealed record Seen(int Tick, DamageNumber Number, IReadOnlyList<GameEvent> Events);

    private static (List<Seen> Numbers, List<GameEvent> Events) Play(string clip)
    {
        var setup = MotionScenes.Find(clip)!.Build(Studio());
        var numbers = new DamageNumbers();
        var seen = new List<Seen>();
        var events = new List<GameEvent>();
        var tick = 0;
        setup.Run(afterTick: () =>
        {
            tick++;
            numbers.Tick(setup.World, setup.World.Events);
            events.AddRange(setup.World.Events);
            seen.AddRange(numbers.Current.Where(number => number.Age == 0).Select(number => new Seen(tick, number, setup.World.Events.ToList())));
        });
        return (seen, events);
    }

    [Fact]
    public void Every_hit_on_the_body_gives_one_plain_number_with_the_damage_of_the_hit()
    {
        var (numbers, events) = Play("damage-numbers-body");

        var hits = events.OfType<GhoulHit>().ToList();
        Assert.Equal(3, hits.Count);
        Assert.All(hits, hit => Assert.False(hit.Critical));
        Assert.Equal(hits.Select(hit => hit.Damage), numbers.Select(seen => seen.Number.Amount));
        Assert.All(numbers, seen => Assert.Equal(DamageNumberKind.Normal, seen.Number.Kind));
    }

    [Theory]
    [InlineData("damage-numbers-head")]
    [InlineData("damage-numbers-crit")]
    public void A_head_hit_gives_a_critical_number(string clip)
    {
        var (numbers, events) = Play(clip);

        Assert.Equal(2, events.OfType<GhoulHit>().Count(hit => hit.Critical));
        Assert.Equal(2, numbers.Count);
        Assert.All(numbers, seen => Assert.Equal(DamageNumberKind.Critical, seen.Number.Kind));
    }

    [Fact]
    public void Hunters_eye_raises_the_critical_number()
    {
        Assert.True(Play("damage-numbers-crit").Numbers[0].Number.Amount > Play("damage-numbers-head").Numbers[0].Number.Amount);
    }

    [Fact]
    public void All_pellets_of_a_blunderbuss_shot_on_one_enemy_are_one_number()
    {
        var (numbers, events) = Play("damage-numbers-blunderbuss");

        Assert.Equal(2, numbers.Count);
        foreach (var seen in numbers)
        {
            var pellets = seen.Events.OfType<GhoulHit>().ToList();
            Assert.True(pellets.Count > 1, $"only {pellets.Count} pellet hit");
            Assert.Equal(pellets.Sum(hit => hit.Damage), seen.Number.Amount);
        }

        Assert.Equal(events.OfType<GhoulHit>().Sum(hit => hit.Damage), numbers.Sum(seen => seen.Number.Amount));
    }

    [Fact]
    public void One_pellet_in_the_head_makes_the_number_of_the_shot_critical()
    {
        var (numbers, _) = Play("damage-numbers-blunderbuss");

        var mixed = numbers[1];
        var pellets = mixed.Events.OfType<GhoulHit>().ToList();
        Assert.Contains(pellets, hit => hit.Critical);
        Assert.Contains(pellets, hit => !hit.Critical);
        Assert.Equal(DamageNumberKind.Critical, mixed.Number.Kind);
    }

    [Fact]
    public void Burning_comes_in_bundles_and_loses_nothing()
    {
        var (numbers, events) = Play("damage-numbers-burn");

        var pulses = events.OfType<GhoulHit>().Where(hit => hit.Kind == DamageKind.Burn).ToList();
        var burns = numbers.Where(seen => seen.Number.Kind == DamageNumberKind.Burn).ToList();
        Assert.True(burns.Count < pulses.Count, $"{burns.Count} numbers for {pulses.Count} pulses");
        Assert.InRange(burns.Count, 3, 5);
        Assert.Equal(pulses.Sum(hit => hit.Damage), burns.Sum(seen => seen.Number.Amount));
        // The shot during the fire is a number of its own.
        Assert.Single(numbers, seen => seen.Number.Kind == DamageNumberKind.Normal);
        Assert.All(burns.Zip(burns.Skip(1)), pair => Assert.True(pair.Second.Tick - pair.First.Tick >= DamageNumbers.BurnWindowTicks - 1));
    }

    [Fact]
    public void Gorm_gets_numbers_for_body_and_head()
    {
        var (numbers, events) = Play("damage-numbers-gorm");

        var hits = events.OfType<GormHit>().ToList();
        Assert.Equal(hits.Select(hit => hit.Damage), numbers.Select(seen => seen.Number.Amount));
        Assert.Equal(hits.Select(hit => hit.Critical), numbers.Select(seen => seen.Number.Kind == DamageNumberKind.Critical));
        Assert.Contains(hits, hit => hit.Critical);
        // Two shots at the body, then two at the head.
        Assert.Equal([false, false, true, true], hits.Select(hit => hit.Critical));
        Assert.All(numbers, seen => Assert.False(EnemyLifeBarLayout.ShowsBar(seen.Number.Class!.Value, true)));
    }

    [Fact]
    public void The_number_of_the_killing_blow_stands_where_the_enemy_was()
    {
        var setup = MotionScenes.Find("damage-numbers-body")!.Build(Studio());
        var world = setup.World;
        var numbers = new DamageNumbers();
        numbers.Tick(world, []);
        var ghoul = world.Ghouls[0];
        var events = new List<GameEvent>();
        ghoul.TakeDamage(ghoul.Health, events);

        numbers.Tick(world, events);

        var number = Assert.Single(numbers.Current);
        Assert.Equal(ghoul.ShownPosition.X, number.Anchor.X, 0.001f);
        var headTop = ghoul.ShotBodies.Max(body => body.Position.Y + body.Height);
        Assert.Equal(headTop + EnemyLifeBarLayout.HeadClearance, number.Anchor.Y, 0.001f);
    }

    // A hall with a ghoul, a bat and a crypt warden, the player before them.
    private static GameWorld Hall()
    {
        var level = LevelParser.Parse(string.Join('\n', Enumerable.Range(0, 9).Select(row => row == 1 ? "...P..." : ".......")))
            .WithEnemies([(1, 5)], [(3, 5)], null, [(5, 5)]);
        return new GameWorld(level, 0, Balance.Default);
    }

    [Fact]
    public void A_bat_and_a_crypt_warden_get_numbers_too()
    {
        var world = Hall();
        var numbers = new DamageNumbers();
        var events = new List<GameEvent>();
        var bat = world.Bats[0];
        var warden = world.CryptWardens[0];
        var batDamage = bat.TakeDamage(Balance.Default.Pistol.Damage, events);
        var wardenDamage = warden.TakeDamage(Balance.Default.Pistol.Damage, events);

        numbers.Tick(world, events);

        Assert.Equal(batDamage, Assert.Single(numbers.Current, number => number.EnemyId == bat.Id).Amount);
        Assert.Equal(wardenDamage, Assert.Single(numbers.Current, number => number.EnemyId == warden.Id).Amount);
    }

    [Fact]
    public void The_open_burn_bundle_shows_at_once_when_the_enemy_dies()
    {
        var world = Hall();
        var numbers = new DamageNumbers();
        var ghoul = world.Ghouls[0];
        var flame = Balance.Default.StatusEffects.CleansingFlame;
        var pulse = (int)(flame.DamagePerSecond * flame.TickSeconds);
        var burning = new List<GameEvent>();
        ghoul.TakeDamage(pulse, burning, kind: DamageKind.Burn);
        numbers.Tick(world, burning);
        Assert.Empty(numbers.Current);

        var killing = new List<GameEvent>();
        ghoul.TakeDamage(ghoul.Health, killing);
        numbers.Tick(world, killing);

        Assert.Equal(pulse, Assert.Single(numbers.Current, number => number.Kind == DamageNumberKind.Burn).Amount);
    }

    [Fact]
    public void No_more_than_the_most_numbers_are_up_and_the_oldest_goes_first()
    {
        var world = Hall();
        var numbers = new DamageNumbers();
        var warden = world.CryptWardens[0];

        // One number each tick, all within their lifetime: one more than may be up.
        const int hits = DamageNumbers.MaxNumbers + 1;
        for (var hit = 0; hit < hits; hit++)
        {
            var events = new List<GameEvent>();
            warden.TakeDamage(1, events);
            numbers.Tick(world, events);
        }

        Assert.True(hits <= DamageNumbers.LifeTicks && !warden.IsDead);
        Assert.Equal(DamageNumbers.MaxNumbers, numbers.Current.Count);
        // The oldest went: what is left came in the last ticks.
        Assert.Equal(DamageNumbers.MaxNumbers - 1, numbers.Current.Max(number => number.Age));
    }

    [Fact]
    public void No_number_shows_behind_a_wall_or_behind_the_camera()
    {
        var level = LevelParser.Parse(".......\n...P...\n#######\n.......\n.......\n.......")
            .WithEnemies([(3, 3)], [], null, []);
        var world = new GameWorld(level, 0, Balance.Default);
        var numbers = new DamageNumbers();
        var events = new List<GameEvent>();
        world.Ghouls[0].TakeDamage(Balance.Default.Pistol.Damage, events);
        numbers.Tick(world, events);
        var anchor = Assert.Single(numbers.Current).Anchor;
        var near = anchor + new Vector3(0f, 0f, 3f);
        var towards = Vector3.Normalize(anchor - near);

        Assert.Single(numbers.Visible(world, near, towards));
        Assert.Empty(numbers.Visible(world, near, -towards));
        var beyondTheWall = world.Player.EyePosition;
        Assert.Empty(numbers.Visible(world, beyondTheWall, Vector3.Normalize(anchor - beyondTheWall)));
    }

    [Fact]
    public void Reading_the_numbers_leaves_a_run_exactly_as_without_them()
    {
        foreach (var clip in DamageNumberScenes.Clips())
        {
            var watched = clip.Build(Studio());
            var plain = clip.Build(Studio());
            var numbers = new DamageNumbers();
            var with = new List<string>();
            var without = new List<string>();
            watched.Run(afterTick: () =>
            {
                numbers.Tick(watched.World, watched.World.Events);
                numbers.Visible(watched.World, watched.World.Player.EyePosition, Vector3.UnitZ);
                with.Add(StateOf(watched.World));
            });
            plain.Run(afterTick: () => without.Add(StateOf(plain.World)));

            Assert.Equal(without, with);
        }
    }

    private static string StateOf(GameWorld world) => string.Join(
        '|',
        world.Events.Select(gameEvent => gameEvent.ToString())
            .Concat(world.Ghouls.Select(ghoul => $"{ghoul.Health} {ghoul.Position}"))
            .Append($"{world.Ticks} {world.Player.Position} {world.Player.Health} {world.Gorm?.Health}"));

    [Fact]
    public void The_setting_never_reaches_the_input_of_a_tick()
    {
        var input = PlayerInput.None with { Shoot = true, Move = Vector2.UnitY };

        Assert.Equal(new GameSettings().Applied(input), new GameSettings { DamageNumbers = true }.Applied(input));
    }

    [Fact]
    public void A_number_rises_fades_and_goes()
    {
        var setup = MotionScenes.Find("damage-numbers-body")!.Build(Studio());
        var numbers = new DamageNumbers();
        var ghoul = setup.World.Ghouls[0];
        var events = new List<GameEvent>();
        ghoul.TakeDamage(10, events);
        numbers.Tick(setup.World, events);
        var first = Assert.Single(numbers.Current);
        Assert.Equal(0, first.RisePx);
        Assert.Equal(1f, first.Opacity);
        Assert.Equal(3, first.Scale);   // fresh: one size larger

        for (var tick = 1; tick < DamageNumbers.LifeTicks; tick++)
        {
            numbers.Tick(setup.World, []);
        }

        var last = Assert.Single(numbers.Current);
        Assert.Equal(DamageNumbers.RiseTotalPx, last.RisePx);
        Assert.InRange(last.Opacity, 0.01f, 0.3f);
        Assert.Equal(2, last.Scale);
        numbers.Tick(setup.World, []);
        Assert.Empty(numbers.Current);
    }

    [Fact]
    public void Two_numbers_on_one_enemy_stand_side_by_side()
    {
        var setup = MotionScenes.Find("damage-numbers-body")!.Build(Studio());
        var numbers = new DamageNumbers();
        var events = new List<GameEvent>();
        setup.World.Ghouls[0].TakeDamage(10, events);
        numbers.Tick(setup.World, events);
        numbers.Tick(setup.World, events);
        numbers.Tick(setup.World, events);

        Assert.Equal(3, numbers.Current.Select(number => number.SidePx).Distinct().Count());
    }

    [Fact]
    public void A_critical_number_is_one_size_larger_and_no_colour_is_red()
    {
        Assert.Equal(3, DamageNumbers.ScaleOf(DamageNumberKind.Critical, DamageNumbers.PopTicks));
        Assert.Equal(2, DamageNumbers.ScaleOf(DamageNumberKind.Normal, DamageNumbers.PopTicks));
        var colours = Enum.GetValues<DamageNumberKind>().Select(DamageNumbers.ColourOf).ToList();
        Assert.Equal(3, colours.Distinct().Count());
        Assert.All(colours, colour => Assert.True(colour.G * 2 > colour.R, $"{colour} is red"));
    }

    [Fact]
    public void The_number_stands_above_the_health_bar_if_there_is_one()
    {
        var bar = new EnemyLifeBar(1, EnemyClass.Elite, 1f, default, 5f);

        Assert.Equal(bar.TopLiftPx + 1, DamageNumbers.LiftPx(EnemyClass.Elite, 5f, barsOn: true));
        Assert.Equal(EnemyLifeBarLayout.GapAboveHeadPx, DamageNumbers.LiftPx(EnemyClass.Elite, 5f, barsOn: false));
        Assert.Equal(EnemyLifeBarLayout.GapAboveHeadPx, DamageNumbers.LiftPx(null, 5f, barsOn: true));
    }
}
