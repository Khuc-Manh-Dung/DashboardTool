using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DashboardTool.App.Views;
using DashboardTool.Core.Interfaces;
using Wpf.Ui.Controls;

namespace DashboardTool.App.ViewModels;

public sealed record ToolMenuItem(
    ITool Tool,
    SymbolRegular IconSymbol)
{
    public string Id => Tool.Id;
    public string Name => Tool.Name;
    public string Category => string.IsNullOrWhiteSpace(Tool.Category) ? "Khác" : Tool.Category;
    public string Description => Tool.Description;
}

public sealed record ToolCategoryGroup(
    string Category,
    IReadOnlyList<ToolMenuItem> Tools);

public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly IReadOnlyList<ToolMenuItem> _allTools;
    private readonly IAppLogger _logger;
    private readonly SettingsViewModel _settingsViewModel;
    private readonly Dictionary<string, FrameworkElement> _cachedToolViews = new(StringComparer.OrdinalIgnoreCase);

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private ObservableCollection<ToolCategoryGroup> _filteredGroups = [];

    [ObservableProperty]
    private ToolMenuItem? _selectedTool;

    [ObservableProperty]
    private object? _currentContent;

    [ObservableProperty]
    private string _currentTitle = "Trang chủ";

    [ObservableProperty]
    private string _currentSubtitle = "Chọn một công cụ ở menu bên trái để bắt đầu";

    [ObservableProperty]
    private bool _isHomeActive = true;

    [ObservableProperty]
    private bool _isSettingsActive;

    public int TotalToolCount => _allTools.Count;
    public IReadOnlyList<ToolMenuItem> AllTools => _allTools;

    public MainWindowViewModel(
        IReadOnlyList<ITool> tools,
        IAppLogger logger,
        SettingsViewModel settingsViewModel)
    {
        _logger = logger;
        _settingsViewModel = settingsViewModel;
        _allTools = tools
            .OrderBy(t => t.Category, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(t => t.Order)
            .ThenBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(t => new ToolMenuItem(t, ParseSymbol(t.Icon)))
            .ToList();

        RebuildGroups();
        ShowHome();
    }

    partial void OnSearchTextChanged(string value)
    {
        RebuildGroups();
    }

    [RelayCommand]
    private void ShowHome()
    {
        SelectedTool = null;
        IsHomeActive = true;
        IsSettingsActive = false;
        CurrentTitle = "Trang chủ";
        CurrentSubtitle = $"Đã nạp {TotalToolCount} công cụ từ thư mục Plugins";
        CurrentContent = new HomeView { DataContext = this };
    }

    [RelayCommand]
    private void ShowSettings()
    {
        SelectedTool = null;
        IsHomeActive = false;
        IsSettingsActive = true;
        CurrentTitle = "Cài đặt";
        CurrentSubtitle = "Tùy chỉnh giao diện và xem nhật ký hoạt động";
        _settingsViewModel.RefreshLogsCommand.Execute(null);
        CurrentContent = new SettingsView { DataContext = _settingsViewModel };
    }

    [RelayCommand]
    private void SelectTool(ToolMenuItem? item)
    {
        if (item is null)
        {
            return;
        }

        SelectedTool = item;
        IsHomeActive = false;
        IsSettingsActive = false;
        CurrentTitle = item.Name;
        CurrentSubtitle = item.Description;

        if (_cachedToolViews.TryGetValue(item.Id, out var cachedView))
        {
            CurrentContent = cachedView;
            return;
        }

        try
        {
            var view = item.Tool.CreateView();
            _cachedToolViews[item.Id] = view;
            CurrentContent = view;
        }
        catch (Exception ex)
        {
            _logger.Error($"Không thể tạo giao diện cho plugin '{item.Name}' ({item.Id}).", ex);
            CurrentContent = BuildToolErrorView(item.Name, ex.Message);
        }
    }

    private void RebuildGroups()
    {
        var query = SearchText.Trim();
        var matching = string.IsNullOrEmpty(query)
            ? _allTools
            : _allTools.Where(t =>
                t.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                t.Description.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                t.Category.Contains(query, StringComparison.CurrentCultureIgnoreCase));

        var groups = matching
            .GroupBy(t => t.Category)
            .Select(g => new ToolCategoryGroup(g.Key, g.ToList()))
            .ToList();

        FilteredGroups = new ObservableCollection<ToolCategoryGroup>(groups);
    }

    private static SymbolRegular ParseSymbol(string iconName)
    {
        return Enum.TryParse<SymbolRegular>(iconName, ignoreCase: true, out var symbol)
            ? symbol
            : SymbolRegular.Apps24;
    }

    private static FrameworkElement BuildToolErrorView(string toolName, string errorMessage)
    {
        return new InfoBar
        {
            Title = $"Không thể mở công cụ \"{toolName}\"",
            Message = $"Chi tiết lỗi: {errorMessage}",
            Severity = InfoBarSeverity.Error,
            IsOpen = true,
            IsClosable = false,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 8, 0, 0)
        };
    }
}
