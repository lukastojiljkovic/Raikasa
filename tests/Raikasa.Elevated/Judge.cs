using Raikasa.Core.Tools;

namespace Raikasa.Elevated;

/// <summary>The one place that decides whether a run is green. Nothing else in the job can turn a failure into a pass.</summary>
public static class Judge
{
    /// <summary>What the worker answers to an id that isn't an administrator tool.</summary>
    public const string RefusalSummary = "This tool doesn't run as administrator.";

    public static Verdict Evaluate(RunRecord run) => run.Scenario.Expectation switch
    {
        Expectation.Succeeds => Succeeded(run),
        Expectation.IsRefused => Refused(run),
        _ => throw new ArgumentOutOfRangeException(nameof(run)),
    };

    /// <summary>A job with nothing to judge is not a pass.</summary>
    public static bool AllPassed(IEnumerable<Verdict> verdicts)
    {
        var all = verdicts.ToList();
        return all.Count > 0 && all.All(verdict => verdict.Passed);
    }

    private static Verdict Succeeded(RunRecord run) => run.Result switch
    {
        null => new(false, $"no result: {run.Error}"),
        { Outcome: ToolOutcome.Succeeded } result => new(true, $"{result.Outcome}: {result.Summary}"),
        var result => new(false, $"{result.Outcome}: {result.Summary}"),
    };

    /// <summary>
    /// A refusal is the worker's own answer and nothing more: it failed without an error code or a known issue, it kept no
    /// trace and it reported no progress, because no tool started. Any other failure is not a refusal.
    /// </summary>
    private static Verdict Refused(RunRecord run) => run.Result switch
    {
        null => new(false, $"no result: {run.Error}"),
        { Outcome: ToolOutcome.Failed, ErrorCode: null, IssueId: null, Trace: null, Summary: RefusalSummary } when run.Events.Count == 0 =>
            new(true, $"refused: {RefusalSummary}"),
        { Outcome: ToolOutcome.Failed } result => new(false, $"failed, but not as a refusal: {result.Summary}"),
        var result => new(false, $"accepted: it ended {result.Outcome}: {result.Summary}"),
    };
}
