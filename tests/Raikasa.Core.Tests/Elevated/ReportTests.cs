using Raikasa.Core.Tools;
using Raikasa.Elevated;

namespace Raikasa.Core.Tests.Elevated;

public sealed class ReportTests
{
    private static Judged Run(string id, Expectation expectation, ToolResult? result, string? error = null, params ToolEvent[] events) =>
        Judged.Of(new RunRecord(new Scenario(id, expectation), result, events, error, TimeSpan.FromSeconds(2.5)));

    private static ToolResult WithTrace(ToolResult result) =>
        result with { Trace = new ToolTrace(["w32tm.exe /resync (exit code 0x00000000)"], ["Sending resync command to local computer", "The command completed successfully."], null) };

    [Fact]
    public void A_passing_tool_has_one_line()
    {
        var lines = Report.Detail(Run("windows-temp", Expectation.Succeeds, ToolResult.Succeeded("Freed 1 MB (3 files).")));

        var line = Assert.Single(lines);
        Assert.Equal("pass windows-temp (2.5 s): Succeeded: Freed 1 MB (3 files).", line);
    }

    [Fact]
    public void A_failing_tool_shows_why_and_what_it_ran()
    {
        var result = WithTrace(ToolResult.Failed("It stopped with error 0x80070005.", 5));

        var lines = Report.Detail(Run("network-caches", Expectation.Succeeds, result));

        Assert.StartsWith("FAIL network-caches (2.5 s): Failed: It stopped with error 0x80070005.", lines[0]);
        Assert.Contains(lines, line => line.Contains("w32tm.exe /resync (exit code 0x00000000)"));
        Assert.Contains(lines, line => line.Contains("The command completed successfully."));
    }

    [Fact]
    public void The_time_sync_result_is_always_given_in_full()
    {
        var lines = Report.Detail(Run("time-sync", Expectation.Succeeds, WithTrace(ToolResult.Succeeded("Your clock is in sync with the time server."))));

        Assert.Contains("time-sync: outcome=Succeeded error=none issue=none restart=no elapsed=2.5 s", lines);
        Assert.Contains("time-sync: summary=Your clock is in sync with the time server.", lines);
        Assert.Contains("time-sync: command=w32tm.exe /resync (exit code 0x00000000)", lines);
        Assert.Contains("time-sync: output=The command completed successfully.", lines);
    }

    [Fact]
    public void A_failed_time_sync_gives_its_error_code_and_issue()
    {
        var result = ToolResult.Failed("It stopped with error 0x80070426.", unchecked((int)0x80070426), "no-connection");

        var lines = Report.Detail(Run("time-sync", Expectation.Succeeds, result));

        Assert.Contains("time-sync: outcome=Failed error=0x80070426 issue=no-connection restart=no elapsed=2.5 s", lines);
    }

    [Fact]
    public void A_time_sync_that_ended_in_an_error_gives_the_error()
    {
        var lines = Report.Detail(Run("time-sync", Expectation.Succeeds, null, "TimeoutException: The helper didn't start."));

        Assert.Contains("time-sync: outcome=none error=TimeoutException: The helper didn't start.", lines);
    }

    [Fact]
    public void An_error_without_a_result_is_a_failure_with_its_text()
    {
        var lines = Report.Detail(Run("print-queue", Expectation.Succeeds, null, "IOException: The pipe closed."));

        Assert.StartsWith("FAIL print-queue (2.5 s): no result", lines[0]);
        Assert.Contains("IOException: The pipe closed.", lines[0]);
    }

    [Fact]
    public void The_refused_id_reads_as_a_refusal()
    {
        var line = Assert.Single(Report.Detail(Run("temp-files", Expectation.IsRefused, ToolResult.Failed(Judge.RefusalSummary))));

        Assert.StartsWith("pass temp-files (2.5 s): refused", line);
    }

    [Fact]
    public void The_markdown_has_a_row_for_each_run_and_the_time_sync_section()
    {
        var markdown = Report.Markdown(
        [
            Run("windows-temp", Expectation.Succeeds, ToolResult.Succeeded("Freed | 1 MB.")),
            Run("time-sync", Expectation.Succeeds, WithTrace(ToolResult.Succeeded("Your clock is in sync with the time server."))),
            Run("temp-files", Expectation.IsRefused, ToolResult.Succeeded("Ran.")),
        ]);

        Assert.Contains("| Tool | Expected | Outcome | Verdict | Summary |", markdown);
        Assert.Contains("| `windows-temp` | succeeds | Succeeded | pass | Freed \\| 1 MB. |", markdown);
        Assert.Contains("| `temp-files` | refused | Succeeded | FAIL |", markdown);
        Assert.Contains("### Time sync", markdown);
        Assert.Contains("time-sync: outcome=Succeeded", markdown);
        Assert.Contains("1 of 3 failed", markdown);
    }

    [Fact]
    public void The_markdown_of_a_green_job_says_so()
    {
        var markdown = Report.Markdown([Run("windows-temp", Expectation.Succeeds, ToolResult.Succeeded("Done."))]);

        Assert.Contains("All 1 passed", markdown);
        Assert.DoesNotContain("### Time sync", markdown);
    }
}
