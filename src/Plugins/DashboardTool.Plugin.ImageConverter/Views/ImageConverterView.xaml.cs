using System.Windows;
using System.Windows.Controls;
using DashboardTool.Plugin.ImageConverter.ViewModels;

namespace DashboardTool.Plugin.ImageConverter.Views;

public partial class ImageConverterView : UserControl
{
    private readonly ImageConverterViewModel _viewModel = new();

    public ImageConverterView()
    {
        InitializeComponent();
        DataContext = _viewModel;
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop) &&
            e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            _viewModel.AddPaths(paths);
        }
    }
}
