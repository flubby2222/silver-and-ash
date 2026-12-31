using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1801: the breath of the chest before every strike of the reveal (<see cref="ChestBreath"/>). It is walked the way
/// the game draws it: the tick of the reveal, the stage of that tick, and frames between two ticks (tick + alpha).
/// </summary>
public class ChestBreathTests
{
    private const int FramesPerTick = 4;

    private static readonly ItemTier[] Tiers = Enum.GetValues<ItemTier>();

    private static readonly PlayerInput Forward = PlayerInput.None with { Move = new Vector2(0f, 1f) };

    /// <summary>One drawn frame of a reveal, with what <c>ChestRevealView</c> asks of the breath for it.</summary>
    private readonly record struct Frame(int Tick, float Time, int Stage, float Breath, float Rays);

    private static Frame At(ItemTier tier, int tick, float alpha)
    {
        var time = tick + alpha;
        var stage = ChestReveal.Stage(tier, tick);
        return new Frame(tick, time, stage, ChestBreath.Progress(tier, stage, time), ChestBreath.RayRelease(tier, stage, time));
    }

    private static List<Frame> Reveal(ItemTier tier) =>
        [.. from tick in Enumerable.Range(0, ChestReveal.TotalTicks(tier))
            from part in Enumerable.Range(0, FramesPerTick)
            select At(tier, tick, part / (float)FramesPerTick)];

    /// <summary>The frames of the breath of one stage, in order.</summary>
    private static List<Frame> Breath(ItemTier tier, int stage) =>
        [.. Reveal(tier).Where(frame => frame.Stage == stage && frame.Breath > 0f)];

    private static IEnumerable<(ItemTier Tier, int Stage)> EveryBreath() =>
        from tier in Tiers
        from stage in Enumerable.Range(0, ChestReveal.StrikeCount(tier))
        select (tier, stage);

    [Fact]
    public void Every_strike_of_every_tier_has_one_breath_that_runs_into_it_and_ends_with_it()
    {
        foreach (var tier in Tiers)
        {
            var frames = Reveal(tier);
            var ends = new List<int>();
            for (var index = 1; index < frames.Count; index++)
            {
                var (before, now) = (frames[index - 1], frames[index]);
                if (before.Breath > 0f && now.Breath < before.Breath)
                {
                    Assert.Equal(0f, now.Breath);
                    Assert.True(before.Breath > 0.95f, $"{tier}: the breath breaks off at {before.Breath} at tick {before.Time}.");
                    ends.Add(now.Tick);
                }
            }

            Assert.Equal(Enumerable.Range(1, ChestReveal.StrikeCount(tier)).Select(ChestReveal.StrikeTick), ends);
        }
    }

    [Fact]
    public void A_breath_begins_only_after_the_strike_before_it_has_stood_in_full()
    {
        foreach (var (tier, stage) in EveryBreath())
        {
            var last = stage == 0 ? 0 : ChestReveal.StrikeTick(stage);
            var first = Breath(tier, stage)[0];

            Assert.True(first.Time > last + ChestReveal.RayGrow, $"{tier} stage {stage}: the breath begins at {first.Time}.");
            Assert.True(first.Breath < 0.1f, $"{tier} stage {stage}: the breath jumps in at {first.Breath}.");
        }
    }

    [Fact]
    public void The_rays_of_a_strike_stand_whole_and_are_pulled_back_before_the_next_breath()
    {
        foreach (var (tier, stage) in EveryBreath().Where(breath => breath.Stage > 0))
        {
            var frames = Reveal(tier).Where(frame => frame.Stage == stage).ToList();

            Assert.All(frames.Where(frame => frame.Time <= ChestReveal.StrikeTick(stage) + ChestReveal.RayGrow), frame => Assert.Equal(1f, frame.Rays));
            Assert.All(frames.Where(frame => frame.Breath > 0f), frame => Assert.Equal(0f, frame.Rays));
            for (var index = 1; index < frames.Count; index++)
            {
                // Pulled back, not switched off, and they never come back.
                Assert.InRange(frames[index - 1].Rays - frames[index].Rays, 0f, 0.1f);
            }
        }

        // After the strike that reveals there is no breath left to make room for.
        foreach (var tier in Tiers)
        {
            var revealed = Reveal(tier).Where(frame => frame.Stage == ChestReveal.StrikeCount(tier)).ToList();

            Assert.NotEmpty(revealed);
            Assert.All(revealed, frame => Assert.Equal((0f, 1f), (frame.Breath, frame.Rays)));
        }
    }

