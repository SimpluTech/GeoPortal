using System.Security.Cryptography;
using GeoPortal.Infrastructure.Geospatial;

namespace GeoPortal.IntegrationTests;

public sealed class GeospatialProcessTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("geoportal-process-");
    private const string Python = "/usr/bin/python3";

    [Fact]
    public async Task Runs_with_literal_arguments_without_inherited_environment()
    {
        var marker = $"GEOPORTAL_TEST_ENV_{Guid.NewGuid():N}";
        Environment.SetEnvironmentVariable(marker, "synthetic marker");
        const string literal = "$(touch unexpected); 'quoted' \"value\"";
        ProcessRunResult result;
        try
        {
            result = await Run(["-c",
                "import os,sys; assert sys.argv[2] not in os.environ; assert 'PATH' not in os.environ; assert os.environ['PROJ_NETWORK']=='OFF'; print(sys.argv[1])",
                literal, marker]);
        }
        finally { Environment.SetEnvironmentVariable(marker, null); }
        Assert.Equal(ProcessRunOutcome.Succeeded, result.Outcome);
        Assert.Equal(literal, result.StandardOutput.TrimEnd());
        Assert.False(File.Exists(Path.Combine(_directory.FullName, "unexpected")));
    }

    [Fact]
    public async Task Binds_both_diagnostics_and_classifies_non_zero_or_missing_executable()
    {
        var excess = await Run(["-c", "import sys; print('o'*100000); print('e'*100000, file=sys.stderr)"]);
        Assert.Equal(ProcessRunOutcome.DiagnosticLimit, excess.Outcome);
        Assert.Equal(BoundedProcessRunner.MaximumDiagnosticBytesPerStream, excess.StandardOutput.Length);
        Assert.Equal(BoundedProcessRunner.MaximumDiagnosticBytesPerStream, excess.StandardError.Length);
        var fail = await Run(["-c", "raise SystemExit(17)"]);
        Assert.Equal(ProcessRunOutcome.NonZeroExit, fail.Outcome);
        Assert.Equal(17, fail.ExitCode);
        var missing = await BoundedProcessRunner.RunAsync(Path.Combine(_directory.FullName, "missing"), [],
            _directory.FullName, TimeSpan.FromSeconds(3));
        Assert.Equal(ProcessRunOutcome.FailedStartup, missing.Outcome);
    }

    [Fact]
    public async Task Timeout_is_bounded()
    {
        var result = await BoundedProcessRunner.RunAsync(Python, ["-c", "import time; time.sleep(30)"],
            _directory.FullName, TimeSpan.FromMilliseconds(400));
        Assert.Equal(ProcessRunOutcome.TimedOut, result.Outcome);
    }

    [Fact]
    public async Task Cancellation_stops_a_live_parent_and_its_child()
    {
        using var cancellation = new CancellationTokenSource();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var pidFile = Path.Combine(_directory.FullName, "pids");
        var run = BoundedProcessRunner.RunAsync(Python, ["-c",
            "import os,sys,time,subprocess; child=subprocess.Popen([sys.executable,'-c','import time; time.sleep(30)']); open(sys.argv[1]+'.tmp','w').write(f'{os.getpid()} {child.pid}'); os.replace(sys.argv[1]+'.tmp', sys.argv[1]); time.sleep(30)",
            pidFile], _directory.FullName, TimeSpan.FromSeconds(20), cancellation.Token);
        int[] pids;
        try { pids = await ReadPidsAsync(pidFile, deadline.Token); }
        finally { await cancellation.CancelAsync(); }
        Assert.Equal(ProcessRunOutcome.Cancelled, (await run.WaitAsync(deadline.Token)).Outcome);
        foreach (var pid in pids)
        {
            var stat = $"/proc/{pid}/stat";
            while (File.Exists(stat))
            {
                string info;
                try { info = await File.ReadAllTextAsync(stat, deadline.Token); }
                catch (FileNotFoundException) { break; }
                if (info[(info.LastIndexOf(')') + 2)] == 'Z')
                    break;
                await Task.Delay(25, deadline.Token);
            }
        }
    }

    [Theory]
    [InlineData("3.13.3", true, true, true, "capabilities_verified")]
    [InlineData("3.8.4", true, true, true, "unsupported_tool_version")]
    [InlineData("3.13.3", false, true, true, "driver_selection_unavailable")]
    [InlineData("3.13.3", true, false, true, "required_drivers_unavailable")]
    [InlineData("3.13.3", true, true, false, "required_drivers_unavailable")]
    public async Task Explicit_hashed_tool_must_report_version_driver_selection_and_drivers(
        string version, bool selection, bool geoJson, bool gpkg, string outcome)
    {
        if (!OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException("The capability probe is tested on Linux.");
        var executable = Path.Combine(_directory.FullName, "ogr2ogr-test");
        await File.WriteAllTextAsync(executable, $$"""
            #!/usr/bin/python3
            import sys
            option = sys.argv[1]
            if option == "--version": print("GDAL {{version}}, released 2026/08/18")
            elif option == "--help": print("usage: ogr2ogr {{(selection ? "[-if <format>]" : "")}}")
            elif option == "--formats":
                print("{{(geoJson ? "  GeoJSON -vector- (rw+v): GeoJSON" : "")}}")
                print("{{(gpkg ? "  GPKG -raster,vector- (rw+vs): GeoPackage" : "  GPKG -vector- (ro): GeoPackage")}}")
            else: raise SystemExit(1)
            """);
        File.SetUnixFileMode(executable, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        var hash = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(executable)));
        var configuredVersion = new Version(3, 13, 3);
        var result = await OgrToolchainProbe.CheckAsync(executable, hash, configuredVersion, _directory.FullName);
        Assert.Equal(outcome, result.Code);
        Assert.Equal(outcome == "capabilities_verified", result.CapabilitiesVerified);
        Assert.Equal("tool_identity_mismatch", (await OgrToolchainProbe.CheckAsync(executable, new string('0', 64),
            configuredVersion, _directory.FullName)).Code);
    }

    [Fact]
    public async Task Readiness_refuses_missing_unconfigured_and_old_tools()
    {
        var hash = new string('0', 64);
        var missing = Path.Combine(_directory.FullName, "missing");
        Assert.Equal("invalid_toolchain_configuration", (await OgrToolchainProbe.CheckAsync("ogr2ogr", hash,
            new Version(3, 13, 3), _directory.FullName)).Code);
        Assert.Equal("invalid_toolchain_configuration", (await OgrToolchainProbe.CheckAsync(missing, hash,
            new Version(3, 8, 4), _directory.FullName)).Code);
        Assert.Equal("tool_unavailable", (await OgrToolchainProbe.CheckAsync(missing, hash,
            new Version(3, 13, 3), _directory.FullName)).Code);
    }

    private Task<ProcessRunResult> Run(string[] args) =>
        BoundedProcessRunner.RunAsync(Python, args, _directory.FullName, TimeSpan.FromSeconds(5));

    private static async Task<int[]> ReadPidsAsync(string path, CancellationToken token)
    {
        while (!File.Exists(path))
            await Task.Delay(25, token);
        return (await File.ReadAllTextAsync(path, token)).Split(' ').Select(int.Parse).ToArray();
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
