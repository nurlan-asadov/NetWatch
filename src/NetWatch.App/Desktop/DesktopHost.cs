using NetWatch.App.ViewModels;
using NetWatch.Contracts.Ipc;
using NetWatch.Infrastructure.Ipc;
using System.Windows.Threading;

namespace NetWatch.App.Desktop;

public static class DesktopHost
{
    public static int Run(bool background)
    {
        using var lifetime = new CancellationTokenSource();
        var client = new DashboardClient();
        var model = new DashboardViewModel(client);
        var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        var window = new MainWindow(model);
        var exiting = false;
        using var tray = new System.Windows.Forms.NotifyIcon
        { Icon = System.Drawing.SystemIcons.Shield, Text = "NetWatch — local network intelligence", Visible = true };
        using var menu = new System.Windows.Forms.ContextMenuStrip();
        void Show() { window.Show(); window.WindowState = System.Windows.WindowState.Normal; window.Activate(); }
        menu.Items.Add("Open NetWatch", null, (_, _) => app.Dispatcher.Invoke(Show));
        menu.Items.Add("Exit UI (keep service running)", null, (_, _) => app.Dispatcher.Invoke(() => { exiting = true; lifetime.Cancel(); window.Close(); app.Shutdown(); }));
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (_, _) => app.Dispatcher.Invoke(Show);
        window.Closing += (_, args) => { if (!exiting) { args.Cancel = true; window.Hide(); } };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += async (_, _) =>
        {
            try { await model.RefreshAsync(lifetime.Token); }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        };
        app.Startup += async (_, _) =>
        {
            if (!background) Show();
            timer.Start();
            try { await model.RefreshAsync(lifetime.Token); }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        };
        try { return app.Run(); }
        finally { timer.Stop(); lifetime.Cancel(); tray.Visible = false; client.DisposeAsync().AsTask().GetAwaiter().GetResult(); }
    }
    private sealed class DashboardClient : IDashboardClient
    {
        private readonly LocalQueryClient _client = new("NetWatch.Data", new ScmServicePeerVerifier());
        public Task<OverviewData> GetOverviewAsync(CancellationToken cancellationToken) => _client.GetOverviewAsync(cancellationToken);
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
