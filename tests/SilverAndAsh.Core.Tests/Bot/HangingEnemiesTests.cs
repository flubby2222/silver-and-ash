using System.Numerics;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #670: what the bot mode "stuck" takes for a hanging enemy. Real worlds, tick by tick, with Balance.Default. A
// hang is made by holding an enemy in place (put back before every tick); it walks and collides as in the game.
public class HangingEnemiesTests
{
    private static readonly Balance Balance = Balance.Default;

    // For a crowd that strikes all through the stay: the player must not die of it.
    private static readonly Balance Tough = Balance with { Player = Balance.Player with { MaxHealth = 1_000_000 } };

    // An open hall of 16 by 16 cells with the player in its middle; ghouls and wardens start east of him, apart.
    private const int Size = 18;

    private sealed record Hall(Play Play, Report Report, RoomState Room, Vector3 Middle)
    {
        public GameWorld World => Play.World;

        public void Stand(Func<int, PlayerInput> input) => new HangingEnemies().Stand(
            Play, Report, new HangingEnemies.Place(1, "test"), "hall", Room, new HangingEnemies.Seen(), input);

        /// <summary>The point <paramref name="east"/> m east and <paramref name="south"/> m south of the middle.</summary>
        public Vector3 At(float east, float south = 0f) => Middle + new Vector3(east, 0f, south);
    }

    private static Hall HallWith(int ghouls, int wardens = 0, int skeletons = 0, Balance? balance = null)
    {
        var rows = Enumerable.Range(0, Size).Select(z => string.Concat(Enumerable.Range(0, Size).Select(x =>
            x == 0 || z == 0 || x == Size - 1 || z == Size - 1 ? "#" : x == 8 && z == 8 ? "P" : ".")));
        var level = LevelParser.Parse(string.Join('\n', rows)).WithEnemies(
            Enumerable.Range(0, ghouls).Select(i => (11 + (2 * (i % 3)), 8 - (2 * (i / 3)))), [], null,
            Enumerable.Range(0, wardens).Select(i => (11 + (2 * i), 11)),
            Enumerable.Range(0, skeletons).Select(i => (12 + (2 * i), 5)));
        var open = Enumerable.Range(1, Size - 2).SelectMany(x => Enumerable.Range(1, Size - 2).Select(z => (x, z))).ToList();
        var world = new GameWorld(level, 1, balance ?? Balance, [], [new PlacedRoom(0, RoomKind.Start, "s", 0, 0, Size, Size, 0, open, [], [])]);
        var report = new Report();
        return new Hall(new Play(world, report, "test"), report, world.Rooms[0], world.Player.Position);
    }

    // Behind <front>, seen from the player, so that the two bodies touch.
    private static Vector3 Behind(Hall hall, ITarget front, ITarget back)
    {
        var away = Vector3.Normalize(front.Body.Position - hall.World.Player.Position);
        return front.Body.Position + (away * (front.Body.Radius + back.Body.Radius - 0.02f));
    }

    // Ghoul <k> of <of> on a ring round the player: within its reach (1.6 m), none touching another.
    private static Vector3 OnTheRing(Hall hall, int k, int of) =>
        hall.At(1.45f * MathF.Cos(k * MathF.Tau / of), 1.45f * MathF.Sin(k * MathF.Tau / of));

    private static PlayerInput HoldOnTheRing(Hall hall, int inTheRing)
    {
        for (var k = 0; k < inTheRing; k++)
        {
            Play.PlaceEnemyAt(hall.World.Ghouls[k], OnTheRing(hall, k, inTheRing));
        }

        return PlayerInput.None;
    }

    // Issue #1889: nine round one player attack one after the other, so each waits longer for its turn than the 192 ticks
    // a ghoul may stand still.
    [Fact]
    public void GhoulsThatWaitForTheirTurn_DoNotHang()
    {
        var hall = HallWith(ghouls: 9, balance: Tough);

        hall.Stand(_ => HoldOnTheRing(hall, 9));

        Assert.Equal(0, hall.Report.Findings);
        Assert.True(hall.Report.Counted("ghoul: stood 192 ticks or more waiting for its turn to attack (not counted as hanging)") > 0);
        Assert.All(hall.World.Ghouls, ghoul => Assert.Contains(hall.Play.Events, ev => ev is GhoulStruck struck && struck.GhoulId == ghoul.Id));
    }

