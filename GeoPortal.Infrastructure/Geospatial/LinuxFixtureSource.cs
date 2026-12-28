using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace GeoPortal.Infrastructure.Geospatial;

internal sealed class FixtureRejection(string code) : Exception(code);

internal static class LinuxFixtureSource
{
    internal readonly record struct Identity(ulong Mount, ulong Inode, ulong Size,
        long Changed, uint ChangedNs, long Modified, uint ModifiedNs);

    // statx UAPI. Omit access time because reading the fixture may update it.
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct Status
    {
        [FieldOffset(0)] public uint Mask;
        [FieldOffset(16)] public uint Links;
        [FieldOffset(20)] public uint User;
        [FieldOffset(24)] public uint Group;
        [FieldOffset(28)] public ushort Mode;
        [FieldOffset(32)] public ulong Inode;
        [FieldOffset(40)] public ulong Size;
        [FieldOffset(96)] public long Changed;
        [FieldOffset(104)] public uint ChangedNs;
        [FieldOffset(112)] public long Modified;
        [FieldOffset(120)] public uint ModifiedNs;
        [FieldOffset(144)] public ulong Mount;
    }

    [DllImport("libc", EntryPoint = "statx")]
    private static extern int Statx(SafeFileHandle fd, string path, int flags, uint mask, out Status status);
    [DllImport("libc", EntryPoint = "openat")]
    private static extern int OpenAt(SafeFileHandle directory, string name, int flags);
    [DllImport("libc", EntryPoint = "geteuid")]
    private static extern uint User();
    [DllImport("libc", EntryPoint = "getegid")]
    private static extern uint Group();

    internal static Identity Inspect(SafeFileHandle handle, bool directory = false)
    {
        const uint required = 0x13df;
        if (!OperatingSystem.IsLinux() || Statx(handle, "", 0x1000, required, out var s) != 0 ||
            (s.Mask & required) != required)
            throw new FixtureRejection("identity_unavailable");
        if (s.User != User() || s.Group != Group() || s.Mode != (directory ? 0x41c0 : 0x8180) ||
            (!directory && s.Links != 1))
            throw new FixtureRejection("unsafe_source");
        if (!directory && s.Size is 0 or > PrivateGeoPackageStaging.MaximumFileBytes)
            throw new FixtureRejection("source_size");
        return new(s.Mount, s.Inode, s.Size, s.Changed, s.ChangedNs, s.Modified, s.ModifiedNs);
    }

    internal static FileStream Admit(SafeFileHandle directory, string name, Identity expected)
    {
        // Use the live O_PATH descriptor rather than resolving the fixture name for data access.
        using var pinned = Pin(directory, name, expected);
        var stream = File.OpenRead(DescriptorPath(pinned));
        try
        {
            if (Inspect(stream.SafeFileHandle) != expected)
                throw new FixtureRejection("source_changed");
            return stream;
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    internal static void CheckEntry(SafeFileHandle directory, string name, Identity expected)
    {
        using var pinned = Pin(directory, name, expected);
    }

    private static SafeFileHandle Pin(SafeFileHandle directory, string name, Identity expected)
    {
        if (Inspect(directory, directory: true).Mount != expected.Mount)
            throw new FixtureRejection("source_mount");
        using var entries = Directory.EnumerateFileSystemEntries(DescriptorPath(directory)).GetEnumerator();
        if (!entries.MoveNext() || Path.GetFileName(entries.Current) != name || entries.MoveNext())
            throw new FixtureRejection("source_inventory");

        const int flags = 0x200000 | 0x20000 | 0x80000; // O_PATH | O_NOFOLLOW | O_CLOEXEC
        var pinned = new SafeFileHandle((IntPtr)OpenAt(directory, name, flags), ownsHandle: true);
        try
        {
            if (pinned.IsInvalid || Inspect(pinned) != expected)
                throw new FixtureRejection("source_changed");
            return pinned;
        }
        catch
        {
            pinned.Dispose();
            throw;
        }
    }

    private static string DescriptorPath(SafeFileHandle handle) =>
        FormattableString.Invariant($"/proc/self/fd/{handle.DangerousGetHandle().ToInt32()}");
}
