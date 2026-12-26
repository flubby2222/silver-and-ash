using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;

namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>The poses of the club's and the whip's own strikes (issue #1379) in even steps, for checks finer than the frames of play (<see cref="PlayedStrikes"/>).</summary>
internal static class DrawnStrike
{
    /// <summary>A strike begun drawn back by <paramref name="windUp"/>, from its first moment to its end, in <paramref name="steps"/> steps. The arm stays drawn back.</summary>
    public static IEnumerable<ArmSwing> Poses(WeaponKind kind, float windUp, int steps)
    {
        var (begin, step, pose) = Strike(kind);
        step(1f, windUp);
        begin(windUp);
        for (var at = 0; at <= steps; at++)
        {
            step(at / (float)steps, windUp);
            yield return pose();
        }
    }

    /// <summary>The arm drawn back from rest to fully charged, without a strike.</summary>
    public static IEnumerable<ArmSwing> WindUps(WeaponKind kind, int steps)
    {
        var (_, step, pose) = Strike(kind);
        for (var at = 0; at <= steps; at++)
        {
            step(1f, at / (float)steps);
            yield return pose();
        }
    }

    private static (Action<float> Begin, Action<float, float> Step, Func<ArmSwing> Pose) Strike(WeaponKind kind)
    {
        if (kind == WeaponKind.Club)
        {
            var club = new ClubStrike();
            return (club.Begin, club.Step, () => club.Pose);
        }

        Assert.Equal(WeaponKind.Whip, kind);
        var whip = new WhipStrike();
        return (whip.Begin, whip.Step, () => whip.Pose);
    }
}