    // The line about the longest still spell stays one to act on: a ghoul that waits for its turn would stand there with
    // one tick less than the threshold in every run.
    [Fact]
    public void AGhoulThatWaitsForItsTurn_IsNotTheLongestStillSpell()
    {
        var hall = HallWith(ghouls: 9, balance: Tough);
        var mode = new HangingEnemies();

        mode.Stand(
            hall.Play, hall.Report, new HangingEnemies.Place(1, "test"), "hall", hall.Room, new HangingEnemies.Seen(),
            _ => HoldOnTheRing(hall, 9));

        var longest = mode.Longest("ghoul");
        Assert.NotNull(longest);
        Assert.InRange(longest.Ticks, 1, longest.Threshold / 2);
    }

    // A time between two attacks far longer than the stay: one strikes, and then no turn comes for anybody. They stand in
    // reach and ask for one in every tick, and all of them hang.
    [Fact]
    public void GhoulsWhoseTurnNeverComes_Hang()
    {
        var hall = HallWith(ghouls: 3, balance: Tough with { AttackTurns = Balance.AttackTurns with { Gap = 100f } });

        hall.Stand(_ => HoldOnTheRing(hall, 3));

        Assert.Single(hall.Play.Events.OfType<GhoulWindUp>());
        Assert.Equal(3, hall.Report.Findings);
    }

    // The others take their turns; one far out of reach asks for none.
    [Fact]
    public void AHangingGhoulAmongOnesThatWaitForTheirTurn_StillHangs()
    {
        var hall = HallWith(ghouls: 10, balance: Tough);
        var caught = hall.World.Ghouls[9];

        hall.Stand(_ =>
        {
            Play.PlaceEnemyAt(caught, hall.At(-6f, 4f));
            return HoldOnTheRing(hall, 9);
        });

        Assert.Equal(1, hall.Report.Findings);
        Assert.True(hall.Report.Counted("ghoul: stood 192 ticks or more waiting for its turn to attack (not counted as hanging)") > 0);
        Assert.DoesNotContain(hall.Play.Events, ev => ev is GhoulStruck struck && struck.GhoulId == caught.Id);
    }

    // The enemy 1 asks; it last attacked (since) in tick 100 and waits since tick 140; now is tick 400, and the turns must
    // have gone round within the last 192 ticks (after tick 208).
    [Theory]
    [InlineData("2:300", true)] // another got a turn
    [InlineData("2:150 3:300", true)] // one each
    [InlineData("1:100 2:300", true)] // its own turn is the attack the spell began with
    [InlineData("1:101 2:300", false)] // it got a turn and did not attack
    [InlineData("2:139,300", true)] // one of the two before it began to wait
    [InlineData("2:140,300", false)] // another came twice before it
    [InlineData("2:150 3:200,300", false)]
    [InlineData("2:209", true)]
    [InlineData("2:208", false)] // no turn for anybody for too long
    [InlineData("1:90", false)]
    [InlineData("", false)]
    public void TheTurnOfAWaitingEnemy_MayStillCome(string turns, bool expected)
    {
        var given = turns.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(enemy => enemy.Split(':'))
            .ToDictionary(enemy => int.Parse(enemy[0]), enemy => enemy[1].Split(',').Select(long.Parse).ToList());

        Assert.Equal(expected, TurnQueue.MayStillCome(1, since: 100, waitingSince: 140, now: 400, within: 192, given));
    }

