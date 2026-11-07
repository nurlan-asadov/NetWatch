using System.Windows;
using System.Windows.Media;
using NetWatch.Contracts.Ipc;
using Point = System.Windows.Point;

namespace NetWatch.App.Desktop;

public sealed class ActivityChart : FrameworkElement
{
    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(nameof(Items), typeof(IReadOnlyList<ActivityBucket>), typeof(ActivityChart), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public IReadOnlyList<ActivityBucket>? Items { get => (IReadOnlyList<ActivityBucket>?)GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }
    protected override void OnRender(DrawingContext drawing)
    {
        base.OnRender(drawing);
        var grid = new Pen(new SolidColorBrush(Color.FromRgb(41, 45, 53)), 1);
        for (var row = 0; row < 4; row++) drawing.DrawLine(grid, new Point(0, ActualHeight * row / 3), new Point(ActualWidth, ActualHeight * row / 3));
        var points = Items?.Take(120).ToArray() ?? [];
        if (points.Length < 2) return;
        var maximum = Math.Max(1, points.Max(point => point.Observations));
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            for (var index = 0; index < points.Length; index++)
            {
                var point = new Point(ActualWidth * index / (points.Length - 1), ActualHeight * (1 - Math.Clamp((double)points[index].Observations / maximum, 0, 1)));
                if (index == 0) context.BeginFigure(point, false, false); else context.LineTo(point, true, false);
            }
        }
        geometry.Freeze();
        drawing.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromRgb(130, 117, 232)), 2), geometry);
    }
}
