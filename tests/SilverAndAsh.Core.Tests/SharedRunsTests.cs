namespace SilverAndAsh.Core.Tests;

/// <summary>Issue #1161: the helper for long runs that several test cases share.</summary>
public class SharedRunsTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    // Only a guard against a hang, never a measure of speed: far above what a busy machine needs (issue #1190).
    private static readonly TimeSpan HangGuard = TimeSpan.FromMinutes(2);

    private static int[] Keys => [1, 2, 3, 4];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Both_ways_give_every_case_the_result_of_its_own_run(bool oneAfterAnother)
    {
        var runs = new SharedRuns<int, string>(Keys, key => $"run {key}", oneAfterAnother);

        Assert.Equal(oneAfterAnother, runs.OneAfterAnother);
        Assert.Equal(["run 3", "run 1", "run 4", "run 2"], new[] { 3, 1, 4, 2 }.Select(runs.Get));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_run_runs_once_however_often_it_is_asked_for_and_not_before(bool oneAfterAnother)
    {
        var started = new int[5];
        var runs = new SharedRuns<int, int>(Keys, key =>
        {
            Interlocked.Increment(ref started[key]);
            return key * 10;
        }, oneAfterAnother);
        Assert.Equal(0, started.Sum());

        Assert.Equal(20, runs.Get(2));
        Assert.Equal(20, runs.Get(2));
        Assert.Equal(20, runs.Get(2));

        Assert.Equal(1, started[2]);
    }

    // A test that compares a run with "the same run again" would check nothing if both came from one run.
    [Fact]
    public void Twice_runs_twice_and_not_one_run_for_both_keys()
    {
        var started = 0;
        var runs = SharedRuns.Twice(() => Interlocked.Increment(ref started));

        var first = runs.Get(0);
        var second = runs.Get(1);

        Assert.Equal([1, 2], new[] { first, second }.Order());
        Assert.Equal(first, runs.Get(0));
        Assert.Equal(2, started);
    }

    [Fact]
    public void Side_by_side_the_first_request_starts_every_run_and_the_runs_really_overlap()
    {
        var started = 0;

        // Every run waits until all four have started: only runs that really are on four threads at once get through.
        using var allStarted = new Barrier(Keys.Length);
        var runs = new SharedRuns<int, bool>(Keys, _ =>
        {
            Interlocked.Increment(ref started);
            return allStarted.SignalAndWait(Patience);
        }, false);

        Assert.True(runs.Get(1));
        Assert.True(runs.Get(2));
        Assert.True(runs.Get(3));
        Assert.True(runs.Get(4));
        Assert.Equal(Keys.Length, started);
    }

    [Fact]
    public async Task One_after_another_a_request_runs_only_its_own_run_and_never_two_at_once()
    {
        const int firstKey = 3;
        var started = new List<int>();
        var active = 0;
        var most = 0;

        // Issue #1190: the four requests are not allowed to depend on how busy the machine is. Each asking thread says it
        // is about to ask, and the first run that has to stand in the queue holds on until all four have said so: from
        // then on, a second run could only start by running beside the first. No clock decides whether the four got
        // there; the time limit below is only a guard against a hang.
        using var allAsking = new CountdownEvent(Keys.Length);
        var runs = new SharedRuns<int, int>(Keys, key =>
        {
            lock (started)
            {
                started.Add(key);
            }

            if (key != firstKey)
            {
                Assert.True(allAsking.Wait(HangGuard), "the four requests never all arrived");
            }

            Interlocked.Exchange(ref most, Math.Max(Volatile.Read(ref most), Interlocked.Increment(ref active)));
            Thread.Sleep(20);
            Interlocked.Decrement(ref active);
            return key;
        }, true);

        Assert.Equal(firstKey, runs.Get(firstKey));
        Assert.Equal([firstKey], started);

        // Asked for from four threads of their own at once (not the thread pool, which a busy test run can starve): still one run at a time.
        var requests = Keys.Select(key => Task.Factory.StartNew(
            () =>
            {
                allAsking.Signal();
                return runs.Get(key);
            },
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default));
        await Task.WhenAll(requests).WaitAsync(HangGuard);
        Assert.Equal(1, most);
        Assert.Equal(Keys.Length, started.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_failing_run_fails_only_the_cases_that_ask_for_it_with_the_exception_it_threw(bool oneAfterAnother)
    {
        var runs = new SharedRuns<int, int>(Keys, key => key == 2 ? throw new InvalidOperationException("run 2 failed") : key, oneAfterAnother);

        Assert.Equal(1, runs.Get(1));
        Assert.Equal("run 2 failed", Assert.Throws<InvalidOperationException>(() => runs.Get(2)).Message);
        Assert.Equal("run 2 failed", Assert.Throws<InvalidOperationException>(() => runs.Get(2)).Message);
        Assert.Equal(3, runs.Get(3));
        Assert.Equal(4, runs.Get(4));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_failed_assertion_inside_a_run_reaches_the_case_as_an_assertion_failure(bool oneAfterAnother)
    {
        var runs = new SharedRuns<int, int>(Keys, key =>
        {
            Assert.True(key != 3, "key 3 is wrong");
            return key;
        }, oneAfterAnother);

        Assert.Equal(2, runs.Get(2));
        var failure = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => runs.Get(3));
        Assert.Contains("key 3 is wrong", failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_unknown_key_is_an_error_not_an_empty_result(bool oneAfterAnother)
    {
        var runs = new SharedRuns<int, int>(Keys, key => key, oneAfterAnother);

        Assert.Throws<KeyNotFoundException>(() => runs.Get(99));
    }

    [Fact]
    public async Task Side_by_side_the_runs_start_on_the_default_scheduler_even_when_the_case_asks_from_another_one()
    {
        // A scheduler with a single thread: if StartNew took the scheduler of the caller (TaskScheduler.Current), the
        // runs would queue behind the caller, who waits for them - and nothing would ever finish.
        using var single = new SingleThreadScheduler();
        var seen = new TaskScheduler?[Keys.Length + 1];
        var runs = new SharedRuns<int, int>(Keys, key =>
        {
            seen[key] = TaskScheduler.Current;
            return key;
        }, false);

        var caller = Task.Factory.StartNew(() => Keys.Select(runs.Get).Sum(), CancellationToken.None, TaskCreationOptions.None, single);

        Assert.Equal(Keys.Sum(), await caller.WaitAsync(Patience));
        Assert.All(Keys, key => Assert.Same(TaskScheduler.Default, seen[key]));
    }

    [Fact]
    public void The_default_way_follows_the_environment_variable_that_the_Stryker_script_sets()
    {
        Assert.Equal(SharedRuns.OneAfterAnotherRequested(), new SharedRuns<int, int>(Keys, key => key).OneAfterAnother);
        Assert.Equal("SILVERANDASH_SEQUENTIAL_RUNS", SharedRuns.SequentialVariable);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("1", true)]
    public void One_after_another_is_requested_by_the_variable_being_set(string? value, bool expected)
    {
        var asked = new List<string>();
        var result = SharedRuns.OneAfterAnotherRequested(name =>
        {
            asked.Add(name);
            return name == "SILVERANDASH_SEQUENTIAL_RUNS" ? value : "something else";
        });

        Assert.Equal(expected, result);
        Assert.Equal(["SILVERANDASH_SEQUENTIAL_RUNS"], asked);
    }

    [Fact]
    public void The_Stryker_script_sets_the_variable_for_every_run()
    {
        var script = File.ReadAllText(RepositoryFiles.Find("tools/stryker.ps1"));

        Assert.Contains($"$env:{SharedRuns.SequentialVariable} = '1'", script, StringComparison.Ordinal);
    }

    private sealed class SingleThreadScheduler : TaskScheduler, IDisposable
    {
        private readonly System.Collections.Concurrent.BlockingCollection<Task> _queue = [];
        private readonly Thread _thread;

        public SingleThreadScheduler()
        {
            _thread = new Thread(() =>
            {
                foreach (var task in _queue.GetConsumingEnumerable())
                {
                    TryExecuteTask(task);
                }
            })
            { IsBackground = true };
            _thread.Start();
        }

        public void Dispose() => _queue.CompleteAdding();

        protected override void QueueTask(Task task) => _queue.Add(task);

        protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued) => false;

        protected override IEnumerable<Task> GetScheduledTasks() => _queue.ToArray();
    }
}
