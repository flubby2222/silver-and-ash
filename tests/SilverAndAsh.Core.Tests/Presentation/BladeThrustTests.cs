using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Photos;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// The silver blade's thrust with the fist (issue #977): variant E1, forearm 6 cm, 0.364 s. The thrust replaces the swing, so
/// it follows the raw progress of <see cref="HandsMotion.Swing"/> tick by tick, as WeaponView draws it. The pose is measured at
/// the point where the fist holds the blade (the rest position of the grip in the model's space).
/// </summary>
public class BladeThrustTests
{
    private static readonly IReadOnlyList<RoomTemplate> Templates = RoomTemplateParser.LoadAll(RepositoryFiles.Find("assets/rooms"));

    private const float Frame = SimulationClock.SecondsPerTick;
    private const float Tolerance = 2e-3f;

    private static readonly Vector3 Grip = new(-0.18699f, -0.14752f, 0.13271f);

    private static Vector3 GripAt(float progress) => Vector3.Transform(Grip, BladeThrust.Pose(progress));

    [Fact]
    public void The_thrust_takes_0_364_seconds_whatever_the_cooldown()
    {
        // Pure display: when the hit falls is decided by the player's cooldown, not by this time (issue #977).
        Assert.Equal(0.364f, BladeThrust.Seconds);
        Assert.Equal(BladeThrust.Seconds, WeaponPose.SwingSeconds(WeaponKind.SilverBlade, Balance.Default.Melee(WeaponKind.SilverBlade).Cooldown));
        Assert.Equal(BladeThrust.Seconds, WeaponPose.SwingSeconds(WeaponKind.SilverBlade, 3f));
    }

    [Fact]
    public void Only_the_silver_blade_thrusts()
    {
        Assert.True(WeaponPose.Thrusts(WeaponKind.SilverBlade));
        Assert.False(WeaponPose.Thrusts(WeaponKind.Club));
        Assert.False(WeaponPose.Thrusts(WeaponKind.HuntersAxe));
        Assert.False(WeaponPose.Thrusts(WeaponKind.Whip));
        Assert.False(WeaponPose.Thrusts(WeaponKind.Rifle));
    }

    [Fact]
    public void The_fist_holds_the_rest_position_at_both_ends_and_reaches_forward_in_between()
    {
        // The E1 stage: 6 cm of forearm and a quarter turn to the side - the golden points of the accepted picture.
        AssertNear(new Vector3(-0.1398f, -0.2890f, 0.4207f), GripAt(0f));
        AssertNear(new Vector3(-0.2728f, -0.3526f, 0.3793f), GripAt(0.25f));
        AssertNear(new Vector3(0.0187f, -0.2720f, 0.4798f), GripAt(0.5f));
        AssertNear(new Vector3(-0.0968f, -0.3008f, 0.4662f), GripAt(0.75f));
        AssertNear(GripAt(0f), GripAt(1f));
        Assert.Equal(170, BladeThrust.Rows);
    }

    [Fact]
    public void A_progress_outside_zero_to_one_is_held_at_the_ends()
    {
        AssertNear(GripAt(0f), GripAt(-3f));
        AssertNear(GripAt(1f), GripAt(7f));
    }

    [Fact]
    public void Tick_by_tick_the_hands_run_the_thrust_in_0_364_seconds_and_back_to_rest()
    {
        var world = new PhotoStudio(Templates, Balance.Default).Arena('D', 10);
        Assert.Equal(WeaponKind.SilverBlade, world.Player.Melee);
        var hands = new HandsMotion(world.Player.Id);
        hands.Step(Frame, world.Player);
        hands.OnEvent(new MeleeSwung(world.Player.Id, Vector3.Zero, Vector3.UnitZ));
        Assert.Equal(0f, hands.Swing);

        var seconds = 0f;
        var ticks = 0;
        var farthest = 0f;
        var farthestTick = 0;
        while (hands.Swing < 1f && ticks < 100)
        {
            var before = hands.Swing;
            hands.Step(Frame, world.Player);
            ticks++;
            seconds += Frame;

            // The raw progress, not the swing's curve: every tick advances by one frame of the thrust time.
            Assert.Equal(MathF.Min(1f, before + (Frame / BladeThrust.Seconds)), hands.Swing, 5);
            var reach = Vector3.Distance(GripAt(hands.Swing), GripAt(0f));
            if (reach > farthest)
            {
                (farthest, farthestTick) = (reach, ticks);
            }
        }

        Assert.Equal(22, ticks); // ceil(0.364 s * 60 ticks/s)
        Assert.InRange(seconds, BladeThrust.Seconds, BladeThrust.Seconds + Frame);
        Assert.InRange(farthest, 0.13f, 0.30f); // the thrust really leaves the rest position
        Assert.InRange(farthestTick, 8, 16);
        AssertNear(GripAt(0f), GripAt(hands.Swing)); // and ends where it began
    }

    private static void AssertNear(Vector3 expected, Vector3 actual) =>
        Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"expected {expected}, got {actual}.");
}
