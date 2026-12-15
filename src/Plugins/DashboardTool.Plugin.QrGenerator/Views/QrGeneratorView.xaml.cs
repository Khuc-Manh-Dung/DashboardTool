using System.Windows.Controls;
using DashboardTool.Plugin.QrGenerator.ViewModels;

namespace DashboardTool.Plugin.QrGenerator.Views;

public partial class QrGeneratorView : UserControl
{
    public QrGeneratorView()
    {
        InitializeComponent();
        DataContext = new QrGeneratorViewModel();
    }
}