    // What the tool reads of the core: one that asked holds its place for AttackTurnsBalance.KeepPlaceTime (60 ticks); one
    // that is due but has no way to anybody (a bat by a teleporter) waits for no turn.
    [Fact]
    public void WaitingForATurn_IsReadFromTheWorld_AsLongAsThePlaceIsKept()
    {
        var hall = HallWith(ghouls: 3);
        var field = typeof(GameWorld).GetField("_turns", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var turns = (AttackTurns)field!.GetValue(hall.World)!;
        var (first, second, due) = (hall.World.Ghouls[0], hall.World.Ghouls[1], hall.World.Ghouls[2]);
        PlayerInput Away()
        {
            for (var k = 0; k < 3; k++)
            {
                Play.PlaceEnemyAt(hall.World.Ghouls[k], hall.At(-6f, (2f * k) - 2f));
            }

            return PlayerInput.None;
        }

        hall.Play.Face(hall.At(-6f)); // all three in view: one out of it may not ask at once (AttackTurnsBalance.BehindDelay)
        hall.Play.Tick(Away());
        Assert.True(turns.TryTake(first, [hall.World.Player], 30));
        Assert.False(turns.TryTake(second, [hall.World.Player], 30));
        turns.IsDue(due);

        Assert.Equal([second.Id], CoreInternals.Waiting(hall.World).Keys);
        Assert.Equal([first.Id], CoreInternals.TurnsGiven(hall.World));

        for (var i = 0; i < 60; i++)
        {
            hall.Play.Tick(Away());
        }

        Assert.Contains(second.Id, CoreInternals.Waiting(hall.World).Keys);
        hall.Play.Tick(Away());
        Assert.Empty(CoreInternals.Waiting(hall.World));
    }

    // The leap of the stronger ghoul takes a turn as a blow does: it counts as an attack.
    [Fact]
    public void TheAnnouncementOfALeap_IsAnAttack() => Assert.Equal(7, HangingEnemies.Attacker(new GhoulLeapAnnounced(7)));

    [Fact]
    public void TwoGhoulsCaughtAtOneEdge_AreNoQueue_TheOneInFrontHangs()
    {
        var hall = HallWith(ghouls: 2);
        var (front, back) = (hall.World.Ghouls[0], hall.World.Ghouls[1]);
        var caught = hall.At(4f);
        var behind = hall.At(4f + front.Body.Radius + back.Body.Radius - 0.02f);

        hall.Stand(_ =>
        {
            Play.PlaceEnemyAt(front, caught);
            Play.PlaceEnemyAt(back, behind);
            return PlayerInput.None;
        });

        // Both touch each other and neither strikes: the one behind waits, the one in front has nobody to wait for.
        Assert.Equal(1, hall.Report.Findings);
        Assert.DoesNotContain(hall.Play.Events, ev => ev is GhoulWindUp);
    }

    [Fact]
    public void AGhoulBehindOneThatStrikes_Queues()
    {
        var hall = HallWith(ghouls: 2);
        var (front, back) = (hall.World.Ghouls[0], hall.World.Ghouls[1]);

        // Both held: the one in front within his reach of the player, the other against his back for the whole stay.
        hall.Stand(_ =>
        {
            Play.PlaceEnemyAt(front, hall.At(1.5f));
            Play.PlaceEnemyAt(back, Behind(hall, front, back));
            return PlayerInput.None;
        });

        Assert.Equal(0, hall.Report.Findings);
        Assert.Contains(hall.Play.Events, ev => ev is GhoulStruck struck && struck.GhoulId == front.Id);
    }

    [Fact]
    public void ACrossbowSkeletonThatShoots_DoesNotHang()
    {
        var hall = HallWith(ghouls: 0, skeletons: 1);

        hall.Stand(_ => PlayerInput.None);

        Assert.Equal(0, hall.Report.Findings);
        Assert.True(hall.Play.Events.OfType<CrossbowSkeletonShot>().Count() >= 2);
    }

    [Fact]
    public void ACrossbowSkeletonThatCannotGetAwayFromItsSpot_Hangs()
    {
        var hall = HallWith(ghouls: 0, skeletons: 1);
        var skeleton = hall.World.CrossbowSkeletons[0];

        // Too near to shoot, with free floor all round, but held: it runs without getting anywhere.
        hall.Stand(_ =>
        {
            Play.PlaceEnemyAt(skeleton, hall.At(4f));
            return PlayerInput.None;
        });

        Assert.Equal(1, hall.Report.Findings);
        Assert.Equal(CrossbowSkeletonState.Evading, skeleton.State);
    }

    [Fact]
    public void AGhoulBehindACryptWardenThatStrikes_Queues()
    {
        var hall = HallWith(ghouls: 1, wardens: 1);
        var ghoul = hall.World.Ghouls[0];
        var warden = hall.World.CryptWardens[0];

        hall.Stand(_ =>
        {
            Play.PlaceEnemyAt(warden, hall.At(1.5f));
            Play.PlaceEnemyAt(ghoul, Behind(hall, warden, ghoul));
            return PlayerInput.None;
        });

        Assert.Equal(0, hall.Report.Findings);
        Assert.Contains(hall.Play.Events, ev => ev is CryptWardenStruck);
    }

    [Fact]
    public void AGhoulBehindACryptWardenThatOnlyStands_Hangs()
    {
        var hall = HallWith(ghouls: 1, wardens: 1);
        var ghoul = hall.World.Ghouls[0];
        var warden = hall.World.CryptWardens[0];

        // Both held, the warden awake but too far for its blow (2.1 m) and its ring (5 m), the ghoul against its back.
        hall.Stand(_ =>
        {
            Play.PlaceEnemyAt(warden, hall.At(6f));
            Play.PlaceEnemyAt(ghoul, Behind(hall, warden, ghoul));
            return PlayerInput.None;
        });

        // The mode does not watch wardens: were its place in front enough, neither of the two would ever be reported.
        Assert.Equal(CryptWardenState.Advancing, warden.State);
        Assert.DoesNotContain(hall.Play.Events, ev => ev is CryptWardenWindUp or CryptWardenRingWindUp);
        Assert.Equal(1, hall.Report.Findings);
    }

    [Fact]
    public void AnEnemyGoingToAndFro_Hangs()
    {
        var hall = HallWith(ghouls: 1);
        var ghoul = hall.World.Ghouls[0];

        // A metre to and fro, far more than its radius, every half second.
        hall.Stand(tick =>
        {
            Play.PlaceEnemyAt(ghoul, hall.At(tick / 30 % 2 == 0 ? 4f : 5f));
            return PlayerInput.None;
        });

        Assert.Equal(1, hall.Report.Findings);
    }

    [Fact]
    public void AnEnemyThatKeepsReachingNewGround_DoesNotHang()
    {
        var hall = HallWith(ghouls: 1);
        var ghoul = hall.World.Ghouls[0];

        // Past the player, 4 m south of him, 3 cm every tick: never in reach, always somewhere new.
        hall.Stand(tick =>
        {
            Play.PlaceEnemyAt(ghoul, hall.At(-6f + (tick * 0.03f), 4f));
            return PlayerInput.None;
        });

        Assert.Equal(0, hall.Report.Findings);
    }

    // The line about the longest still spell names the seed to play again (issue #699): the seed, not the room.
    [Fact]
    public void TheLongestSpellOfAnArena_NamesItsSeedAndItsRoom()
    {
        const int seed = 11;
        var zero = new LevelZero(RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms")));
        var room = zero.NewRun(seed, Play.Balance).Rooms.First(each => each.Kind == RoomKind.Combat && each.Index != seed);
        var mode = new HangingEnemies();

        mode.InArena(zero, seed, room.Index, new Report(), new HangingEnemies.Seen());

        var longest = mode.Longest("ghoul");
        Assert.NotNull(longest);
        Assert.Equal(seed, longest.Seed);
        Assert.StartsWith($"room {room.Index} ", longest.Place, StringComparison.Ordinal);
    }

    // A ghoul waits 100 ticks pressed against one that strikes, then the front one is gone: the wait counts into its still
    // spell as before, and is told apart (issue #708).
    [Fact]
    public void TheTicksPressedAgainstAnother_AreToldApartInTheLongestSpell()
    {
        const int pressed = 100;
        var hall = HallWith(ghouls: 2);
        var (front, back) = (hall.World.Ghouls[0], hall.World.Ghouls[1]);
        var post = hall.At(4f + front.Body.Radius + back.Body.Radius - 0.02f);
        var mode = new HangingEnemies();

        mode.Stand(
            hall.Play, hall.Report, new HangingEnemies.Place(1, "test"), "hall", hall.Room, new HangingEnemies.Seen(),
            tick =>
            {
                Play.PlaceEnemyAt(front, tick < pressed ? hall.At(4f) : hall.At(-6f, 4f));
                Play.PlaceEnemyAt(back, post);
                return PlayerInput.None;
            });

        var longest = mode.Longest("ghoul");
        Assert.NotNull(longest);
        Assert.Equal(back.Id, longest.EnemyId);
        Assert.Equal(longest.Threshold - 1, longest.Ticks);
        Assert.InRange(longest.Pressed, pressed - 5, pressed);
    }

    // The count starts anew with the still spell: a ghoul that moved on after waiting carries nothing of it over.
    [Fact]
    public void TheTicksPressedBeforeItMovedOn_DoNotCountIntoTheNextSpell()
    {
        const int pressed = 100;
        var hall = HallWith(ghouls: 2);
        var (front, back) = (hall.World.Ghouls[0], hall.World.Ghouls[1]);
        var post = hall.At(4f + front.Body.Radius + back.Body.Radius - 0.02f);
        var mode = new HangingEnemies();

        mode.Stand(
            hall.Play, hall.Report, new HangingEnemies.Place(1, "test"), "hall", hall.Room, new HangingEnemies.Seen(),
            tick =>
            {
                // The one in front moves a tick later: of two spells of the same length the earlier one is kept, and it
                // is the spell of the one behind the test is about.
                Play.PlaceEnemyAt(front, tick <= pressed ? hall.At(4f) : hall.At(-6f, -4f));
                Play.PlaceEnemyAt(back, tick < pressed ? post : hall.At(-6f, 4f));
                return PlayerInput.None;
            });

        var longest = mode.Longest("ghoul");
        Assert.NotNull(longest);
        Assert.Equal(back.Id, longest.EnemyId);
        Assert.True(longest.Ticks > pressed, $"the spell after the move is too short to tell: {longest.Ticks} ticks");
        Assert.Equal(0, longest.Pressed);
    }

    [Theory]
    [InlineData(2f, null, true)] // nearer to the player
    [InlineData(4f, null, false)] // farther and has not attacked
    [InlineData(3f, null, false)] // just as far
    [InlineData(4f, 100L, true)] // farther, attacked in the window
    [InlineData(4f, 99L, false)] // farther, attacked before it
    public void ATouchedEnemy_IsAReasonToWait_IfNearerOrAttacking(float other, long? attacked, bool expected) =>
        Assert.Equal(expected, HangingEnemies.Justifies(3f, other, attacked, 100L));

    [Fact]
    public void WithAMovingPlayer_AHangingEnemyStillHangs()
    {
        var hall = HallWith(ghouls: 1);
        var ghoul = hall.World.Ghouls[0];

        hall.Stand(tick =>
        {
            Play.PlaceEnemyAt(ghoul, hall.At(10f));
            return HangingEnemies.Moving(hall.Play, hall.Middle, tick);
        });

        Assert.Equal(1, hall.Report.Findings);
        Assert.Contains(hall.Play.Events, ev => ev is PlayerJumped);
        Assert.Contains(hall.Play.Events, ev => ev is PlayerDodged);
    }

    [Fact]
    public void TheMovingPlayer_WalksJumpsAndDodges_StaysNear_AndTakesTheSameWayEveryRun()
    {
        static (HangingEnemies.Seen Seen, Vector3 End, float Away) Run()
        {
            var hall = HallWith(ghouls: 1);
            var seen = new HangingEnemies.Seen();
            new HangingEnemies().StandMoving(hall.Play, hall.Report, new HangingEnemies.Place(1, "test"), "hall", hall.Room, seen);
            return (seen, hall.World.Player.Position, Play.Distance(hall.World.Player.Position, hall.Middle));
        }

        var first = Run();
        var second = Run();

        Assert.True(first.Seen.Walked > 0);
        Assert.True(first.Seen.Jumps > 0);
        Assert.True(first.Seen.Dodges > 0);
        Assert.True(first.Away < 8f, $"ended {first.Away} m from where he started");
        Assert.Equal(first.End, second.End);
    }
}
