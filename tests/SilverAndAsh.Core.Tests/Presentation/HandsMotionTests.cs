using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Input;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The hands of one player in the first-person view (<see cref="HandsMotion"/>, issue #881): they follow the swings, shots
/// and reloads of their own player only - in online co-op the events of every player come through the same tick (ADR 0003,
/// the finding of the review of PR 883) -, and their trailing behind the turning view stops at its cap.
/// </summary>
public class HandsMotionTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private const float Frame = SimulationClock.SecondsPerTick;

    // A world with the rifle in the hand (the slot after the pistol), and hands that have followed it for a second.
    private static (GameWorld World, HandsMotion Hands) RifleInHand()
    {
        var world = new PhotoStudio(Templates, Balance.Default).Arena('D', 10);
        world.Player.Equip(1, WeaponKind.Rifle);
        world.Tick(PlayerInput.None with { SelectSlot = 1 });
        var hands = new HandsMotion(world.Player.Id);
        for (var tick = 0; tick < SimulationClock.TicksPerSecond; tick++)
        {
            hands.Step(Frame, world.Player);
        }

        return (world, hands);
    }

    private static GameEvent[] SwingAndShot(int playerId) =>
    [
        new MeleeSwung(playerId, Vector3.Zero, Vector3.UnitZ),
        new ShotFired(playerId, Vector3.Zero, Vector3.UnitZ, false, WeaponKind.Rifle),
    ];

    [Fact]
    public void The_hands_belong_to_the_player_they_were_made_for()
    {
        var (world, hands) = RifleInHand();

        Assert.Equal(world.Player.Id, hands.PlayerId);
    }

    [Fact]
    public void The_swing_and_the_shot_of_another_player_leave_the_hands_as_they_are()
    {
        var (world, hands) = RifleInHand();
        Assert.Equal((1f, 0f, 0f), (hands.Swing, hands.Kick, hands.LongKick));

        foreach (var gameEvent in SwingAndShot(world.Player.Id + 1))
        {
            hands.OnEvent(gameEvent);
        }

        hands.Step(Frame, world.Player);
        Assert.Equal((1f, 0f, 0f), (hands.Swing, hands.Kick, hands.LongKick));
    }

    // The other half: the same events of the hands' own player do move them - else the test above would prove nothing.
    [Fact]
    public void The_swing_and_the_shot_of_their_own_player_move_the_hands()
    {
        var (world, hands) = RifleInHand();

        foreach (var gameEvent in SwingAndShot(world.Player.Id))
        {
            hands.OnEvent(gameEvent);
        }

        hands.Step(Frame, world.Player);
        Assert.True(hands.Swing < 1f, $"Swing {hands.Swing}, expected the swing to have started.");
        Assert.True(hands.Kick > 0f, $"Kick {hands.Kick}, expected the kick of the shot.");
        Assert.True(hands.LongKick > 0f, $"LongKick {hands.LongKick}, expected the kick of the rifle.");
    }

    [Fact]
    public void Only_the_own_player_finishing_the_reload_ends_the_reload_motion()
    {
        // The pistol (it has a reload motion of its own), one shot, then R: the hands follow the reload for a while.
        var world = new PhotoStudio(Templates, Balance.Default).Arena('D', 10);
        var hands = new HandsMotion(world.Player.Id);
        world.Tick(PlayerInput.None with { Shoot = true });
        hands.Step(Frame, world.Player);
        world.Tick(PlayerInput.None with { Reload = true });
        hands.Step(Frame, world.Player);
        for (var tick = 0; tick < 10; tick++)
        {
            world.Tick(PlayerInput.None);
            hands.Step(Frame, world.Player);
        }

        Assert.True(world.Player.Ranged.Magazine.IsReloading, "The pistol should still be reloading.");
        var weight = hands.ReloadWeight;
        Assert.True(weight > 0f, $"ReloadWeight {weight}, expected the reload motion to show.");

        hands.OnEvent(new ReloadFinished(world.Player.Id + 1));
        Assert.Equal(weight, hands.ReloadWeight);

        hands.OnEvent(new ReloadFinished(world.Player.Id));
        Assert.Equal(0f, hands.ReloadWeight);
    }

    [Fact]
    public void However_fast_the_view_turns_the_hands_trail_no_further_than_the_cap()
    {
        var (world, hands) = RifleInHand();
        Assert.False(hands.TurnSwayCapped);

        // A quarter turn in one frame: far more than the cap allows.
        world.Player.Look(PlayerInput.None with { Look = new Vector2(MathF.PI / 2f / ControlSettings.MouseSensitivity, 0f) });
        hands.Step(Frame, world.Player);

        Assert.True(hands.TurnSwayCapped);
        Assert.InRange(hands.TurnSway, 0.5f * HandsMotion.MaxTurnSway, HandsMotion.MaxTurnSway);
    }

    // The game draws as many frames as the screen allows (no frame limit): the hands step by each frame's time. However
    // many frames there are, a jerk of the mouse (0.15 radians per tick for six ticks, spread evenly over the frames) makes
    // the hands trail exactly as far as the cap, no less and no more (review of PR 883: with the cap before the catching up,
    // 0.0226 m at 60 frames per second, 0.0244 m at 240).
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(16)]
    public void At_every_frame_rate_a_jerk_makes_the_hands_trail_exactly_as_far_as_the_cap(int framesPerTick)
    {
        var (world, hands) = RifleInHand();
        var jerk = new Vector2(0.15f, -0.15f) / ControlSettings.MouseSensitivity / framesPerTick;
        var most = 0f;
        for (var frame = 0; frame < 6 * framesPerTick; frame++)
        {
            world.Player.Look(PlayerInput.None with { Look = jerk });
            hands.Step(Frame / framesPerTick, world.Player);
            most = MathF.Max(most, hands.TurnSway);
        }

        Assert.True(hands.TurnSwayCapped, $"{framesPerTick} frame(s) per tick: the jerk should hold the hands at their cap.");
        Assert.Equal(HandsMotion.MaxTurnSway, most, 1e-6f);
    }
}
