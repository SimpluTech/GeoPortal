using System.Security.Cryptography;
using System.Text.RegularExpressions;
using GeoPortal.Infrastructure.Storage;

namespace GeoPortal.Infrastructure.Geospatial;

public sealed record OgrToolchainResult(bool CapabilitiesVerified, string Code);

/// <summary>Checks a pre-approved local ogr2ogr binary. Successful probes do not authorise conversion.</summary>
public static partial class OgrToolchainProbe
{
    public static async Task<OgrToolchainResult> CheckAsync(string executable, string sha256, Version expectedVersion,
        string workingDirectory, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsLinux() || !Path.IsPathFullyQualified(executable) ||
            !Path.IsPathFullyQualified(workingDirectory) || sha256.Length != 64 || !sha256.All(Uri.IsHexDigit) ||
            expectedVersion < new Version(3, 10, 0) || expectedVersion.Build < 0 || expectedVersion.Revision != -1)
            return new(false, "invalid_toolchain_configuration");

        try
        {
            // The configured binary, its parent directories and dynamic dependencies must be operator-controlled.
            var file = new FileInfo(executable);
            if (!file.Exists)
                return new(false, "tool_unavailable");
            if (file.LinkTarget is not null)
                return new(false, "tool_identity_mismatch");
            await using var input = LinuxRegularFile.Open(executable);
            if (input.Length is < 1 or > 128 * 1024 * 1024 || !Convert.ToHexString(await SHA256.HashDataAsync(input, cancellationToken))
                .Equals(sha256, StringComparison.OrdinalIgnoreCase))
                return new(false, "tool_identity_mismatch");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new(false, "tool_unavailable");
        }

        var version = await ProbeAsync("--version");
        if (version.Outcome != ProcessRunOutcome.Succeeded)
            return Failure(version);
        var banner = VersionBanner().Match(version.StandardOutput.Trim());
        if (!banner.Success || !Version.TryParse(banner.Groups[1].Value, out var actual) || actual != expectedVersion)
            return new(false, "unsupported_tool_version");

        var help = await ProbeAsync("--help");
        if (help.Outcome != ProcessRunOutcome.Succeeded)
            return Failure(help);
        if (!InputDriverOption().IsMatch(help.StandardOutput))
            return new(false, "driver_selection_unavailable");

        var formats = await ProbeAsync("--formats");
        if (formats.Outcome != ProcessRunOutcome.Succeeded)
            return Failure(formats);
        if (!GeoJsonDriver().IsMatch(formats.StandardOutput) || !GeoPackageDriver().IsMatch(formats.StandardOutput))
            return new(false, "required_drivers_unavailable");
        return new(true, "capabilities_verified");

        async Task<ProcessRunResult> ProbeAsync(string option) =>
            await BoundedProcessRunner.RunAsync(executable, [option], workingDirectory, TimeSpan.FromSeconds(5), cancellationToken);
    }

    private static OgrToolchainResult Failure(ProcessRunResult result) =>
        new(false, result.Outcome switch
        {
            ProcessRunOutcome.Cancelled => "probe_cancelled",
            ProcessRunOutcome.TimedOut => "probe_timeout",
            ProcessRunOutcome.FailedStartup => "tool_startup_failed",
            ProcessRunOutcome.TerminationUnconfirmed => "probe_termination_unconfirmed",
            ProcessRunOutcome.DiagnosticLimit => "probe_diagnostic_limit",
            _ => "tool_probe_failed"
        });

    [GeneratedRegex(@"^GDAL ([0-9]+\.[0-9]+\.[0-9]+)(?:,|\s|$)", RegexOptions.CultureInvariant)]
    private static partial Regex VersionBanner();
    [GeneratedRegex(@"(?:^|[\s\[])-if\s+\S+", RegexOptions.CultureInvariant)]
    private static partial Regex InputDriverOption();
    [GeneratedRegex(@"^[ \t]*GeoJSON[ \t]+-[^\r\n]*\(r[^\r\n)]*\)", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex GeoJsonDriver();
    [GeneratedRegex(@"^[ \t]*GPKG[ \t]+-[^\r\n]*\([^\r\n)]*w[^\r\n)]*\)", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex GeoPackageDriver();
}
