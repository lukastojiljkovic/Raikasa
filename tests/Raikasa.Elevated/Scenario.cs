namespace Raikasa.Elevated;

/// <summary>What the job requires of one tool id sent to the worker.</summary>
public enum Expectation
{
    /// <summary>An administrator tool: the worker runs it and it succeeds.</summary>
    Succeeds,

    /// <summary>A user tool: the worker refuses the id and runs nothing.</summary>
    IsRefused,
}

public sealed record Scenario(string ToolId, Expectation Expectation);
