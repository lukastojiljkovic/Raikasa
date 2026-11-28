using System.Diagnostics;
using System.Globalization;
using Raikasa.Core.Catalog;
using Raikasa.Core.Engine;
using Raikasa.Core.Tools;

namespace Raikasa.Elevated;

/// <param name="Timeout">How long a tool may run before the worker is asked to stop it.</param>
/// <param name="Grace">How much longer the harness waits for that answer before it gives up on the tool.</param>
public sealed record RunLimits(TimeSpan Timeout, TimeSpan Grace);

/// <summary>Sends each scenario's tool id through an executor, which in the job is the real worker client.</summary>
public static class ElevatedRun
{
    /// <param name="diagnose">Says more about a failed run, such as how the worker process ended. Its text is added to the error.</param>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static async Task<IReadOnlyList<RunRecord>> RunAsync(
        IToolExecutor executor, IEnumerable<Scenario> scenarios, RunLimits limits, Func<string?>? diagnose, CancellationToken cancellationToken)
    {
        var records = new List<RunRecord>();
        var stuck = false;
        foreach (var scenario in scenarios)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // The client serves one request at a time, so a request that never ends blocks every one after it.
            if (stuck)
            {
                records.Add(new RunRecord(scenario, null, [], "Not run: a tool before it never answered.", TimeSpan.Zero));
                continue;
            }

            var (record, neverAnswered) = await RunOneAsync(executor, scenario, limits, diagnose, cancellationToken);
            stuck = neverAnswered;
            records.Add(record);
        }

        return records;
    }

    private static async Task<(RunRecord Record, bool NeverAnswered)> RunOneAsync(
        IToolExecutor executor, Scenario scenario, RunLimits limits, Func<string?>? diagnose, CancellationToken cancellationToken)
    {
        var tool = ToolCatalog.Find(scenario.ToolId) ?? throw new ArgumentException($"No tool with the id '{scenario.ToolId}' is in the catalog.", nameof(scenario));
        var events = new List<ToolEvent>();
        var watch = Stopwatch.StartNew();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        stop.CancelAfter(limits.Timeout);
        Task<ToolResult>? run = null;
        try
        {
            run = executor.RunAsync(tool, new ToolOptions(), new SynchronousProgress<ToolEvent>(events.Add), stop.Token);
            var result = await run.WaitAsync(limits.Timeout + limits.Grace, cancellationToken);
            return (new RunRecord(scenario, result, events, null, watch.Elapsed), false);
        }
        catch (TimeoutException) when (run is { IsCompleted: false })
        {
            // Nobody waits for the abandoned call any more, so a later failure of it must not go unobserved.
            _ = run.ContinueWith(task => task.Exception, TaskContinuationOptions.OnlyOnFaulted);
            var error = $"The tool didn't finish within {Seconds(limits.Timeout)} s, plus {Seconds(limits.Grace)} s to stop.{Diagnosis(diagnose)}";
            return (new RunRecord(scenario, null, events, error, watch.Elapsed), true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return (new RunRecord(scenario, null, events, $"{ex.GetType().Name}: {ex.Message}{Diagnosis(diagnose)}", watch.Elapsed), false);
        }
    }

    private static string Diagnosis(Func<string?>? diagnose) => diagnose?.Invoke() is { Length: > 0 } text ? $" ({text})" : string.Empty;

    private static string Seconds(TimeSpan span) => span.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
}
