using System.Security.Cryptography;
using GeoPortal.Application.Geospatial;
using Microsoft.Win32.SafeHandles;
using static GeoPortal.Application.Geospatial.FixtureTransferOutcome;

namespace GeoPortal.Infrastructure.Geospatial;

internal enum TransferStep { Admitted, Reading, Writing, Hashing, Verifying, Cleaning }

/// <summary>The trusted producer issues one transfer after closing all writers. It supplies an
/// independently retained descriptor for the original inode and its expected SHA-256.</summary>
public sealed class ClosedFixtureTransfer : IClosedFixtureTransfer
{
    private readonly string _source;
    private readonly string _stage;
    private readonly string _name;
    private readonly byte[] _digest;
    private readonly LinuxFixtureSource.Identity _expected;
    private readonly string? _rejection;
    private int _started;

    internal Action<TransferStep>? Observe { get; init; }

    public ClosedFixtureTransfer(string sourceDirectory, string stagingDirectory, string fixtureId,
        SafeFileHandle trustedClosedFixture, ReadOnlySpan<byte> expectedSha256)
    {
        _source = sourceDirectory;
        _stage = stagingDirectory;
        _name = string.Empty;
        _digest = [];
        if (fixtureId is not { Length: 32 } || !Guid.TryParseExact(fixtureId, "N", out var id) ||
            id.ToString("N") != fixtureId || expectedSha256.Length != SHA256.HashSizeInBytes)
        {
            _rejection = "invalid_fixture";
            return;
        }
        try
        {
            _name = fixtureId + ".gpkg";
            PrivateGeoPackageStaging.ValidateRoot(_source);
            PrivateGeoPackageStaging.ValidateRoot(_stage);
            _expected = LinuxFixtureSource.Inspect(trustedClosedFixture);
            _digest = expectedSha256.ToArray();
        }
        catch (FixtureRejection error) { _rejection = error.Message; }
        catch (Exception) { _rejection = "fixture_unavailable"; }
    }

    public async Task<FixtureTransferResult> TransferAsync(Stream? geoJson = null,
        CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
            return new(AlreadyConsumed);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(60));
        var token = deadline.Token;
        try
        {
            token.ThrowIfCancellationRequested();
            if (_rejection != null)
                return new(SourceRejected, _rejection);

            using var fidelity = geoJson is null ? null : new SyntheticFidelity();
            if (fidelity != null)
                await fidelity.ValidateAsync(geoJson!, Stream.Null, token);

            token.ThrowIfCancellationRequested();
            using var directory = PrivateGeoPackageStaging.OpenDirectory(_source);
            using var input = LinuxFixtureSource.Admit(directory, _name, _expected);
            Observe?.Invoke(TransferStep.Admitted);
            using var copy = new CheckedCopy(input, this, directory, fidelity);
            var staging = new PrivateGeoPackageStaging(_stage, copy) { GuardCleanup = true, Observe = Observe };
            var result = await staging.StageAndVerifyAsync(copy, token);
            if (result.FailureCode == "staging_cleanup_failed")
                return new(CleanupFailed, result.FailureCode);

            token.ThrowIfCancellationRequested();
            if (!result.Verified)
                return new(result.FailureCode switch
                {
                    "destination_mismatch" => IntegrityFailed,
                    "output_limit" or "staging_busy" or "staging_unavailable" or "staging_not_empty" => StagingFailed,
                    _ => VerificationFailed
                }, result.FailureCode);

            copy.CheckSource();
            token.ThrowIfCancellationRequested();
            return new(fidelity is null ? StructuralMatch : FidelityMatch, Bytes: copy.Count,
                Sha256: Convert.ToHexString(copy.Digest), FeatureCount: result.FeatureCount);
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
            return new(cancellationToken.IsCancellationRequested ? Cancelled : TimedOut);
        }
        catch (InvalidGeoJsonInputException error) { return new(InvalidInput, error.Code); }
        catch (InvalidGeoJsonTopologyException error) { return new(TopologyRejected, error.Code); }
        catch (FixtureRejection error)
        {
            return new(error.Message == "source_digest" ? IntegrityFailed : SourceRejected, error.Message);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new(SourceRejected, "source_unavailable");
        }
        catch (Exception) { return new(Failed, "transfer_failed"); }
    }

    // Staging owns its writer. Only its verifier callback sees the closed destination.
    private sealed class CheckedCopy(FileStream source, ClosedFixtureTransfer owner, SafeFileHandle directory,
        SyntheticFidelity? fidelity) : Stream, IGeoPackageOutputVerifier
    {
        private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        internal long Count { get; private set; }
        internal byte[] Digest { get; private set; } = [];

        internal void CheckSource()
        {
            using var current = PrivateGeoPackageStaging.OpenDirectory(owner._source);
            if (LinuxFixtureSource.Inspect(current, directory: true) != LinuxFixtureSource.Inspect(directory, directory: true) ||
                LinuxFixtureSource.Inspect(source.SafeFileHandle) != owner._expected)
                throw new FixtureRejection("source_changed");
            LinuxFixtureSource.CheckEntry(directory, owner._name, owner._expected);
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            owner.Observe?.Invoke(TransferStep.Reading);
            cancellationToken.ThrowIfCancellationRequested();
            var remaining = (long)owner._expected.Size - Count;
            int read;
            try
            {
                read = await source.ReadAsync(buffer[..(int)Math.Min(buffer.Length, remaining + 1)], cancellationToken);
            }
            catch (IOException) { throw new FixtureRejection("source_read"); }

            if (read > remaining || (read == 0 && remaining != 0))
                throw new FixtureRejection("source_length");
            if (read != 0)
            {
                _hash.AppendData(buffer.Span[..read]);
                Count += read;
                return read;
            }

            CheckSource();
            Digest = _hash.GetHashAndReset();
            if (!Digest.AsSpan().SequenceEqual(owner._digest))
                throw new FixtureRejection("source_digest");
            return 0;
        }

        public GeoPackageVerificationResult Verify(IStagedGeoPackage package, CancellationToken cancellationToken)
        {
            owner.Observe?.Invoke(TransferStep.Hashing);
            using (var staged = File.OpenRead(((PrivateGeoPackageStaging.StagedFile)package).Path))
            using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                var buffer = new byte[64 * 1024];
                long total = 0;
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    int read = staged.Read(buffer, 0, (int)Math.Min(buffer.Length, Count - total + 1));
                    if (read == 0)
                        break;
                    total += read;
                    if (total > Count)
                        return new("destination_mismatch");
                    hash.AppendData(buffer, 0, read);
                }
                if (total != Count || !hash.GetHashAndReset().AsSpan().SequenceEqual(Digest))
                    return new("destination_mismatch");
            }

            owner.Observe?.Invoke(TransferStep.Verifying);
            return new SqliteGeoPackageOutputVerifier { Fidelity = fidelity }.Verify(package, cancellationToken);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _hash.Dispose();
            base.Dispose(disposing);
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
