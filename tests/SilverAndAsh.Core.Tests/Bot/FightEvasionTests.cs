using System.Numerics;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #1514: how the fight bot gets out of the way of what is coming, and how it goes round its target. Plain flat
// numbers, no world. The bot stands at (0, 0); what it can do comes from Balance.Default.
public class FightEvasionTests
{
    private static readonly FightMover Mover = FightMover.From(Balance.Default.Player);

    private static readonly IReadOnlyList<Foe> NoFoes = [];

    private static EvasionView View(
        Danger danger, Vector2 intent = default, bool canJump = true, bool canDodge = true,
        Func<Vector2, float>? free = null, Func<Vector2, float>? openness = null) =>
        new(Mover, Vector2.Zero, intent, [danger], free ?? (_ => 5f), openness ?? (_ => 8f), NoFoes, null, canJump, canDodge);

    // A blow all round a point: the warden's ring, a falling stone.
    private static BlowDanger Circle(float x, float z, float reach, float inSeconds, float clearAbove = float.PositiveInfinity) =>
        new(new StrikeZone(new Vector2(x, z), reach, Vector2.UnitY, -1f), inSeconds, clearAbove);

    private static FightMotion Motion(Evasion evasion) =>
        new(Mover, Vector2.Zero, evasion.Direction, evasion.Direction == Vector2.Zero ? 0f : 5f, evasion.Kind);

    [Fact]
    public void WhatTheBotWantsToDo_IsKept_WhenNothingHitsIt()
    {
        var choice = FightEvasion.Choose(View(Circle(10f, 0f, 2f, 0.3f), intent: Vector2.UnitY));

        Assert.Null(choice);
    }

    [Fact]
    public void AWayOutThatWalkingReaches_CostsNoStamina()
    {
        var danger = Circle(0f, 0.5f, 1.5f, 0.5f);

        var choice = FightEvasion.Choose(View(danger));

        Assert.NotNull(choice);
        Assert.Equal(EvadeKind.Walk, choice.Value.Kind);
        Assert.True(choice.Value.Safe);
        Assert.Null(danger.HitAt(Motion(choice.Value)));
    }

    [Fact]
    public void WhenWalkingDoesNotGetClear_AndTheHitIsClose_TheBotDodges()
    {
        var danger = Circle(0f, 0f, 2.5f, 0.3f);

        var choice = FightEvasion.Choose(View(danger));

        Assert.Equal(EvadeKind.Dodge, choice!.Value.Kind);
        Assert.Null(danger.HitAt(Motion(choice.Value)));
    }

    [Fact]
    public void WithoutStaminaForADodge_TheBotStillWalksAway()
    {
        var choice = FightEvasion.Choose(View(Circle(0f, 0.5f, 3f, 0.3f), canDodge: false));

        Assert.Equal(EvadeKind.Walk, choice!.Value.Kind);
        Assert.False(choice.Value.Safe);
        Assert.True(choice.Value.Direction.Y < -0.5f, $"walks {choice.Value.Direction}, away from the middle of the blow");
    }

    [Fact]
    public void WhileThereIsTime_TheDodgeWaits()
    {
        // 6 m to get out within 0.7 s: walking does not make it, but the hit is still further off than the lead time.
        var choice = FightEvasion.Choose(View(Circle(0f, 0f, 6f, 0.7f)));

        Assert.Equal(EvadeKind.Walk, choice!.Value.Kind);
    }

    [Fact]
    public void ABlowNoJumpGetsOver_IsNotJumped()
    {
        // In the air the bot is a little faster, which alone would carry it out: not worth a jump.
        var choice = FightEvasion.Choose(View(Circle(0f, 0f, 1.77f, 0.3f), canDodge: false));

        Assert.Equal(EvadeKind.Walk, choice!.Value.Kind);
    }

    [Fact]
    public void ADodgeThatWouldGetClear_IsNotSpent_BeforeTheHitIsClose()
    {
        // 3.5 m to get out within 0.5 s: a dodge would make it, walking does not - but there is still time.
        var choice = FightEvasion.Choose(View(Circle(0f, 0f, 3.2f, 0.5f)));

        Assert.Equal(EvadeKind.Walk, choice!.Value.Kind);
    }

