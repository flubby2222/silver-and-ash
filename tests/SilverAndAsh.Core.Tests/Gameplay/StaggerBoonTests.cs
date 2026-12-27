using System.Globalization;
using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #1595, the stagger boon: every choice adds a fixed share to the chance that a melee blow staggers, on top of its
/// charge, at most 100 %. The time of grace and the counter stay as they are. The tests choose the boon through the input
/// of the tick and charge and swing like a player; the values are those of <see cref="Balance.Default"/>.
/// </summary>
public class StaggerBoonTests
{
    private static readonly int Second = SimulationClock.TicksPerSecond;
    private static readonly PlayerInput Melee = PlayerInput.None with { Melee = true };
    private static readonly float PerBoon = Balance.Default.Boons.Stagger;

    /// <summary>
    /// Every level up offers the whole pool, everybody survives everything and the enemy stands where it is put: the ghoul
    /// does not come on and a push does not move it, Gorm only walks up and never attacks.
    /// </summary>
    private static readonly Balance Still = Tough with
    {
        Boons = Balance.Default.Boons with { Offered = Enum.GetValues<Boon>().Length },
        Ghoul = Tough.Ghoul with { Speed = 0f, KnockbackFactor = 0f, MaxHealth = 1_000_000 },
        Gorm = Tough.Gorm with { MaxHealth = 1_000_000, NearRange = 0f, FarRange = 0f, ChargeRange = 0f, StopDistance = 1.5f },
    };

    private static int Ticks(float seconds) => SimulationClock.SecondsToTicks(seconds);

    private static Balance Strength(float perBoon) => Still with { Boons = Still.Boons with { Stagger = perBoon } };

    /// <summary>A world with one ghoul a cell ahead of the player, who has chosen the boon <paramref name="boons"/> times.</summary>
    private static (GameWorld World, IEnemy Enemy) Arena(int boons, Balance? balance = null, int seed = 1)
    {
        var world = new GameWorld(LevelParser.Parse("P\nG\n."), seed, balance ?? Still);
        Take(world, boons);
        return (world, world.Enemies.Single());
    }

    private static void Take(GameWorld world, int boons)
    {
        for (var i = 0; i < boons; i++)
        {
            world.Player.AddExperience(world.Player.ExperienceToNextLevel - world.Player.Experience, []);
            world.Tick(PlayerInput.None with { ChooseBoon = Boon.Stagger });
        }

        Assert.Equal(boons, world.Player.BoonCount(Boon.Stagger));
    }

    private static List<GameEvent> Aimed(GameWorld world, IEnemy enemy, PlayerInput input)
    {
        PhotoStudio.Face(world.Player, enemy.Body.Position + new Vector3(0f, enemy.Body.Height / 2f, 0f));
        world.Tick(input);
        return [.. world.Events];
    }

    /// <summary>Holds the button for <paramref name="hold"/> ticks and lets go; the events of the tick of the blow.</summary>
    private static List<GameEvent> Blow(GameWorld world, IEnemy enemy, int hold = 1)
    {
        for (var tick = 0; tick < hold; tick++)
        {
            Aimed(world, enemy, Melee);
        }

        var events = Aimed(world, enemy, PlayerInput.None);
        Assert.Contains(events, e => e is TargetHitBy hit && hit.TargetId == enemy.Id);
        return events;
    }

    // ---- The chance --------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(0f, 0, 0f, 0)]
    [InlineData(0f, 1, 0f, 1)]
    [InlineData(0f, 3, 0f, 3)]
    [InlineData(0f, 10, 0f, 10)]
    [InlineData(0.5f, 3, 0.5f, 3)]
    [InlineData(1f, 0, 1f, 0)]
    [InlineData(1f, 1, 1f, 0)]
    [InlineData(1f, 3, 1f, 0)]
    [InlineData(1f, 10, 1f, 0)]
    public void Every_boon_adds_its_share_to_the_charge(float charge, int boons, float fromCharge, int sharesOnTop)
    {
        var (world, _) = Arena(boons);

        Assert.Equal(fromCharge + (sharesOnTop * PerBoon), world.Player.StaggerChance(charge), 0.00001f);
    }

