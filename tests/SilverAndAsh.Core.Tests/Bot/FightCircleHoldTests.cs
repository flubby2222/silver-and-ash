using System.Numerics;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #1514, review of PR #1549: two rules that both say "the other side" took turns tick by tick, and the bot trembled
// in one place. The bot moves here, step by step: with fixed inputs the fault does not show.
public class FightCircleHoldTests
{
    private const float Step = 0.1f;

    // Walks `ticks` ticks round a target at the origin with one course and returns the ticks it turned at.
    private static (List<int> Turns, CircleCourse Course) Walk(
        Vector2 from, float preferred, int ticks, Func<Vector2, bool> isFree, Func<Vector2, float> openness, Vector2? front)
    {
        var course = new CircleCourse();
        var turns = new List<int>();
        for (var tick = 0; tick < ticks; tick++)
        {
            var before = course.Side;
            var side = course.Next(tick, from, Vector2.Zero, preferred, isFree, openness, front);
            if (course.Side != before)
            {
                turns.Add(tick);
            }

            if (side != 0)
            {
                from += FightCircle.Direction(from, Vector2.Zero, preferred, side) * Step;
            }
        }

        return (turns, course);
    }

    private static void AssertNoTwoTurnsClose(List<int> turns) =>
        Assert.All(
            turns.Zip(turns.Skip(1)),
            pair => Assert.True(pair.Second - pair.First > CircleCourse.QuickTicks, string.Join(",", turns)));

    // The case of the review: a wall behind the guarded target. The way to its back ends at the wall, a step on the other
    // side it is free again. Without the hold: 84 turns in 84 ticks.
    [Fact]
    public void AtAWallBehindAGuardedTarget_GroundEndsAndBack_DoNotTakeTurns()
    {
        var (turns, course) = Walk(
            new Vector2(2.525f, 0f), 2.525f, 84, end => end.Y > -1.95f, _ => 8f, Vector2.UnitY);

        AssertNoTwoTurnsClose(turns);
        Assert.InRange(turns.Count, 1, 4);
        Assert.True(course.Turns.GroundEnds >= 1, course.Turns.Text());
        Assert.Equal(0, course.Turns.Quick);
    }

    // The same between the open ground and the wall: the more open side ends at it.
    [Fact]
    public void AtAWall_GroundEndsAndOpen_DoNotTakeTurns()
    {
        var (turns, course) = Walk(
            new Vector2(2.525f, 0f), 2.525f, 84, end => end.Y > -1.95f, end => end.Y < 0f ? 8f : 5f, null);

        AssertNoTwoTurnsClose(turns);
        Assert.InRange(turns.Count, 1, 4);
        Assert.Equal(0, course.Turns.Quick);
    }

    // Both sides end in turn: the bot waits where the side it holds ends, it does not turn back and forth.
    [Fact]
    public void WhereBothSidesEndInTurn_TheBotWaits()
    {
        var course = new CircleCourse();
        var turns = 0;
        var waited = 0;
        for (var tick = 0; tick < 60; tick++)
        {
            var before = course.Side;
            var odd = tick % 2;
            var side = course.Next(
                tick, new Vector2(2f, 0f), Vector2.Zero, 2f, end => (end.Y > 0f) == (odd == 0), _ => 8f);
            turns += course.Side != before ? 1 : 0;
            waited += side == 0 ? 1 : 0;
        }

        Assert.InRange(turns, 1, 2);
        Assert.True(waited > 0);
        Assert.Equal(waited, course.Turns.Waited);
    }

    [Fact]
    public void AfterTheHold_TheRulesTurnTheSideAgain()
    {
        var course = new CircleCourse();
        var front = Vector2.UnitY;
        var from = new Vector2(2f, 0f);
        Func<Vector2, bool> wallBelow = end => end.Y > -1f;

        Assert.Equal(-1, course.Next(0, from, Vector2.Zero, 2f, wallBelow, _ => 8f, front));
        Assert.Equal(-1, course.Next(CircleCourse.HoldTicks - 1, from, Vector2.Zero, 2f, _ => true, _ => 8f, front));
        Assert.Equal(1, course.Next(CircleCourse.HoldTicks, from, Vector2.Zero, 2f, _ => true, _ => 8f, front));
        Assert.Equal(new CircleTurns(1, 1, 0, 0), course.Turns);
    }

