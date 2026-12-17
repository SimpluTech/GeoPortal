using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using GeoPortal.Application.Geospatial;
using GeoPortal.Infrastructure.Geospatial;
using static GeoPortal.Application.Geospatial.FixtureTransferOutcome;

namespace GeoPortal.IntegrationTests;

public sealed partial class GeoPackageVerificationTests
{
    private const string FixtureId = "0123456789abcdef0123456789abcdef";
    private string Scratch => Path.Combine(_workspace.FullName, "scratch");
    private string Leaf => Path.Combine(Scratch, FixtureId + ".gpkg");

    private ClosedFixtureTransfer Issue(Action<TransferStep>? observe = null, string id = FixtureId,
        Action<string>? prepare = null, bool wrongDigest = false)
    {
        Directory.CreateDirectory(Scratch, (UnixFileMode)448);
        Directory.CreateDirectory(Stage, (UnixFileMode)448);
        if (!File.Exists(Leaf))
        {
            File.Move(CreateDatabase(Schema() + PointRows), Leaf);
            File.SetUnixFileMode(Leaf, (UnixFileMode)384);
        }
        prepare?.Invoke(Leaf);
        using var original = File.OpenRead(Leaf);
        var digest = SHA256.HashData(original);
        if (wrongDigest)
            digest[0] ^= 1;
        return new ClosedFixtureTransfer(Scratch, Stage, id, original.SafeFileHandle, digest)
        {
            Observe = observe
        };
    }

    private async Task<FixtureTransferResult> Consume(IClosedFixtureTransfer transfer, string? json = null,
        CancellationToken token = default)
    {
        using var input = json is null ? null : new MemoryStream(Encoding.UTF8.GetBytes(json));
        var result = await transfer.TransferAsync(input, token);
        Assert.Empty(Directory.EnumerateFileSystemEntries(Stage));
        Assert.Equal(AlreadyConsumed, (await transfer.TransferAsync()).Outcome);
        if (result.Outcome is not (StructuralMatch or FidelityMatch))
        {
            Assert.Null(result.Sha256);
            Assert.Equal(0, result.Bytes);
        }
        return result;
    }

