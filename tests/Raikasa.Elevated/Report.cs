using System.Globalization;
using System.Text;

namespace Raikasa.Elevated;

/// <summary>The text of a run: lines for the job's log, and the markdown of its summary.</summary>
public static class Report
{
    private const string TimeSync = "time-sync";

    /// <summary>The line of one run. A tool that failed, and the time-sync tool whatever it did, add what they ran and printed.</summary>
    public static IReadOnlyList<string> Detail(Judged judged)
    {
        var (run, verdict) = judged;
        var lines = new List<string> { $"{(verdict.Passed ? "pass" : "FAIL")} {run.Scenario.ToolId} ({Seconds(run.Elapsed)} s): {verdict.Reason}" };
        if (run.Scenario.ToolId == TimeSync)
            lines.AddRange(TimeSyncRecord(run));
        else if (!verdict.Passed)
            lines.AddRange(Trace(run, "  "));
        return lines;
    }

    public static string Markdown(IReadOnlyList<Judged> all)
    {
        var failed = all.Count(one => !one.Verdict.Passed);
        var text = new StringBuilder();
        text.AppendLine("### Elevated integration").AppendLine();
        text.AppendLine(failed == 0 ? $"All {all.Count} passed." : $"{failed} of {all.Count} failed.").AppendLine();
        text.AppendLine("| Tool | Expected | Outcome | Verdict | Summary |").AppendLine("| --- | --- | --- | --- | --- |");
        foreach (var (run, verdict) in all)
        {
            var expected = run.Scenario.Expectation == Expectation.Succeeds ? "succeeds" : "refused";
            var summary = verdict.Passed ? run.Result?.Summary : verdict.Reason;
            text.AppendLine($"| `{run.Scenario.ToolId}` | {expected} | {run.Result?.Outcome.ToString() ?? "none"} | {(verdict.Passed ? "pass" : "FAIL")} | {Cell(summary)} |");
        }

        if (all.FirstOrDefault(one => one.Run.Scenario.ToolId == TimeSync) is { } timeSync)
        {
            text.AppendLine().AppendLine("### Time sync").AppendLine().AppendLine("```text");
            foreach (var line in TimeSyncRecord(timeSync.Run))
                text.AppendLine(line);
            text.AppendLine("```");
        }

        return text.ToString();
    }

    /// <summary>What <c>time-sync</c> did, in full, so that the first runs of the job show whether the clock can be synced on a hosted runner.</summary>
    private static IEnumerable<string> TimeSyncRecord(RunRecord run)
    {
        if (run.Result is not { } result)
        {
            yield return $"{TimeSync}: outcome=none error={run.Error}";
            yield break;
        }

        var code = result.ErrorCode is { } value ? $"0x{value:X8}" : "none";
        yield return $"{TimeSync}: outcome={result.Outcome} error={code} issue={result.IssueId ?? "none"} restart={(result.RestartRequired ? "yes" : "no")} elapsed={Seconds(run.Elapsed)} s";
        yield return $"{TimeSync}: summary={result.Summary}";
        foreach (var command in result.Trace?.Commands ?? [])
            yield return $"{TimeSync}: command={command}";
        foreach (var output in result.Trace?.Output ?? [])
            yield return $"{TimeSync}: output={output}";
    }

    private static IEnumerable<string> Trace(RunRecord run, string indent)
    {
        foreach (var command in run.Result?.Trace?.Commands ?? [])
            yield return $"{indent}command: {command}";
        foreach (var output in run.Result?.Trace?.Output ?? [])
            yield return $"{indent}output: {output}";
    }

    private static string Seconds(TimeSpan span) => span.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture);

    private static string Cell(string? text) => (text ?? string.Empty).Replace("|", "\\|", StringComparison.Ordinal).ReplaceLineEndings(" ");
}
