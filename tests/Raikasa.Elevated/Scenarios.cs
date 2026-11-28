using Raikasa.Core.Catalog;
using Raikasa.Core.Tools;

namespace Raikasa.Elevated;

/// <summary>The ids the job sends, by their ids in <see cref="ToolCatalog"/>.</summary>
public static class Scenarios
{
    /// <summary>Administrator tools that run to the end on a hosted runner and have to succeed.</summary>
    public static IReadOnlyList<Scenario> Subset { get; } =
    [
        new("network-caches", Expectation.Succeeds),
        new("time-sync", Expectation.Succeeds),
        new("windows-temp", Expectation.Succeeds),
        new("print-queue", Expectation.Succeeds),
        new("disk-check", Expectation.Succeeds),
    ];

    /// <summary>A user tool, which the app never sends to the worker, and which the worker has to refuse.</summary>
    public static Scenario Refused { get; } = new("temp-files", Expectation.IsRefused);

    public static IReadOnlyList<Scenario> Default { get; } = [.. Subset, Refused];

    /// <summary>One catalog id, with the expectation its context gives: an administrator tool succeeds, any other is refused.</summary>
    public static Scenario ForTool(string id) =>
        ToolCatalog.Find(id) is { } tool
            ? new(id, tool.Info.RunAs == RunAs.Administrator ? Expectation.Succeeds : Expectation.IsRefused)
            : throw new ArgumentException($"No tool with the id '{id}' is in the catalog.", nameof(id));
}
