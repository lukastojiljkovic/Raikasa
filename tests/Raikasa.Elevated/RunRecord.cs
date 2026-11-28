using Raikasa.Core.Tools;

namespace Raikasa.Elevated;

/// <summary>Everything one request to the worker produced: the result and its progress, or why there is no result.</summary>
public sealed record RunRecord(Scenario Scenario, ToolResult? Result, IReadOnlyList<ToolEvent> Events, string? Error, TimeSpan Elapsed);

public sealed record Verdict(bool Passed, string Reason);

public sealed record Judged(RunRecord Run, Verdict Verdict)
{
    public static Judged Of(RunRecord run) => new(run, Judge.Evaluate(run));
}
