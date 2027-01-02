namespace SilverAndAsh.Core.Tests.Logging;

/// <summary>
/// Issue #722: which runs go into <c>runs.log</c> is decided in Core (<c>RunLog.AppendRun</c>, <c>GiveOptions.GiveTo</c>),
/// but the calls that get a run there are in Game, which no test runs. Read as text, they are held down here: without one
/// of them every rule of Core stays green while the game writes nothing, or writes a run with <c>--give</c>.
/// </summary>
public class RunLogSourceTests
{
    private static string Source(string file) =>
        File.ReadAllText(RepositoryFiles.Find("src/SilverAndAsh.Game/" + file)).ReplaceLineEndings("\n");

    [Fact]
    public void A_run_is_written_through_AppendRun_with_the_world_it_ran_in()
    {
        Assert.Contains("RunLog.AppendRun(_runLogPath, GameWorld, line)", Source("RunSession.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_run_that_ends_and_a_run_that_is_left_are_both_written()
    {
        Assert.Contains("session.WriteRun(finished);", Source("RunTicks.cs"), StringComparison.Ordinal);
        Assert.Matches(@"GameWorld\.TakeLeaveSummary\(\) is \{ \} left\)\s*\{\s*WriteRun\(left\);", Source("RunSession.cs"));
    }

    [Fact]
    public void Give_hands_its_pieces_to_the_first_world_and_to_every_world_after_it_through_GiveTo()
    {
        var program = Source("Program.cs");

        Assert.Contains("newWorld = (worldSeed, balance) => GiveOptions.GiveTo(plainNew(worldSeed, balance), give, options.GiveEffects);", program, StringComparison.Ordinal);
        Assert.Contains("nextWorld = world => GiveOptions.GiveTo(plainNext(world), give, options.GiveEffects);", program, StringComparison.Ordinal);
    }
}
