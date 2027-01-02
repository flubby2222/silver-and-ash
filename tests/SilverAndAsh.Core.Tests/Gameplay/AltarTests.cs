using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #513, the Ash Altar and the skill slot: the offer, the choice for one skill point, the window and the wait of the
/// skill - driven through <see cref="GameWorld.Tick"/>. The altar room does not exist yet, so the tests open the window
/// the way the altar will (<see cref="GameWorld.OpenAltar"/>).
/// </summary>
public class AltarTests
{
    private static readonly int CooldownTicks = SimulationClock.SecondsToTicks(Balance.Default.Skills.AshNova.Cooldown);
    private static readonly PlayerInput Choose = PlayerInput.None with { ChooseSkill = SkillKind.AshNova };
    private static readonly PlayerInput Use = PlayerInput.None with { UseSkill = true };
    private static readonly string Hall = string.Join('\n', "P.....", "......", "......", "......");

    // Five skills as if five were built: only the first is real, the others stand in.
    private static readonly SkillKind[] Five = [SkillKind.AshNova, (SkillKind)1, (SkillKind)2, (SkillKind)3, (SkillKind)4];

    private static GameWorld World(string? map = null, int seed = 1, Balance? balance = null) =>
        new(LevelParser.Parse(map ?? Hall), seed, balance ?? Balance.Default);

    /// <summary>Levels <paramref name="player"/> up the real way until they have <paramref name="points"/> skill points.</summary>
    private static void GivePoints(Player player, int points)
    {
        var events = new List<GameEvent>();
        while (player.SkillPoints < points)
        {
            player.AddExperience(player.ExperienceToNextLevel, events);
        }
    }

    private static GameWorld Learned(GameWorld world)
    {
        GivePoints(world.Player, 1);
        world.OpenAltar(world.Player);
        world.Tick(Choose);
        Assert.Equal(SkillKind.AshNova, world.Player.Skill);
        return world;
    }

    private static List<GameEvent> Step(GameWorld world, PlayerInput input)
    {
        world.Tick(input);
        return [.. world.Events];
    }

    [Fact]
    public void Nothing_in_the_game_opens_the_altar_yet()
    {
        var world = World();
        GivePoints(world.Player, 1);

        var events = Step(world, PlayerInput.None with { Interact = true })
            .Concat(Step(world, Choose))
            .Concat(Step(world, Use))
            .ToList();

        Assert.False(world.Player.IsAtAltar);
        Assert.Null(world.Player.Skill);
        Assert.Equal(1, world.Player.SkillPoints);
        Assert.DoesNotContain(events, e => e is AltarChoice or SkillUsed);
    }

    [Fact]
    public void The_choice_costs_one_point_closes_the_window_and_is_reported_once()
    {
        var world = World();
        var player = world.Player;
        GivePoints(player, 1);
        world.OpenAltar(player);
        Assert.Equal([SkillKind.AshNova], player.SkillOffer);

        var events = Step(world, Choose);

        var choice = Assert.Single(events.OfType<AltarChoice>());
        Assert.Equal((player.Id, SkillKind.AshNova), (choice.PlayerId, choice.Skill));
        Assert.Equal(player.EyePosition, choice.Place);
        Assert.Equal(SkillKind.AshNova, player.Skill);
        Assert.Equal(0, player.SkillPoints);
        Assert.False(player.IsAtAltar);
        Assert.Empty(player.SkillOffer);
        Assert.Equal("Ash Nova", Skills.NameOf(SkillKind.AshNova));
    }

    [Fact]
    public void Without_a_point_the_offer_shows_but_the_choice_does_nothing()
    {
        var world = World();
        var player = world.Player;
        world.OpenAltar(player);

        var events = Step(world, Choose);

        Assert.Equal([SkillKind.AshNova], player.SkillOffer);
        Assert.Null(player.Skill);
        Assert.True(player.IsAtAltar);
        Assert.Equal(0, player.SkillPoints);
        Assert.DoesNotContain(events, e => e is AltarChoice);
    }

