using NetWatch.Core.Intelligence;
using NetWatch.Infrastructure.Intelligence;
using Xunit;

namespace NetWatch.IntegrationTests.Intelligence;

public sealed class PendingLookupQueueTests : IAsyncLifetime
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "NetWatch-synthetic-queue-" + Guid.NewGuid().ToString("N"));
    private readonly ManualClock _clock = new();
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private string DatabasePath => Path.Combine(_directory, "pending.db");
    private static PublicIpIndicator Ip(string value = "8.8.8.8")
    {
        Assert.True(PublicIpIndicator.TryCreate(value, out var result));
        return result;
    }
    private PendingLookupQueue Create(int capacity = 3, int attempts = 3, TimeSpan? lifetime = null) =>
        new(DatabasePath, _clock, capacity, attempts, lifetime);
    public ValueTask InitializeAsync() { Directory.CreateDirectory(_directory); return ValueTask.CompletedTask; }
    public ValueTask DisposeAsync() { Directory.Delete(_directory, recursive: true); return ValueTask.CompletedTask; }

    [Fact]
    public async Task DefaultAndStaleConsent_CannotCreateWork()
    {
        await using var queue = Create();
        await queue.InitializeAsync(Token);
        Assert.Equal(new StoredProviderConsent(ReputationProvider.VirusTotal, 0, false), await queue.GetConsentAsync(ReputationProvider.VirusTotal, Token));
        Assert.Equal(LookupEnqueueResult.ConsentRequired, await queue.EnqueueAsync(Ip(), ReputationProvider.VirusTotal, 0, cancellationToken: Token));
        await queue.SetConsentAsync(ReputationProvider.VirusTotal, true, 0, Token);
        Assert.Equal(LookupEnqueueResult.ConsentRequired, await queue.EnqueueAsync(Ip(), ReputationProvider.VirusTotal, 0, cancellationToken: Token));
        Assert.Equal(0, (await queue.GetStatusAsync(Token)).Count);
    }

    [Fact]
    public async Task ConsentAndJobs_SurviveRestartWithoutImplicitOtherProviderConsent()
    {
        await using (var queue = Create())
        {
            await queue.InitializeAsync(Token);
            Assert.Equal(1, (await queue.SetConsentAsync(ReputationProvider.Otx, true, 0, Token)).Revision);
            Assert.Equal(LookupEnqueueResult.Added, await queue.EnqueueAsync(Ip(), ReputationProvider.Otx, 1, cancellationToken: Token));
        }
        await using var restarted = Create();
        await restarted.InitializeAsync(Token);
        Assert.True((await restarted.GetConsentAsync(ReputationProvider.Otx, Token)).Enabled);
        Assert.False((await restarted.GetConsentAsync(ReputationProvider.AbuseIpDb, Token)).Enabled);
        var claim = Assert.IsType<PendingLookupClaim>(await restarted.ClaimAsync(ReputationProvider.Otx, Token));
        Assert.Equal("8.8.8.8", claim.Ip.Value);
        Assert.Equal(1, claim.Consent.Revision);
        Assert.Equal(1, claim.Attempt);
        Assert.False(claim.Consent.CancellationToken.IsCancellationRequested);
    }

    [Fact]
    public async Task CapacityAndDedup_AreGlobalAndDoNotEvictExistingWork()
    {
        await using var queue = Create(capacity: 2);
        await queue.InitializeAsync(Token);
        await queue.SetConsentAsync(ReputationProvider.Otx, true, 0, Token);
        await queue.SetConsentAsync(ReputationProvider.VirusTotal, true, 0, Token);
        Assert.Equal(LookupEnqueueResult.Added, await queue.EnqueueAsync(Ip(), ReputationProvider.Otx, 1, cancellationToken: Token));
        Assert.Equal(LookupEnqueueResult.Added, await queue.EnqueueAsync(Ip(), ReputationProvider.VirusTotal, 1, cancellationToken: Token));
        Assert.Equal(LookupEnqueueResult.Duplicate, await queue.EnqueueAsync(Ip(), ReputationProvider.Otx, 1, manual: true, cancellationToken: Token));
        Assert.Equal(LookupEnqueueResult.Full, await queue.EnqueueAsync(Ip("1.1.1.1"), ReputationProvider.Otx, 1, cancellationToken: Token));
        Assert.Equal(new PendingQueueStatus(2, 2), await queue.GetStatusAsync(Token));
        Assert.Equal("8.8.8.8", (await queue.ClaimAsync(ReputationProvider.Otx, Token))!.Ip.Value);
    }

    [Fact]
    public async Task ManualPriority_DoesNotAlterOriginalExpiry()
    {
        await using var queue = Create(lifetime: TimeSpan.FromMinutes(2));
        await queue.InitializeAsync(Token);
        await queue.SetConsentAsync(ReputationProvider.Otx, true, 0, Token);
        await queue.EnqueueAsync(Ip(), ReputationProvider.Otx, 1, cancellationToken: Token);
        _clock.Advance(TimeSpan.FromMinutes(1));
        await queue.EnqueueAsync(Ip("1.1.1.1"), ReputationProvider.Otx, 1, cancellationToken: Token);
        await queue.EnqueueAsync(Ip(), ReputationProvider.Otx, 1, manual: true, cancellationToken: Token);
        Assert.Equal("8.8.8.8", (await queue.ClaimAsync(ReputationProvider.Otx, Token))!.Ip.Value);
        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(1, (await queue.GetStatusAsync(Token)).Count);
        Assert.Equal("1.1.1.1", (await queue.ClaimAsync(ReputationProvider.Otx, Token))!.Ip.Value);
    }

    [Fact]
    public async Task Revocation_CancelsInflightPurgesQueuedAndRejectsOldCompletion()
    {
        await using var queue = Create();
        await queue.InitializeAsync(Token);
        await queue.SetConsentAsync(ReputationProvider.Otx, true, 0, Token);
        await queue.EnqueueAsync(Ip(), ReputationProvider.Otx, 1, cancellationToken: Token);
        await queue.EnqueueAsync(Ip("1.1.1.1"), ReputationProvider.Otx, 1, cancellationToken: Token);
        var claim = (await queue.ClaimAsync(ReputationProvider.Otx, Token))!;
        await queue.SetConsentAsync(ReputationProvider.Otx, false, 1, Token);
        Assert.True(claim.Consent.CancellationToken.IsCancellationRequested);
        Assert.Equal(0, (await queue.GetStatusAsync(Token)).Count);
        Assert.Null(await queue.ClaimAsync(ReputationProvider.Otx, Token));
        Assert.False(await queue.CompleteAsync(claim, LookupCompletion.TransientFailure, cancellationToken: Token));
        await queue.SetConsentAsync(ReputationProvider.Otx, true, 2, Token);
        Assert.Equal(LookupEnqueueResult.ConsentRequired, await queue.EnqueueAsync(Ip(), ReputationProvider.Otx, 1, cancellationToken: Token));
        Assert.Null(await queue.ClaimAsync(ReputationProvider.Otx, Token));
    }

    [Fact]
    public async Task ClaimLease_RecoversAfterCrashAndOldTicketCannotAcknowledgeNewAttempt()
    {
        PendingLookupClaim first;
        await using (var queue = Create())
        {
            await queue.InitializeAsync(Token);
            await queue.SetConsentAsync(ReputationProvider.Otx, true, 0, Token);
            await queue.EnqueueAsync(Ip(), ReputationProvider.Otx, 1, cancellationToken: Token);
            first = (await queue.ClaimAsync(ReputationProvider.Otx, Token))!;
            Assert.Null(await queue.ClaimAsync(ReputationProvider.Otx, Token));
        }
        Assert.True(first.Consent.CancellationToken.IsCancellationRequested);
        await using var restarted = Create();
        await restarted.InitializeAsync(Token);
        Assert.Null(await restarted.ClaimAsync(ReputationProvider.Otx, Token));
        _clock.Advance(TimeSpan.FromMinutes(1));
        var second = (await restarted.ClaimAsync(ReputationProvider.Otx, Token))!;
        Assert.Equal(2, second.Attempt);
        Assert.NotEqual(first.Ticket, second.Ticket);
        Assert.False(await restarted.CompleteAsync(first, LookupCompletion.Checked, cancellationToken: Token));
        Assert.True(await restarted.CompleteAsync(second, LookupCompletion.Checked, cancellationToken: Token));
        Assert.Equal(0, (await restarted.GetStatusAsync(Token)).Count);
    }

    [Fact]
    public async Task RetryBackoff_AndMaximumAttemptsBoundOfflineRecovery()
    {
        await using var queue = Create(attempts: 2);
        await queue.InitializeAsync(Token);
        await queue.SetConsentAsync(ReputationProvider.Otx, true, 0, Token);
        await queue.EnqueueAsync(Ip(), ReputationProvider.Otx, 1, cancellationToken: Token);
        var first = (await queue.ClaimAsync(ReputationProvider.Otx, Token))!;
        Assert.True(await queue.CompleteAsync(first, LookupCompletion.TransientFailure, cancellationToken: Token));
        _clock.Advance(TimeSpan.FromSeconds(14));
        Assert.Null(await queue.ClaimAsync(ReputationProvider.Otx, Token));
        _clock.Advance(TimeSpan.FromSeconds(1));
        var last = (await queue.ClaimAsync(ReputationProvider.Otx, Token))!;
        Assert.Equal(2, last.Attempt);
        await queue.CompleteAsync(last, LookupCompletion.TransientFailure, cancellationToken: Token);
        _clock.Advance(TimeSpan.FromHours(1));
        Assert.Null(await queue.ClaimAsync(ReputationProvider.Otx, Token));
        Assert.Equal(0, (await queue.GetStatusAsync(Token)).Count);
    }

    [Fact]
    public async Task RateLimit_PersistsProviderCooldownWithoutBlockingOtherProviders()
    {
        await using (var queue = Create())
        {
            await queue.InitializeAsync(Token);
            foreach (var provider in new[] { ReputationProvider.Otx, ReputationProvider.VirusTotal })
            {
                await queue.SetConsentAsync(provider, true, 0, Token);
                await queue.EnqueueAsync(Ip(), provider, 1, cancellationToken: Token);
            }
            var claim = (await queue.ClaimAsync(ReputationProvider.Otx, Token))!;
            await queue.CompleteAsync(claim, LookupCompletion.RateLimited, TimeSpan.FromSeconds(90), Token);
        }
        await using var restarted = Create();
        await restarted.InitializeAsync(Token);
        Assert.NotNull(await restarted.ClaimAsync(ReputationProvider.VirusTotal, Token));
        _clock.Advance(TimeSpan.FromSeconds(89));
        Assert.Null(await restarted.ClaimAsync(ReputationProvider.Otx, Token));
        _clock.Advance(TimeSpan.FromSeconds(1));
        Assert.NotNull(await restarted.ClaimAsync(ReputationProvider.Otx, Token));
    }

    [Fact]
    public async Task ConcurrentEnqueue_EnforcesCapacityAtomically()
    {
        await using var queue = Create(capacity: 1);
        await queue.InitializeAsync(Token);
        await queue.SetConsentAsync(ReputationProvider.Otx, true, 0, Token);
        var results = await Task.WhenAll(new[] { "8.8.8.8", "1.1.1.1" }.Select(value =>
            queue.EnqueueAsync(Ip(value), ReputationProvider.Otx, 1, cancellationToken: Token)));
        Assert.Equal(1, results.Count(value => value == LookupEnqueueResult.Added));
        Assert.Equal(1, results.Count(value => value == LookupEnqueueResult.Full));
        Assert.Equal(1, (await queue.GetStatusAsync(Token)).Count);
    }

    [Fact]
    public async Task StaleConsentMutation_DoesNotDeleteOrEnableOtherWork()
    {
        await using var queue = Create();
        await queue.InitializeAsync(Token);
        await queue.SetConsentAsync(ReputationProvider.Otx, true, 0, Token);
        await queue.EnqueueAsync(Ip(), ReputationProvider.Otx, 1, cancellationToken: Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => queue.SetConsentAsync(ReputationProvider.Otx, false, 0, Token));
        Assert.NotNull(await queue.ClaimAsync(ReputationProvider.Otx, Token));
    }

    [Fact]
    public async Task AuthenticationFailure_PausesProviderUntilCredentialReplacementWithoutWaivingCooldown()
    {
        await using var queue = Create();
        await queue.InitializeAsync(Token);
        await queue.SetConsentAsync(ReputationProvider.Otx, true, 0, Token);
        await queue.EnqueueAsync(Ip(), ReputationProvider.Otx, 1, manual: true, cancellationToken: Token);
        await queue.EnqueueAsync(Ip("1.1.1.1"), ReputationProvider.Otx, 1, cancellationToken: Token);
        var claim = (await queue.ClaimAsync(ReputationProvider.Otx, Token))!;
        await queue.CompleteAsync(claim, LookupCompletion.AuthenticationFailed, cancellationToken: Token);
        _clock.Advance(TimeSpan.FromHours(1));
        Assert.Null(await queue.ClaimAsync(ReputationProvider.Otx, Token));
        await queue.NotifyCredentialReplacedAsync(ReputationProvider.Otx, Token);
        Assert.Equal("1.1.1.1", (await queue.ClaimAsync(ReputationProvider.Otx, Token))!.Ip.Value);
    }

    [Fact]
    public async Task DelayedOldCredentialFailure_DoesNotRejectReplacementKey()
    {
        await using var queue = Create();
        await queue.InitializeAsync(Token);
        await queue.SetConsentAsync(ReputationProvider.Otx, true, 0, Token);
        await queue.EnqueueAsync(Ip(), ReputationProvider.Otx, 1, manual: true, cancellationToken: Token);
        await queue.EnqueueAsync(Ip("1.1.1.1"), ReputationProvider.Otx, 1, cancellationToken: Token);
        var old = (await queue.ClaimAsync(ReputationProvider.Otx, Token))!;
        await queue.NotifyCredentialReplacedAsync(ReputationProvider.Otx, Token);
        await queue.CompleteAsync(old, LookupCompletion.AuthenticationFailed, cancellationToken: Token);
        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.NotNull(await queue.ClaimAsync(ReputationProvider.Otx, Token));
    }

    [Theory]
    [InlineData(LookupCompletion.RateLimited)]
    [InlineData(LookupCompletion.AuthenticationFailed)]
    public async Task ExpiryDuringInflightRequest_StillRecordsProviderFailure(LookupCompletion failure)
    {
        await using var queue = Create(lifetime: TimeSpan.FromMinutes(1));
        await queue.InitializeAsync(Token);
        await queue.SetConsentAsync(ReputationProvider.Otx, true, 0, Token);
        await queue.EnqueueAsync(Ip(), ReputationProvider.Otx, 1, cancellationToken: Token);
        _clock.Advance(TimeSpan.FromSeconds(59));
        var claim = (await queue.ClaimAsync(ReputationProvider.Otx, Token))!;
        _clock.Advance(TimeSpan.FromSeconds(2));
        Assert.True(await queue.CompleteAsync(claim, failure, TimeSpan.FromSeconds(90), Token));
        await queue.EnqueueAsync(Ip("1.1.1.1"), ReputationProvider.Otx, 1, cancellationToken: Token);
        Assert.Null(await queue.ClaimAsync(ReputationProvider.Otx, Token));
    }

    [Fact]
    public async Task ExclusiveOwnership_PreventsSecondLedgerFromIgnoringRevocation()
    {
        await using var first = Create();
        await first.InitializeAsync(Token);
        await using var second = Create();
        await Assert.ThrowsAsync<IOException>(() => second.InitializeAsync(Token));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(10001, 3)]
    [InlineData(3, 0)]
    [InlineData(3, 11)]
    public void InvalidLimits_AreRejectedBeforeOpeningDatabase(int capacity, int attempts) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(capacity, attempts));

    [Fact]
    public async Task RestoredNonPublicIndicator_IsRejectedWithoutAClaim()
    {
        await using (var queue = Create())
        {
            await queue.InitializeAsync(Token);
            await queue.SetConsentAsync(ReputationProvider.Otx, true, 0, Token);
            await queue.EnqueueAsync(Ip(), ReputationProvider.Otx, 1, cancellationToken: Token);
        }
        await using (var database = new Microsoft.Data.Sqlite.SqliteConnection(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
        { DataSource = DatabasePath, Pooling = false }.ToString()))
        {
            await database.OpenAsync(Token);
            using var corrupt = database.CreateCommand();
            corrupt.CommandText = "UPDATE PendingLookups SET Ip='local-only.invalid'";
            await corrupt.ExecuteNonQueryAsync(Token);
        }
        await using var restarted = Create();
        await restarted.InitializeAsync(Token);
        var error = await Assert.ThrowsAsync<InvalidDataException>(() => restarted.ClaimAsync(ReputationProvider.Otx, Token));
        Assert.DoesNotContain("local-only.invalid", error.Message);
    }

    [Fact]
    public async Task CancelledEnqueue_DoesNotPersistWork()
    {
        await using var queue = Create();
        await queue.InitializeAsync(Token);
        await queue.SetConsentAsync(ReputationProvider.Otx, true, 0, Token);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queue.EnqueueAsync(Ip(), ReputationProvider.Otx, 1, cancellationToken: cancelled.Token));
        Assert.Equal(0, (await queue.GetStatusAsync(Token)).Count);
    }

    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _utc = new(2026, 11, 7, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _utc;
        public void Advance(TimeSpan duration) => _utc += duration;
    }
}