    [Fact]
    public void Ten_boons_leave_a_light_blow_far_from_certain()
    {
        // The human's judgment on the first strength (issue #1595): after ten pickups not everything may stagger.
        var (world, _) = Arena(10);

        Assert.InRange(world.Player.StaggerChance(0f), PerBoon, 0.5f);
        Assert.Equal(1f, world.Player.StaggerChance(1f));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.9f)]
    public void The_chance_never_goes_beyond_certain(float charge)
    {
        var (world, _) = Arena(3, Strength(0.4f));

        Assert.Equal(1f, world.Player.StaggerChance(charge));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(10)]
    public void A_light_blow_staggers_as_often_as_the_boons_say(int boons)
    {
        // The roll of the first blow of a run is the first number of its stagger stream: no luck in the test.
        var staggered = 0;
        const int Runs = 200;
        for (var seed = 0; seed < Runs; seed++)
        {
            var roll = SeedStreams.Start(SeedStream.Stagger, seed).NextDouble();
            var (world, ghoul) = Arena(boons, seed: seed);

            var events = Blow(world, ghoul);

            Assert.Equal(0f, events.OfType<MeleeSwung>().Single().Charge);
            var stands = events.Any(e => e is EnemyStaggered);
            Assert.Equal(roll < boons * PerBoon, stands);
            Assert.Equal(stands, ghoul.Stagger.IsActive);
            staggered += stands ? 1 : 0;
        }

        // Some of the blows and not all of them - none at all without the boon.
        Assert.Equal(boons > 0, staggered > 0);
        Assert.True(staggered < Runs);
    }

    [Theory]
    [InlineData(0f, false)]
    [InlineData(1f, true)]
    public void The_strength_is_a_value_of_the_balance(float perBoon, bool staggers)
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var (world, ghoul) = Arena(1, Strength(perBoon), seed);

            Assert.Equal(staggers, Blow(world, ghoul).Any(e => e is EnemyStaggered));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(10)]
    public void A_full_blow_staggers_whatever_the_boons(int boons)
    {
        var hold = Ticks(Balance.Default.Blade.ChargeTime) + 1;
        for (var seed = 0; seed < 20; seed++)
        {
            var (world, ghoul) = Arena(boons, seed: seed);

            var events = Blow(world, ghoul, hold);

            Assert.Equal(1f, events.OfType<MeleeSwung>().Single().Charge);
            Assert.Contains(events, e => e is EnemyStaggered);
        }
    }

    [Fact]
    public void Shots_stagger_nothing_with_the_boon()
    {
        var (world, ghoul) = Arena(1, Strength(1f));

        var events = Aimed(world, ghoul, PlayerInput.None with { Shoot = true });

        Assert.Contains(events, e => e is TargetHitBy);
        Assert.DoesNotContain(events, e => e is EnemyStaggered);
        Assert.False(ghoul.Stagger.IsActive);
    }

    // ---- The time of grace --------------------------------------------------------------------------------------------

    /// <summary>
    /// Light blows without a break, as fast as the weapon allows, for <paramref name="ticks"/> ticks. The ticks in which a
    /// stagger began, and the longest time the enemy stood without a break.
    /// </summary>
    private static (List<int> Began, int Longest) Flurry(GameWorld world, IEnemy enemy, int ticks)
    {
        List<int> began = [];
        var (stretch, longest) = (0, 0);
        for (var tick = 0; tick < ticks; tick++)
        {
            var press = !world.Player.MeleeCharge.IsCharging && world.Player.MeleeCooldown.IsReady;
            if (Aimed(world, enemy, press ? Melee : PlayerInput.None).Any(e => e is EnemyStaggered))
            {
                began.Add(tick);
            }

            stretch = enemy.Stagger.IsActive ? stretch + 1 : 0;
            longest = Math.Max(longest, stretch);
        }

        return (began, longest);
    }

    private static void AssertGraceHolds((List<int> Began, int Longest) flurry, StaggerStep step)
    {
        Assert.True(flurry.Began.Count > 2, $"Only {flurry.Began.Count} staggers: the case would prove nothing.");
        // The world counts the first tick off in the very tick of the blow.
        Assert.Equal(Ticks(step.Seconds) - 1, flurry.Longest);
        Assert.All(
            flurry.Began.Zip(flurry.Began.Skip(1), (first, next) => next - first),
            apart => Assert.True(apart >= Ticks(step.Seconds) + Ticks(step.GraceSeconds), $"Staggered again after {apart} ticks."));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(3, false)]
    [InlineData(1, true)]
    public void The_time_of_grace_stays_between_two_staggers(int boons, bool certain)
    {
        var (world, ghoul) = Arena(boons, certain ? Strength(1f) : Still);

        // Long enough for some staggers even at the small chance of a single boon.
        AssertGraceHolds(Flurry(world, ghoul, 180 * Second), Balance.Default.Stagger.Light);
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(1, true)]
    public void Gorm_keeps_his_longer_time_of_grace(int boons, bool certain)
    {
        var world = GormHallWorld(seed: 1, balance: certain ? Strength(1f) : Still);
        EnterGormHall(world);
        Take(world, boons);
        var gorm = world.Gorm!;
        Assert.True(RunUntil(world, PlayerInput.None, 30 * Second, _ => Vector3.Distance(gorm.Body.Position, world.Player.Position) < 1.7f));

        AssertGraceHolds(Flurry(world, gorm, 60 * Second), Balance.Default.Stagger.Boss);
    }

    // ---- The counter is not touched -----------------------------------------------------------------------------------

    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    public void The_boon_never_turns_a_weak_blow_into_a_counter(int hold)
    {
        // Sure to stagger through the boon, in the counter's window, below its charge: the announced blow still comes.
        var balance = Strength(1f) with { Ghoul = Tough.Ghoul with { MaxHealth = 1_000_000 } };
        var (world, enemy) = Arena(1, balance);
        var ghoul = (Ghoul)enemy;
        var waited = 0;
        while (!ghoul.CounterWindow.IsOpen)
        {
            Aimed(world, ghoul, PlayerInput.None);
            Assert.True(++waited < 30 * Second, "The window never opened.");
        }

        var events = Blow(world, ghoul, hold);

        Assert.InRange(events.OfType<MeleeSwung>().Single().Charge, 0f, Balance.Default.Counter.MinCharge - 0.01f);
        Assert.Contains(events, e => e is EnemyStaggered);
        Assert.DoesNotContain(events, e => e is EnemyCountered);
        Assert.True(ghoul.IsAnnouncingBlow);
        Assert.True(RunUntil(world, PlayerInput.None, Second, w => w.Events.Any(e => e is GhoulStruck)), "The announced blow never came.");
    }

    // ---- What the player sees -----------------------------------------------------------------------------------------

    private static string Share(int boons) => string.Create(CultureInfo.InvariantCulture, $"+{PerBoon * boons * 100f:0.#} %");

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void The_level_up_window_shows_the_card_and_what_it_changes(int boons)
    {
        var (world, _) = Arena(boons);
        world.Player.AddExperience(world.Player.ExperienceToNextLevel - world.Player.Experience, []);

        var content = LevelUpContent.Of(world, world.Player);

        var index = content.Cards.Select(card => card.Boon).ToList().IndexOf(Boon.Stagger);
        var card = content.Cards[index];
        Assert.Equal("IMPACT", card.Name);
        Assert.Equal($"{Share(1)} STAGGER CHANCE", card.Effect);
        Assert.Equal(LevelUpIcon.Burst, card.Icon);
        Assert.Equal(new LevelUpRow("Stagger chance", Share(boons), null), Row(content.Plain));
        Assert.Equal(new LevelUpRow("Stagger chance", Share(boons), Share(boons + 1)), Row(content.Previews[index]));
        Assert.All(
            content.Previews.Where((_, i) => i != index),
            preview => Assert.Null(Row(preview).After));

        static LevelUpRow Row(LevelUpValues values) => values.Rows.Single(row => row.Label == "Stagger chance");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void The_map_page_shows_the_boon_with_what_it_gives_together(int boons)
    {
        var (world, _) = Arena(boons);

        var chosen = CharacterSheet.Boons(world.Player, world.Balance.Boons);

        Assert.Equal(new SheetLine($"IMPACT x{boons}", $"{Share(boons)} stagger chance"), Assert.Single(chosen));
    }
}
