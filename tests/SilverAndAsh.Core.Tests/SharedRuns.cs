namespace SilverAndAsh.Core.Tests;

/// <summary>
/// Long runs that several test cases share (issue #1161): one run per key, started when the first case asks for any of
/// them. xUnit runs the cases of one class one after the other, so a class whose cases each wait for a long run of
/// their own - or share a few of them - is as slow as the sum of its runs. Here the first <see cref="Get"/> starts
/// every run at once, each on a thread of its own (<see cref="TaskCreationOptions.LongRunning"/>, always on
/// <see cref="TaskScheduler.Default"/>: <c>StartNew</c> alone would use the scheduler the caller happens to run on), and
/// every case waits only for the run it asks for. A failure inside a run (an assertion too) reaches only the cases that
/// ask for that run, as the exception it was. Use it only for runs that share nothing that changes: no mutable
/// <c>static</c>, no file they write, no window.
/// <para>
/// Under Stryker the runs go one after the other instead, each when a case asks for it: Stryker works out which tests
/// reach a mutant from what runs while a test case runs, so a run that a test merely waits for would be counted for
/// the case that started it (a mutant would then look as if no test reached it, or only the wrong one). Stryker is
/// recognised by the variable <see cref="SharedRuns.SequentialVariable"/>, which <c>tools/stryker.ps1</c> sets.
/// </para>
/// </summary>
internal sealed class SharedRuns<TKey, TResult>
    where TKey : notnull
{
    private readonly Lazy<Dictionary<TKey, Func<TResult>>> _gets;

    /// <summary>Runs side by side, unless Stryker is running the tests (<see cref="SharedRuns.OneAfterAnotherRequested()"/>).</summary>
    public SharedRuns(IEnumerable<TKey> keys, Func<TKey, TResult> run)
        : this(keys, run, SharedRuns.OneAfterAnotherRequested())
    {
    }

    /// <summary>The same with the way chosen: <paramref name="oneAfterAnother"/> true runs each run when it is asked for.</summary>
    public SharedRuns(IEnumerable<TKey> keys, Func<TKey, TResult> run, bool oneAfterAnother)
    {
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(run);
        var all = keys.ToList();
        OneAfterAnother = oneAfterAnother;
        _gets = new Lazy<Dictionary<TKey, Func<TResult>>>(() => oneAfterAnother ? InTurn(all, run) : AtOnce(all, run));
    }

    /// <summary>True if the runs go one after the other, each when asked for; false if they all start with the first request.</summary>
    public bool OneAfterAnother { get; }

    /// <summary>The result of the run for <paramref name="key"/>; waits for it, and throws what it threw.</summary>
    public TResult Get(TKey key) => _gets.Value[key]();

    private static Dictionary<TKey, Func<TResult>> AtOnce(List<TKey> keys, Func<TKey, TResult> run) =>
        keys.ToDictionary(
            key => key,
            key =>
            {
                var task = Task.Factory.StartNew(() => run(key), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                return (Func<TResult>)(() => task.GetAwaiter().GetResult());
            });

    private static Dictionary<TKey, Func<TResult>> InTurn(List<TKey> keys, Func<TKey, TResult> run)
    {
        var gate = new object(); // one run at a time, whichever case asks
        return keys.ToDictionary(
            key => key,
            key =>
            {
                var lazy = new Lazy<TResult>(() => run(key));
                return (Func<TResult>)(() =>
                {
                    lock (gate)
                    {
                        return lazy.Value;
                    }
                });
            });
    }
}

/// <summary>What <see cref="SharedRuns{TKey, TResult}"/> needs to know about the way the tests are run.</summary>
internal static class SharedRuns
{
    /// <summary>
    /// The variable that <c>tools/stryker.ps1</c> sets for a Stryker run; the test processes inherit it (measured with
    /// Stryker.NET 5.2 in issue #1161: in the initial run, the coverage run and the mutation runs alike). Stryker's own
    /// <c>STRYKER_MUTANT_ID_CONTROL_VAR</c> does not do: it never reached the test process of the VSTest runner used here.
    /// </summary>
    public const string SequentialVariable = "SILVERANDASH_SEQUENTIAL_RUNS";

    /// <summary>True if the runs are to go one after the other: <see cref="SequentialVariable"/> is set (to anything but nothing).</summary>
    public static bool OneAfterAnotherRequested() => OneAfterAnotherRequested(Environment.GetEnvironmentVariable);

    /// <summary>The same for any source of environment variables.</summary>
    public static bool OneAfterAnotherRequested(Func<string, string?> environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return !string.IsNullOrEmpty(environment(SequentialVariable));
    }

    /// <summary>
    /// The same run twice, under the keys 0 and 1 - for a test that checks that a run repeats exactly. The two really are
    /// two runs of <paramref name="run"/>, side by side (one after the other under Stryker), so the test takes about as
    /// long as one of them. <paramref name="run"/> must share nothing that changes between the two.
    /// </summary>
    public static SharedRuns<int, TResult> Twice<TResult>(Func<TResult> run)
    {
        ArgumentNullException.ThrowIfNull(run);
        return new SharedRuns<int, TResult>([0, 1], _ => run());
    }
}
