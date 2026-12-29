using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using Xunit.Abstractions;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1683: walking, standing and staggering the rules put Gorm's head where it is drawn - a real Gorm and one player,
/// tick by tick, each tick with the pose and the stride the view draws.
/// </summary>
public class GormWalkHeadTests(ITestOutputHelper output)
{
    // No attack of any kind: he only walks and stands.
    private static readonly Balance NoAttack = Tough with
    {
        Gorm = Tough.Gorm with { NearRange = 0f, FarRange = 0f, ChargeRange = 0f, ChaseThrowTime = 0f },
    };

    // Rules and picture read the same pose: what is left is rounding (the pivots of the model file, metres).
    private const float Rounding = 0.001f;

    // Name, ticks, metres to the player at the start, seconds of stagger.
    private static readonly Dictionary<string, (int Ticks, float Distance, float Stagger)> Moves = new()
    {
        ["walking"] = (120, 14f, 0f),
        ["standing"] = (30, 2.5f, 0f),
        ["staggered"] = (12, 14f, 0.2f),
    };

    [Theory]
    [InlineData("walking", false)]
    [InlineData("walking", true)]
    [InlineData("standing", false)]
    [InlineData("standing", true)]
    [InlineData("staggered", false)]
    [InlineData("staggered", true)]
    public void In_every_tick_the_drawn_head_is_where_the_rules_put_it(string name, bool phase2)
    {
        var (ticks, distance, stagger) = Moves[name];
        var seen = 0;
        var moving = 0;
        var worst = 0f;
        GormStrikeRun.Walk(
            phase2,
            ticks,
            distance,
            NoAttack,
            run =>
            {
                var gorm = run.Gorm;
                var drawn = GormHeadTests.DrawnHead(run);
                var head = gorm.ShotBodies[1];
                seen++;
                moving += gorm.Velocity.LengthSquared() > 0.01f ? 1 : 0;
                worst = MathF.Max(worst, Vector3.Distance(drawn, head.Position + new Vector3(0f, head.Height / 2f, 0f)));
                Assert.Equal(HitZone.BossHead, gorm.ZoneAt(drawn));
            },
            stagger);

        output.WriteLine(FormattableString.Invariant($"{name}: {seen} ticks, {moving} moving, farthest {worst:0.0000} m"));
        Assert.Equal(ticks, seen);
        Assert.Equal(name == "walking" ? ticks : 0, moving);
        Assert.True(worst <= Rounding, FormattableString.Invariant($"Farthest apart: {worst:0.0000} m"));
    }

    // Rays from a player's eyes at the drawn head of his walk, from close up (1.4 to 2.5 m from the middle of his feet) and
    // from afar (4 to 12 m), as in GormHeadTests. Before this issue up to 62 % of them flew past him altogether and as few
    // as 15 % counted as head.
    [Theory]
    [InlineData(false, 0f)]
    [InlineData(false, 45f)]
    [InlineData(false, -45f)]
    [InlineData(true, 0f)]
    [InlineData(true, 45f)]
    [InlineData(true, -45f)]
    public void A_shot_at_the_drawn_head_of_the_walk_counts_as_head(bool phase2, float degrees)
    {
        var close = new GormHeadTests.Tally();
        var far = new GormHeadTests.Tally();
        var tick = 0;
        GormStrikeRun.Walk(phase2, 120, 14f, NoAttack, run =>
        {
            if (tick++ % 8 == 0)
            {
                GormHeadTests.Measure(run.Gorm, run.Samples[^1], degrees, [1.4f, 1.8f, 2.5f], close);
                GormHeadTests.Measure(run.Gorm, run.Samples[^1], degrees, [4f, 8f, 12f], far);
            }
        });

        output.WriteLine($"close: {close}");
        output.WriteLine($"far: {far}");
        Assert.All(new[] { close, far }, tally =>
        {
            Assert.True(tally.Seen > 1000, $"Only {tally.Seen} rays saw the head.");
            Assert.Equal(0, tally.Missed);
            Assert.True(tally.HeadShare >= 0.98f, $"From {degrees} degrees: {tally}");
            Assert.True(tally.EmptyShare <= 0.1f, $"From {degrees} degrees rays past the head count: {tally}");
        });
    }
}
