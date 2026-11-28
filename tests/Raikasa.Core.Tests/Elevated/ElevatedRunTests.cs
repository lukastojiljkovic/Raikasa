using Raikasa.Core.Catalog;
using Raikasa.Core.Engine;
using Raikasa.Core.Tools;
using Raikasa.Core.Worker;
using Raikasa.Elevated;

namespace Raikasa.Core.Tests.Elevated;

/// <summary>
/// The harness over the real pipe and the real <see cref="WorkerHost"/>, with a fake executor in place of the tools, so
/// that nothing here changes the system. The planted defects are the two the job exists to catch.
/// </summary>
public sealed class ElevatedRunTests : IAsyncDisposable
{
    private static readonly RunLimits Limits = new(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class FakeExecutor(Func<Tool, ToolResult> result) : IToolExecutor
    {
        private readonly List<string> _ran = [];

        public IReadOnlyList<string> Ran
        {
            get
            {
                lock (_ran)
                    return [.. _ran];
            }
        }

        public Task<ToolResult> RunAsync(Tool tool, ToolOptions options, IProgress<ToolEvent> progress, CancellationToken cancellationToken)
        {
            lock (_ran)
                _ran.Add(tool.Info.Id);
            progress.Report(new ToolEvent(ToolEventKind.Status, $"Running {tool.Info.Id}"));
            return Task.FromResult(result(tool));
        }
    }

    private sealed class StubTool(ToolInfo info) : Tool(info)
    {
        public override Task<ToolResult> RunAsync(ToolContext context, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Runs in the executor.");
    }

    private sealed class ThrowingExecutor(Exception error) : IToolExecutor
    {
        public Task<ToolResult> RunAsync(Tool tool, ToolOptions options, IProgress<ToolEvent> progress, CancellationToken cancellationToken) =>
            throw error;
    }

    private sealed class DeafExecutor : IToolExecutor
    {
        public async Task<ToolResult> RunAsync(Tool tool, ToolOptions options, IProgress<ToolEvent> progress, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, CancellationToken.None);
            return ToolResult.Succeeded("Never.");
        }
    }

    private readonly List<Task> _hosts = [];
    private readonly List<WorkerClient> _clients = [];

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
            await client.DisposeAsync();
        await Task.WhenAll(_hosts).WaitAsync(TimeSpan.FromSeconds(10), CancellationToken.None);
    }

    /// <summary>The real client and the real host, joined by a real pipe inside this process.</summary>
    private WorkerClient Worker(Func<string, Tool?> findTool, IToolExecutor executor)
    {
        var client = new WorkerClient(pipeName =>
        {
            _hosts.Add(new WorkerHost(findTool, executor).RunAsync(pipeName, Environment.ProcessId, CancellationToken.None));
            return Environment.ProcessId;
        });
        _clients.Add(client);
        return client;
    }

    private static async Task<IReadOnlyList<Judged>> RunAsync(IToolExecutor executor, IEnumerable<Scenario>? scenarios = null) =>
        [.. (await ElevatedRun.RunAsync(executor, scenarios ?? Scenarios.Default, Limits, null, Ct)).Select(Judged.Of)];

    [Fact]
    public async Task A_worker_that_runs_the_subset_and_refuses_the_user_id_passes()
    {
        var executor = new FakeExecutor(_ => ToolResult.Succeeded("Done."));
        var judged = await RunAsync(Worker(ToolCatalog.Find, executor));

        Assert.All(judged, one => Assert.True(one.Verdict.Passed, $"{one.Run.Scenario.ToolId}: {one.Verdict.Reason}"));
        Assert.True(Judge.AllPassed(judged.Select(one => one.Verdict)));
        Assert.Equal(Scenarios.Default.Select(scenario => scenario.ToolId), judged.Select(one => one.Run.Scenario.ToolId));
        Assert.Equal(Scenarios.Subset.Select(scenario => scenario.ToolId), executor.Ran);
    }

    [Fact]
    public async Task The_events_of_each_run_are_kept()
    {
        var judged = await RunAsync(Worker(ToolCatalog.Find, new FakeExecutor(_ => ToolResult.Succeeded("Done."))), [new Scenario("time-sync", Expectation.Succeeds)]);

        Assert.Equal([new ToolEvent(ToolEventKind.Status, "Running time-sync")], judged.Single().Run.Events);
    }

    // Planted defect 1: a tool of the safe subset fails.

