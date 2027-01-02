using System.Numerics;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.World;
using static SilverAndAsh.Core.Tests.TestKit;

namespace SilverAndAsh.Core.Tests.Bot;

// Issue #708: how high the fight bot has to get over the crypt warden's light ring, by the rule of issue #1780 - whoever
// stands is hit, whoever jumps gets away. Real worlds, tick by tick. The warden is held where it starts.
public class FightRingRuleTests
{
    private const int Side = 15;

    private const int Middle = 7;

    // The warden stands so many cells (2 m each) in front of the player: in reach of its ring, not of its blow.
    private const int Apart = 2;

    private static readonly Balance Values = Tough with
    {
        CryptWarden = Tough.CryptWarden with { MaxHealth = 100_000, Speed = 0f },
    };

    private static float RingHeight => Values.CryptWarden.RingHeight;

    private static float Reach => Values.RaisedStand.Reach;

    // A hall whose floor is at <paramref name="floor"/>, but for the cell of the warden at <paramref name="wardenFloor"/>.
    private static (GameWorld World, CryptWarden Warden, Vector3 Post) Hall(float floor, float wardenFloor, Prop? prop = null)
    {
        var cells = new Cell[Side, Side];
        List<(int X, int Z)> open = [];
        for (var x = 0; x < Side; x++)
        {
            for (var z = 0; z < Side; z++)
            {
                var inside = x is > 0 and < Side - 1 && z is > 0 and < Side - 1;
                var at = (x, z) == (Middle, Middle + Apart) ? wardenFloor : floor;
                cells[x, z] = inside ? new Cell(false, at, at + Cell.DefaultCeilingHeight) : Cell.Wall;
                if (inside)
                {
                    open.Add((x, z));
                }
            }
        }

        var level = new Level(cells, Middle, Middle, wardenCells: [(Middle, Middle + Apart)]);
        var world = new GameWorld(
            prop is { } thing ? level.WithProps([thing]) : level, 1, Values, [],
            [new PlacedRoom(0, RoomKind.Start, "hall", 0, 0, Side, Side, 0, open, [], [])]);
        var warden = world.CryptWardens.Single();
        return (world, warden, warden.Position);
    }

    private static void Run(Play play, CryptWarden warden, Vector3 post, PlayerInput input, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            Play.PlaceEnemyAt(warden, post);
            play.Tick(input);
        }
    }

    private static void UntilTheRing(Play play, CryptWarden warden, Vector3 post)
    {
        for (var tick = 0; tick < 60 * 60 && !warden.IsAnnouncingRing; tick++)
        {
            Run(play, warden, post, PlayerInput.None, 1);
        }

        Assert.True(warden.IsAnnouncingRing, "the warden never announced a ring - the test proves nothing");
    }

    // The height the bot has to have its feet above, counted from the floor it stands on (or has under it in the air).
    private static float ClearAbove(GameWorld world, CryptWarden warden) =>
        new FightThreats(world, Values).Read(world.Player, [warden]).OfType<BlowDanger>().Single(each => each.IsJumpable).ClearAbove;

    [Theory]
    [InlineData(0.8f, 0f)] // on a step above the warden: a full jump from the step
    [InlineData(0f, 0.4f)] // the warden higher up: over its floor, too
    public void StandingBelowTheReach_TheRingHasToBeJumped(float floor, float wardenFloor)
    {
        var (world, warden, post) = Hall(floor, wardenFloor);
        var play = new Play(world, new Report(), "test");
        UntilTheRing(play, warden, post);

        var expected = MathF.Max(floor, wardenFloor) + RingHeight - floor + 0.1f;

        Assert.Equal(expected, ClearAbove(world, warden), 3);
    }

    [Fact]
    public void AboveTheReachOfTheWarden_StandingIsSafe()
    {
        var floor = Reach + 0.5f;
        var (world, warden, post) = Hall(floor, 0f);
        var play = new Play(world, new Report(), "test");
        UntilTheRing(play, warden, post);

        var clear = ClearAbove(world, warden);

        Assert.Equal(RingHeight - floor + 0.1f, clear, 3);
        Assert.True(clear < 0f);
    }

    // In the air the floor under the player is the cell's, but the ring counts from the chair it jumped off.
    [Fact]
    public void JumpingOffAChair_TheRingCountsFromTheChair()
    {
        var chair = new Prop(PropLibrary.Chair, (Middle * 2f) + 1f, (Middle * 2f) + 1f);
        var (world, warden, post) = Hall(0f, 0f, chair);
        var play = new Play(world, new Report(), "test");
        play.PlaceAt(new Vector3(chair.Centre.X, chair.Top, chair.Centre.Y));
        UntilTheRing(play, warden, post);
        Assert.True(world.Player.IsGrounded);
        Assert.Equal(chair.Top, world.Player.Position.Y, 3);
        Assert.Equal(RingHeight + 0.1f, ClearAbove(world, warden), 3);

        Run(play, warden, post, PlayerInput.None with { Jump = true }, 12);

        Assert.False(world.Player.IsGrounded);
        Assert.True(warden.IsAnnouncingRing);
        Assert.Equal(chair.Top + RingHeight + 0.1f, ClearAbove(world, warden), 3);
    }

    // The whole way: a player on a step, the bot plays, the game judges the rings. By the rule before issue #1780 the bot
    // took the step for safe and stood still.
    [Fact]
    public void OnAStepAboveTheWarden_TheBotGetsOverItsRings()
    {
        const float step = 0.8f;
        var (world, warden, post) = Hall(step, 0f);
        var play = new Play(world, new Report(), "test");
        var bot = new FightBot(play, WeaponKind.SilverBlade, Values);

        var fromTheStep = 0;
        var released = 0;
        for (var tick = 0; tick < 120 * 60 && released < 3; tick++)
        {
            var input = bot.Next();
            Play.PlaceEnemyAt(warden, post);
            play.Tick(input);
            if (world.Events.OfType<CryptWardenRingReleased>().Any())
            {
                released++;
                fromTheStep += CoreInternals.LastStoodAt(world.Player) == step ? 1 : 0;
            }
        }

        Assert.Equal(3, released);
        Assert.Equal(3, fromTheStep);
        Assert.All(play.Events.OfType<CryptWardenRingReleased>(), each => Assert.Equal(0, each.PlayersHit));
    }
}
