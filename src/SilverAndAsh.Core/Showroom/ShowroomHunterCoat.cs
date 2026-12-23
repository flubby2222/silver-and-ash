using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation.Coat;

namespace SilverAndAsh.Core.Showroom;

/// <summary>
/// The coat of one showroom hunter going through its loop (issue #1135, <see cref="ShowroomHunterCycle"/>): the picture is
/// drawn now and then, the coat must swing as if stepped every tick. <see cref="Follow"/> steps it through every tick since
/// the last picture. The first time, after the world went back, or after a gap longer than a loop, it starts one loop
/// earlier at rest and steps up to now - so a photo after any number of ticks shows the same coat as a game drawn every
/// frame. Pure presentation, no rule sees it.
/// </summary>
public sealed class ShowroomHunterCoat(CoatRig rig)
{
    private long? _tick;

    /// <summary>The swinging coat, at the tick of the last <see cref="Follow"/>.</summary>
    public CoatSway Sway { get; } = new(rig);

    /// <summary>Steps the coat up to <paramref name="worldTicks"/> and returns where <paramref name="hunter"/> stands then.</summary>
    public HunterPose Follow(long worldTicks, ExhibitHunter hunter, PlayerBalance player)
    {
        var length = ShowroomHunterCycle.Length(player);
        var from = _tick ?? long.MinValue;
        if (_tick is null || worldTicks < from || worldTicks - from > length)
        {
            from = Math.Max(0, worldTicks - length);
            var start = ShowroomHunterCycle.Pose(from, hunter, player);
            Sway.Reset(start.Position, start.Yaw);
        }

        for (var t = from + 1; t <= worldTicks; t++)
        {
            var pose = ShowroomHunterCycle.Pose(t, hunter, player);
            Sway.Step(pose.Position, pose.Yaw);
        }

        _tick = worldTicks;
        return ShowroomHunterCycle.Pose(worldTicks, hunter, player);
    }
}
