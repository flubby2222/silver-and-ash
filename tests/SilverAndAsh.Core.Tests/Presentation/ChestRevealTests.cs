using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The time course of the reveal of a chest's contents (issue #1339).</summary>
public class ChestRevealTests
{
    private static readonly ItemTier[] Tiers = Enum.GetValues<ItemTier>();

    [Fact]
    public void Each_tier_has_one_strike_more_than_the_one_below_and_runs_through_all_the_lower_ones()
    {
        Assert.Equal([1, 2, 3, 4, 5], Tiers.Select(ChestReveal.StrikeCount));
        foreach (var tier in Tiers)
        {
            for (var strike = 1; strike <= ChestReveal.StrikeCount(tier); strike++)
            {
                // The strikes of a lower tier are the first strikes of every higher one, at the same ticks.
                Assert.Equal(ChestReveal.StrikeTick(strike), ChestReveal.StrikeTick(strike));
                Assert.Equal(strike, ChestReveal.Stage(tier, ChestReveal.StrikeTick(strike)));
                Assert.Equal(strike - 1, ChestReveal.Stage(tier, ChestReveal.StrikeTick(strike) - 1));
            }
        }

        Assert.Equal(Tiers.OrderBy(tier => ChestReveal.TotalTicks(tier)), Tiers);
        Assert.Equal(Tiers.Length, Tiers.Select(ChestReveal.TotalTicks).Distinct().Count());
    }

    [Fact]
    public void The_phase_before_the_first_strike_lasts_half_a_second_longer_than_in_round_3_of_the_trial()
    {
        Assert.Equal(50, ChestReveal.FirstStrike);
        Assert.Equal(ChestReveal.FirstStrike, ChestReveal.StrikeTick(1));
        Assert.Equal(0, ChestReveal.Stage(ItemTier.Vampiric, ChestReveal.FirstStrike - 1));
    }

    [Fact]
    public void The_rays_are_equal_on_both_sides_and_grow_with_the_stage()
    {
        for (var stage = 1; stage <= 5; stage++)
        {
            Assert.Equal(0, ChestReveal.RayCount(stage) % 2);
            Assert.Equal(2 * stage, ChestReveal.RayCount(stage));
        }

        Assert.Equal(0, ChestReveal.RayCount(0));
    }

    [Fact]
    public void The_piece_appears_with_the_last_strike_only_and_the_rise_ends_at_the_hover_height()
    {
        foreach (var tier in Tiers)
        {
            var last = ChestReveal.StrikeTick(ChestReveal.StrikeCount(tier));
            Assert.False(ChestReveal.PieceShown(tier, last - 1));
            Assert.True(ChestReveal.PieceShown(tier, last));
            Assert.Equal(ChestReveal.HoverHeight, ChestReveal.RiseHeight(tier, ChestReveal.TotalTicks(tier)), 4);
            Assert.Equal(1f, ChestReveal.RiseScale(tier, ChestReveal.TotalTicks(tier)), 4);
            Assert.Equal(0f, ChestReveal.RiseTurnLeft(tier, ChestReveal.TotalTicks(tier)), 4);
        }
    }

    [Fact]
    public void The_flash_shows_other_pieces_and_ends_on_the_piece_itself()
    {
        var all = Equipment.All;
        foreach (var tier in Tiers)
        {
            // Legendary has no equipment yet: a piece of another tier stands in for the index.
            var pieceIndex = Math.Max(0, all.ToList().FindIndex(piece => piece.Tier == tier));
            var end = ChestReveal.FlashEnd(tier);
            Assert.Equal(-1, ChestReveal.FlashedPiece(tier, end, all.Count, pieceIndex, 3));
            Assert.Equal(pieceIndex, ChestReveal.FlashedPiece(tier, end - 1, all.Count, pieceIndex, 3));
            var shown = Enumerable.Range(0, end - ChestReveal.PieceStands).Select(tick => ChestReveal.FlashedPiece(tier, tick, all.Count, pieceIndex, 3)).ToList();
            Assert.DoesNotContain(pieceIndex, shown);
            Assert.True(shown.Distinct().Count() > 3, "Many different pieces flash.");
            Assert.All(shown, index => Assert.InRange(index, 0, all.Count - 1));
        }
    }

    // A tier without a piece has no chest in the game.
    public static TheoryData<ItemTier> TiersInChests => [.. Equipment.All.Select(piece => piece.Tier).Distinct()];