    [Theory]
    [InlineData(null, FixtureTransferOutcome.StructuralMatch)]
    [InlineData(PointInput, FixtureTransferOutcome.FidelityMatch)]
    [InlineData("{}", FixtureTransferOutcome.InvalidInput)]
    public async Task ClosedTransferVerifiesAndDiscards(string? input, FixtureTransferOutcome expected)
    {
        var transfer = Issue();
        var result = await Consume(transfer, input);
        Assert.Equal(expected, result.Outcome);
        Assert.Single(Directory.EnumerateFiles(Scratch));
        Assert.Equal(new[] { Scratch, Stage }.Order(), Directory.EnumerateFileSystemEntries(_workspace.FullName).Order());
        if (expected != InvalidInput)
        {
            using var original = File.OpenRead(Leaf);
            Assert.Equal(original.Length, result.Bytes);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(original)), result.Sha256);
            Assert.Equal(1, result.FeatureCount);
        }
    }

    [Fact]
    public async Task ClosedTransferRequiresMatchingGeometry()
    {
        var result = await Consume(Issue(), PointInput.Replace("[1,2]", "[2,1]"));
        Assert.Equal(VerificationFailed, result.Outcome);
        Assert.Equal("geometry_mismatch", result.FailureCode);
    }

    [Theory]
    [InlineData("/abs")]
    [InlineData("../secret")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("")]
    public async Task ClosedTransferRejectsNonOpaqueNames(string id) =>
        Assert.Equal(SourceRejected, (await Consume(Issue(id: id))).Outcome);

    [Theory]
    [InlineData(0, FixtureTransferOutcome.SourceRejected)]
    [InlineData(512, FixtureTransferOutcome.VerificationFailed)]
    [InlineData(67108864, FixtureTransferOutcome.VerificationFailed)]
    [InlineData(67108865, FixtureTransferOutcome.SourceRejected)]
    public async Task ClosedTransferBoundsLogicalLength(long length, FixtureTransferOutcome expected)
    {
        var verified = false;
        var transfer = Issue(step => verified |= step == TransferStep.Verifying, prepare: file =>
        {
            using var writer = File.OpenWrite(file);
            writer.SetLength(length);
        });
        var result = await Consume(transfer, PointInput);
        Assert.Equal(expected, result.Outcome);
        Assert.Equal(expected == VerificationFailed, verified);
        if (verified)
            Assert.Equal("invalid_sqlite", result.FailureCode);
    }

    [Fact]
    public async Task ClosedTransferRejectsGarbageBeforeFidelity()
    {
        var result = await Consume(Issue(prepare: file => File.WriteAllBytes(file, new byte[512])), PointInput);
        Assert.Equal("invalid_sqlite", result.FailureCode);
    }

    [DllImport("libc", EntryPoint = "link")]
    private static extern int LinkFixture(string existing, string other);
    [DllImport("libc", EntryPoint = "mkfifo")]
    private static extern int MakePipe(string path, uint mode);

    [Theory]
    [InlineData("symlink")]
    [InlineData("directory_link")]
    [InlineData("hardlink")]
    [InlineData("fifo")]
    [InlineData("replace")]
    [InlineData("missing")]
    [InlineData("file_mode")]
    [InlineData("directory_mode")]
    [InlineData("extra")]
    public async Task ClosedTransferRejectsSubstitutionBeforeAdmission(string attack)
    {
        var transfer = Issue();
        var other = Path.Combine(_workspace.FullName, "other");
        switch (attack)
        {
            case "symlink":
                File.Move(Leaf, other);
                File.CreateSymbolicLink(Leaf, other);
                break;
            case "directory_link":
                Directory.Move(Scratch, other);
                Directory.CreateSymbolicLink(Scratch, other);
                break;
            case "hardlink": Assert.Equal(0, LinkFixture(Leaf, other)); break;
            case "fifo":
                File.Move(Leaf, other);
                Assert.Equal(0, MakePipe(Leaf, 384));
                break;
            case "replace":
                File.Move(Leaf, other);
                File.Copy(other, Leaf);
                break;
            case "missing": File.Delete(Leaf); break;
            case "file_mode": File.SetUnixFileMode(Leaf, (UnixFileMode)420); break;
            case "directory_mode": File.SetUnixFileMode(Scratch, (UnixFileMode)493); break;
            case "extra": File.WriteAllText(Leaf + "-wal", "extra"); break;
        }
        Assert.Equal(SourceRejected, (await Consume(transfer)).Outcome);
    }

    [Theory]
    [InlineData("replace")]
    [InlineData("mutate")]
    [InlineData("truncate")]
    [InlineData("grow")]
    public async Task ClosedTransferPinsDescriptorAndRejectsChanges(string action)
    {
        var reads = 0;
        var other = Path.Combine(_workspace.FullName, "original");
        var transfer = Issue(step =>
        {
            if (step != TransferStep.Reading || ++reads != 2)
                return;
            if (action == "replace")
            {
                File.Move(Leaf, other);
                File.WriteAllText(Leaf, "replacement");
                return;
            }
            using var writer = new FileStream(Leaf, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
            if (action == "mutate")
                writer.WriteByte(0);
            else
                writer.SetLength(action == "grow" ? writer.Length + 1 : 1);
        }, prepare: file =>
        {
            using var writer = File.OpenWrite(file);
            writer.SetLength(131072);
        });
        var result = await Consume(transfer);
        Assert.Equal(SourceRejected, result.Outcome);
        if (action == "replace")
        {
            Assert.Equal(3, reads);
            Assert.Equal("replacement", File.ReadAllText(Leaf));
        }
        if (action is "truncate" or "grow")
            Assert.Equal("source_length", result.FailureCode);
    }

    [Theory]
    [InlineData("before")]
    [InlineData("Reading")]
    [InlineData("Writing")]
    [InlineData("Hashing")]
    [InlineData("Verifying")]
    [InlineData("Cleaning")]
    public async Task ClosedTransferCancelsAtBoundaries(string boundary)
    {
        using var stop = new CancellationTokenSource();
        var transfer = Issue(step =>
        {
            if (step.ToString() == boundary)
                stop.Cancel();
        });
        if (boundary == "before")
            stop.Cancel();
        Assert.Equal(Cancelled, (await Consume(transfer, PointInput, stop.Token)).Outcome);
    }

    [Theory]
    [InlineData("source", FixtureTransferOutcome.IntegrityFailed)]
    [InlineData("destination", FixtureTransferOutcome.IntegrityFailed)]
    [InlineData("short_destination", FixtureTransferOutcome.IntegrityFailed)]
    [InlineData("write", FixtureTransferOutcome.StagingFailed)]
    [InlineData("unexpected", FixtureTransferOutcome.Failed)]
    public async Task ClosedTransferClassifiesFaults(string fault, FixtureTransferOutcome expected)
    {
        var transfer = Issue(step =>
        {
            if (step == TransferStep.Writing && fault == "write")
                throw new IOException(Leaf);
            if (step == TransferStep.Verifying && fault == "unexpected")
                throw new InvalidOperationException(Leaf);
            if (step == TransferStep.Hashing && fault.EndsWith("destination", StringComparison.Ordinal))
            {
                using var file = File.OpenWrite(Directory.GetFiles(Stage, "*.gpkg").Single());
                if (fault == "destination")
                    file.WriteByte(0);
                else
                    file.SetLength(1);
            }
        }, wrongDigest: fault == "source");
        var result = await Consume(transfer);
        Assert.Equal(expected, result.Outcome);
        Assert.DoesNotContain(Leaf, result.ToString());
    }

    [Fact]
    public async Task ClosedTransferQuarantinesUncertainCleanup()
    {
        var transfer = Issue(step =>
        {
            if (step == TransferStep.Cleaning)
                throw new IOException();
        });
        Assert.Equal(CleanupFailed, (await transfer.TransferAsync()).Outcome);
        var orphan = Assert.Single(Directory.GetFiles(Stage, "*.gpkg"));
        Assert.Equal("staging_not_empty", (await Issue().TransferAsync()).FailureCode);
        Assert.True(File.Exists(orphan));
    }

    [Fact]
    public async Task ClosedTransferBlocksReuseEvenIfDestinationDisappears()
    {
        var transfer = Issue(step =>
        {
            if (step == TransferStep.Cleaning)
                File.Delete(Directory.GetFiles(Stage, "*.gpkg").Single());
        });
        Assert.Equal(CleanupFailed, (await transfer.TransferAsync()).Outcome);
        Assert.True(File.Exists(Path.Combine(Stage, ".transfer-pending")));
        Assert.Equal("staging_not_empty", (await Issue().TransferAsync()).FailureCode);
    }

    [Fact]
    public async Task ClosedTransferRejectsConcurrentConsumption()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var transfer = Issue(step =>
        {
            if (step != TransferStep.Admitted)
                return;
            entered.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(10)))
                throw new TimeoutException();
        });
        var running = Task.Run(() => transfer.TransferAsync());
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(AlreadyConsumed, (await transfer.TransferAsync()).Outcome);
        }
        finally
        {
            release.Set();
        }
        Assert.Equal(StructuralMatch, (await running).Outcome);
        Assert.Empty(Directory.GetFiles(Stage, "*.gpkg"));
    }
}
