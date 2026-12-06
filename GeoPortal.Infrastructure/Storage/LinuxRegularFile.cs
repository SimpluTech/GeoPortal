using System.Globalization;
using System.Runtime.InteropServices;
using GeoPortal.Application.Interfaces;
using Microsoft.Win32.SafeHandles;

namespace GeoPortal.Infrastructure.Storage;

internal static class LinuxRegularFile
{
    private const int PathOnly = 0x200000;
    private const int NoFollow = 0x20000;
    private const int CloseOnExec = 0x80000;
    private const int EmptyPath = 0x1000;
    private const uint TypeMask = 1;
    private const ushort FileTypeMask = 0xf000;
    private const ushort RegularFile = 0x8000;

    internal static FileStream Open(string path)
    {
        if (!OperatingSystem.IsLinux())
            throw new JobStorageException("storage_unavailable", true);

        // O_PATH acquires an inode reference without invoking device or FIFO open handlers.
        var descriptor = OpenPath(path, PathOnly | NoFollow | CloseOnExec);
        if (descriptor < 0)
            ThrowOpenError(Marshal.GetLastPInvokeError());

        using var handle = new SafeFileHandle((IntPtr)descriptor, ownsHandle: true);
        if (Statx(descriptor, "", EmptyPath, TypeMask, out var status) != 0 || (status.Mask & TypeMask) == 0)
            throw new JobStorageException("storage_io_uncertain", true);
        if ((status.Mode & FileTypeMask) != RegularFile)
            throw new JobStorageException("invalid_managed_key", false);

        // Reopen the verified inode through the live descriptor, not the original pathname.
        try
        {
            return new FileStream("/proc/self/fd/" + descriptor.ToString(CultureInfo.InvariantCulture),
                FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
        }
        catch (FileNotFoundException)
        {
            throw new JobStorageException("storage_unavailable", true);
        }
    }

    private static void ThrowOpenError(int errno)
    {
        throw errno switch
        {
            2 => new FileNotFoundException(),
            20 => new DirectoryNotFoundException(),
            1 or 13 => new UnauthorizedAccessException(),
            _ => new JobStorageException("storage_io_uncertain", true)
        };
    }

    [DllImport("libc", EntryPoint = "open", SetLastError = true)]
    private static extern int OpenPath(string path, int flags);

    [DllImport("libc", EntryPoint = "statx")]
    private static extern int Statx(int fd, string path, int flags, uint mask, out FileStatus status);

    // Linux's fixed UAPI statx layout. Only stx_mask and stx_mode are read.
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct FileStatus
    {
        [FieldOffset(0)] public uint Mask;
        [FieldOffset(28)] public ushort Mode;
    }
}