    [Theory]
    [MemberData(nameof(TiersInChests))]
    public void The_rays_of_each_strike_grow_after_it_and_are_gone_before_the_next_one(ItemTier tier)
    {
        var ticks = RevealTicks(Equipment.All.First(piece => piece.Tier == tier));
        Assert.Equal(Enumerable.Range(0, ChestReveal.TotalTicks(tier)), ticks);

        for (var stage = 1; stage <= ChestReveal.StrikeCount(tier); stage++)
        {
            // The list is indexed by the tick of the reveal.
            var amounts = ticks.Select(tick => ChestReveal.RayAmount(tier, stage, tick)).ToList();
            var strike = ChestReveal.StrikeTick(stage);
            var full = strike + ChestReveal.RayGrow;

            Assert.All(amounts.Take(strike + 1), amount => Assert.Equal(0f, amount));
            Assert.Equal(0.5f, amounts[strike + (ChestReveal.RayGrow / 2)], 0.001f);
            Assert.Equal(1f, amounts[full]);
            for (var tick = strike + 1; tick <= full; tick++)
            {
                Assert.True(amounts[tick] > amounts[tick - 1], $"Stage {stage}, tick {tick}: the rays do not grow.");
            }

            if (stage == ChestReveal.StrikeCount(tier))
            {
                // The last stage stays until the piece can be taken.
                Assert.All(amounts.Skip(full), amount => Assert.Equal(1f, amount));
                continue;
            }

            var fading = ChestReveal.StrikeTick(stage + 1) - ChestReveal.Hold;
            Assert.All(amounts.Skip(full).Take(fading + 1 - full), amount => Assert.Equal(1f, amount));
            Assert.Equal(0.5f, amounts[fading + (ChestReveal.RayFade / 2)], 0.001f);
            Assert.All(amounts.Skip(fading + ChestReveal.RayFade), amount => Assert.Equal(0f, amount));
        }
    }

    [Theory]
    [MemberData(nameof(TiersInChests))]
    public void There_are_no_rays_for_a_stage_the_piece_does_not_have(ItemTier tier)
    {
        // Longer than any reveal: without the refusal the stage after the last would light up late.
        for (var tick = 0; tick <= ChestReveal.TotalTicks(ItemTier.Vampiric); tick++)
        {
            Assert.Equal(0f, ChestReveal.RayAmount(tier, 0, tick));
            Assert.Equal(0f, ChestReveal.RayAmount(tier, ChestReveal.StrikeCount(tier) + 1, tick));
        }
    }

    // The ticks the view draws a reveal with: a chest in a bare hall is opened, and after every tick of the world the
    // piece says how far it is - as long as it is being revealed.
    private static List<int> RevealTicks(Equipment piece)
    {
        var world = new GameWorld(
            LevelParser.Parse("#####\n#.P.#\n#...#\n#...#\n#####"),
            1,
            Balance.Default,
            chests: [new ChestPlan(2, 3, 0, piece.Tier, false, RisesWhenCleared: false)]);
        world.FillChest(world.Chests[0], piece);
        world.Chests[0].Open(world.Player.Position);
        var ticks = new List<int>();
        for (var tick = 0; tick < 2000; tick++)
        {
            world.Tick(PlayerInput.None);
            var drop = world.EquipmentDrops.SingleOrDefault();
            if (drop is { IsRevealing: true })
            {
                ticks.Add(drop.RevealElapsed);
            }
            else if (drop is not null)
            {
                return ticks;
            }
        }

        throw new InvalidOperationException("The reveal never ended.");
    }

    [Fact]
    public void A_ray_has_no_density_at_its_foot_and_is_full_from_the_end_of_the_foot_on()
    {
        Assert.Equal(0f, ChestReveal.RayFootDensity(0f));
        Assert.Equal(1f, ChestReveal.RayFootDensity(ChestReveal.RayFootShare));
        Assert.Equal(1f, ChestReveal.RayFootDensity(0.7f));
        var previous = -1f;
        for (var step = 0; step <= 16; step++)
        {
            var density = ChestReveal.RayFootDensity(ChestReveal.RayFootShare * step / 16f);
            Assert.True(density > previous || step == 0 && density == 0f, "the foot fades in steadily");
            previous = density;
        }
    }
}