    // In the real world, tick by tick: a crypt warden with a wall at its back, resting after a blow, so it keeps looking
    // the way it struck. The way to its back runs into the wall.
    [Theory]
    [InlineData(WeaponKind.SilverBlade, 1.3f)]
    [InlineData(WeaponKind.HuntersAxe, 1.3f)]
    public void AWardenWithItsBackToAWall_TheBotDoesNotTremble(WeaponKind weapon, float fromWall)
    {
        var (world, play) = WardenAtTheWall(fromWall);
        var warden = world.CryptWardens.Single();
        var bot = new FightBot(play, weapon, Resting);
        for (var tick = 0; tick < 600 && warden.State != CryptWardenState.Recovering; tick++)
        {
            play.Tick(Core.Input.PlayerInput.None);
        }

        Assert.Equal(CryptWardenState.Recovering, warden.State);
        var facing = warden.Facing;
        var reversals = 0;
        var last = Vector2.Zero;
        for (var tick = 0; tick < 900; tick++)
        {
            var input = bot.Next();
            var walk = new Vector2(
                (world.Player.View.FlatRight.X * input.Move.X) + (world.Player.View.FlatForward.X * input.Move.Y),
                (world.Player.View.FlatRight.Z * input.Move.X) + (world.Player.View.FlatForward.Z * input.Move.Y));
            reversals += Vector2.Dot(walk, last) < -0.5f ? 1 : 0;
            last = walk;
            play.Tick(input);
        }

        Assert.Equal(facing, warden.Facing);
        Assert.True(bot.CircleTurns.Back >= 1 && bot.CircleTurns.GroundEnds >= 1, bot.CircleTurns.Text());
        Assert.True(bot.CircleTurns.Quick == 0, bot.CircleTurns.Text());
        Assert.True(reversals <= 30, $"{reversals} reversals; {bot.CircleTurns.Text()}");
    }

    private static readonly Balance Resting = Tough with
    {
        CryptWarden = Tough.CryptWarden with
        {
            MaxHealth = 100_000, Speed = 0f, AttackReach = 40f, HitReach = 0.1f, SightRange = 40f, WindUpTime = 0.1f,
            RecoverTime = 1000f, RingInterval = 1000f, RingIntervalHurtAllies = 1000f,
        },
    };

    // A square hall, the warden `fromWall` metres before the far wall, the player in the middle: the warden looks at the
    // player, so its back is to the wall.
    private static (GameWorld World, Play Play) WardenAtTheWall(float fromWall)
    {
        const int side = 15;
        const int middle = 7;
        var cells = new Cell[side + 5, side];
        List<(int X, int Z)> hall = [];
        List<(int X, int Z)> boss = [];
        for (var x = 0; x < cells.GetLength(0); x++)
        {
            for (var z = 0; z < side; z++)
            {
                var inHall = x is > 0 and < side - 1 && z is > 0 and < side - 1;
                var inBoss = x is > side and < side + 4 && z is >= 1 and <= 3;
                cells[x, z] = inHall || inBoss ? new Cell(false, Cell.DefaultFloorHeight, Cell.DefaultCeilingHeight) : Cell.Wall;
                (inHall ? hall : inBoss ? boss : null)?.Add((x, z));
            }
        }

        var level = new Level(cells, middle, middle, wardenCells: [(middle, side - 2)]);
        PlacedRoom[] rooms =
        [
            new(0, RoomKind.Start, "hall", 0, 0, side, side, 0, hall, [], []),
            new(1, RoomKind.Boss, "boss", side, 0, 5, side, 1, boss, [], []),
        ];
        var world = new GameWorld(level, 1, Resting, [], rooms);
        var warden = world.CryptWardens.Single();
        warden.PlaceAt(warden.Position with { Z = ((side - 1) * Level.CellSize) - fromWall });
        return (world, new Play(world, new Report(), "test"));
    }
}