    [Fact]
    public void A_choice_without_an_open_window_does_nothing()
    {
        var world = World();
        var player = world.Player;
        GivePoints(player, 1);
        world.OpenAltar(player);
        Step(world, PlayerInput.None with { Move = new Vector2(0f, 1f) });   // walks away: the offer stays, the window goes

        var events = Step(world, Choose);

        Assert.Null(player.Skill);
        Assert.Equal(1, player.SkillPoints);
        Assert.DoesNotContain(events, e => e is AltarChoice);
    }

    [Fact]
    public void A_skill_that_is_not_on_offer_cannot_be_chosen()
    {
        var world = World();
        var player = world.Player;
        GivePoints(player, 1);
        world.OpenAltar(player);

        var events = Step(world, PlayerInput.None with { ChooseSkill = (SkillKind)99 });

        Assert.Null(player.Skill);
        Assert.Equal(1, player.SkillPoints);
        Assert.True(player.IsAtAltar);
        Assert.DoesNotContain(events, e => e is AltarChoice);
    }

    [Fact]
    public void Who_has_a_skill_is_offered_none_and_pays_nothing_more()
    {
        var world = Learned(World());
        var player = world.Player;
        GivePoints(player, 1);

        world.OpenAltar(player);
        var events = Step(world, Choose);

        Assert.True(player.IsAtAltar);   // the altar does not wear out: the window opens again
        Assert.Empty(player.SkillOffer);
        Assert.Equal(1, player.SkillPoints);
        Assert.DoesNotContain(events, e => e is AltarChoice);
    }

    [Fact]
    public void The_altar_does_nothing_for_the_dead_and_their_skill_stays_silent()
    {
        var world = Learned(World());
        var player = world.Player;
        player.TakeDamage(player.MaxHealth, []);

        world.OpenAltar(player);
        var events = Step(world, Use);

        Assert.True(player.IsDead);
        Assert.False(player.IsAtAltar);
        Assert.DoesNotContain(events, e => e is SkillUsed);
    }

    [Fact]
    public void Death_closes_the_window()
    {
        var world = World();
        var player = world.Player;
        GivePoints(player, 1);
        world.OpenAltar(player);

        player.TakeDamage(player.MaxHealth, []);
        var events = Step(world, Choose);

        Assert.False(player.IsAtAltar);
        Assert.Null(player.Skill);
        Assert.DoesNotContain(events, e => e is AltarChoice);
    }

    [Theory]
    [InlineData("walk")]
    [InlineData("jump")]
    [InlineData("dash")]
    public void Moving_closes_the_window(string how)
    {
        var world = World();
        world.OpenAltar(world.Player);

        world.Tick(how switch
        {
            "walk" => PlayerInput.None with { Move = new Vector2(1f, 0f) },
            "jump" => PlayerInput.None with { Jump = true },
            _ => PlayerInput.None with { Dash = true },
        });

        Assert.False(world.Player.IsAtAltar);
    }

    [Fact]
    public void Standing_and_looking_around_keeps_the_window_open()
    {
        var world = World();
        world.OpenAltar(world.Player);

        RunTicks(world, PlayerInput.None with { Look = new Vector2(3f, 1f) }, SimulationClock.TicksPerSecond);

        Assert.True(world.Player.IsAtAltar);
    }

    [Fact]
    public void Whoever_is_moved_without_a_key_has_left_the_altar()
    {
        var world = World();
        var player = world.Player;
        world.OpenAltar(player);

        player.TeleportTo(player.Position + new Vector3(0f, 0f, 2f));
        world.Tick(PlayerInput.None);

        Assert.False(player.IsAtAltar);
    }

    [Fact]
    public void The_world_goes_on_and_the_first_hit_closes_the_window()
    {
        var world = World("P\n.\n.\nG");
        var ghoul = world.Ghouls[0];
        var start = ghoul.Position;
        world.OpenAltar(world.Player);

        var hit = false;
        for (var tick = 0; tick < 10 * SimulationClock.TicksPerSecond && !hit; tick++)
        {
            Assert.True(world.Player.IsAtAltar, "The window closed before any hit.");
            hit = Step(world, PlayerInput.None).Any(e => e is PlayerHit);
        }

        Assert.True(hit, "The ghoul never struck - the test would prove nothing.");
        Assert.NotEqual(start, ghoul.Position);
        Assert.False(world.Player.IsAtAltar);
    }

