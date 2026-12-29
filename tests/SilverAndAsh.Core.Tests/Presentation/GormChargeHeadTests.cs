using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Presentation;
using Xunit.Abstractions;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1562: through the whole charge the rules put Gorm's head where it is drawn - out of the roar, in the warning, the
/// run and the rest after it, however it ended, and out of his walk without a warning. Real charges of a real Gorm at a
/// real player, tick by tick, each with the pose the view draws.
/// </summary>
public class GormChargeHeadTests(ITestOutputHelper output)
{
    // No hammer, swing or throw.
    private static readonly Balance OnlyCharge = Tough with { Gorm = Tough.Gorm with { NearRange = 0f, FarRange = 0f } };

    // The next charge comes as soon as the player is far enough away.
    private static readonly Balance NoWaiting = OnlyCharge with { Gorm = OnlyCharge.Gorm with { ChargeCooldown = 0f } };

    // Rules and picture read the same poses: what is left is rounding (the pivots of the model file, metres).
    private const float Rounding = 0.001f;

    public static TheoryData<string> Charges => ["hit", "crash", "miss", "stunned", "unwarned"];

    // The charge called `name`, `during` in every tick from the roar on; gives how its (last) run ended.
    private static GormChargeEnding? Play(string name, Action<GormStrikeRun> during)
    {
        GormChargeEnding? ending = null;
        void Watch(GormStrikeRun run)
        {
            ending = run.Gorm.ChargeEnding ?? ending;
            during(run);
        }

        // Steps aside, to the side without the club, when he comes near. / Runs back after the first charge until he runs again, this time out of his walk.
        PlayerInput Aside(GormStrikeRun run) =>
            PlayerInput.None with { Move = new Vector2(run.Gorm.State == GormState.Charging && run.Distance < 12f ? -1f : 0f, 0f) };
        PlayerInput Back(GormStrikeRun run) =>
            PlayerInput.None with { Move = new Vector2(0f, run.Gorm.ChargeWarned && run.Gorm.State != GormState.Charging ? -1f : 0f) };
        PlayerInput StandAndStun(GormStrikeRun run)
        {
            if (run.Gorm is { Attack: GormAttack.Charge, State: GormState.WindingUp } gorm && !gorm.Status.Has(StatusKind.Stun))
            {
                gorm.Status.Apply(StatusKind.Stun, 10 * SimulationClock.TicksPerSecond, 0);
            }

            return PlayerInput.None;
        }

        switch (name)
        {
            case "hit":
                GormStrikeRun.Charge(40, 18f, OnlyCharge, 1, _ => PlayerInput.None, Watch);
                break;
            case "crash":
                GormStrikeRun.Charge(3, 18f, OnlyCharge, 1, Aside, Watch);
                break;
            case "miss":
                GormStrikeRun.Charge(40, 18f, OnlyCharge, 1, Aside, Watch);
                break;
            case "stunned":
                GormStrikeRun.Charge(40, 18f, OnlyCharge, 1, StandAndStun, Watch);
                break;
            case "unwarned":
                GormStrikeRun.Charge(40, 18f, NoWaiting, 2, Back, Watch);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(name), name, "No such charge.");
        }

