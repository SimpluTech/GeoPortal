using GeoPortal.Application.Options;
using GeoPortal.Application.Uploads;
using GeoPortal.Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GeoPortal.UnitTests;

public sealed class LocalFileStorageTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("geoportal-unit-");
    private readonly Guid _project = Guid.NewGuid();
    private static readonly byte[] Payload = "test"u8.ToArray();

    private LocalFileStorageService CreateStorage() =>
        new(Options.Create(new StorageOptions { UploadRootPath = _directory.FullName }),
            NullLogger<LocalFileStorageService>.Instance);

    [Fact]
    public async Task Saves_distinct_relative_keys_and_preserves_existing_bytes()
    {
        var storage = CreateStorage();
        using var first = new MemoryStream(Payload);
        using var second = new MemoryStream("next"u8.ToArray());
        var original = await storage.SaveAsync(first, ".geojson", _project, 4, 4);
        var clone = await storage.SaveAsync(second, ".geojson", _project, 4, 4);
        Assert.NotEqual(original.FileName, clone.FileName);
        Assert.Equal($"v1/{_project:N}/{original.FileName}", original.Key);
        Assert.Equal(4, original.SizeBytes);
        var path = Path.Combine(_directory.FullName, original.Key);
        Assert.Equal(Payload, await File.ReadAllBytesAsync(path));
        Assert.Equal("next"u8.ToArray(), await File.ReadAllBytesAsync(Path.Combine(_directory.FullName, clone.Key)));
        Assert.True(storage.Exists(_project, original.Key, original.FileName, 4));
        Assert.False(storage.Exists(_project, original.Key, original.FileName, 3));
        storage.Delete(_project, original.Key);
        Assert.False(storage.Exists(_project, original.Key, original.FileName, 4));
    }

    [Theory]
    [InlineData("/tmp/test.geojson")]
    [InlineData("v1/../test.geojson")]
    [InlineData("v1\\folder\\test.geojson")]
    [InlineData("arbitrary.geojson")]
    public void Invalid_keys_cannot_resolve_or_delete_files(string key)
    {
        var storage = CreateStorage();
        Assert.False(storage.Exists(_project, key, "test.geojson", 4));
        Assert.Throws<IOException>(() => storage.Delete(_project, key));
    }

    [Theory]
    [InlineData(3, 3, 4, UploadRejection.TooLarge)]
    [InlineData(4, 4, 3, UploadRejection.Invalid)]
    [InlineData(4, 4, 0, UploadRejection.Invalid)]
    public async Task Actual_stream_size_is_checked_and_rejected_files_are_removed(
        int expected, int limit, int actual, UploadRejection reason)
    {
        using var bytes = new MemoryStream(new byte[actual]);
        var error = await Assert.ThrowsAsync<UploadValidationException>(() =>
            CreateStorage().SaveAsync(bytes, ".geojson", _project, expected, limit));
        Assert.Equal(reason, error.Reason);
        Assert.Empty(_directory.EnumerateFiles("*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Mid_copy_read_failure_leaves_no_partial_file()
    {
        using var stream = new InterruptedStream(() => new IOException("Synthetic read failure"));
        await Assert.ThrowsAsync<IOException>(() => CreateStorage().SaveAsync(stream, ".geojson", _project, 8, 8));
        Assert.Empty(_directory.EnumerateFiles("*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Mid_copy_cancellation_leaves_no_partial_file()
    {
        using var cancellation = new CancellationTokenSource();
        using var stream = new InterruptedStream(() =>
        {
            cancellation.Cancel();
            return new OperationCanceledException(cancellation.Token);
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateStorage().SaveAsync(stream, ".geojson", _project, 8, 8, cancellation.Token));
        Assert.Empty(_directory.EnumerateFiles("*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Rejects_symlinked_storage_components_on_linux()
    {
        if (!OperatingSystem.IsLinux())
            return; // GeoPortal's supported local and CI environment is Linux.

        var target = _directory.CreateSubdirectory("target");
        var storage = CreateStorage();
        var projectPath = Path.Combine(_directory.CreateSubdirectory("v1").FullName, _project.ToString("N"));
        Directory.CreateSymbolicLink(projectPath, target.FullName);
        using var stream = new MemoryStream(Payload);
        await Assert.ThrowsAsync<IOException>(() => storage.SaveAsync(stream, ".geojson", _project, 4, 4));
        Assert.Empty(target.EnumerateFiles());
    }

    public void Dispose() => _directory.Delete(recursive: true);

    private sealed class InterruptedStream(Func<Exception> failure) : MemoryStream
    {
        private bool _started;

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_started)
                return ValueTask.FromException<int>(failure());

            _started = true;
            Payload.CopyTo(buffer);
            return ValueTask.FromResult(Payload.Length);
        }
    }
}
