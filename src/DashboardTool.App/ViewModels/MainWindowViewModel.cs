using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DashboardTool.App.Views;
using DashboardTool.Core.Interfaces;
using DashboardTool.Core.Services;
using Wpf.Ui.Controls;

namespace DashboardTool.App.ViewModels;

public sealed record ToolMenuItem(
    ITool Tool,
    SymbolRegular IconSymbol)
{
    public string Id => Tool.Id;
    public string Name => Tool.Name;
    public string Category => string.IsNullOrWhiteSpace(Tool.Category) ? AppLanguageManager.T("Other", "Khác") : Tool.Category;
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
    private string _currentTitle = "Home";

    [ObservableProperty]
    private string _currentSubtitle = string.Empty;

    [ObservableProperty]
    private bool _isHomeActive = true;

    [ObservableProperty]
    private bool _isSettingsActive;

    public int TotalToolCount => _allTools.Count;
    public IReadOnlyList<ToolMenuItem> AllTools => _allTools;

    public string SearchPlaceholder => AppLanguageManager.T("Search tools...", "Tìm kiếm công cụ...");
    public string HomeButtonText => AppLanguageManager.T("Home", "Trang chủ");
    public string SettingsButtonText => AppLanguageManager.T("Settings", "Cài đặt");
    public string WelcomeTitle => AppLanguageManager.T("Welcome to Dashboard Tool", "Chào mừng đến với Dashboard Tool");
    public string WelcomeMessage => AppLanguageManager.T(
        "Everyday utility tools running locally on your PC. Select a tool from the sidebar or below to get started.",
        "Bộ công cụ tiện ích hằng ngày chạy trực tiếp trên máy tính của bạn. Chọn một công cụ ở menu bên trái hoặc bên dưới để bắt đầu.");
    public string AvailableToolsTitle => AppLanguageManager.T("Available Tools", "Danh sách công cụ hiện có");

    public MainWindowViewModel(
        IReadOnlyList<ITool> tools,
        IAppLogger logger,
        SettingsViewModel settingsViewModel)
    {
        _logger = logger;
        _settingsViewModel = settingsViewModel;
        _allTools = tools
            .OrderBy(t => GetCategorySortOrder(t.Category))
            .ThenBy(t => t.Category, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(t => t.Order)
            .ThenBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(t => new ToolMenuItem(t, ParseSymbol(t.Icon)))
            .ToList();

        AppLanguageManager.LanguageChanged += (_, _) => OnLanguageChanged();

        RebuildGroups();
        ShowHome();
    }

    private void OnLanguageChanged()
    {
        _cachedToolViews.Clear();
        RebuildGroups();
        OnPropertyChanged(nameof(AllTools));
        OnPropertyChanged(nameof(SearchPlaceholder));
        OnPropertyChanged(nameof(HomeButtonText));
        OnPropertyChanged(nameof(SettingsButtonText));
        OnPropertyChanged(nameof(WelcomeTitle));
        OnPropertyChanged(nameof(WelcomeMessage));
        OnPropertyChanged(nameof(AvailableToolsTitle));

        if (IsSettingsActive)
        {
            CurrentTitle = AppLanguageManager.T("Settings", "Cài đặt");
            CurrentSubtitle = AppLanguageManager.T("Customize appearance and view activity logs", "Tùy chỉnh giao diện và xem nhật ký hoạt động");
        }
        else if (IsHomeActive)
        {
            CurrentTitle = AppLanguageManager.T("Home", "Trang chủ");
            CurrentSubtitle = string.Empty;
        }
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
        CurrentTitle = AppLanguageManager.T("Home", "Trang chủ");
        CurrentSubtitle = string.Empty;
        CurrentContent = new HomeView { DataContext = this };
    }

    [RelayCommand]
    private void ShowSettings()
    {
        SelectedTool = null;
        IsHomeActive = false;
        IsSettingsActive = true;
        CurrentTitle = AppLanguageManager.T("Settings", "Cài đặt");
        CurrentSubtitle = AppLanguageManager.T("Customize appearance and view activity logs", "Tùy chỉnh giao diện và xem nhật ký hoạt động");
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
            .OrderBy(g => GetCategorySortOrder(g.Key))
            .ThenBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase)
            .Select(g => new ToolCategoryGroup(g.Key, g.OrderBy(t => t.Tool.Order).ThenBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase).ToList()))
            .ToList();

        FilteredGroups = new ObservableCollection<ToolCategoryGroup>(groups);
    }

    private static int GetCategorySortOrder(string? category)
    {
        if (string.IsNullOrWhiteSpace(category))
        {
            return 99;
        }

        if (category.Equals("System", StringComparison.OrdinalIgnoreCase)
            || category.Equals("Hệ thống", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        if (category.Equals("Images & Documents", StringComparison.OrdinalIgnoreCase)
            || category.Equals("Hình ảnh & Tài liệu", StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        return 2;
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
            Title = $"Unable to open tool \"{toolName}\"",
            Message = $"Error details: {errorMessage}",
            Severity = InfoBarSeverity.Error,
            IsOpen = true,
            IsClosable = false,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 8, 0, 0)
        };
    }
}
