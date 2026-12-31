using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Presentation;

/// <summary>
/// The leap of the stronger ghoul as it is shown (issue #1581): the rows of <see cref="GhoulLeapTable"/> by the ticks of
/// <see cref="GhoulLeap"/>, mirrored for every other half stride. Up to the landing a row is the whole pose; after it the ghoul crawls and a row
/// is what is left of the leap on top. Picture only.
/// </summary>
public static class GhoulLeapPose
{
    // Once the claw has hit, the arm lies along the target within so many ticks.
    private const float HitTicks = 4f;

    // The places of the parts on the left and their twins on the right, and of what turns to the side.
    private static readonly (int Left, int Right)[] Twins = [(3, 5), (4, 6), (7, 9), (8, 10), (11, 12)];
    private static readonly int[] Sideways = [14, 15, 16, 17, 18];

    // Torn from the air: the trunk is thrown up, head and jaw fall back, arms and legs are drawn in under it.
    private static readonly GhoulPosture Thrown = GhoulPosture.FromValues(
        [24f, 26f, -34f, 28f, -58f, 12f, -44f, 44f, -30f, 30f, -22f, 24f, 30f, 0.16f, 0f, -14f, 10f, 12f, -8f, 0f]);

    /// <summary>The pose of a ghoul in <paramref name="leap"/> with the crawling of <paramref name="motion"/>.</summary>
    public static GhoulPosture Posture(GhoulLeap leap, GhoulMotion motion)
    {
        ArgumentNullException.ThrowIfNull(leap);
        // The row of the landing itself is still a whole pose; from the next one on it is what is left on top of the crawl.
        var crawls = leap.Phase == GhoulLeapPhase.TurningBack || leap.Ticks > GhoulLeapMotion.LandsAt;
        if (!crawls)
        {
            return GhoulPosture.FromValues(Row(leap));
        }

        var crawl = GhoulPosture.Of(motion with { WindUp = 0f, Lunge = 0f });
        if (leap.Phase == GhoulLeapPhase.TurningBack)
        {
            return crawl;
        }

        var values = crawl.CopyValues();
        var rest = Row(leap);
        for (var i = 0; i < values.Length; i++)
        {
            values[i] += rest[i];
        }

        return GhoulPosture.FromValues(values);
    }

    /// <summary>The pose while it falls out of a leap that was broken off in the air (<see cref="GhoulLeap.IsFalling"/>).</summary>
    public static GhoulPosture Falling(GhoulLeap leap)
    {
        ArgumentNullException.ThrowIfNull(leap);
        return leap.IsMirrored ? GhoulPosture.FromValues(Mirrored(Thrown.CopyValues())) : Thrown;
    }

    private static float[] Row(GhoulLeap leap)
    {
        var values = (float[])GhoulLeapTable.Miss[Math.Min(leap.Ticks, GhoulLeapTable.Miss.Length - 1)].Clone();
        if (leap.Ticks < GhoulLeapTable.FromNear.Length)
        {
            // The hands lie on the floor for long: from nearer and farther it moves on another way over them.
            var (other, amount) = leap.Far < 0.5f
                ? (GhoulLeapTable.FromNear[leap.Ticks], 1f - (2f * leap.Far))
                : (GhoulLeapTable.FromFar[leap.Ticks], (2f * leap.Far) - 1f);
            for (var i = 0; i < values.Length; i++)
            {
                values[i] += (other[i] - values[i]) * amount;
            }
        }

        if (leap.HasHit && leap.Ticks >= GhoulLeapTable.HitFrom)
        {
            var hit = GhoulLeapTable.Hit[Math.Min(leap.Ticks - GhoulLeapTable.HitFrom, GhoulLeapTable.Hit.Length - 1)];
            var amount = Math.Clamp((leap.Ticks - GhoulLeapMotion.StrikesAt + 1) / HitTicks, 0f, 1f);
            for (var i = 0; i < values.Length; i++)
            {
                values[i] += (hit[i] - values[i]) * amount;
            }
        }

        return leap.IsMirrored ? Mirrored(values) : values;
    }

    // Left becomes right, and what turned to one side turns to the other.
    private static float[] Mirrored(float[] values)
    {
        foreach (var (left, right) in Twins)
        {
            (values[left], values[right]) = (values[right], values[left]);
        }

        foreach (var place in Sideways)
        {
            values[place] = -values[place];
        }

        return values;
    }
}