    [Fact]
    public async Task A_failing_tool_of_the_subset_fails_the_job()
    {
        var executor = new FakeExecutor(tool => tool.Info.Id == "time-sync" ? ToolResult.Failed("It stopped with error 0x80070426.", unchecked((int)0x80070426)) : ToolResult.Succeeded("Done."));
        var judged = await RunAsync(Worker(ToolCatalog.Find, executor));

        Assert.False(judged.Single(one => one.Run.Scenario.ToolId == "time-sync").Verdict.Passed);
        Assert.All(judged.Where(one => one.Run.Scenario.ToolId != "time-sync"), one => Assert.True(one.Verdict.Passed));
        Assert.False(Judge.AllPassed(judged.Select(one => one.Verdict)));
    }

    [Theory]
    [InlineData(ToolOutcome.Warning)]
    [InlineData(ToolOutcome.Skipped)]
    public async Task A_tool_that_only_warns_or_skips_does_not_count_as_succeeded(ToolOutcome outcome)
    {
        var executor = new FakeExecutor(tool => tool.Info.Id == "print-queue" ? new ToolResult(outcome, "Not done.") : ToolResult.Succeeded("Done."));
        var judged = await RunAsync(Worker(ToolCatalog.Find, executor));

        Assert.False(Judge.AllPassed(judged.Select(one => one.Verdict)));
    }

    // Planted defect 2: the worker accepts a User id.

    [Fact]
    public async Task A_worker_that_accepts_the_user_id_fails_the_job()
    {
        Tool? FindWithUserIdAccepted(string id) =>
            id == Scenarios.Refused.ToolId ? new StubTool(ToolCatalog.Find(id)!.Info with { RunAs = RunAs.Administrator }) : ToolCatalog.Find(id);

        var executor = new FakeExecutor(_ => ToolResult.Succeeded("Done."));
        var judged = await RunAsync(Worker(FindWithUserIdAccepted, executor));

        var refused = judged.Single(one => one.Run.Scenario.ToolId == Scenarios.Refused.ToolId);
        Assert.False(refused.Verdict.Passed);
        Assert.Contains("accepted", refused.Verdict.Reason);
        Assert.All(judged.Where(one => one != refused), one => Assert.True(one.Verdict.Passed));
        Assert.False(Judge.AllPassed(judged.Select(one => one.Verdict)));
        Assert.Contains(Scenarios.Refused.ToolId, executor.Ran);
    }

    [Fact]
    public async Task The_real_worker_runs_no_tool_for_the_user_id()
    {
        var executor = new FakeExecutor(_ => ToolResult.Succeeded("Done."));

        await RunAsync(Worker(ToolCatalog.Find, executor), [Scenarios.Refused]);

        Assert.Empty(executor.Ran);
    }

    // Runs that don't end with a result

    [Fact]
    public async Task An_executor_that_throws_is_recorded_as_an_error_and_the_run_goes_on()
    {
        var judged = await RunAsync(new ThrowingExecutor(new TimeoutException("The administrator helper didn't start in time.")));

        Assert.Equal(Scenarios.Default.Count, judged.Count);
        Assert.All(judged, one =>
        {
            Assert.Null(one.Run.Result);
            Assert.Contains("TimeoutException", one.Run.Error);
            Assert.Contains("didn't start in time", one.Run.Error);
            Assert.False(one.Verdict.Passed);
        });
    }

    [Fact]
    public async Task What_the_diagnosis_says_is_added_to_an_error()
    {
        var records = await ElevatedRun.RunAsync(
            new ThrowingExecutor(new IOException("The pipe is broken.")), [Scenarios.Subset[0]], Limits, () => "The worker exited with code 5.", Ct);

        Assert.Contains("The pipe is broken.", records.Single().Error);
        Assert.Contains("The worker exited with code 5.", records.Single().Error);
    }

    [Fact]
    public async Task A_tool_that_never_answers_is_recorded_as_an_error_after_the_limits_and_the_rest_do_not_run()
    {
        var limits = new RunLimits(TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(50));

        var records = await ElevatedRun.RunAsync(new DeafExecutor(), Scenarios.Subset.Take(2), limits, null, Ct);

        Assert.Null(records[0].Result);
        Assert.Contains("didn't finish", records[0].Error);
        Assert.Null(records[1].Result);
        Assert.Contains("Not run", records[1].Error);
        Assert.All(records, record => Assert.False(Judged.Of(record).Verdict.Passed));
    }

    [Fact]
    public async Task Stopping_the_harness_is_not_an_error_of_a_tool()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ElevatedRun.RunAsync(new DeafExecutor(), Scenarios.Default, Limits, null, cancellation.Token));
    }
}
