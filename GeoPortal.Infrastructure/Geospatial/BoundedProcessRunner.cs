using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace GeoPortal.Infrastructure.Geospatial;

public enum ProcessRunOutcome { Succeeded, FailedStartup, NonZeroExit, Cancelled, TimedOut, TerminationUnconfirmed, DiagnosticLimit }

public sealed record ProcessRunResult(ProcessRunOutcome Outcome, int? ExitCode, string StandardOutput, string StandardError);

/// <summary>Runs a trusted local executable with bounded diagnostics. This is not a sandbox.</summary>
public static class BoundedProcessRunner
{
    public const int MaximumDiagnosticBytesPerStream = 32 * 1024;
    private static readonly TimeSpan TerminationBudget = TimeSpan.FromSeconds(3);

    public static async Task<ProcessRunResult> RunAsync(string executable, IReadOnlyList<string> arguments,
        string workingDirectory, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        if (!Path.IsPathFullyQualified(executable) || !Path.IsPathFullyQualified(workingDirectory))
            throw new ArgumentException("Absolute operator-controlled paths are required.");
        if (timeout <= TimeSpan.Zero || timeout > TimeSpan.FromMinutes(1))
            throw new ArgumentOutOfRangeException(nameof(timeout));
        if (cancellationToken.IsCancellationRequested)
            return new(ProcessRunOutcome.Cancelled, null, "", "");

        using var process = new Process { StartInfo = new ProcessStartInfo(executable)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        }};
        foreach (var argument in arguments)
            process.StartInfo.ArgumentList.Add(argument);
        process.StartInfo.Environment.Clear();
        process.StartInfo.Environment["LC_ALL"] = "C";
        process.StartInfo.Environment["HOME"] = "/nonexistent";
        process.StartInfo.Environment["GDAL_CONFIG_FILE"] = "/dev/null";
        process.StartInfo.Environment["GDAL_DRIVER_PATH"] = "disable";
        process.StartInfo.Environment["OGR_DRIVER_PATH"] = "disable";
        process.StartInfo.Environment["PROJ_NETWORK"] = "OFF";

        try
        {
            if (!process.Start())
                return new(ProcessRunOutcome.FailedStartup, null, "", "");
        }
        catch (Win32Exception)
        {
            return new(ProcessRunOutcome.FailedStartup, null, "", "");
        }

        process.StandardInput.Close();
        using var readStop = new CancellationTokenSource();
        var stdout = DrainAsync(process.StandardOutput.BaseStream, readStop.Token);
        var stderr = DrainAsync(process.StandardError.BaseStream, readStop.Token);
        var completion = Task.WhenAll(process.WaitForExitAsync(), stdout, stderr);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            await completion.WaitAsync(deadline.Token);
        }
        catch (OperationCanceledException)
        {
            var stopOutcome = cancellationToken.IsCancellationRequested ? ProcessRunOutcome.Cancelled : ProcessRunOutcome.TimedOut;
            try
            {
                // An already-exited parent with a live pipe cannot be used to locate its descendants.
                if (process.HasExited && !completion.IsCompleted)
                    return new(ProcessRunOutcome.TerminationUnconfirmed, null, "", "");
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
                await completion.WaitAsync(TerminationBudget);
            }
            catch (Exception error) when (error is InvalidOperationException or Win32Exception or TimeoutException or AggregateException)
            {
                return new(ProcessRunOutcome.TerminationUnconfirmed, null, "", "");
            }
            finally
            {
                await readStop.CancelAsync();
            }
            return new(stopOutcome, process.ExitCode, "", "");
        }

        var output = await stdout;
        var errorOutput = await stderr;
        var outcome = output.Truncated || errorOutput.Truncated ? ProcessRunOutcome.DiagnosticLimit :
            process.ExitCode == 0 ? ProcessRunOutcome.Succeeded : ProcessRunOutcome.NonZeroExit;
        return new(outcome, process.ExitCode, output.Text, errorOutput.Text);
    }

    private static async Task<(string Text, bool Truncated)> DrainAsync(Stream stream, CancellationToken token)
    {
        var kept = new byte[MaximumDiagnosticBytesPerStream];
        var chunk = new byte[4096];
        var length = 0;
        var truncated = false;
        int read;
        while ((read = await stream.ReadAsync(chunk, token)) > 0)
        {
            var count = Math.Min(read, kept.Length - length);
            chunk.AsSpan(0, count).CopyTo(kept.AsSpan(length));
            length += count;
            truncated |= count < read;
        }
        return (Encoding.UTF8.GetString(kept, 0, length), truncated);
    }
}
