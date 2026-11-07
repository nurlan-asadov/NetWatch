using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NetWatch.App.Desktop;
using NetWatch.App.ViewModels;
using NetWatch.Contracts.Ipc;
using Xunit;

namespace NetWatch.IntegrationTests.Desktop;

public sealed class DashboardRenderingTests
{
    [Fact]
    public async Task RealWpfOverview_RendersThreeCardsOneTableAndFourHealthItemsAtThreeScales()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var window = new MainWindow(new DashboardViewModel(new Disconnected()));
                var root = Assert.IsAssignableFrom<FrameworkElement>(window.Content);
                root.Measure(new System.Windows.Size(1280, 800));
                root.Arrange(new Rect(0, 0, 1280, 800));
                root.UpdateLayout();
                Assert.Equal(3, Assert.IsAssignableFrom<ItemsControl>(window.FindName("KpiCards")).Items.Count);
                Assert.Equal(4, Assert.IsAssignableFrom<ItemsControl>(window.FindName("HealthItems")).Items.Count);
                var table = Assert.IsType<DataGrid>(window.FindName("RecentConnections"));
                Assert.Equal(new[] { "Time", "Process", "Remote IP", "Domain", "Provider", "Risk" }, table.Columns.Select(column => (string)column.Header));
                Assert.All(table.Columns, column => Assert.True(column.ActualWidth >= 40, "Every required column must remain visible when history is empty."));
                Assert.True(new Typeface(window.FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal).TryGetGlyphTypeface(out var font));
                Assert.Contains(font.FamilyNames.Values, value => value.Contains("Geist", StringComparison.Ordinal));
                foreach (var scale in new[] { 1.0, 1.5, 2.0 })
                {
                    var bitmap = new RenderTargetBitmap((int)(1280 * scale), (int)(800 * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
                    bitmap.Render(root);
                    var pixels = new byte[4];
                    bitmap.CopyPixels(new Int32Rect(5, 5, 1, 1), pixels, 4, 0);
                    Assert.Equal(new byte[] { 0x1B, 0x16, 0x14, 0xFF }, pixels);
                    var directory = new DirectoryInfo(AppContext.BaseDirectory);
                    while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "NetWatch.slnx"))) directory = directory.Parent;
                    Assert.NotNull(directory);
                    var output = Path.Combine(directory.FullName, "artifacts", "ui");
                    Directory.CreateDirectory(output);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    using var stream = File.Create(Path.Combine(output, $"overview-{(int)(scale * 100)}.png"));
                    encoder.Save(stream);
                }
                window.Close();
                completion.SetResult();
            }
            catch (Exception exception) { completion.SetException(exception); }
        })
        { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await completion.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
    }
    private sealed class Disconnected : IDashboardClient
    {
        public Task<OverviewData> GetOverviewAsync(CancellationToken cancellationToken) => throw new IOException("Synthetic unavailable service");
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
