using System.Diagnostics;
using System.Globalization;

namespace Raikasa.Elevated;

/// <summary>
/// Starts the worker of an installed copy for the pipe the harness has opened. The runner's account is an administrator
/// with UAC off, so the worker starts elevated without a prompt, which is why this starts it directly.
/// </summary>
public sealed class InstalledWorker(string executable)
{
    private readonly List<Process> _started = [];

    /// <summary>The launch function of the worker client: starts <c>--worker</c> and returns the process id.</summary>
    public int Launch(string pipeName)
    {
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add("--worker");
        start.ArgumentList.Add(pipeName);
        start.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        var process = Process.Start(start) ?? throw new InvalidOperationException("The worker didn't start.");
        lock (_started)
            _started.Add(process);
        return process.Id;
    }

    /// <summary>How the latest worker ended, for the error of a run that has no result.</summary>
    public string? Describe()
    {
        lock (_started)
        {
            return _started.LastOrDefault() switch
            {
                null => "no worker was started",
                { HasExited: true } worker => $"the worker exited with code 0x{worker.ExitCode:X8}",
                _ => "the worker is still running",
            };
        }
    }

    /// <summary>Waits for the workers to end once their pipe is closed, and ends those that don't.</summary>
    public void Stop(TimeSpan wait)
    {
        lock (_started)
        {
            foreach (var worker in _started)
            {
                if (!worker.WaitForExit(wait))
                    worker.Kill(entireProcessTree: true);
                worker.Dispose();
            }

            _started.Clear();
        }
    }
}
