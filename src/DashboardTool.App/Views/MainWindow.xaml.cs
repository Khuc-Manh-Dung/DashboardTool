using DashboardTool.App.ViewModels;
using Wpf.Ui.Controls;

namespace DashboardTool.App.Views;

public partial class MainWindow : FluentWindow
{
    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
