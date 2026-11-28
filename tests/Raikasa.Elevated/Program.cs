using System.Security.Principal;
using Raikasa.Core.Worker;

namespace Raikasa.Elevated;

/// <summary>
/// The harness of the elevated integration job. It acts as the app window: it opens the worker pipe, starts the installed
/// worker, sends tool ids and judges the answers. Exit code 0 means every verdict passed, 1 that one did not, 2 that it
/// was not started correctly.
/// </summary>
internal static class Program
{
    private static readonly RunLimits Limits = new(TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(1));

    private static async Task<int> Main(string[] args)
    {
        if (!Options.TryParse(args, out var options, out var error))
            return Usage(error);

        using var identity = WindowsIdentity.GetCurrent();
        if (HostGuard.Refusal(Environment.GetEnvironmentVariable, new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator)) is { } refusal)
            return Usage(refusal);
        if (!File.Exists(options.App))
            return Usage($"{options.App} doesn't exist.");

        IReadOnlyList<Scenario> scenarios;
        try
        {
            scenarios = options.Tool is { } id ? [Scenarios.ForTool(id)] : Scenarios.Default;
        }
        catch (ArgumentException ex)
        {
            return Usage(ex.Message);
        }

        var worker = new InstalledWorker(options.App);
        var client = new WorkerClient(worker.Launch);
        IReadOnlyList<RunRecord> records;
        try
        {
            records = await ElevatedRun.RunAsync(client, scenarios, Limits, worker.Describe, CancellationToken.None);
        }
        finally
        {
            await client.DisposeAsync();
            worker.Stop(TimeSpan.FromSeconds(30));
        }

        var judged = records.Select(Judged.Of).ToList();
        foreach (var one in judged)
        {
            Console.WriteLine($"::group::{one.Run.Scenario.ToolId}");
            foreach (var line in Report.Detail(one))
                Console.WriteLine(line);
            Console.WriteLine("::endgroup::");
        }

        var markdown = Report.Markdown(judged);
        Console.WriteLine(markdown);
        if (options.Report is { } path)
            await File.WriteAllTextAsync(path, markdown);

        var passed = Judge.AllPassed(judged.Select(one => one.Verdict));
        foreach (var one in judged.Where(one => !one.Verdict.Passed))
            Console.WriteLine($"::error title=Elevated integration::{one.Run.Scenario.ToolId}: {one.Verdict.Reason.ReplaceLineEndings(" ")}");
        Console.WriteLine(passed ? "Elevated integration: passed." : "Elevated integration: FAILED.");
        return passed ? 0 : 1;
    }

    private static int Usage(string message)
    {
        Console.Error.WriteLine(message);
        return 2;
    }
}
