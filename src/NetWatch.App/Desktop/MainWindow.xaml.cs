using NetWatch.App.ViewModels;

namespace NetWatch.App.Desktop;

public partial class MainWindow : System.Windows.Window
{
    public MainWindow(DashboardViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }
    private void NavigationChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs args)
    {
        if (DataContext is DashboardViewModel model && Navigation.SelectedItem is string page) model.NavigateCommand.Execute(page);
    }
}
