using Microsoft.Data.Sqlite;
using NetWatch.Core.Intelligence;

namespace NetWatch.Infrastructure.Intelligence;

public enum LookupEnqueueResult { Added, Duplicate, Full, ConsentRequired }
public enum LookupCompletion { Checked, TransientFailure, RateLimited, AuthenticationFailed, InvalidResponse }
public sealed record StoredProviderConsent(ReputationProvider Provider, long Revision, bool Enabled);
public sealed record PendingQueueStatus(int Count, int Capacity);

public sealed class PendingLookupClaim
{
    internal PendingLookupClaim(Guid ticket, PublicIpIndicator ip, ProviderConsentLease consent, int attempt, long credentialRevision)
    { Ticket = ticket; Ip = ip; Consent = consent; Attempt = attempt; CredentialRevision = credentialRevision; }
    public Guid Ticket { get; }
    public PublicIpIndicator Ip { get; }
    public ProviderConsentLease Consent { get; }
    public int Attempt { get; }
    public long CredentialRevision { get; }
}

// Service-private scheduling database. No capture, domain, process or key fields.
// Claiming does not send; the transport must still honor the consent lease.
public sealed class PendingLookupQueue : IAsyncDisposable
{
    private readonly string _path;
    private readonly TimeProvider _clock;
    private readonly int _capacity;
    private readonly int _maxAttempts;
    private readonly TimeSpan _lifetime;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly SemaphoreSlim _consentGate = new(1, 1);
    private readonly SqliteConnection _connection;
    private ProviderConsentLedger? _consent;
    private FileStream? _exclusiveOwner;
    private bool _ready;
    private bool _disposed;

