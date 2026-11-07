using System.Net;
using Microsoft.Data.Sqlite;
using NetWatch.Core.Capture;
using NetWatch.Core.Processes;
using NetWatch.Infrastructure.History;
using Xunit;

namespace NetWatch.IntegrationTests.History;

public sealed class HistoryStoreTests : IAsyncLifetime
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "NetWatch-synthetic-history-" + Guid.NewGuid().ToString("N"));
    private string DatabasePath => Path.Combine(_directory, "history.db");
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(_directory);
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        // Only this fixture's fixed, uniquely created directory, never a supplied path.
        Directory.Delete(_directory, recursive: true);
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task WalStore_CommitsRealFactsAndDurableCursorAcrossRestart()
    {
        var id = Guid.NewGuid();
        Guid epoch;
        await using (var store = new HistoryStore(DatabasePath))
        {
            await store.InitializeAsync(Token);
            await store.AppendAsync([Observation(id)], Token);
            var page = await store.ReadAsync(0, 100, Token);
            epoch = page.Epoch;
            Assert.NotEqual(Guid.Empty, epoch);
            Assert.Equal(1, page.Watermark);
            Assert.Equal(1, Assert.Single(page.Entries).Sequence);
        }
        await using var restarted = new HistoryStore(DatabasePath);
        await restarted.InitializeAsync(Token);
        var persisted = await restarted.ReadAsync(0, 100, Token);
        Assert.Equal(epoch, persisted.Epoch);
        var item = Assert.Single(persisted.Entries).Observation;
        Assert.Equal(id, item.Id);
        Assert.Equal(new ProcessKey(42, 123456), item.Process);
        Assert.Equal(42, item.ObservedPid);
        Assert.Equal("192.0.2.20", item.LocalAddress.ToString());
        Assert.Equal(49152, item.LocalPort);
        Assert.Equal("198.51.100.10", item.RemoteAddress!.ToString());
        Assert.Equal(443, item.RemotePort);
        Assert.Equal(TransportProtocol.Tcp, item.Protocol);
        Assert.Equal(NetworkState.Established, item.State);
        Assert.Equal(ObservationSource.Snapshot, item.Source);
        Assert.Equal(new DateTimeOffset(2026, 11, 7, 12, 0, 0, TimeSpan.Zero).AddTicks(123450), item.ObservedUtc);
        await using var connection = Open(DatabasePath);
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode";
        Assert.Equal("wal", (string)(await command.ExecuteScalarAsync(Token))!);
    }

    [Fact]
    public async Task ConcurrentBatches_AreSerializedWithoutLostOrDuplicateFacts()
    {
        await using var store = new HistoryStore(DatabasePath);
        await store.InitializeAsync(Token);
        var items = Enumerable.Range(0, 20).Select(_ => Observation(Guid.NewGuid())).ToArray();
        await Task.WhenAll(items.Select(item => Task.Run(() => store.AppendAsync([item], Token), Token)));
        await store.AppendAsync([items[0]], Token);
        var first = await store.ReadAsync(0, 7, Token);
        Assert.Equal(7, first.Entries.Count);
        Assert.Equal(20, first.Watermark);
        var second = await store.ReadAsync(first.Entries[^1].Sequence, 100, Token);
        Assert.Equal(13, second.Entries.Count);
        Assert.Equal(first.Epoch, second.Epoch);
        Assert.Equal(Enumerable.Range(1, 20).Select(value => (long)value), first.Entries.Concat(second.Entries).Select(entry => entry.Sequence));
        Assert.Equal(items.Select(item => item.Id).Order(), first.Entries.Concat(second.Entries).Select(entry => entry.Observation.Id).Order());
    }

    [Fact]
    public async Task OnlineBackup_ContainsCommittedWalDataAndLeavesSourceUsable()
    {
        await using var store = new HistoryStore(DatabasePath);
        await store.InitializeAsync(Token);
        var id = Guid.NewGuid();
        await store.AppendAsync([Observation(id)], Token);
        var backupPath = Path.Combine(_directory, "backup.db");
        await store.BackupToAsync(backupPath, Token);
        await store.AppendAsync([Observation(Guid.NewGuid())], Token);
        await using var restored = new HistoryStore(backupPath);
        await restored.InitializeAsync(Token);
        var backup = await restored.ReadAsync(0, 100, Token);
        Assert.Equal(id, Assert.Single(backup.Entries).Observation.Id);
        Assert.Equal(2, (await store.ReadAsync(0, 100, Token)).Entries.Count);
        await using var connection = Open(backupPath);
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check";
        Assert.Equal("ok", (string)(await command.ExecuteScalarAsync(Token))!);
    }

    [Fact]
    public async Task Backup_RefusesToOverwriteAnExistingBackup()
    {
        await using var store = new HistoryStore(DatabasePath);
        await store.InitializeAsync(Token);
        var path = Path.Combine(_directory, "backup.db");
        await store.BackupToAsync(path, Token);
        var before = await File.ReadAllBytesAsync(path, Token);
        await Assert.ThrowsAsync<IOException>(() => store.BackupToAsync(path, Token));
        Assert.Equal(before, await File.ReadAllBytesAsync(path, Token));
    }

    [Fact]
    public async Task UnknownSchema_IsNotOverwritten()
    {
        await using (var connection = Open(DatabasePath))
        {
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA user_version=999; CREATE TABLE future_data(value TEXT); INSERT INTO future_data VALUES('synthetic-preserve');";
            await command.ExecuteNonQueryAsync(Token);
        }
        await using var store = new HistoryStore(DatabasePath);
        await Assert.ThrowsAsync<NotSupportedException>(() => store.InitializeAsync(Token));
        await using var read = Open(DatabasePath);
        using var query = read.CreateCommand();
        query.CommandText = "SELECT value FROM future_data";
        Assert.Equal("synthetic-preserve", (string)(await query.ExecuteScalarAsync(Token))!);
    }

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(0, 0)]
    [InlineData(0, 501)]
    public async Task InvalidPageBounds_AreRejected(long after, int size)
    {
        await using var store = new HistoryStore(DatabasePath);
        await store.InitializeAsync(Token);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => store.ReadAsync(after, size, Token));
    }

    [Fact]
    public async Task CancelledWrite_DoesNotAdvanceCursor()
    {
        await using var store = new HistoryStore(DatabasePath);
        await store.InitializeAsync(Token);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.AppendAsync([Observation(Guid.NewGuid())], cancelled.Token));
        var page = await store.ReadAsync(0, 10, Token);
        Assert.Equal(0, page.Watermark);
        Assert.Empty(page.Entries);
    }

    [Fact]
    public async Task MisreportedBatchCount_CannotBypassBoundOrAdvanceCursor()
    {
        await using var store = new HistoryStore(DatabasePath);
        await store.InitializeAsync(Token);
        var dishonest = new MisreportedBatch();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => store.AppendAsync(dishonest, Token));
        Assert.True(dishonest.Enumerated <= 501);
        Assert.Equal(0, (await store.ReadAsync(0, 10, Token)).Watermark);
    }

    private sealed class MisreportedBatch : IReadOnlyList<NetworkObservation>
    {
        public int Enumerated { get; private set; }
        public int Count => 1;
        public NetworkObservation this[int index] => Observation(Guid.NewGuid());
        public IEnumerator<NetworkObservation> GetEnumerator()
        {
            for (var i = 0; i < 1000; i++)
            {
                Enumerated++;
                yield return Observation(Guid.NewGuid());
            }
        }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [Fact]
    public async Task IncrementalBackup_AllowsAppendBetweenStepsAndHonorsCancellation()
    {
        await using var store = new HistoryStore(DatabasePath);
        await store.InitializeAsync(Token);
        for (var batch = 0; batch < 10; batch++)
            await store.AppendAsync(Enumerable.Range(0, 500).Select(_ => Observation(Guid.NewGuid())).ToArray(), Token);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var sawPartialCopy = false;
        Task? concurrentWrite = null;
        var progress = new InlineProgress(value =>
        {
            if (sawPartialCopy) return;
            Assert.True(value.RemainingPages > 0);
            Assert.True(value.TotalPages > value.RemainingPages);
            sawPartialCopy = true;
            concurrentWrite = store.AppendAsync([Observation(Guid.NewGuid())], Token);
            // Async SQLite operations complete synchronously when the gate is free.
            // No blocking test wait: a held backup writer gate fails this assertion.
            Assert.True(concurrentWrite.IsCompletedSuccessfully);
            cancellation.Cancel();
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.BackupToAsync(
            Path.Combine(_directory, "cancelled-backup.db"), cancellation.Token, progress));
        Assert.True(sawPartialCopy);
        Assert.NotNull(concurrentWrite);
        await concurrentWrite;
        Assert.Equal(5001, (await store.ReadAsync(0, 1, Token)).Watermark);
    }

    private sealed class InlineProgress(Action<HistoryBackupProgress> report) : IProgress<HistoryBackupProgress>
    {
        public void Report(HistoryBackupProgress value) => report(value);
    }

    private static NetworkObservation Observation(Guid id) => new(id, new ProcessKey(42, 123456), 42,
        IPAddress.Parse("192.0.2.20"), 49152, IPAddress.Parse("198.51.100.10"), 443,
        TransportProtocol.Tcp, NetworkState.Established, ObservationSource.Snapshot,
        new DateTimeOffset(2026, 11, 7, 12, 0, 0, TimeSpan.Zero).AddTicks(123450));

    private static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }
}