    [Fact]
    public void Every_breath_of_a_reveal_is_longer_and_stronger_than_the_one_before_it()
    {
        foreach (var tier in Tiers)
        {
            for (var stage = 1; stage < ChestReveal.StrikeCount(tier); stage++)
            {
                Assert.True(Breath(tier, stage).Count > Breath(tier, stage - 1).Count, $"{tier} stage {stage} is not longer.");
                Assert.True(ChestBreath.Strength(tier, stage) > ChestBreath.Strength(tier, stage - 1), $"{tier} stage {stage} is not stronger.");
            }
        }
    }

    [Fact]
    public void The_breath_that_reveals_is_the_longest_and_that_of_a_Common_piece_stays_small()
    {
        var common = ChestBreath.Strength(ItemTier.Common, 0);
        foreach (var tier in Tiers.Where(tier => tier != ItemTier.Common))
        {
            var revealing = ChestReveal.StrikeCount(tier) - 1;

            Assert.Equal(Enumerable.Range(1, 5).Max(), ChestBreath.Strength(tier, revealing));
            Assert.True(common < ChestBreath.Strength(tier, revealing));
            Assert.All(
                Enumerable.Range(0, revealing),
                stage => Assert.True(Breath(tier, stage).Count < Breath(tier, revealing).Count));
        }
    }

    [Fact]
    public void The_breaths_before_the_reveal_look_the_same_in_every_tier()
    {
        // A player cannot tell from a breath on the way which tier comes: only the one that reveals differs.
        foreach (var (tier, stage) in EveryBreath().Where(breath => breath.Stage < ChestReveal.StrikeCount(breath.Tier) - 1))
        {
            var highest = ItemTier.Vampiric;

            Assert.Equal(ChestBreath.Strength(highest, stage), ChestBreath.Strength(tier, stage));
            Assert.Equal(Breath(highest, stage), Breath(tier, stage));
        }
    }

    [Fact]
    public void A_stronger_breath_has_a_cone_and_trails_that_reach_further()
    {
        static float Tallest(int strength) =>
            Enumerable.Range(0, ChestBreath.ConeRays(strength)).Max(ray => ChestBreath.ConeFullRows(strength, ray) * MathF.Cos(ChestBreath.ConeAngle(strength, ray)));
        static float Widest(int strength) => ChestBreath.ConeAngle(strength, ChestBreath.ConeRays(strength) - 1);

        for (var strength = 2; strength <= 5; strength++)
        {
            Assert.True(ChestBreath.ConeRays(strength) >= ChestBreath.ConeRays(strength - 1));
            Assert.True(Tallest(strength) > Tallest(strength - 1), $"The cone of {strength} is not taller.");
            Assert.True(Widest(strength) > Widest(strength - 1), $"The cone of {strength} is not wider.");
            Assert.True(ChestBreath.ConeWidth(strength) > ChestBreath.ConeWidth(strength - 1));
            Assert.True(ChestBreath.TrailAt(strength, 0, 0f).Y > ChestBreath.TrailAt(strength - 1, 0, 0f).Y);
            Assert.True(ChestBreath.TrailAt(strength, 0, 0f).X > ChestBreath.TrailAt(strength - 1, 0, 0f).X);
            Assert.True(ChestBreath.TrailDots(strength) > ChestBreath.TrailDots(strength - 1));
        }
    }