    [Fact]
    public void ABlow_IsNotJumped_EvenWhereTheFasterWayThroughTheAirWouldCarryOut()
    {
        // 1.6 m to get out within 0.3 s: walking covers 1.5 m, a jump 1.7 m - but a blow is not something to jump over.
        var choice = FightEvasion.Choose(View(Circle(0f, 0f, 1.3f, 0.3f), canDodge: false));

        Assert.Equal(EvadeKind.Walk, choice!.Value.Kind);
        Assert.False(choice.Value.Safe);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void OfTheWaysOut_TheOneOntoOpenGround_IsTaken(float openSide)
    {
        // Every way walks out of the blow; only the ground round the ends on one side is open.
        var choice = FightEvasion.Choose(View(Circle(0f, 0f, 1.5f, 0.6f), openness: spot => spot.X * openSide > 0.1f ? 8f : 3f));

        Assert.True(choice!.Value.Direction.X * openSide > 0.1f, $"walks {choice.Value.Direction}");
    }

    [Fact]
    public void ARetreat_KeepsOutOfTheCorner()
    {
        var foe = new Foe(new Vector2(0f, 2f), 0.4f, null);

        var right = FightRetreat.Choose(Vector2.Zero, [foe], _ => true, openness: spot => spot.X > 0.1f ? 8f : 3f);
        var left = FightRetreat.Choose(Vector2.Zero, [foe], _ => true, openness: spot => spot.X < -0.1f ? 8f : 3f);

        Assert.True(right!.Value.X > 0.1f, $"{right}");
        Assert.True(left!.Value.X < -0.1f, $"{left}");
    }

    [Fact]
    public void AWave_IsJumpedOver_NotDodged()
    {
        var wave = new WaveDanger(new Vector2(0f, 6f), 5.2f, 8f, 12f, 0.4f);

        var choice = FightEvasion.Choose(View(wave));

        Assert.Equal(EvadeKind.Jump, choice!.Value.Kind);
        Assert.Null(wave.HitAt(Motion(choice.Value)));
    }

    [Fact]
    public void AWaveFarAway_IsNotJumpedYet()
    {
        var choice = FightEvasion.Choose(View(new WaveDanger(new Vector2(0f, 11f), 1f, 8f, 12f, 0.4f)));

        Assert.NotEqual(EvadeKind.Jump, choice!.Value.Kind);
    }

    [Fact]
    public void TheSweepingChain_IsDucked()
    {
        // Gorm 4 m ahead looks at the bot; the chain, already swinging, comes from just beside it and reaches 12 m.
        var sweep = new SweepDanger(new Vector2(0f, 4f), -Vector2.UnitY, Vector2.UnitX, -0.5f, MathF.PI / 2f, MathF.PI / 0.6f, 0f, 12f, 1.05f, 1.2f);

        var choice = FightEvasion.Choose(View(sweep, canJump: false));

        Assert.Equal(EvadeKind.Dodge, choice!.Value.Kind);
        Assert.Null(sweep.HitAt(Motion(choice.Value)));
    }

    [Fact]
    public void AFlyingBolt_IsSteppedAside()
    {
        // 12 m/s straight at the bot's chest from 6 m ahead.
        var bolt = new FlyerDanger(new Vector2(0f, 6f), 1.2f, new Vector2(0f, -12f), 0f, 0.15f, 0f, 2f);

        var choice = FightEvasion.Choose(View(bolt));

        Assert.Equal(EvadeKind.Walk, choice!.Value.Kind);
        Assert.True(MathF.Abs(choice.Value.Direction.X) > 0.5f, $"walks {choice.Value.Direction}");
        Assert.Null(bolt.HitAt(Motion(choice.Value)));
    }

    [Fact]
    public void ABoltOverTheHead_OfADuckedBody_IsNoHit()
    {
        var bolt = new FlyerDanger(new Vector2(0f, 2f), 1.4f, new Vector2(0f, -12f), 0f, 0.15f, 0f, 1f);

        Assert.NotNull(bolt.HitAt(new FightMotion(Mover, Vector2.Zero, Vector2.Zero, 0f, EvadeKind.Walk)));
        Assert.Null(bolt.HitAt(new FightMotion(Mover, Vector2.Zero, Vector2.Zero, 0f, EvadeKind.Dodge)));
    }

    [Fact]
    public void GormsCharge_IsSteppedOutOf()
    {
        var charge = new ChargeDanger(new Vector2(0f, 8f), -Vector2.UnitY, 16f, 30f * MathF.PI / 180f, 1.6f, 0.1f, 1.5f);
        Assert.NotNull(charge.HitAt(new FightMotion(Mover, Vector2.Zero, Vector2.Zero, 0f, EvadeKind.Walk)));

        var choice = FightEvasion.Choose(View(charge));

        Assert.True(choice!.Value.Safe);
        Assert.Null(charge.HitAt(Motion(choice.Value)));
    }

    // Review of PR #1549: until he sets off he turns with the body, so a step taken and ended before that does not count.
    [Fact]
    public void GormsWarnedCharge_AimsWhereTheBodyIs_WhenHeSetsOff()
    {
        var warned = Charge(8f, 0.5f);
        var step = new FightMotion(Mover, Vector2.Zero, Vector2.UnitX, 3f, EvadeKind.Walk);

        Assert.NotNull(warned.HitAt(step));
        Assert.Null(Charge(8f, 0f).HitAt(step));
    }

    // Close up the dodge is paid for only when he is about to set off; before that the bot walks.
    [Theory]
    [InlineData(0.24f, false)]
    [InlineData(0.12f, true)]
    public void GormsWarnedCharge_IsDodged_NotBeforeHeIsAboutToSetOff(float inSeconds, bool dodges)
    {
        var choice = FightEvasion.Choose(View(Charge(3f, inSeconds)));

        Assert.Equal(dodges ? EvadeKind.Dodge : EvadeKind.Walk, choice!.Value.Kind);
        Assert.Equal(!dodges, inSeconds > ChargeDanger.StepWindow);
        Assert.True(choice.Value.Safe);
    }

    // A dodge that would already get clear this early is still held back: with a wall behind the bot no walk lasts until
    // the lead time, so only the window keeps the dodge for later.
    [Fact]
    public void GormsWarnedCharge_WithAWallBehind_IsNotDodgedBeforeTheWindow()
    {
        var charge = Charge(3f, 0.2f);
        var view = View(charge, free: direction => direction.Y < -0.1f ? 0.3f : 5f);

        var choice = FightEvasion.Choose(view);

        Assert.Equal(EvadeKind.Walk, choice!.Value.Kind);
        Assert.True(choice.Value.Safe);
    }

    private static ChargeDanger Charge(float metres, float inSeconds) =>
        new(new Vector2(0f, metres), -Vector2.UnitY, 16f, 30f * MathF.PI / 180f, 1.6f, inSeconds, 1.5f);

    [Fact]
    public void OfTwoWaysOut_TheOpenOne_NotTheCorner_IsTaken()
    {
        // Both sides get out of the blow; on the right (positive x) the ground round the end is shut in.
        var choice = FightEvasion.Choose(View(Circle(0f, 0f, 1.5f, 0.6f), openness: spot => spot.X > 0.1f ? 3f : 8f));

        Assert.True(choice!.Value.Direction.X <= 0.01f, $"walks {choice.Value.Direction}");
        var mirrored = FightEvasion.Choose(View(Circle(0f, 0f, 1.5f, 0.6f), openness: spot => spot.X < -0.1f ? 3f : 8f));
        Assert.True(mirrored!.Value.Direction.X >= -0.01f, $"walks {mirrored.Value.Direction}");
    }

    [Fact]
    public void TheCircle_GoesSideways_AtThePreferredDistance()
    {
        var direction = FightCircle.Direction(Vector2.Zero, new Vector2(0f, 2f), 2f, 1);

        Assert.True(MathF.Abs(direction.Y) < 0.01f, $"{direction}");
        Assert.True(MathF.Abs(direction.X) > 0.99f, $"{direction}");
        Assert.True(Vector2.Dot(direction, FightCircle.Direction(Vector2.Zero, new Vector2(0f, 2f), 2f, -1)) < -0.99f);
    }

    [Theory]
    [InlineData(5f, 0.5f)] // too far: leans in
    [InlineData(1f, -0.5f)] // too close: leans out
    public void TheCircle_LeansToThePreferredDistance(float distance, float towards)
    {
        var direction = FightCircle.Direction(Vector2.Zero, new Vector2(0f, distance), 2f, 1);

        Assert.True(towards > 0 ? direction.Y > towards : direction.Y < towards, $"{direction}");
    }

    [Fact]
    public void TheCircle_TurnsRound_WhereTheGroundEnds()
    {
        var target = new Vector2(0f, 2f);
        var ahead = FightCircle.Direction(Vector2.Zero, target, 2f, 1) * FightCircle.Probe;

        Assert.Equal(1, FightCircle.Side(1, Vector2.Zero, target, 2f, _ => true, _ => 8f));
        Assert.Equal(-1, FightCircle.Side(1, Vector2.Zero, target, 2f, end => Vector2.Distance(end, ahead) > 0.1f, _ => 8f));
        Assert.Equal(0, FightCircle.Side(1, Vector2.Zero, target, 2f, _ => false, _ => 8f));
    }

    [Fact]
    public void TheCircle_TurnsAwayFromACorner()
    {
        var target = new Vector2(0f, 2f);
        var ahead = FightCircle.Direction(Vector2.Zero, target, 2f, 1) * FightCircle.Probe;

        var side = FightCircle.Side(1, Vector2.Zero, target, 2f, _ => true, end => Vector2.Distance(end, ahead) < 0.1f ? 3f : 8f);

        Assert.Equal(-1, side);
    }

    [Fact]
    public void RoundAGuardedTarget_TheCircleGoesTowardsItsBack()
    {
        // The target looks to the side the bot would go on (+1): it turns round.
        var target = new Vector2(0f, 2f);
        var ahead = FightCircle.Direction(Vector2.Zero, target, 2f, 1) * FightCircle.Probe;
        var front = Vector2.Normalize(ahead - target);

        Assert.Equal(-1, FightCircle.Side(1, Vector2.Zero, target, 2f, _ => true, _ => 8f, front));
    }

    // Test of PR #1549: the way to the back is the narrower one. Openness must not turn the side round again, or the two
    // rules take turns tick by tick and the bot stays where it is.
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void RoundAGuardedTarget_TheSideStays_ThoughTheOtherIsMoreOpen(int first)
    {
        var from = new Vector2(0f, 3f);
        var front = Vector2.Normalize(new Vector2(0.2f, 1f));
        var side = first;

        for (var call = 0; call < 6; call++)
        {
            side = FightCircle.Side(side, from, Vector2.Zero, 2f, _ => true, spot => spot.X > 0f ? 8f : 5f, front);

            Assert.Equal(-1, side);
        }
    }

    // Walked tick by tick, from in front to behind: there it sways, it does not turn round every other tick.
    [Theory]
    [InlineData(8f, 8f)] // alike open
    [InlineData(8f, 5f)] // one side more open
    public void RoundAGuardedTarget_BehindIt_TheSideDoesNotFlutter(float openRight, float openLeft)
    {
        var from = new Vector2(0.1f, 2.2f);
        var side = 1;
        var turns = new List<int>();

        for (var tick = 0; tick < 300; tick++)
        {
            var next = FightCircle.Side(
                side, from, Vector2.Zero, 2f, _ => true, spot => spot.X > 0f ? openRight : openLeft, Vector2.UnitY);
            if (next != side)
            {
                turns.Add(tick);
            }

            side = next;
            from += FightCircle.Direction(from, Vector2.Zero, 2f, side) * 0.1f;
            if (tick > 100)
            {
                Assert.True(from.Y < 0f, $"tick {tick} at {from}");
            }
        }

        Assert.All(turns.Zip(turns.Skip(1)), pair => Assert.True(pair.Second - pair.First >= 4, string.Join(",", turns)));
    }
}
