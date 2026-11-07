using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetWatch.Contracts.Ipc;
using System.Globalization;
using System.IO;

namespace NetWatch.App.ViewModels;

public interface IDashboardClient : IAsyncDisposable
{
    Task<OverviewData> GetOverviewAsync(CancellationToken cancellationToken);
}

public sealed record MetricCard(string Title, string Value, string Detail);

public sealed class DashboardViewModel : ObservableObject
{
    private static readonly string[] HealthNames = ["Network Monitoring", "Threat Intelligence", "Process Tracking", "Data Collection"];
    private readonly IDashboardClient _client;
    private readonly SemaphoreSlim _refresh = new(1, 1);
    private IReadOnlyList<LocalConnectionRow> _allRows = [];
    private string _search = string.Empty;
    private string _page = "Overview";
    private int? _active;
    private int? _unique;
    private int? _alerts;
    public DashboardViewModel(IDashboardClient client)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        NavigateCommand = new RelayCommand<string>(page =>
        {
            if (page is not null && Pages.Contains(page)) { _page = page; OnPropertyChanged(nameof(Page)); OnPropertyChanged(nameof(IsOverview)); }
        });
    }
    public IAsyncRelayCommand RefreshCommand { get; }
    public IRelayCommand<string> NavigateCommand { get; }
    public IReadOnlyList<string> Pages { get; } = ["Overview", "Connections", "DNS Activity", "Threat Intelligence", "Analytics", "Processes", "Security Alerts", "History", "Reports", "Firewall", "Settings"];
    public string Page => _page;
    public bool IsOverview => _page == "Overview";
    public string ActiveConnectionsText => Display(_active);
    public string UniqueExternalIpsText => Display(_unique);
    public string ThreatAlertsText => Display(_alerts);
    public IReadOnlyList<MetricCard> Cards => [new("Active Connections", ActiveConnectionsText, "Current observable endpoints"),
        new("Unique External IPs", UniqueExternalIpsText, "Public IPs in the selected window"), new("Threat Alerts", ThreatAlertsText, "Recorded security findings")];
    public string ConnectionState { get; private set; } = "Service unavailable";
    public string ConnectionDetail { get; private set; } = "No verified service connection. Monitoring values are unavailable.";
    public string SearchText
    {
        get => _search;
        set { if (SetProperty(ref _search, (value ?? string.Empty)[..Math.Min(value?.Length ?? 0, 256)])) Filter(); }
    }
    public IReadOnlyList<LocalConnectionRow> Rows { get; private set; } = [];
    public IReadOnlyList<ComponentHealth> Health { get; private set; } = Unavailable();
    public IReadOnlyList<ActivityBucket> Activity { get; private set; } = [];
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        if (!await _refresh.WaitAsync(0, cancellationToken)) return;
        try
        {
            var snapshot = await _client.GetOverviewAsync(cancellationToken);
            OverviewValidation.RequireValid(snapshot);
            _active = snapshot.ActiveConnections;
            _unique = snapshot.UniqueExternalIps;
            _alerts = snapshot.ThreatAlerts;
            _allRows = snapshot.Recent.Take(500).ToArray();
            Activity = snapshot.Activity.Take(120).ToArray();
            Health = HealthNames.Select(name => snapshot.Health.FirstOrDefault(item => item.Name == name)
                ?? new(name, "Unavailable", "No service evidence for this component.")).ToArray();
            ConnectionState = "Connected";
            ConnectionDetail = "Local service data. Missing attribution and intelligence remain unverified.";
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or TimeoutException)
        {
            _active = _unique = _alerts = null;
            _allRows = [];
            Activity = [];
            Health = Unavailable();
            ConnectionState = "Service unavailable";
            ConnectionDetail = "A verified local service is required. This development build does not install or elevate a service.";
        }
        finally
        {
            Filter();
            foreach (var property in new[] { nameof(Cards), nameof(ActiveConnectionsText), nameof(UniqueExternalIpsText), nameof(ThreatAlertsText), nameof(Health), nameof(Activity), nameof(ConnectionState), nameof(ConnectionDetail) })
                OnPropertyChanged(property);
            _refresh.Release();
        }
    }
    private void Filter()
    {
        Rows = string.IsNullOrWhiteSpace(_search) ? _allRows : _allRows.Where(row =>
            row.Process.Contains(_search, StringComparison.OrdinalIgnoreCase) || row.RemoteIp?.Contains(_search, StringComparison.OrdinalIgnoreCase) == true ||
            row.Domain?.Contains(_search, StringComparison.OrdinalIgnoreCase) == true || row.Provider.Contains(_search, StringComparison.OrdinalIgnoreCase)).ToArray();
        OnPropertyChanged(nameof(Rows));
    }
    private static IReadOnlyList<ComponentHealth> Unavailable() => HealthNames.Select(name => new ComponentHealth(name, "Unavailable", "No verified service connection.")).ToArray();
    private static string Display(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "—";
}