    [Fact]
    public void The_cone_shoots_out_once_and_is_drawn_back_into_the_chest_without_a_jump()
    {
        foreach (var (tier, stage) in EveryBreath())
        {
            var span = ChestBreath.Span(tier, stage);
            var end = ChestReveal.StrikeTick(stage + 1);
            var shares = Enumerable.Range(0, (span * 16) + 1)
                .Select(step => ChestBreath.ConeShare(ChestBreath.Progress(tier, stage, end - span + (step / 16f))))
                .ToList();
            var peak = shares.IndexOf(shares.Max());

            Assert.Equal(0f, shares[0]);
            Assert.True(shares[peak] > 0.99f, $"{tier} stage {stage}: the cone never stands in full.");
            Assert.True(shares[^1] < 0.1f, $"{tier} stage {stage}: the cone is not drawn back ({shares[^1]}).");
            for (var index = 1; index < shares.Count; index++)
            {
                var step = shares[index] - shares[index - 1];
                Assert.True(index <= peak ? step >= 0f : step <= 0f, $"{tier} stage {stage}: the cone goes to and fro.");
                Assert.InRange(MathF.Abs(step), 0f, 0.05f);
            }
        }
    }

    [Fact]
    public void A_dot_of_a_ray_comes_once_while_the_ray_grows_and_never_thins_out_on_the_way()
    {
        for (var strength = 1; strength <= 5; strength++)
        {
            var full = ChestBreath.ConeFullRows(strength, 0);
            for (var row = 0; row < full; row++)
            {
                for (var rows = row + 1; rows < full; rows++)
                {
                    Assert.True(ChestBreath.ConeDensity(row, rows + 1, full) >= ChestBreath.ConeDensity(row, rows, full));
                }

                Assert.InRange(ChestBreath.ConeDensity(row, full, full), 0f, 1f);
            }
        }
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    public void The_gaps_run_down_the_cone_and_no_dot_blinks_for_a_single_tick(float alpha)
    {
        foreach (var (tier, stage) in EveryBreath())
        {
            var span = ChestBreath.Span(tier, stage);
            var breaths = Breath(tier, stage).Where(frame => frame.Time - frame.Tick == alpha).Select(frame => frame.Breath).ToList();
            var gapped = 0;
            for (var row = 0; row < ChestBreath.ConeFullRows(ChestBreath.Strength(tier, stage), 0); row++)
            {
                // Only the ticks in which the gaps are open: a row may lie at the edge of a gap when they open.
                var dark = breaths.SkipWhile(breath => breath <= 0.2f).Select(breath => ChestBreath.InGap(span, breath, 0, row)).ToList();
                var changes = Enumerable.Range(1, dark.Count - 1).Where(index => dark[index] != dark[index - 1]).ToList();
                gapped += dark.Count(inGap => inGap);

                // Between two changes a dot stays dark or lit for two ticks or more.
                Assert.All(changes.Zip(changes.Skip(1)), pair => Assert.True(pair.Second - pair.First >= 2, $"{tier} stage {stage} row {row} blinks."));
            }

            Assert.True(gapped > 0, $"{tier} stage {stage} has no gaps.");
        }
    }

    [Fact]
    public void Both_trails_circle_down_and_end_in_the_mouth_of_the_chest_before_the_strike()
    {
        foreach (var (tier, stage) in EveryBreath())
        {
            var strength = ChestBreath.Strength(tier, stage);
            var frames = Breath(tier, stage);
            var heads = frames.Select(frame => ChestBreath.TrailHead(frame.Breath)).ToList();

            Assert.Equal(heads.Order(), heads);
            Assert.True(ChestBreath.TrailHead(At(tier, ChestReveal.StrikeTick(stage + 1) - 1, 0f).Breath) >= 1f, $"{tier} stage {stage}: the trail is still on its way.");
            for (var side = 0; side < 2; side++)
            {
                var path = heads.Select(head => ChestBreath.TrailAt(strength, side, MathF.Min(head, 1f))).ToList();
                var (x, y, z) = path[^1];

                Assert.Equal(path.Select(at => at.Y).OrderDescending(), path.Select(at => at.Y));
                Assert.Equal(0f, y, 0.001f);
                // Inside the glowing plane, 0.82 m across and 0.44 m from front to back.
                Assert.InRange(x, -0.41f, 0.41f);
                Assert.InRange(z, -0.22f, 0.22f);
                Assert.True(MathF.Sqrt((x * x) + (z * z)) < 0.1f, $"{tier} stage {stage}: the trail ends beside the middle.");
            }

            // The two stand opposite each other all the way down.
            foreach (var head in heads)
            {
                var (first, second) = (ChestBreath.TrailAt(strength, 0, MathF.Min(head, 1f)), ChestBreath.TrailAt(strength, 1, MathF.Min(head, 1f)));
                Assert.Equal(-first.X, second.X, 0.001f);
                Assert.Equal(-first.Z, second.Z, 0.001f);
            }
        }
    }

    [Fact]
    public void The_light_in_the_chest_gathers_in_small_steps_up_to_the_strike()
    {
        foreach (var (tier, stage) in EveryBreath())
        {
            var lifts = Breath(tier, stage).Select(frame => ChestBreath.PlaneLift(frame.Breath)).ToList();

            Assert.Equal(0f, lifts[0]);
            Assert.Equal(lifts.Order(), lifts);
            Assert.True(lifts.Distinct().Count() > 3, $"{tier} stage {stage}: the light switches over.");
            Assert.All(lifts.Zip(lifts.Skip(1)), pair => Assert.InRange(pair.Second - pair.First, 0f, 0.2f));
            Assert.InRange(lifts[^1], 0.5f, 1f);
        }

        Assert.Equal(0f, ChestBreath.PlaneLift(0f));
    }

    [Theory]
    [InlineData(ItemTier.Common)]
    [InlineData(ItemTier.Rare)]
    [InlineData(ItemTier.Epic)]
    [InlineData(ItemTier.Vampiric)]
    public void A_chest_of_the_game_breathes_before_each_of_its_strikes(ItemTier tier)
    {
        // Legendary has no piece yet (issue #1305); the other tests walk its ticks like those of the others.
        var world = WorldWithChest(tier);
        var breathing = new List<int>();
        var ticks = new List<int>();
        for (var tick = 0; tick < ChestOpening.TotalTicks(false) + ChestReveal.TotalTicks(tier) + 1; tick++)
        {
            world.Tick(tick == 0 ? PlayerInput.None with { Interact = true } : PlayerInput.None);
            foreach (var drop in world.EquipmentDrops.Where(drop => drop.IsRevealing))
            {
                ticks.Add(drop.RevealElapsed);
                if (At(tier, drop.RevealElapsed, 0.5f).Breath > 0f)
                {
                    breathing.Add(drop.RevealElapsed);
                }
            }
        }

        // The game counts the ticks the other tests walk.
        Assert.Equal(Enumerable.Range(0, ChestReveal.TotalTicks(tier)), ticks);
        var expected = Enumerable.Range(1, ChestReveal.StrikeCount(tier))
            .SelectMany(strike => Enumerable.Range(ChestReveal.StrikeTick(strike) - ChestBreath.Span(tier, strike - 1), ChestBreath.Span(tier, strike - 1)));
        Assert.Equal(expected, breathing);
    }

    // The corridor of ChestRevealSoundTests: a player in front of a chest with a piece of the tier in it.
    private static GameWorld WorldWithChest(ItemTier tier)
    {
        var balance = Balance.Default with
        {
            Drops = Balance.Default.Drops with { GhoulChance = 0f, BatChance = 0f },
            Silver = Balance.Default.Silver with { GhoulChance = 0f, BatChance = 0f },
            Keys = new KeysBalance { RoomChance = 0f, EnemyChance = 0f },
        };
        var plan = new ChestPlan(1, 3, 0, ItemTier.Rare, false, false);
        var world = new GameWorld(LevelParser.Parse("#P#\n#G#\n#.#\n#.#\n#.#"), 1, balance, chests: [plan]);
        world.Ghouls[0].TakeDamage(10_000, []);
        for (var tick = 0; world.Player.Position.Z < 5f; tick++)
        {
            Assert.True(tick < 3 * SimulationClock.TicksPerSecond, "The player never got close to the chest.");
            world.Tick(Forward);
        }

        TestKit.Run(world, PlayerInput.None, SimulationClock.TicksPerSecond / 2);
        world.Player.Look(PlayerInput.None with { Look = new Vector2(0f, 35f * MathF.PI / 180f / ControlSettings.MouseSensitivity) });
        world.FillChest(world.Chests[0], Equipment.All.First(piece => piece.Tier == tier));
        return world;
    }
}
