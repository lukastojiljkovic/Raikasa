using Raikasa.Core.Catalog;
using Raikasa.Core.Tools;
using Raikasa.Elevated;

namespace Raikasa.Core.Tests.Elevated;

public sealed class ScenariosTests
{
    [Fact]
    public void The_subset_is_the_five_tools_of_the_job()
    {
        Assert.Equal(
            ["network-caches", "time-sync", "windows-temp", "print-queue", "disk-check"],
            Scenarios.Subset.Select(scenario => scenario.ToolId));
        Assert.All(Scenarios.Subset, scenario => Assert.Equal(Expectation.Succeeds, scenario.Expectation));
    }

    [Fact]
    public void Every_tool_of_the_subset_is_an_administrator_tool_of_the_catalog()
    {
        foreach (var scenario in Scenarios.Subset)
            Assert.Equal(RunAs.Administrator, ToolCatalog.Find(scenario.ToolId)?.Info.RunAs);
    }

    [Fact]
    public void The_refused_id_is_a_user_tool_of_the_catalog()
    {
        Assert.Equal(Expectation.IsRefused, Scenarios.Refused.Expectation);
        Assert.Equal(RunAs.User, ToolCatalog.Find(Scenarios.Refused.ToolId)?.Info.RunAs);
    }

    [Fact]
    public void The_job_runs_the_subset_then_the_refused_id()
    {
        Assert.Equal([.. Scenarios.Subset, Scenarios.Refused], Scenarios.Default);
    }

    [Fact]
    public void One_tool_by_id_runs_as_its_context_says()
    {
        Assert.Equal(new Scenario("sfc", Expectation.Succeeds), Scenarios.ForTool("sfc"));
        Assert.Equal(new Scenario("fix-enable-wuauserv", Expectation.Succeeds), Scenarios.ForTool("fix-enable-wuauserv"));
        Assert.Equal(new Scenario("store-cache", Expectation.IsRefused), Scenarios.ForTool("store-cache"));
    }

    [Fact]
    public void An_id_that_is_not_in_the_catalog_is_an_error()
    {
        var error = Assert.Throws<ArgumentException>(() => Scenarios.ForTool("no-such-tool"));

        Assert.Contains("no-such-tool", error.Message);
    }
}
