using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace GeoPortal.Infrastructure.Geospatial;

// A narrow binding to Ubuntu's SQLite. No SQL or native handle is exposed outside Infrastructure.
internal sealed class ReadOnlyGeoPackageSqlite : IDisposable
{
    private const string Library = "libsqlite3.so.0";
    private const int Row = 100;
    private const int Done = 101;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private readonly CancellationToken _token;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Progress _progress;
    private readonly Authorizer _authorizer = Authorise;
    private IntPtr _handle;
    private int _ticks;

    internal ReadOnlyGeoPackageSqlite(string path, CancellationToken token)
    {
        _token = token;
        _progress = () => _token.IsCancellationRequested || _clock.Elapsed.TotalSeconds >= 5 || ++_ticks > 10_000 ? 1 : 0;
        try
        {
            Check(Open(new Uri(path).AbsoluteUri + "?immutable=1", out _handle, 1 | 0x40, IntPtr.Zero));
            if (IsReadOnly(_handle, "main") != 1)
                throw new GeoPackageRejection("sqlite_unavailable");
            // SQLITE_DBCONFIG_TRUSTED_SCHEMA, DEFENSIVE, ENABLE_LOAD_EXTENSION.
            Check(Configure(_handle, 1017, 0, out _));
            Check(Configure(_handle, 1010, 1, out _));
            Check(Configure(_handle, 1005, 0, out _));
            Check(Configure(_handle, 1013, 0, out _)); // DQS_DML
            Check(Configure(_handle, 1014, 0, out _)); // DQS_DDL
            Limit(_handle, 0, 1024 * 1024); // Maximum value and encoded row bytes.
            Limit(_handle, 1, 16 * 1024);
            Limit(_handle, 2, 64);
            Limit(_handle, 3, 32);
            Limit(_handle, 7, 0); // SQLITE_LIMIT_ATTACHED.
            SetProgress(_handle, 1_000, _progress, IntPtr.Zero);
            foreach (var sql in new[] { "PRAGMA query_only=ON", "PRAGMA temp_store=MEMORY", "PRAGMA cache_size=-2048",
                         "PRAGMA mmap_size=0" })
                foreach (var _ in Query(sql)) { }
            Check(SetAuthorizer(_handle, _authorizer, IntPtr.Zero));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal IEnumerable<SqliteRow> Query(string sql)
    {
        CheckBudget();
        // SQLITE_PREPARE_NO_VTAB prohibits virtual tables even if the schema declares one.
        var rc = Prepare(_handle, sql, -1, 4, out var statement, IntPtr.Zero);
        try
        {
            Check(rc);
            while (true)
            {
                CheckBudget();
                rc = Step(statement);
                if (rc == Done)
                    yield break;
                if (rc != Row)
                    Check(rc);
                yield return new SqliteRow(statement);
            }
        }
        finally
        {
            if (statement != IntPtr.Zero)
                FinalizeStatement(statement);
        }
    }

    internal void Dispose()
    {
        if (_handle != IntPtr.Zero)
        {
            Close(_handle);
            _handle = IntPtr.Zero;
        }
        GC.KeepAlive(_progress);
        GC.KeepAlive(_authorizer);
    }

    void IDisposable.Dispose() => Dispose();

    private void CheckBudget()
    {
        _token.ThrowIfCancellationRequested();
        if (_clock.Elapsed.TotalSeconds >= 5)
            throw new GeoPackageRejection("sqlite_work_limit");
    }

    private void Check(int code)
    {
        _token.ThrowIfCancellationRequested();
        if (code != 0)
            throw new GeoPackageRejection(code switch
            {
                9 => "sqlite_work_limit",
                18 => "sqlite_value_limit",
                _ => "invalid_sqlite"
            });
    }

    private static int Authorise(IntPtr _, int action, IntPtr arg1, IntPtr arg2, IntPtr database, IntPtr origin)
    {
        if (origin != IntPtr.Zero)
            return 1;
        return action switch
        {
            20 or 21 => 0, // READ and SELECT.
            19 when Marshal.PtrToStringUTF8(arg1) is
                "application_id" or "user_version" or "integrity_check" or "foreign_key_check" or "table_list" or "table_xinfo" or "index_list" => 0,
            _ => 1
        };
    }

    internal readonly struct SqliteRow(IntPtr statement)
    {
        internal bool IsNull(int index) => ColumnType(statement, index) == 5;
        internal long Integer(int index) => ColumnType(statement, index) == 1
            ? ColumnInteger(statement, index) : throw new GeoPackageRejection("invalid_metadata");
        internal double Number(int index) => ColumnType(statement, index) is 1 or 2
            ? ColumnDouble(statement, index) : throw new GeoPackageRejection("invalid_metadata");
        internal string Text(int index, int maxBytes = 256)
        {
            if (ColumnType(statement, index) != 3 || ColumnBytes(statement, index) > maxBytes)
                throw new GeoPackageRejection("invalid_metadata");
            var bytes = new byte[ColumnBytes(statement, index)];
            if (bytes.Length != 0)
                Marshal.Copy(ColumnText(statement, index), bytes, 0, bytes.Length);
            try
            {
                var value = StrictUtf8.GetString(bytes);
                return !value.Contains('\0') ? value : throw new GeoPackageRejection("invalid_metadata");
            }
            catch (DecoderFallbackException)
            {
                throw new GeoPackageRejection("invalid_metadata");
            }
        }

        internal byte[] Blob(int index, int maxBytes)
        {
            if (ColumnType(statement, index) != 4)
                throw new GeoPackageRejection("invalid_geometry_blob");
            var length = ColumnBytes(statement, index);
            if (length > maxBytes)
                throw new GeoPackageRejection("geometry_work_limit");
            var bytes = new byte[length];
            if (length != 0)
                Marshal.Copy(ColumnBlob(statement, index), bytes, 0, length);
            return bytes;
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int Progress();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int Authorizer(IntPtr data, int action, IntPtr arg1, IntPtr arg2, IntPtr database, IntPtr origin);

    [DllImport(Library, EntryPoint = "sqlite3_open_v2")]
    private static extern int Open([MarshalAs(UnmanagedType.LPUTF8Str)] string filename, out IntPtr db, int flags, IntPtr vfs);
    [DllImport(Library, EntryPoint = "sqlite3_db_readonly")]
    private static extern int IsReadOnly(IntPtr db, [MarshalAs(UnmanagedType.LPUTF8Str)] string schema);
    [DllImport(Library, EntryPoint = "sqlite3_close_v2")]
    private static extern int Close(IntPtr db);
    [DllImport(Library, EntryPoint = "sqlite3_db_config", CallingConvention = CallingConvention.Cdecl)]
    private static extern int Configure(IntPtr db, int option, int value, out int effective);
    [DllImport(Library, EntryPoint = "sqlite3_limit")]
    private static extern int Limit(IntPtr db, int limit, int amount);
    [DllImport(Library, EntryPoint = "sqlite3_progress_handler")]
    private static extern void SetProgress(IntPtr db, int instructions, Progress callback, IntPtr data);
    [DllImport(Library, EntryPoint = "sqlite3_set_authorizer")]
    private static extern int SetAuthorizer(IntPtr db, Authorizer callback, IntPtr data);
    [DllImport(Library, EntryPoint = "sqlite3_prepare_v3")]
    private static extern int Prepare(IntPtr db, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql,
        int length, uint flags, out IntPtr statement, IntPtr tail);
    [DllImport(Library, EntryPoint = "sqlite3_step")]
    private static extern int Step(IntPtr statement);
    [DllImport(Library, EntryPoint = "sqlite3_finalize")]
    private static extern int FinalizeStatement(IntPtr statement);
    [DllImport(Library, EntryPoint = "sqlite3_column_type")]
    private static extern int ColumnType(IntPtr statement, int index);
    [DllImport(Library, EntryPoint = "sqlite3_column_int64")]
    private static extern long ColumnInteger(IntPtr statement, int index);
    [DllImport(Library, EntryPoint = "sqlite3_column_double")]
    private static extern double ColumnDouble(IntPtr statement, int index);
    [DllImport(Library, EntryPoint = "sqlite3_column_text")]
    private static extern IntPtr ColumnText(IntPtr statement, int index);
    [DllImport(Library, EntryPoint = "sqlite3_column_blob")]
    private static extern IntPtr ColumnBlob(IntPtr statement, int index);
    [DllImport(Library, EntryPoint = "sqlite3_column_bytes")]
    private static extern int ColumnBytes(IntPtr statement, int index);
}

internal sealed class GeoPackageRejection(string code) : Exception(code);