    public PendingLookupQueue(string databasePath, TimeProvider clock, int capacity = 1000,
        int maxAttempts = 5, TimeSpan? lifetime = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentNullException.ThrowIfNull(clock);
        if (capacity is < 1 or > 10000) throw new ArgumentOutOfRangeException(nameof(capacity));
        if (maxAttempts is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(maxAttempts));
        _lifetime = lifetime ?? TimeSpan.FromHours(24);
        if (_lifetime <= TimeSpan.Zero || _lifetime > TimeSpan.FromDays(7)) throw new ArgumentOutOfRangeException(nameof(lifetime));
        _path = Path.GetFullPath(databasePath);
        _clock = clock;
        _capacity = capacity;
        _maxAttempts = maxAttempts;
        _connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _path, Pooling = false, DefaultTimeout = 1 }.ToString());
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_ready) return;
            // One live owner is essential: cancellation leases are in memory.
            // The installer must protect this directory, including this lock file.
            _exclusiveOwner ??= new FileStream(_path + ".owner", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            if (_connection.State != System.Data.ConnectionState.Open) await _connection.OpenAsync(cancellationToken);
            using var version = Command(null, "PRAGMA user_version");
            var schema = Convert.ToInt64(await version.ExecuteScalarAsync(cancellationToken), System.Globalization.CultureInfo.InvariantCulture);
            using var application = Command(null, "PRAGMA application_id");
            var applicationId = Convert.ToInt64(await application.ExecuteScalarAsync(cancellationToken), System.Globalization.CultureInfo.InvariantCulture);
            if (schema is not (0 or 2) || (schema == 2 && applicationId != 1314345297))
                throw new NotSupportedException("Pending work database is not compatible; preserve it for recovery.");
            if (schema == 0)
            {
                using var tables = Command(null, "SELECT count(*) FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'");
                if ((long)(await tables.ExecuteScalarAsync(cancellationToken))! != 0)
                    throw new NotSupportedException("Unrecognized database was preserved without schema changes.");
            }
            using var wal = Command(null, "PRAGMA journal_mode=WAL");
            if (!string.Equals((string?)await wal.ExecuteScalarAsync(cancellationToken), "wal", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Pending work requires WAL mode.");
            using var settings = Command(null, "PRAGMA foreign_keys=ON; PRAGMA synchronous=FULL; PRAGMA busy_timeout=1000");
            await settings.ExecuteNonQueryAsync(cancellationToken);
            using var transaction = _connection.BeginTransaction();
            using var create = Command(transaction, """
                CREATE TABLE IF NOT EXISTS QueueConsent(
                    Provider INTEGER PRIMARY KEY CHECK(Provider IN (0,1,2)), Revision INTEGER NOT NULL CHECK(Revision>=0),
                    Enabled INTEGER NOT NULL CHECK(Enabled IN (0,1)), NextAllowedUtc INTEGER NOT NULL DEFAULT 0,
                    CredentialRejected INTEGER NOT NULL DEFAULT 0 CHECK(CredentialRejected IN (0,1)),
                    CredentialRevision INTEGER NOT NULL DEFAULT 0 CHECK(CredentialRevision>=0));
                INSERT INTO QueueConsent(Provider,Revision,Enabled) VALUES(0,0,0),(1,0,0),(2,0,0) ON CONFLICT DO NOTHING;
                CREATE TABLE IF NOT EXISTS PendingLookups(
                    Provider INTEGER NOT NULL REFERENCES QueueConsent(Provider), Ip TEXT NOT NULL CHECK(length(Ip) BETWEEN 2 AND 45),
                    ConsentRevision INTEGER NOT NULL CHECK(ConsentRevision>0), CreatedUtc INTEGER NOT NULL,
                    ExpiresUtc INTEGER NOT NULL, NextUtc INTEGER NOT NULL, Manual INTEGER NOT NULL CHECK(Manual IN (0,1)),
                    Attempts INTEGER NOT NULL DEFAULT 0 CHECK(Attempts>=0), Ticket TEXT, LeaseUntilUtc INTEGER NOT NULL DEFAULT 0,
                    CredentialRevision INTEGER NOT NULL DEFAULT 0 CHECK(CredentialRevision>=0),
                    PRIMARY KEY(Provider,Ip));
                CREATE INDEX IF NOT EXISTS IX_Pending_Due ON PendingLookups(Provider,NextUtc,Manual,CreatedUtc);
                PRAGMA application_id=1314345297;
                PRAGMA user_version=2;
                """);
            await create.ExecuteNonQueryAsync(cancellationToken);
            var restored = new List<ProviderConsentSnapshot>(3);
            using (var query = Command(transaction, "SELECT Provider,Revision,Enabled FROM QueueConsent ORDER BY Provider"))
            await using (var reader = await query.ExecuteReaderAsync(cancellationToken))
                while (await reader.ReadAsync(cancellationToken))
                    restored.Add(new((ReputationProvider)reader.GetInt32(0), reader.GetInt64(1), reader.GetInt32(2) == 1));
            _consent = new ProviderConsentLedger(restored);
            cancellationToken.ThrowIfCancellationRequested();
            transaction.Commit();
            using var check = Command(null, "PRAGMA quick_check");
            if (!string.Equals((string?)await check.ExecuteScalarAsync(cancellationToken), "ok", StringComparison.Ordinal))
                throw new InvalidDataException("Pending work integrity failed; database preserved.");
            _ready = true;
        }
        finally { _gate.Release(); }
    }

    public async Task<StoredProviderConsent> GetConsentAsync(ReputationProvider provider, CancellationToken cancellationToken = default)
    {
        Validate(provider);
        await _gate.WaitAsync(cancellationToken);
        try { Ready(); return await ReadConsent(provider, null, cancellationToken); }
        finally { _gate.Release(); }
    }

    public async Task<StoredProviderConsent> SetConsentAsync(ReputationProvider provider, bool enabled, long expectedRevision,
        CancellationToken cancellationToken = default)
    {
        Validate(provider);
        ArgumentOutOfRangeException.ThrowIfNegative(expectedRevision);
        await _consentGate.WaitAsync(cancellationToken);
        try
        {
            StoredProviderConsent changed;
            await _gate.WaitAsync(cancellationToken);
            try
            {
                Ready();
                using var transaction = _connection.BeginTransaction();
                var previous = await ReadConsent(provider, transaction, cancellationToken);
                if (previous.Revision != expectedRevision) throw new InvalidOperationException("Consent revision is stale.");
                changed = new(provider, checked(previous.Revision + 1), enabled);
                using var update = Command(transaction, """
                    UPDATE QueueConsent SET Revision=$revision, Enabled=$enabled WHERE Provider=$provider;
                    DELETE FROM PendingLookups WHERE Provider=$provider;
                    """, ("$revision", changed.Revision), ("$enabled", enabled ? 1 : 0), ("$provider", (int)provider));
                await update.ExecuteNonQueryAsync(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                transaction.Commit();
            }
            finally { _gate.Release(); }
            // A concurrent claim sees a durable revision mismatch and fails closed
            // during this handover. Callbacks run without the database gate held.
            _consent!.Set(provider, enabled, expectedRevision);
            return changed;
        }
        finally { _consentGate.Release(); }
    }

    public async Task<LookupEnqueueResult> EnqueueAsync(PublicIpIndicator ip, ReputationProvider provider, long consentRevision,
        bool manual = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ip);
        Validate(provider);
        ArgumentOutOfRangeException.ThrowIfNegative(consentRevision);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            Ready();
            using var transaction = _connection.BeginTransaction();
            var now = Now();
            await Prune(transaction, now, cancellationToken);
            var consent = await ReadConsent(provider, transaction, cancellationToken);
            if (!consent.Enabled || consent.Revision != consentRevision) return LookupEnqueueResult.ConsentRequired;
            using var duplicate = Command(transaction, "UPDATE PendingLookups SET Manual=MAX(Manual,$manual) WHERE Provider=$provider AND Ip=$ip",
                ("$manual", manual ? 1 : 0), ("$provider", (int)provider), ("$ip", ip.Value));
            if (await duplicate.ExecuteNonQueryAsync(cancellationToken) != 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                transaction.Commit();
                return LookupEnqueueResult.Duplicate;
            }
            using var count = Command(transaction, "SELECT count(*) FROM PendingLookups");
            if ((long)(await count.ExecuteScalarAsync(cancellationToken))! >= _capacity) return LookupEnqueueResult.Full;
            using var insert = Command(transaction, """
                INSERT INTO PendingLookups(Provider,Ip,ConsentRevision,CreatedUtc,ExpiresUtc,NextUtc,Manual)
                VALUES($provider,$ip,$revision,$now,$expires,$now,$manual)
                """, ("$provider", (int)provider), ("$ip", ip.Value), ("$revision", consentRevision), ("$now", now),
                ("$expires", (_clock.GetUtcNow() + _lifetime).ToUnixTimeMilliseconds()), ("$manual", manual ? 1 : 0));
            await insert.ExecuteNonQueryAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            transaction.Commit();
            return LookupEnqueueResult.Added;
        }
        finally { _gate.Release(); }
    }

    public async Task<PendingLookupClaim?> ClaimAsync(ReputationProvider provider, CancellationToken cancellationToken = default)
    {
        Validate(provider);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            Ready();
            using var transaction = _connection.BeginTransaction();
            var now = Now();
            await Prune(transaction, now, cancellationToken);
            var consent = await ReadConsent(provider, transaction, cancellationToken);
            if (!consent.Enabled || !_consent!.TryAcquire(provider, consent.Revision, out var lease)) return null;
            using var query = Command(transaction, """
                SELECT p.Ip,p.Attempts,c.CredentialRevision FROM PendingLookups p JOIN QueueConsent c ON c.Provider=p.Provider
                WHERE p.Provider=$provider AND p.NextUtc<=$now AND p.LeaseUntilUtc<=$now AND p.Attempts<$max
                    AND p.ExpiresUtc>$now
                    AND c.NextAllowedUtc<=$now AND c.CredentialRejected=0
                    AND NOT EXISTS(SELECT 1 FROM PendingLookups x WHERE x.Provider=$provider AND x.LeaseUntilUtc>$now)
                ORDER BY p.Manual DESC,p.CreatedUtc,p.Ip LIMIT 1
                """, ("$provider", (int)provider), ("$now", now), ("$max", _maxAttempts));
            string ip;
            int attempt;
            long credentialRevision;
            await using (var reader = await query.ExecuteReaderAsync(cancellationToken))
            {
                if (!await reader.ReadAsync(cancellationToken)) { transaction.Commit(); return null; }
                ip = reader.GetString(0);
                attempt = checked(reader.GetInt32(1) + 1);
                credentialRevision = reader.GetInt64(2);
            }
            // Revalidate restored data at the typed egress boundary as well.
            if (!PublicIpIndicator.TryCreate(ip, out var indicator)) throw new InvalidDataException("Pending work contains an ineligible indicator; no dispatch permitted.");
            var ticket = Guid.NewGuid();
            using var update = Command(transaction, """
                UPDATE PendingLookups SET Attempts=$attempt, Ticket=$ticket, LeaseUntilUtc=$until, CredentialRevision=$credential
                WHERE Provider=$provider AND Ip=$ip
                """, ("$attempt", attempt), ("$ticket", ticket.ToString("D")), ("$until", now + 60000), ("$provider", (int)provider), ("$ip", ip));
            update.Parameters.AddWithValue("$credential", credentialRevision);
            await update.ExecuteNonQueryAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            transaction.Commit();
            return new PendingLookupClaim(ticket, indicator, lease, attempt, credentialRevision);
        }
        finally { _gate.Release(); }
    }

    public async Task<bool> CompleteAsync(PendingLookupClaim claim, LookupCompletion completion, TimeSpan? retryAfter = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(claim);
        if (!Enum.IsDefined(completion)) throw new ArgumentOutOfRangeException(nameof(completion));
        if (retryAfter < TimeSpan.Zero || retryAfter > TimeSpan.FromDays(1)) throw new ArgumentOutOfRangeException(nameof(retryAfter));
        await _gate.WaitAsync(cancellationToken);
        try
        {
            Ready();
            using var transaction = _connection.BeginTransaction();
            var now = Now();
            await Prune(transaction, now, cancellationToken);
            using var find = Command(transaction, """
                SELECT Attempts FROM PendingLookups WHERE Ticket=$ticket AND Provider=$provider AND Ip=$ip
                    AND ConsentRevision=$revision AND LeaseUntilUtc>$now
                    AND CredentialRevision=$credential
                """, ("$ticket", claim.Ticket.ToString("D")), ("$provider", (int)claim.Consent.Provider), ("$ip", claim.Ip.Value),
                ("$revision", claim.Consent.Revision), ("$now", now), ("$credential", claim.CredentialRevision));
            var value = await find.ExecuteScalarAsync(cancellationToken);
            if (value is null) { transaction.Commit(); return false; }
            var attempt = Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture);
            var retry = completion is LookupCompletion.TransientFailure or LookupCompletion.RateLimited or LookupCompletion.InvalidResponse;
            var delay = TimeSpan.FromSeconds(Math.Min(3600, 15 * Math.Pow(2, attempt - 1)));
            if (completion == LookupCompletion.RateLimited && retryAfter is null) retryAfter = TimeSpan.FromMinutes(1);
            if (retryAfter > delay) delay = retryAfter.Value;
            using var finish = Command(transaction,
                retry && attempt < _maxAttempts
                    ? "UPDATE PendingLookups SET Ticket=NULL,LeaseUntilUtc=0,NextUtc=$next WHERE Ticket=$ticket; DELETE FROM PendingLookups WHERE Ticket IS NULL AND ExpiresUtc<=$now"
                    : "DELETE FROM PendingLookups WHERE Ticket=$ticket",
                ("$ticket", claim.Ticket.ToString("D")), ("$next", (_clock.GetUtcNow() + delay).ToUnixTimeMilliseconds()), ("$now", now));
            await finish.ExecuteNonQueryAsync(cancellationToken);
            if (completion is LookupCompletion.RateLimited or LookupCompletion.AuthenticationFailed)
            {
                using var cooldown = Command(transaction, """
                    UPDATE QueueConsent SET NextAllowedUtc=MAX(NextAllowedUtc,$next),
                        CredentialRejected=CASE WHEN CredentialRevision=$credential THEN MAX(CredentialRejected,$rejected) ELSE CredentialRejected END
                    WHERE Provider=$provider
                    """, ("$next", (_clock.GetUtcNow() + delay).ToUnixTimeMilliseconds()),
                    ("$rejected", completion == LookupCompletion.AuthenticationFailed ? 1 : 0), ("$provider", (int)claim.Consent.Provider),
                    ("$credential", claim.CredentialRevision));
                await cooldown.ExecuteNonQueryAsync(cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();
            transaction.Commit();
            return true;
        }
        finally { _gate.Release(); }
    }

    // Invoke only after the service successfully stores a replacement credential.
    public async Task NotifyCredentialReplacedAsync(ReputationProvider provider, CancellationToken cancellationToken = default)
    {
        Validate(provider);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            Ready();
            using var update = Command(null, "UPDATE QueueConsent SET CredentialRejected=0,CredentialRevision=CredentialRevision+1 WHERE Provider=$provider AND CredentialRevision<9223372036854775807", ("$provider", (int)provider));
            if (await update.ExecuteNonQueryAsync(cancellationToken) != 1) throw new InvalidOperationException("Credential revision is exhausted.");
        }
        finally { _gate.Release(); }
    }

    public async Task<PendingQueueStatus> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            Ready();
            using var transaction = _connection.BeginTransaction();
            await Prune(transaction, Now(), cancellationToken);
            using var query = Command(transaction, "SELECT count(*) FROM PendingLookups");
            var count = Convert.ToInt32(await query.ExecuteScalarAsync(cancellationToken), System.Globalization.CultureInfo.InvariantCulture);
            transaction.Commit();
            return new(count, _capacity);
        }
        finally { _gate.Release(); }
    }

    public async ValueTask DisposeAsync()
    {
        await _consentGate.WaitAsync();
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
            try { _consent?.Dispose(); }
            finally { _exclusiveOwner?.Dispose(); }
        }
        finally { _consentGate.Release(); }
    }

    private async Task<StoredProviderConsent> ReadConsent(ReputationProvider provider, SqliteTransaction? transaction, CancellationToken token)
    {
        using var query = Command(transaction, "SELECT Revision,Enabled FROM QueueConsent WHERE Provider=$provider", ("$provider", (int)provider));
        await using var reader = await query.ExecuteReaderAsync(token);
        if (!await reader.ReadAsync(token)) throw new InvalidDataException("Consent persistence is incomplete.");
        return new(provider, reader.GetInt64(0), reader.GetInt32(1) == 1);
    }

    private async Task Prune(SqliteTransaction transaction, long now, CancellationToken token)
    {
        using var prune = Command(transaction, """
            DELETE FROM PendingLookups WHERE (ExpiresUtc<=$now AND LeaseUntilUtc<=$now) OR (Attempts>=$max AND LeaseUntilUtc<=$now)
                OR NOT EXISTS(SELECT 1 FROM QueueConsent c WHERE c.Provider=PendingLookups.Provider AND c.Enabled=1 AND c.Revision=PendingLookups.ConsentRevision)
            """, ("$now", now), ("$max", _maxAttempts));
        await prune.ExecuteNonQueryAsync(token);
    }

    private SqliteCommand Command(SqliteTransaction? transaction, string sql, params (string Name, object Value)[] parameters)
    {
        var command = _connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var parameter in parameters) command.Parameters.AddWithValue(parameter.Name, parameter.Value);
        return command;
    }
    private long Now() => _clock.GetUtcNow().ToUnixTimeMilliseconds();
    private static void Validate(ReputationProvider provider)
    {
        if (!Enum.IsDefined(provider)) throw new ArgumentOutOfRangeException(nameof(provider));
    }
    private void Ready()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_ready) throw new InvalidOperationException("Pending work must be initialized before use.");
    }
}
