using System.Runtime.InteropServices;
using GeoPortal.Application.Geospatial;
using Microsoft.Win32.SafeHandles;

namespace GeoPortal.Infrastructure.Geospatial;

/// <summary>Stages one file at a time in a pre-provisioned, dedicated Linux directory.</summary>
public sealed class PrivateGeoPackageStaging : IPrivateGeoPackageStaging
{
    public const int MaximumFileBytes = 64 * 1024 * 1024;
    private const int DirectoryFlags = 0x10000 | 0x20000 | 0x80000; // DIRECTORY | NOFOLLOW | CLOEXEC
    private const int CreateFlags = 1 | 0x40 | 0x80 | 0x20000 | 0x80000; // WRONLY | CREAT | EXCL | NOFOLLOW | CLOEXEC
    internal bool GuardCleanup { get; init; }
    internal Action<TransferStep>? Observe { get; init; }
    private readonly string _root;
    private readonly IGeoPackageOutputVerifier _verifier;

    public PrivateGeoPackageStaging(string root, IGeoPackageOutputVerifier verifier)
    {
        ValidateRoot(root);
        _root = root;
        _verifier = verifier;
    }

    internal static void ValidateRoot(string root)
    {
        if (!Path.IsPathFullyQualified(root) || root.StartsWith("//", StringComparison.Ordinal) ||
            root.Split('/').Any(part => part is "." or "..") || Path.GetFullPath(root) == "/" ||
            root.Contains('\0'))
            throw new ArgumentException("A dedicated absolute staging directory is required.", nameof(root));
    }

    public async Task<GeoPackageVerificationResult> StageAndVerifyAsync(Stream source,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!OperatingSystem.IsLinux())
            return new("staging_unavailable");

        try
        {
            using var directory = OpenDirectory(_root);
            var fd = directory.DangerousGetHandle().ToInt32();
            var anchoredPath = $"/proc/self/fd/{fd}";
            if (Flock(fd, 2 | 4) != 0) // LOCK_EX | LOCK_NB
                return new(Marshal.GetLastPInvokeError() == 11 ? "staging_busy" : "staging_unavailable");

            // Anything left from an interrupted process requires operator inspection.
            if (Directory.EnumerateFileSystemEntries(anchoredPath).Any())
                return new("staging_not_empty");

            var name = Guid.NewGuid().ToString("N") + ".gpkg";
            using var file = new SafeFileHandle((IntPtr)OpenAt(fd, name, CreateFlags, 0x180), ownsHandle: true); // 0600
            if (file.IsInvalid)
                return new("staging_unavailable");

            // Leave a separate empty marker until the closed transfer file has been removed.
            const string marker = ".transfer-pending";
            var guarded = false;
            try
            {
                if (GuardCleanup)
                {
                    using var pending = new SafeFileHandle((IntPtr)OpenAt(fd, marker, CreateFlags, 0x180), true);
                    if (pending.IsInvalid)
                        return new("staging_unavailable");
                    guarded = true;
                }

                await using (var output = new FileStream(file, FileAccess.Write, 64 * 1024))
                {
                    var buffer = new byte[64 * 1024];
                    var total = 0;
                    while (true)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var count = await source.ReadAsync(buffer.AsMemory(0,
                            Math.Min(buffer.Length, MaximumFileBytes + 1 - total)), cancellationToken);
                        if (count == 0)
                            break;
                        if (count > MaximumFileBytes - total)
                            return new("output_limit");
                        Observe?.Invoke(TransferStep.Writing);
                        await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
                        total += count;
                    }
                }

                cancellationToken.ThrowIfCancellationRequested();
                var result = _verifier.Verify(new StagedFile($"{anchoredPath}/{name}"), cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                return result;
            }
            finally
            {
                try
                {
                    Observe?.Invoke(TransferStep.Cleaning);
                    if (UnlinkAt(fd, name, 0) != 0 || (guarded && UnlinkAt(fd, marker, 0) != 0))
                        throw new IOException();
                }
                catch (Exception)
                {
                    throw new StagingCleanupException();
                }
            }
        }
        catch (StagingCleanupException)
        {
            return new("staging_cleanup_failed");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new("staging_unavailable");
        }
    }

    private sealed class StagingCleanupException : IOException;

    internal sealed record StagedFile(string Path) : IStagedGeoPackage;

    internal static SafeFileHandle OpenDirectory(string root)
    {
        var current = new SafeFileHandle((IntPtr)OpenAt(-100, "/", DirectoryFlags, 0), ownsHandle: true);
        try
        {
            foreach (var part in root.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                if (current.IsInvalid)
                    throw new IOException("Staging directory unavailable.");
                var next = new SafeFileHandle((IntPtr)OpenAt(current.DangerousGetHandle().ToInt32(), part,
                    DirectoryFlags, 0), ownsHandle: true);
                current.Dispose();
                current = next;
            }

            if (current.IsInvalid || Statx(current.DangerousGetHandle().ToInt32(), "", 0x1000, 0x0a, out var status) != 0 ||
                (status.Mask & 0x0a) != 0x0a || (status.Mode & 0x0fff) != 0x01c0 || status.Owner != EffectiveUser())
                throw new IOException("Staging requires a directory owned by this account with mode 0700.");

            var result = current;
            current = null!;
            return result;
        }
        finally
        {
            current?.Dispose();
        }
    }

    [DllImport("libc", EntryPoint = "openat", SetLastError = true)]
    private static extern int OpenAt(int fd, string path, int flags, uint mode);
    [DllImport("libc", EntryPoint = "flock", SetLastError = true)]
    private static extern int Flock(int fd, int operation);
    [DllImport("libc", EntryPoint = "unlinkat", SetLastError = true)]
    private static extern int UnlinkAt(int fd, string path, int flags);
    [DllImport("libc", EntryPoint = "statx", SetLastError = true)]
    private static extern int Statx(int fd, string path, int flags, uint mask, out FileStatus status);
    [DllImport("libc", EntryPoint = "geteuid")]
    private static extern uint EffectiveUser();

    // Linux statx UAPI layout, shared by the supported Linux architectures.
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct FileStatus
    {
        [FieldOffset(0)] public uint Mask;
        [FieldOffset(20)] public uint Owner;
        [FieldOffset(28)] public ushort Mode;
    }
}
