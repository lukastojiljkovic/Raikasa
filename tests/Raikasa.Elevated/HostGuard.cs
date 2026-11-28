namespace Raikasa.Elevated;

/// <summary>
/// The harness starts the installed worker and runs real administrator tools, so it runs only on a GitHub-hosted runner,
/// where the job's account is an administrator and the machine is thrown away afterwards.
/// </summary>
public static class HostGuard
{
    /// <returns>Why the harness must not run here, or <see langword="null"/> when it may.</returns>
    public static string? Refusal(Func<string, string?> environment, bool isAdministrator)
    {
        if (environment("GITHUB_ACTIONS") != "true")
            return "This harness runs real administrator tools, so it runs only on a GitHub Actions runner.";
        if (!isAdministrator)
            return "The runner's account is expected to be an administrator, and this process isn't one.";
        return null;
    }
}
