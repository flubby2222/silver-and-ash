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

    // One swing of the axe in the game, held for some ticks and let go: the drawn axe (a point far out on it) before the swing and in every tick of it.
    private static (Vector3 Before, List<Vector3> Swing) AxeSwing(string map, int heldTicks)
    {
        var world = new GameWorld(LevelParser.Parse(map), 1, Balance.Default with { Ghoul = Balance.Default.Ghoul with { MaxHealth = 10_000 } });
        world.Player.EquipMelee(WeaponKind.HuntersAxe);
        var hands = new HandsMotion(world.Player.Id);
        Vector3 Drawn() => Vector3.Transform(new Vector3(0f, 0.05f, 0.3f), hands.Fist(DrawnAxe.ForearmPivot).Unit);
        var (before, swing, swung) = (Drawn(), new List<Vector3>(), false);
        for (var tick = 0; tick < heldTicks + 36; tick++)
        {
            before = swung ? before : Drawn();
            world.Tick(PlayerInput.None with { Melee = tick < heldTicks });
            swung |= world.Events.Any(e => e is MeleeSwung);
            foreach (var gameEvent in world.Events)
            {
                hands.OnEvent(gameEvent);
            }

            hands.Step(Frame, world.Player);
            if (swung)
            {
                swing.Add(Drawn());
            }
        }

        return (before, swing);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(90)]
    public void In_the_game_the_axe_that_hits_sticks_and_the_one_that_misses_runs_on(int heldTicks)
    {
        // Through the real events of the world (issue #1541): the hit has to reach the strike.
        var (_, hit) = AxeSwing("P\nG", heldTicks);
        var (_, miss) = AxeSwing("P\n.", heldTicks);

        Assert.Equal(miss[..8], hit[..8]);
        var stuck = Vector3.Distance(hit[10], hit[13]);
        var through = Vector3.Distance(miss[10], miss[13]);
        Assert.True(stuck < 0.03f && through > 2f * stuck, $"From tick 10 to 13 the axe that hits moves {stuck:0.000} m, the one that misses {through:0.000} m.");
    }

    [Fact]
    public void In_the_game_a_charged_blow_of_the_axe_starts_where_it_was_drawn_back_to()
    {
        // The wind-up has to reach the strike: a charged blow starts from the drawn-back axe and comes down another way than a tap.
        var (before, charged) = AxeSwing("P\n.", heldTicks: 90);
        var (rest, tap) = AxeSwing("P\n.", heldTicks: 1);

        Assert.True(Vector3.Distance(rest, before) > 0.05f, "The axe is not drawn back: the test would see no jump.");
        Assert.True(Vector3.Distance(before, charged[0]) < 0.03f, $"The charged blow begins with a jump of {Vector3.Distance(before, charged[0]):0.000} m.");
        Assert.True(Vector3.Distance(charged[8], tap[8]) > 0.003f, "The charged blow arrives like a tap.");
    }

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
