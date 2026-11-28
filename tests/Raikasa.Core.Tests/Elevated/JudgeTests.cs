using Raikasa.Core.Tools;
using Raikasa.Elevated;

namespace Raikasa.Core.Tests.Elevated;

public sealed class JudgeTests
{
    private static RunRecord Record(Expectation expectation, ToolResult? result, string? error = null, params ToolEvent[] events) =>
        new(new Scenario("some-tool", expectation), result, events, error, TimeSpan.FromSeconds(1));

    private static ToolResult Refusal() => ToolResult.Failed(Judge.RefusalSummary);

    // A tool that must succeed

    [Fact]
    public void A_succeeded_tool_passes()
    {
        var verdict = Judge.Evaluate(Record(Expectation.Succeeds, ToolResult.Succeeded("Done.")));

        Assert.True(verdict.Passed);
    }

    [Theory]
    [InlineData(ToolOutcome.Warning)]
    [InlineData(ToolOutcome.Failed)]
    [InlineData(ToolOutcome.Skipped)]
    [InlineData(ToolOutcome.Cancelled)]
    public void Any_other_outcome_fails_a_tool_that_must_succeed(ToolOutcome outcome)
    {
        var verdict = Judge.Evaluate(Record(Expectation.Succeeds, new ToolResult(outcome, "It didn't work.")));

        Assert.False(verdict.Passed);
        Assert.Contains(outcome.ToString(), verdict.Reason);
        Assert.Contains("It didn't work.", verdict.Reason);
    }

    [Fact]
    public void An_error_fails_a_tool_that_must_succeed()
    {
        var verdict = Judge.Evaluate(Record(Expectation.Succeeds, null, "The helper didn't start."));

        Assert.False(verdict.Passed);
        Assert.Contains("The helper didn't start.", verdict.Reason);
    }

    [Fact]
    public void A_refusal_fails_a_tool_that_must_succeed()
    {
        var verdict = Judge.Evaluate(Record(Expectation.Succeeds, Refusal()));

        Assert.False(verdict.Passed);
    }

    // An id that must be refused

    [Fact]
    public void The_workers_refusal_passes()
    {
        var verdict = Judge.Evaluate(Record(Expectation.IsRefused, Refusal()));

        Assert.True(verdict.Passed);
    }

    [Theory]
    [InlineData(ToolOutcome.Succeeded)]
    [InlineData(ToolOutcome.Warning)]
    [InlineData(ToolOutcome.Skipped)]
    [InlineData(ToolOutcome.Cancelled)]
    public void An_accepted_id_fails_a_refusal(ToolOutcome outcome)
    {
        var verdict = Judge.Evaluate(Record(Expectation.IsRefused, new ToolResult(outcome, "Ran.")));

        Assert.False(verdict.Passed);
        Assert.Contains("accepted", verdict.Reason);
    }

    [Fact]
    public void A_failure_for_another_reason_is_not_a_refusal()
    {
        Assert.False(Judge.Evaluate(Record(Expectation.IsRefused, ToolResult.Failed("It stopped with error 0x80070005.", 5))).Passed);
        Assert.False(Judge.Evaluate(Record(Expectation.IsRefused, ToolResult.Failed(Judge.RefusalSummary, issueId: "some-issue"))).Passed);
        Assert.False(Judge.Evaluate(Record(Expectation.IsRefused, ToolResult.Failed("Another tool is still running."))).Passed);
    }

    [Fact]
    public void A_run_that_reported_progress_is_not_a_refusal()
    {
        var verdict = Judge.Evaluate(Record(Expectation.IsRefused, Refusal(), null, new ToolEvent(ToolEventKind.Status, "Deleting files")));

        Assert.False(verdict.Passed);
    }

    [Fact]
    public void A_run_that_kept_a_trace_is_not_a_refusal()
    {
        var result = Refusal() with { Trace = new ToolTrace(["tool.exe (exit code 0)"], [], null) };

        Assert.False(Judge.Evaluate(Record(Expectation.IsRefused, result)).Passed);
    }

    [Fact]
    public void An_error_is_not_a_refusal()
    {
        var verdict = Judge.Evaluate(Record(Expectation.IsRefused, null, "The pipe closed."));

        Assert.False(verdict.Passed);
        Assert.Contains("The pipe closed.", verdict.Reason);
    }

    // The job as a whole

    [Fact]
    public void The_job_passes_only_when_every_verdict_passes()
    {
        Verdict pass = new(true, "ok"), fail = new(false, "no");

        Assert.True(Judge.AllPassed([pass, pass]));
        Assert.False(Judge.AllPassed([pass, fail]));
        Assert.False(Judge.AllPassed([fail, pass]));
    }

    [Fact]
    public void A_job_with_nothing_to_judge_does_not_pass()
    {
        Assert.False(Judge.AllPassed([]));
    }
}
