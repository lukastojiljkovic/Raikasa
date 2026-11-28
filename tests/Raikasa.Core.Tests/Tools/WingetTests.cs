using Raikasa.Core.Tools;

namespace Raikasa.Core.Tests.Tools;

public class WingetTests
{
    [Theory]
    [InlineData("(2/5) Found Example App [Example.App] Version 1.2.3", 2, 5)]
    [InlineData("(0/0)", 0, 0)]
    [InlineData("(999999999/999999999)", 999999999, 999999999)]
    public void The_package_counter_is_read_from_the_start_of_the_line(string line, int index, int count) =>
        Assert.Equal((index, count), Winget.ParseCounter(line));

    [Theory]
    [InlineData("Found Example App (2/5)")]
    [InlineData("No installed package found matching input criteria.")]
    [InlineData("(1000000000/1)")]
    [InlineData("(12345678901/1)")]
    [InlineData("(\u0664/\u0665)")]
    public void Anything_else_is_not_a_counter(string line) =>
        Assert.Null(Winget.ParseCounter(line));

    [Fact]
    public void The_largest_count_of_the_run_is_the_number_of_apps()
    {
        var result = Winget.Classify(0, ["(1/5) Found A [A.A] Version 1", "(2/3) Found B [B.B] Version 2"]);

        Assert.Equal("Updated 5 apps.", result.Summary);
    }

    [Fact]
    public void Apps_that_were_open_make_a_warning_in_plain_language()
    {
        var result = Winget.Classify(unchecked((int)0x8A15002C), []);

        Assert.Equal("Some apps couldn't update, usually because they were open.", result.Summary);
    }

    [Fact]
    public void A_list_of_apps_that_cannot_be_read_is_explained()
    {
        var result = Winget.Classify(unchecked((int)0x8A15000B), []);

        Assert.Equal("winget couldn't read its list of apps.", result.Summary);
    }

    [Fact]
    public void Any_other_failure_names_its_code()
    {
        var result = Winget.Classify(unchecked((int)0x8A150001), []);

        Assert.Equal("It stopped with error 0x8A150001.", result.Summary);
    }
}