        return ending;
    }

    [Theory]
    [MemberData(nameof(Charges))]
    public void In_every_tick_of_a_charge_the_drawn_head_is_where_the_rules_put_it(string name)
    {
        var ticks = new Dictionary<string, (int All, int Outside)>();
        var unwarned = 0;
        var worst = 0f;
        var ending = Play(name, run =>
        {
            var gorm = run.Gorm;
            var drawn = GormHeadTests.DrawnHead(run);
            var key = gorm.Attack == GormAttack.Charge ? $"{gorm.State} {(gorm.State == GormState.Recovering ? gorm.ChargeEnding : null)}" : $"{gorm.State}";
            var (all, outside) = ticks.GetValueOrDefault(key);
            ticks[key] = (all + 1, outside + (gorm.ZoneAt(drawn) == HitZone.BossHead ? 0 : 1));
            unwarned += gorm.State == GormState.Charging && !gorm.ChargeWarned ? 1 : 0;
            if (gorm.Attack == GormAttack.Charge)
            {
                var head = gorm.ShotBodies.Count > 1 ? gorm.ShotBodies[1] : gorm.Body;
                worst = MathF.Max(worst, Vector3.Distance(drawn, head.Position + new Vector3(0f, head.Height / 2f, 0f)));
            }
            else if (gorm.State == GormState.Walking)
            {
                Assert.Equal(2, gorm.ShotBodies.Count);   // issue #1683: walking his head is a body of its own too
            }
        });

        var summary = FormattableString.Invariant($"{name}, ended {ending}, farthest {worst:0.0000} m; ")
            + string.Join("; ", ticks.Select(pair => $"{pair.Key}: outside in {pair.Value.Outside} of {pair.Value.All}"));
        output.WriteLine(summary);

        Assert.Equal(name switch { "crash" => GormChargeEnding.Crashed, "miss" => GormChargeEnding.RanOut, _ => GormChargeEnding.Hit }, ending);
        Assert.True(ticks["WindingUp "].All >= 40 && ticks["Charging "].All >= 40 && ticks[$"Recovering {ending}"].All >= 100, summary);
        Assert.Equal(name == "unwarned", unwarned > 0);
        Assert.All(ticks.Values, state => Assert.True(state.Outside == 0, summary));
        Assert.True(worst <= Rounding, summary);
    }

    // The figures of the rules (GormSkeleton) are those of the model file: a new model says so here.
    [Fact]
    public void The_rules_know_the_pivots_and_the_head_of_the_model_file()
    {
        var file = GormCharge.SkeletonOf(GormStrikeRun.Rig);
        var rules = GormSkeleton.Standard;

        Assert.All(
            new[]
            {
                (file.Torso, rules.Torso), (file.Head, rules.Head),
                (file.ThighClubSide, rules.ThighClubSide), (file.ShinClubSide, rules.ShinClubSide),
                (file.ThighChainSide, rules.ThighChainSide), (file.ShinChainSide, rules.ShinChainSide),
                (GormHeadTests.Drawn.HeadMiddle, GormSkeleton.HeadMiddle),
            },
            pair => Assert.True(Vector3.Distance(pair.Item1, pair.Item2) <= Rounding, $"{pair.Item1} in the file, {pair.Item2} in the rules."));
    }

    // Rays from a player's eyes at the drawn head, from afar and close up, as in GormHeadTests: those that see head or jaw
    // first count as head. Of those that pass it by, from afar next to none do (before this issue 2 to 11 %); close up,
    // where the head zone lies right before the eyes, more than before (9 % from the front, 7 and 4 % from 45 degrees). A
    // zone narrow enough to avoid that (radius 0.34 m) would lose a tenth of the visible heads from afar.
    [Theory]
    [InlineData(0f, false, 0.98f, 0.005f)]
    [InlineData(45f, false, 0.98f, 0.005f)]
    [InlineData(-45f, false, 0.98f, 0.005f)]
    [InlineData(0f, true, 0.96f, 0.1f)]
    [InlineData(45f, true, 0.96f, 0.08f)]
    [InlineData(-45f, true, 0.96f, 0.05f)]
    public void A_shot_at_the_drawn_head_of_the_charge_counts_as_head(float degrees, bool closeUp, float least, float mostPast)
    {
        var tally = new SortedDictionary<string, GormHeadTests.Tally>(StringComparer.Ordinal);
        var all = new GormHeadTests.Tally();
        foreach (var name in new[] { "crash", "miss", "unwarned" })
        {
            var tick = 0;
            Play(name, run =>
            {
                var gorm = run.Gorm;
                if (gorm.Attack != GormAttack.Charge || tick++ % 8 != 0)
                {
                    return;
                }

                var key = gorm.State == GormState.Recovering ? $"{gorm.State} {gorm.ChargeEnding}" : $"{gorm.State}";
                if (!tally.TryGetValue(key, out var state))
                {
                    tally[key] = state = new GormHeadTests.Tally();
                }

                GormHeadTests.Measure(gorm, run.Samples[^1], degrees, closeUp ? [1.4f, 1.8f, 2.5f] : [4f, 8f, 12f], state, all);
            });
        }

        foreach (var (key, state) in tally)
        {
            output.WriteLine($"{key}: {state}");
        }

        output.WriteLine($"all ticks of the charge: {all}");
        Assert.Equal(5, tally.Count);
        Assert.All(tally, pair => Assert.True(pair.Value.Seen > 500, $"{pair.Key}: only {pair.Value.Seen} rays saw the head."));
        Assert.All(tally, pair => Assert.True(pair.Value.HeadShare >= least, $"{pair.Key} from {degrees} degrees: {pair.Value}"));
        Assert.True(all.EmptyShare <= mostPast, $"From {degrees} degrees rays past the head count: {all}");
    }
}
