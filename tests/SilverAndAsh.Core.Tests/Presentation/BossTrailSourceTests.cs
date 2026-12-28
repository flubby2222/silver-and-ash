namespace SilverAndAsh.Core.Tests.Presentation;

/// <summary>
/// Issue #1711: the trail of Gorm's bar counts in the game where the tests of <see cref="BossTrailTests"/> count it - after
/// every tick the world went on, forgotten with a new run. The game cannot start without a window, so this reads its source.
/// </summary>
public class BossTrailSourceTests
{
    private static string Source(string file) => File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/" + file));

    [Fact]
    public void The_HUD_counts_the_trail_after_every_tick_the_world_went_on()
    {
        var events = Source("RunEvents.cs");

        // Inside the block of the ticks the world went on in, after the held blows were read.
        Assert.Matches(@"if \(worldWentOn\)\s*\{[^{}]*session\.ComboCrosshair\.Tick\(\);[^{}]*hud\?\.Tick\(session\.GameWorld, session\.Player\);", events);
        Assert.True(
            events.IndexOf("ReadHits(secondsToImpact);", StringComparison.Ordinal)
                < events.IndexOf("hud?.Tick(", StringComparison.Ordinal));
    }

    [Fact]
    public void The_HUD_ticks_draws_and_resets_the_same_trail()
    {
        var hud = Source("Rendering/HudView.cs");

        Assert.Contains("_bossTrail.Tick(Shown(world, player))", hud, StringComparison.Ordinal);
        Assert.Contains("_bossTrail.Light(Shown(world, player))", hud, StringComparison.Ordinal);
        Assert.Contains("_bossTrail.Reset();", hud, StringComparison.Ordinal);
        Assert.Contains("_hud?.Reset();", Source("RunSession.cs"), StringComparison.Ordinal);
    }
}
