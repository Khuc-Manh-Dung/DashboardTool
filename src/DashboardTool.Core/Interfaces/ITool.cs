using System.Windows;

namespace DashboardTool.Core.Interfaces;

/// <summary>
/// Contract implemented by every tool plugin in Dashboard Tool.
/// </summary>
public interface ITool
{
    string Id { get; }
    string Name { get; }
    string Category { get; }
    string Icon { get; }
    string Description { get; }

    /// <summary>
    /// Optional display order within the same category (smaller values appear first).
    /// </summary>
    int Order => 100;

    /// <summary>
    /// Creates the WPF view for this tool.
    /// </summary>
    FrameworkElement CreateView();
}
