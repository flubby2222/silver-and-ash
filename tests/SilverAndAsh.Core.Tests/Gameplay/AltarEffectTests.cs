using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Gameplay;

/// <summary>
/// Issue #514, the second point at the Ash Altar: the offer of status effects for the skill and the choice, driven through
/// <see cref="GameWorld.Tick"/> with <see cref="Balance.Default"/>. What the effect then does: <see cref="SkillEffectTests"/>.
/// </summary>
public class AltarEffectTests
{
    private static readonly PlayerInput LearnNova = PlayerInput.None with { ChooseSkill = SkillKind.AshNova };
    private static readonly PlayerInput WalkAway = PlayerInput.None with { Move = new Vector2(0f, 1f) };
    private static readonly string Hall = string.Join('\n', "P.....", "......", "......", "......");

    private static PlayerInput Choose(StatusKind effect) => PlayerInput.None with { ChooseEffect = effect };

    private static void GivePoints(Player player, int points)
    {
        while (player.SkillPoints < points)
        {
            player.AddExperience(player.ExperienceToNextLevel, []);
        }
    }

    /// <summary>A world whose player has learned Ash Nova with their first point and has <paramref name="points"/> more.</summary>
    private static GameWorld Learned(int points, int seed = 1, params SkillKind[] pool)
    {
        var world = new GameWorld(LevelParser.Parse(Hall), seed, Balance.Default);
        world.SkillPool = pool.Length > 0 ? pool : world.SkillPool;
        GivePoints(world.Player, 1);
        world.OpenAltar(world.Player);
        world.Tick(LearnNova);
        Assert.Equal((SkillKind.AshNova, 0), (world.Player.Skill, world.Player.SkillPoints));
        GivePoints(world.Player, points);
        return world;
    }

    /// <summary>A player besides the one of the world, who has learned Ash Nova.</summary>
    private static Player LearnedPlayer(int id)
    {
        var player = new Player(LevelParser.Parse("P"), new Random(0)) { Id = id };
        GivePoints(player, 1);
        player.OpenAltar([SkillKind.AshNova], []);
        Assert.True(player.Learn(SkillKind.AshNova));
        return player;
    }

    private static List<GameEvent> Step(GameWorld world, PlayerInput input)
    {
        world.Tick(input);
        return [.. world.Events];
    }

    // Asks for every effect there is, one a tick: none may be given.
    private static void AssertNothingCanBeChosen(GameWorld world)
    {
        var (effect, points) = (world.Player.SkillEffect, world.Player.SkillPoints);
        foreach (var kind in WeaponEffects.Choosable)
        {
            Assert.DoesNotContain(Step(world, Choose(kind)), e => e is AltarChoice);
            Assert.Equal((effect, points), (world.Player.SkillEffect, world.Player.SkillPoints));
        }
    }

    [Fact]
    public void Who_has_a_skill_is_offered_three_different_effects_of_the_five()
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var world = Learned(points: 1, seed);

            world.OpenAltar(world.Player);

