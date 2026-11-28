using System.Diagnostics.CodeAnalysis;

namespace Raikasa.Elevated;

/// <param name="App">The installed executable, which serves as the worker.</param>
/// <param name="Tool">One tool id to run alone; none runs the whole job.</param>
/// <param name="Report">Where to write the markdown of the run.</param>
public sealed record Options(string App, string? Tool, string? Report)
{
    public const string Usage = "Usage: --app <installed executable> [--tool <tool id>] [--report <markdown file>]";

    public static bool TryParse(string[] args, [NotNullWhen(true)] out Options? options, [NotNullWhen(false)] out string? error)
    {
        var values = new Dictionary<string, string>();
        for (var i = 0; i < args.Length; i += 2)
        {
            var name = args[i];
            if (name is not ("--app" or "--tool" or "--report") || i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]))
            {
                (options, error) = (null, $"'{name}' is not understood, or has no value. {Usage}");
                return false;
            }

            if (!values.TryAdd(name, args[i + 1]))
            {
                (options, error) = (null, $"{name} is given twice. {Usage}");
                return false;
            }
        }

        if (!values.TryGetValue("--app", out var app))
        {
            (options, error) = (null, $"--app is required. {Usage}");
            return false;
        }

        (options, error) = (new Options(app, values.GetValueOrDefault("--tool"), values.GetValueOrDefault("--report")), null);
        return true;
    }
}