    [Fact]
    public void The_offer_stays_the_same_however_often_the_window_opens_again()
    {
        var world = World(balance: Balance.Default with { Skills = Balance.Default.Skills with { Offered = 1 } });
        world.SkillPool = Five;
        world.OpenAltar(world.Player);
        var first = world.Player.SkillOffer.ToList();

        for (var again = 0; again < 20; again++)
        {
            world.Tick(PlayerInput.None with { Move = new Vector2(0f, 1f) });
            Assert.False(world.Player.IsAtAltar);
            world.OpenAltar(world.Player);
            Assert.Equal(first, world.Player.SkillOffer);
        }
    }

    [Fact]
    public void Of_more_skills_than_the_window_holds_three_different_ones_are_offered()
    {
        var world = World();
        world.SkillPool = Five;

        world.OpenAltar(world.Player);

        Assert.Equal(Balance.Default.Skills.Offered, world.Player.SkillOffer.Count);
        Assert.Equal(world.Player.SkillOffer.Count, world.Player.SkillOffer.Distinct().Count());
        Assert.All(world.Player.SkillOffer, kind => Assert.Contains(kind, Five));
    }

    [Fact]
    public void The_offer_comes_from_the_seed_of_the_run_and_of_the_player()
    {
        static string Offer(int seed, int id)
        {
            var world = World(seed: seed);
            world.SkillPool = Five;
            var player = new Player(LevelParser.Parse("P"), new Random(0)) { Id = id };
            world.OpenAltar(player);
            return string.Join(',', player.SkillOffer);
        }

        var seeds = Enumerable.Range(1, 8).ToList();
        Assert.All(seeds, seed => Assert.Equal(Offer(seed, 1), Offer(seed, 1)));
        Assert.True(seeds.Select(seed => Offer(seed, 1)).Distinct().Count() > 1, "Every run offers the same.");
        Assert.True(seeds.Any(seed => Offer(seed, 1) != Offer(seed, 2)), "Every player is offered the same.");
    }

    [Fact]
    public void Every_player_keeps_their_own_points_offer_skill_and_window()
    {
        var world = World();
        var first = world.Player;
        var second = new Player(LevelParser.Parse("P"), new Random(0)) { Id = first.Id + 1 };
        GivePoints(first, 1);
        world.OpenAltar(first);

        Assert.False(second.IsAtAltar);
        Assert.Empty(second.SkillOffer);
        world.Tick(Choose);

        Assert.Equal((SkillKind.AshNova, 0), (first.Skill, first.SkillPoints));
        Assert.Null(second.Skill);
    }

    [Fact]
    public void The_skill_button_without_a_skill_does_nothing()
    {
        var world = World();

        var events = Step(world, Use);

        Assert.DoesNotContain(events, e => e is SkillUsed);
        Assert.Equal(0f, world.Player.SkillCooldownSeconds);
    }

    [Fact]
    public void The_skill_waits_exactly_its_cooldown()
    {
        var world = Learned(World());
        var player = world.Player;

        var first = Step(world, Use);
        var used = Assert.Single(first.OfType<SkillUsed>());
        Assert.Equal((player.Id, SkillKind.AshNova), (used.PlayerId, used.Skill));
        Assert.Equal(player.Position, used.Place);
        Assert.Equal(1f, player.SkillCooldownFraction);
        Assert.Equal(Balance.Default.Skills.AshNova.Cooldown, player.SkillCooldownSeconds, 0.001f);

        // The button every tick: silent until the tick the wait is over, and in that tick it goes off again.
        for (var tick = 1; tick < CooldownTicks; tick++)
        {
            Assert.DoesNotContain(Step(world, Use), e => e is SkillUsed);
        }

        Assert.Single(Step(world, Use).OfType<SkillUsed>());
    }

    [Fact]
    public void A_new_run_begins_without_the_skill()
    {
        var world = Learned(World());

        var restarted = world.Restarted();

        Assert.Null(restarted.Player.Skill);
        Assert.Empty(restarted.Player.SkillOffer);
    }
}
