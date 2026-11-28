using Raikasa.Elevated;

namespace Raikasa.Core.Tests.Elevated;

public sealed class OptionsTests
{
    [Fact]
    public void The_app_is_the_only_required_argument()
    {
        Assert.True(Options.TryParse(["--app", @"C:\Installed\App.exe"], out var options, out var error));

        Assert.Null(error);
        Assert.Equal(new Options(@"C:\Installed\App.exe", null, null), options);
    }

    [Fact]
    public void A_tool_and_a_report_are_read()
    {
        Assert.True(Options.TryParse(["--report", "report.md", "--app", "App.exe", "--tool", "time-sync"], out var options, out _));

        Assert.Equal(new Options("App.exe", "time-sync", "report.md"), options);
    }

    [Theory]
    [InlineData]
    [InlineData("--tool", "sfc")]
    [InlineData("--app")]
    [InlineData("--app", "App.exe", "--tool")]
    [InlineData("--app", "App.exe", "--unknown", "x")]
    [InlineData("--app", "App.exe", "extra")]
    [InlineData("--app", "App.exe", "--app", "Other.exe")]
    [InlineData("--app", "")]
    public void Anything_else_is_an_error_that_says_what_to_pass(params string[] args)
    {
        Assert.False(Options.TryParse(args, out var options, out var error));

        Assert.Null(options);
        Assert.Contains("--app", error);
    }
}
