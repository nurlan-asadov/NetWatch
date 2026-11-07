using NetWatch.App.ViewModels;
using NetWatch.Contracts.Ipc;
using Xunit;

namespace NetWatch.IntegrationTests.Desktop;

public sealed class DashboardViewModelTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void UnconnectedDashboard_HasUnknownMetricsAndExactlyFourUnavailableHealthItems()
    {
        var model = new DashboardViewModel(new Source());
        Assert.Equal("—", model.ActiveConnectionsText);
        Assert.Equal("—", model.UniqueExternalIpsText);
        Assert.Equal("—", model.ThreatAlertsText);
        Assert.Equal("Service unavailable", model.ConnectionState);
        Assert.Empty(model.Rows);
        Assert.Equal(new[] { "Network Monitoring", "Threat Intelligence", "Process Tracking", "Data Collection" }, model.Health.Select(item => item.Name));
        Assert.All(model.Health, item => Assert.Equal("Unavailable", item.State));
    }

    [Fact]
    public async Task ActualServiceSnapshot_DrivesMetricsAndLocalDomainSearch()
    {
        var model = new DashboardViewModel(new Source());
        await model.RefreshAsync(Token);
        Assert.Equal("2", model.ActiveConnectionsText);
        Assert.Equal("1", model.UniqueExternalIpsText);
        Assert.Equal("—", model.ThreatAlertsText);
        Assert.Equal("Connected", model.ConnectionState);
        Assert.Equal(2, model.Rows.Count);
        model.SearchText = "alpha-local.invalid";
        Assert.Equal("alpha-local.invalid", Assert.Single(model.Rows).Domain);
        model.SearchText = "unmatched.invalid";
        Assert.Empty(model.Rows);
        model.SearchText = string.Empty;
        Assert.Equal(2, model.Rows.Count);
    }

    [Fact]
    public async Task LostService_DoesNotDisplayOldMetricsAsCurrentOrClaimHealthy()
    {
        var source = new Source();
        var model = new DashboardViewModel(source);
        await model.RefreshAsync(Token);
        source.Fail = true;
        await model.RefreshAsync(Token);
        Assert.Equal("Service unavailable", model.ConnectionState);
        Assert.Equal("—", model.ActiveConnectionsText);
        Assert.Empty(model.Rows);
        Assert.All(model.Health, item => Assert.Equal("Unavailable", item.State));
    }

    private sealed class Source : IDashboardClient
    {
        public bool Fail { get; set; }
        public Task<OverviewData> GetOverviewAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Fail) throw new IOException("Synthetic service unavailable");
            return Task.FromResult(new OverviewData(2, 1, null, [], [new("Network Monitoring", "Degraded", "ETW unavailable")],
                [Row("alpha-local.invalid"), Row("beta-local.invalid")]));
        }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        private static LocalConnectionRow Row(string domain) => new(Guid.NewGuid(), DateTimeOffset.UnixEpoch, 42, null, "Synthetic",
            "198.51.100.10", 443, domain, "Unknown", "Unverified", "Tcp", "Established", "Snapshot");
    }
}
