using Raikasa.Elevated;

namespace Raikasa.Core.Tests.Elevated;

public sealed class HostGuardTests
{
    private static Func<string, string?> Environment(string? githubActions) => name => name == "GITHUB_ACTIONS" ? githubActions : null;

    [Fact]
    public void The_runner_as_an_administrator_may_run_it()
    {
        Assert.Null(HostGuard.Refusal(Environment("true"), isAdministrator: true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("false")]
    [InlineData("1")]
    public void Anywhere_but_a_github_runner_it_refuses_to_run(string? githubActions)
    {
        var refusal = HostGuard.Refusal(Environment(githubActions), isAdministrator: true);

        Assert.Contains("GitHub", refusal);
    }

    [Fact]
    public void Without_administrator_rights_it_refuses_to_run()
    {
        var refusal = HostGuard.Refusal(Environment("true"), isAdministrator: false);

        Assert.Contains("administrator", refusal);
    }
}
