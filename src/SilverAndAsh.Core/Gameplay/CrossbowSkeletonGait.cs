namespace SilverAndAsh.Core.Gameplay;

/// <summary>
/// The fixed times of the crossbow skeleton's movements (issue #334), in ticks. They belong to the film of its movements
/// (the poses are made for them), not to the balancing - what a player has to reckon with stands in <c>balance.json</c>.
/// </summary>
internal static class CrossbowSkeletonGait
{
    /// <summary>A walking step pair takes this long ...</summary>
    public const int WalkPeriod = 34;

    /// <summary>... and a foot is in the air this long of it.</summary>
    public const int WalkSwing = 16;

    /// <summary>The same for running away.</summary>
    public const int RunPeriod = 22;

    /// <summary>The same for running away.</summary>
    public const int RunSwing = 12;

    /// <summary>Taking the crossbow down again after a shot it gave up.</summary>
    public const int BreakOff = 8;

    /// <summary>It turns round before it runs: so long it does not get faster yet ...</summary>
    public const int TurnBeforeRun = 4;

    /// <summary>... and then takes this long to its full speed.</summary>
    public const int RunUp = 14;

    /// <summary>From standing to its walking speed, and back.</summary>
    public const int WalkUp = 24;

    /// <summary>From running to standing.</summary>
    public const int PullUp = 10;

    /// <summary>It backs away at least this long, so it does not twitch at the edge of its range.</summary>
    public const int ShortestEvade = 14;

    /// <summary>With its back to the wall it cowers at least this long.</summary>
    public const int ShortestCorner = 16;

    /// <summary>Collecting itself after backing away, before it raises the crossbow again.</summary>
    public const int Regroup = 18;

    /// <summary>Waiting and walking it looks only every so many ticks whether its bolt would get to the player; always before it spans.</summary>
    public const int LooksEvery = 6;

    /// <summary>It gives up a place to shoot from that it has not reached by then (something stands in its way).</summary>
    public const int LongestStepAside = 480;

    /// <summary>In the last ticks before the shot it follows its target with the aim.</summary>
    public const int AimFollow = 20;

    /// <summary>
    /// True if a foot comes down in tick <paramref name="tick"/> of moving. The left foot swings first (from tick 0), the
    /// right one half a period later.
    /// </summary>
    public static bool FootComesDown(int tick, bool running)
    {
        var (period, swing) = running ? (RunPeriod, RunSwing) : (WalkPeriod, WalkSwing);
        var phase = tick % period;
        return tick > 0 && (phase == swing || (tick >= period / 2 && phase == (swing + (period / 2)) % period));
    }
}