            Assert.True(world.Player.IsAtAltar);
            Assert.Empty(world.Player.SkillOffer);
            Assert.Equal(3, world.Player.EffectOffer.Count);
            Assert.Equal(3, world.Player.EffectOffer.Distinct().Count());
            Assert.All(world.Player.EffectOffer, kind => Assert.Contains(kind, WeaponEffects.Choosable));
        }
    }

    [Fact]
    public void Every_one_of_the_five_effects_can_be_offered()
    {
        var offered = new HashSet<StatusKind>();
        for (var seed = 1; seed <= 50; seed++)
        {
            var world = Learned(points: 1, seed);
            world.OpenAltar(world.Player);
            offered.UnionWith(world.Player.EffectOffer);
        }

        Assert.Equal(Enum.GetValues<StatusKind>().Order(), offered.Order());
    }

    [Fact]
    public void The_choice_costs_one_point_closes_the_window_and_is_reported_once()
    {
        var world = Learned(points: 2);
        var player = world.Player;
        world.OpenAltar(player);
        var wanted = player.EffectOffer[1];

        var events = Step(world, Choose(wanted));

        var choice = Assert.Single(events.OfType<AltarChoice>());
        Assert.Equal((player.Id, SkillKind.AshNova, (StatusKind?)wanted), (choice.PlayerId, choice.Skill, choice.Effect));
        Assert.Equal(player.EyePosition, choice.Place);
        Assert.Equal((SkillKind.AshNova, wanted), (player.Skill, player.SkillEffect));
        Assert.Equal(1, player.SkillPoints);
        Assert.False(player.IsAtAltar);
        Assert.Empty(player.EffectOffer);
    }

    [Fact]
    public void Without_a_point_the_effects_show_but_none_can_be_chosen()
    {
        var world = Learned(points: 0);
        world.OpenAltar(world.Player);
        var offer = world.Player.EffectOffer.ToList();

        AssertNothingCanBeChosen(world);

        Assert.Equal(3, offer.Count);
        Assert.Equal(offer, world.Player.EffectOffer);
        Assert.True(world.Player.IsAtAltar);
        Assert.Null(world.Player.SkillEffect);
    }

    [Fact]
    public void Who_has_no_skill_is_offered_skills_and_no_effects()
    {
        var world = new GameWorld(LevelParser.Parse(Hall), 1, Balance.Default);
        GivePoints(world.Player, 2);
        world.OpenAltar(world.Player);

        AssertNothingCanBeChosen(world);

        Assert.Equal([SkillKind.AshNova], world.Player.SkillOffer);
        Assert.Empty(world.Player.EffectOffer);
        Assert.True(world.Player.IsAtAltar);
        Assert.Null(world.Player.SkillEffect);
    }

    [Fact]
    public void Who_has_an_effect_is_offered_nothing_more_and_keeps_their_points()
    {
        var world = Learned(points: 2);
        var player = world.Player;
        world.OpenAltar(player);
        var chosen = player.EffectOffer[0];
        Step(world, Choose(chosen));

        world.OpenAltar(player);

        Assert.True(player.IsAtAltar);   // the altar does not wear out: the window opens, empty
        Assert.Empty(player.SkillOffer);
        Assert.Empty(player.EffectOffer);
        AssertNothingCanBeChosen(world);
        Assert.Equal((chosen, 1), (player.SkillEffect, player.SkillPoints));
    }

    [Fact]
    public void An_effect_that_is_not_on_offer_cannot_be_chosen()
    {
        var world = Learned(points: 1);
        var player = world.Player;
        world.OpenAltar(player);
        var others = WeaponEffects.Choosable.Except(player.EffectOffer).ToList();
        Assert.Equal(2, others.Count);

        foreach (var other in others)
        {
            Assert.DoesNotContain(Step(world, Choose(other)), e => e is AltarChoice);
        }

        Assert.Null(player.SkillEffect);
        Assert.Equal(1, player.SkillPoints);
        Assert.True(player.IsAtAltar);
    }

    [Fact]
    public void Without_an_open_window_no_effect_can_be_chosen()
    {
        var world = Learned(points: 1);
        world.OpenAltar(world.Player);
        Step(world, WalkAway);   // the offer stays, the window goes
        Assert.Equal(3, world.Player.EffectOffer.Count);

        AssertNothingCanBeChosen(world);

        Assert.Null(world.Player.SkillEffect);
    }

    [Fact]
    public void One_opening_of_the_window_gives_one_choice()
    {
        var world = new GameWorld(LevelParser.Parse(Hall), 1, Balance.Default);
        GivePoints(world.Player, 2);
        world.OpenAltar(world.Player);

        var events = Step(world, LearnNova with { ChooseEffect = StatusKind.Marked });

        Assert.Null(Assert.Single(events.OfType<AltarChoice>()).Effect);
        Assert.Equal(SkillKind.AshNova, world.Player.Skill);
        Assert.Null(world.Player.SkillEffect);
        Assert.Equal(1, world.Player.SkillPoints);
    }

    [Fact]
    public void The_offer_stays_the_same_however_often_the_window_opens_again()
    {
        var world = Learned(points: 1);
        world.OpenAltar(world.Player);
        var first = world.Player.EffectOffer.ToList();

        for (var again = 0; again < 20; again++)
        {
            Step(world, WalkAway);
            Assert.False(world.Player.IsAtAltar);
            world.OpenAltar(world.Player);
            Assert.Equal(first, world.Player.EffectOffer);
        }
    }

    [Fact]
    public void The_offer_comes_from_the_seed_of_the_run_and_of_the_player()
    {
        static string Offer(int seed, int id)
        {
            var world = new GameWorld(LevelParser.Parse(Hall), seed, Balance.Default);
            var player = LearnedPlayer(id);
            world.OpenAltar(player);
            return string.Join(',', player.EffectOffer);
        }

        var seeds = Enumerable.Range(1, 8).ToList();
        Assert.All(seeds, seed => Assert.Equal(Offer(seed, 1), Offer(seed, 1)));
        Assert.True(seeds.Select(seed => Offer(seed, 1)).Distinct().Count() > 1, "Every run offers the same.");
        Assert.True(seeds.Any(seed => Offer(seed, 1) != Offer(seed, 2)), "Every player is offered the same.");
    }

    [Fact]
    public void How_many_skills_were_drawn_before_does_not_move_the_offer_of_effects()
    {
        // One skill takes one draw, three take three: with a generator for both the effects would come out differently.
        static List<StatusKind> Offer(int seed, params SkillKind[] pool)
        {
            var world = Learned(points: 1, seed, pool);
            world.OpenAltar(world.Player);
            return [.. world.Player.EffectOffer];
        }

        Assert.All(Enumerable.Range(1, 8), seed => Assert.Equal(
            Offer(seed, SkillKind.AshNova),
            Offer(seed, SkillKind.AshNova, (SkillKind)1, (SkillKind)2)));
    }

    [Fact]
    public void Every_player_keeps_their_own_offer_and_effect()
    {
        var world = Learned(points: 1);
        var first = world.Player;
        var second = LearnedPlayer(first.Id + 1);
        GivePoints(second, 1);
        world.OpenAltar(first);
        Assert.Empty(second.EffectOffer);
        world.OpenAltar(second);
        var offer = second.EffectOffer.ToList();

        var chosen = first.EffectOffer[0];
        Step(world, Choose(chosen));

        Assert.Equal((chosen, 0), (first.SkillEffect, first.SkillPoints));
        Assert.Equal(((StatusKind?)null, 1), (second.SkillEffect, second.SkillPoints));
        Assert.True(second.IsAtAltar);
        Assert.Equal(offer, second.EffectOffer);
    }

    [Fact]
    public void A_new_run_begins_without_the_effect()
    {
        var world = Learned(points: 1);
        world.OpenAltar(world.Player);
        Step(world, Choose(world.Player.EffectOffer[0]));
        Assert.NotNull(world.Player.SkillEffect);

        var restarted = world.Restarted();

        Assert.Null(restarted.Player.SkillEffect);
        Assert.Empty(restarted.Player.EffectOffer);
    }
}
