using System.Net;
using Microsoft.Data.Sqlite;
using NetWatch.Core.Capture;
using NetWatch.Core.Processes;

namespace NetWatch.Infrastructure.History;

public sealed record HistoryEntry(long Sequence, NetworkObservation Observation);
public sealed record HistoryPage(Guid Epoch, long Watermark, IReadOnlyList<HistoryEntry> Entries);
public sealed record HistoryBackupProgress(int RemainingPages, int TotalPages);

// The service owns this store. It is not a UI file-access or arbitrary IPC path API.
public sealed class HistoryStore : IAsyncDisposable
{
    private readonly SqliteConnection _connection;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly SemaphoreSlim _backupGate = new(1, 1);
    private readonly CancellationTokenSource _lifetimeCancellation = new();
    private readonly string _databasePath;
    private bool _initialized;
    private bool _disposed;
    private Guid _epoch;

    public HistoryStore(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        _databasePath = Path.GetFullPath(databasePath);
        _connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Pooling = false,
            DefaultTimeout = 5
        }.ToString());
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_initialized) return;
            if (_connection.State != System.Data.ConnectionState.Open) await _connection.OpenAsync(cancellationToken);
            using var command = _connection.CreateCommand();
            command.CommandText = "PRAGMA user_version";
            var version = Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken), System.Globalization.CultureInfo.InvariantCulture);
            if (version is not (0 or 1)) throw new NotSupportedException("History schema requires a compatible application version.");
            if (version == 0)
            {
                command.CommandText = "SELECT count(*) FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'";
                if ((long)(await command.ExecuteScalarAsync(cancellationToken))! != 0)
                    throw new NotSupportedException("Unrecognized existing database; no changes were applied.");
            }
            command.CommandText = "PRAGMA journal_mode=WAL;";
            if (!string.Equals((string?)await command.ExecuteScalarAsync(cancellationToken), "wal", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("WAL mode is unavailable.");
            command.CommandText = "PRAGMA foreign_keys=ON; PRAGMA synchronous=FULL; PRAGMA busy_timeout=5000;";
            await command.ExecuteNonQueryAsync(cancellationToken);
            using (var transaction = _connection.BeginTransaction())
            {
                command.Transaction = transaction;
                command.CommandText = """
                    CREATE TABLE IF NOT EXISTS DatabaseIdentity(Singleton INTEGER PRIMARY KEY CHECK(Singleton=1), Epoch TEXT NOT NULL);
                    CREATE TABLE IF NOT EXISTS CaptureObservations(
                        Sequence INTEGER PRIMARY KEY, ObservationId TEXT NOT NULL UNIQUE,
                        Pid INTEGER NOT NULL CHECK(Pid>=0), CreationFileTime INTEGER CHECK(CreationFileTime>0),
                        LocalAddress BLOB NOT NULL CHECK(length(LocalAddress) IN (4,16)), LocalScope INTEGER NOT NULL,
                        LocalPort INTEGER NOT NULL CHECK(LocalPort BETWEEN 0 AND 65535),
                        RemoteAddress BLOB CHECK(RemoteAddress IS NULL OR length(RemoteAddress) IN (4,16)),
                        RemoteScope INTEGER NOT NULL, RemotePort INTEGER CHECK(RemotePort BETWEEN 0 AND 65535),
                        Protocol INTEGER NOT NULL CHECK(Protocol IN (6,17)), State INTEGER NOT NULL,
                        Source INTEGER NOT NULL CHECK(Source IN (1,2)), ObservedUtc INTEGER NOT NULL,
                        CHECK((RemoteAddress IS NULL)=(RemotePort IS NULL)));
                    CREATE INDEX IF NOT EXISTS IX_Capture_Time ON CaptureObservations(ObservedUtc,Sequence);
                    CREATE INDEX IF NOT EXISTS IX_Capture_Process ON CaptureObservations(Pid,CreationFileTime,Sequence);
                    CREATE TABLE IF NOT EXISTS ChangeLog(Sequence INTEGER PRIMARY KEY REFERENCES CaptureObservations(Sequence), EntityId TEXT NOT NULL);
                    INSERT INTO DatabaseIdentity(Singleton,Epoch) VALUES(1,$epoch) ON CONFLICT(Singleton) DO NOTHING;
                    PRAGMA user_version=1;
                    """;
                command.Parameters.AddWithValue("$epoch", Guid.NewGuid().ToString("D"));
                await command.ExecuteNonQueryAsync(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                transaction.Commit();
                command.Transaction = null;
            }
            command.Parameters.Clear();
            command.CommandText = "SELECT Epoch FROM DatabaseIdentity WHERE Singleton=1";
            _epoch = Guid.Parse((string)(await command.ExecuteScalarAsync(cancellationToken))!);
            command.CommandText = "PRAGMA quick_check";
            if (!string.Equals((string?)await command.ExecuteScalarAsync(cancellationToken), "ok", StringComparison.Ordinal))
                throw new InvalidDataException("History integrity failed; preserve the database for recovery.");
            _initialized = true;
        }
        finally { _gate.Release(); }
    }

    public async Task AppendAsync(IReadOnlyList<NetworkObservation> observations, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(observations);
        if (observations.Count > 500) throw new ArgumentOutOfRangeException(nameof(observations));
        // Bound enumeration itself; IReadOnlyList.Count is not a trustworthy
        // allocation bound and caller-owned collections can change before copying.
        var batch = observations.Take(501).ToArray();
        if (batch.Length > 500) throw new ArgumentOutOfRangeException(nameof(observations));
        if (batch.Any(item => item is null)) throw new ArgumentException("A batch cannot contain absent observations.", nameof(observations));
        await _gate.WaitAsync(cancellationToken);
        try
        {
            EnsureReady();
            using var transaction = _connection.BeginTransaction();
            foreach (var item in batch)
            {
                using var command = _connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = """
                    INSERT INTO CaptureObservations(ObservationId,Pid,CreationFileTime,LocalAddress,LocalScope,LocalPort,
                        RemoteAddress,RemoteScope,RemotePort,Protocol,State,Source,ObservedUtc)
                    VALUES($id,$pid,$created,$local,$localScope,$localPort,$remote,$remoteScope,$remotePort,$protocol,$state,$source,$utc)
                    ON CONFLICT(ObservationId) DO NOTHING RETURNING Sequence;
                    """;
                var local = item.LocalAddress;
                var remote = item.RemoteAddress;
                command.Parameters.AddWithValue("$id", item.Id.ToString("D"));
                command.Parameters.AddWithValue("$pid", item.ObservedPid);
                command.Parameters.AddWithValue("$created", (object?)item.Process?.CreationTimeFileTimeUtc ?? DBNull.Value);
                command.Parameters.AddWithValue("$local", local.GetAddressBytes());
                command.Parameters.AddWithValue("$localScope", Scope(local));
                command.Parameters.AddWithValue("$localPort", item.LocalPort);
                command.Parameters.AddWithValue("$remote", (object?)remote?.GetAddressBytes() ?? DBNull.Value);
                command.Parameters.AddWithValue("$remoteScope", remote is null ? 0 : Scope(remote));
                command.Parameters.AddWithValue("$remotePort", (object?)item.RemotePort ?? DBNull.Value);
                command.Parameters.AddWithValue("$protocol", (int)item.Protocol);
                command.Parameters.AddWithValue("$state", (int)item.State);
                command.Parameters.AddWithValue("$source", (int)item.Source);
                command.Parameters.AddWithValue("$utc", (item.ObservedUtc.UtcTicks - DateTimeOffset.UnixEpoch.UtcTicks) / 10);
                var sequence = await command.ExecuteScalarAsync(cancellationToken);
                if (sequence is null) continue;
                command.CommandText = "INSERT INTO ChangeLog(Sequence,EntityId) VALUES($sequence,$id)";
                command.Parameters.AddWithValue("$sequence", sequence);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();
            transaction.Commit();
        }
        finally { _gate.Release(); }
    }

    public async Task<HistoryPage> ReadAsync(long afterSequence, int pageSize, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(afterSequence);
        if (pageSize is < 1 or > 500) throw new ArgumentOutOfRangeException(nameof(pageSize));
        await _gate.WaitAsync(cancellationToken);
        try
        {
            EnsureReady();
            using var transaction = _connection.BeginTransaction(deferred: true);
            using var command = _connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "SELECT COALESCE(MAX(Sequence),0) FROM ChangeLog";
            var watermark = (long)(await command.ExecuteScalarAsync(cancellationToken))!;
            command.CommandText = "SELECT * FROM CaptureObservations WHERE Sequence>$after AND Sequence<=$watermark ORDER BY Sequence LIMIT $limit";
            command.Parameters.AddWithValue("$after", afterSequence);
            command.Parameters.AddWithValue("$watermark", watermark);
            command.Parameters.AddWithValue("$limit", pageSize);
            var entries = new List<HistoryEntry>(pageSize);
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    var local = Address((byte[])reader[4], reader.GetInt64(5));
                    var remote = reader.IsDBNull(7) ? null : Address((byte[])reader[7], reader.GetInt64(8));
                    entries.Add(new HistoryEntry(reader.GetInt64(0), new NetworkObservation(Guid.Parse(reader.GetString(1)),
                        reader.IsDBNull(3) ? null : new ProcessKey(reader.GetInt32(2), reader.GetInt64(3)), reader.GetInt32(2),
                        local, reader.GetInt32(6), remote, reader.IsDBNull(9) ? null : reader.GetInt32(9),
                        (TransportProtocol)reader.GetInt32(10), (NetworkState)reader.GetInt32(11), (ObservationSource)reader.GetInt32(12),
                        DateTimeOffset.UnixEpoch.AddTicks(checked(reader.GetInt64(13) * 10)))));
                }
            }
            transaction.Commit();
            return new HistoryPage(_epoch, watermark, entries.AsReadOnly());
        }
        finally { _gate.Release(); }
    }

    public async Task BackupToAsync(string backupPath, CancellationToken cancellationToken = default, IProgress<HistoryBackupProgress>? progress = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);
        var target = Path.GetFullPath(backupPath);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetimeCancellation.Token);
        deadline.CancelAfter(TimeSpan.FromMinutes(2));
        var token = deadline.Token;
        await _backupGate.WaitAsync(token);
        try
        {
            await _gate.WaitAsync(token);
            try { EnsureReady(); }
            finally { _gate.Release(); }
            token.ThrowIfCancellationRequested();
            // Atomic reservation prevents overwriting an existing backup. Errors
            // preserve the new partial file for explicit recovery/inspection.
            using (new FileStream(target, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None)) { }
            await using var destination = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = target,
                Mode = SqliteOpenMode.ReadWrite,
                Pooling = false
            }.ToString());
            await destination.OpenAsync(token);
            // Each job owns a separate read connection. No store writer gate is
            // held across backup I/O or caller progress notifications.
            await using var source = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = _databasePath,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false,
                DefaultTimeout = 1
            }.ToString());
            await source.OpenAsync(token);
            using var backup = SQLitePCL.raw.sqlite3_backup_init(destination.Handle!, "main", source.Handle!, "main");
            if (backup is null || backup.IsInvalid) throw new IOException("Cannot initialize a consistent history backup.");
            while (true)
            {
                token.ThrowIfCancellationRequested();
                var result = SQLitePCL.raw.sqlite3_backup_step(backup, 64);
                progress?.Report(new HistoryBackupProgress(SQLitePCL.raw.sqlite3_backup_remaining(backup), SQLitePCL.raw.sqlite3_backup_pagecount(backup)));
                if (result == SQLitePCL.raw.SQLITE_DONE) break;
                if (result == SQLitePCL.raw.SQLITE_OK) { await Task.Yield(); continue; }
                if (result is SQLitePCL.raw.SQLITE_BUSY or SQLitePCL.raw.SQLITE_LOCKED)
                {
                    await Task.Delay(25, token);
                    continue;
                }
                throw new SqliteException("Incremental history backup failed.", result);
            }
            var finish = SQLitePCL.raw.sqlite3_backup_finish(backup);
            if (finish != SQLitePCL.raw.SQLITE_OK) throw new SqliteException("History backup finalization failed.", finish);
            using var command = destination.CreateCommand();
            command.CommandText = "PRAGMA integrity_check";
            if (!string.Equals((string?)await command.ExecuteScalarAsync(token), "ok", StringComparison.Ordinal))
                throw new InvalidDataException("Backup integrity failed; the candidate was preserved.");
        }
        finally { _backupGate.Release(); }
    }

    public async ValueTask DisposeAsync()
    {
        _lifetimeCancellation.Cancel();
        await _backupGate.WaitAsync();
        try
        {
            await _gate.WaitAsync();
            try
            {
                if (_disposed) return;
                _disposed = true;
                await _connection.DisposeAsync();
            }
            finally { _gate.Release(); }
        }
        finally { _backupGate.Release(); }
    }

    private void EnsureReady()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_initialized) throw new InvalidOperationException("History must be initialized before use.");
    }

    private static long Scope(IPAddress address) => address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6 ? address.ScopeId : 0;
    private static IPAddress Address(byte[] bytes, long scope) => bytes.Length == 16 ? new IPAddress(bytes, scope) : new IPAddress(bytes);
}
