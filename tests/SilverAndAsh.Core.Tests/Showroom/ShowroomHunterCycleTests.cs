using System.Numerics;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Showroom;

namespace SilverAndAsh.Core.Tests.Showroom;

/// <summary>The showroom's hunter in its loop (issue #1135): stand, turn right, walk, stop, turn round, walk back, stop, turn ahead.</summary>
public class ShowroomHunterCycleTests
{
    private static readonly ExhibitHunter Hunter = new(new Vector3(4f, 0f, 7f), Vector3.Normalize(new Vector3(1f, 0f, 1f)));
    private static readonly PlayerBalance Player = Balance.Default.Player;
    private static readonly float Ahead = MathF.Atan2(Hunter.Facing.X, Hunter.Facing.Z);
    private static readonly Vector3 Right = new(Hunter.Facing.Z, 0f, -Hunter.Facing.X);

    private static int Length => ShowroomHunterCycle.Length(Player);

    private static int Walk => (Length - ShowroomHunterCycle.StandTicks - (3 * ShowroomHunterCycle.TurnTicks) - (2 * ShowroomHunterCycle.PauseTicks)) / 2;

    [Fact]
    public void It_stands_at_its_place_looking_ahead_at_the_start()
    {
        for (var t = 0; t <= ShowroomHunterCycle.StandTicks; t++)
        {
            var pose = ShowroomHunterCycle.Pose(t, Hunter, Player);
            Assert.Equal(Hunter.Position, pose.Position);
            Assert.Equal(Ahead, pose.Yaw, 5);
        }
    }

    [Fact]
    public void It_turns_to_its_right_and_walks_off_that_way()
    {
        var turned = ShowroomHunterCycle.StandTicks + ShowroomHunterCycle.TurnTicks;
        var pose = ShowroomHunterCycle.Pose(turned, Hunter, Player);
        var walked = ShowroomHunterCycle.Pose(turned + Walk, Hunter, Player);

        Assert.Equal(Right.X, pose.Facing.X, 4);
        Assert.Equal(Right.Z, pose.Facing.Z, 4);
        Assert.Equal(Hunter.Position + (Right * ShowroomHunterCycle.WalkMetres), walked.Position);
        Assert.Equal(pose.Yaw, walked.Yaw, 5);
    }

    [Fact]
    public void It_never_walks_faster_than_a_player()
    {
        var most = Enumerable.Range(1, Length)
            .Max(t => Vector3.Distance(ShowroomHunterCycle.Pose(t, Hunter, Player).Position, ShowroomHunterCycle.Pose(t - 1, Hunter, Player).Position));

        Assert.InRange(most, Player.MaxSpeed / 60f * 0.9f, (Player.MaxSpeed / 60f) + 1e-4f);
    }

    [Fact]
    public void It_comes_back_and_the_loop_starts_again()
    {
        var back = ShowroomHunterCycle.Pose(Length - ShowroomHunterCycle.TurnTicks, Hunter, Player);

        Assert.Equal(Hunter.Position, back.Position);
        Assert.Equal(-Right.X, back.Facing.X, 4);
        Assert.Equal(ShowroomHunterCycle.Pose(0, Hunter, Player), ShowroomHunterCycle.Pose(Length, Hunter, Player));
        Assert.Equal(ShowroomHunterCycle.Pose(170, Hunter, Player), ShowroomHunterCycle.Pose(170 + (2 * Length), Hunter, Player));
    }

    [Fact]
    public void The_loop_follows_the_players_top_speed()
    {
        var slow = Player with { MaxSpeed = Player.MaxSpeed / 2f };

        Assert.True(ShowroomHunterCycle.Length(slow) > Length);
    }
}
