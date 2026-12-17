using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DashboardTool.App.ViewModels;
using Wpf.Ui.Controls;

namespace DashboardTool.App.Views;

public partial class MainWindow : FluentWindow
{
    private readonly MainWindowViewModel _viewModel;
    private bool _hasInitializedIndicator;

    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        Loaded += (_, _) =>
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => UpdateActiveNavIndicator(animate: false));
        };

        SidebarRootGrid.SizeChanged += (_, _) =>
        {
            if (_hasInitializedIndicator)
            {
                UpdateActiveNavIndicator(animate: false);
            }
        };

        _viewModel.PropertyChanged += ViewModel_OnPropertyChanged;
    }

    private void ViewModel_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainWindowViewModel.IsHomeActive)
            or nameof(MainWindowViewModel.IsSettingsActive)
            or nameof(MainWindowViewModel.SelectedTool)
            or nameof(MainWindowViewModel.FilteredGroups))
        {
            var shouldAnimate = _hasInitializedIndicator && e.PropertyName != nameof(MainWindowViewModel.FilteredGroups);
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => UpdateActiveNavIndicator(animate: shouldAnimate));
        }
    }

    private void NavScrollViewer_OnScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (_hasInitializedIndicator && (e.VerticalChange != 0 || e.ExtentHeightChange != 0))
        {
            UpdateActiveNavIndicator(animate: false);
        }
    }

    private void UpdateActiveNavIndicator(bool animate)
    {
        var activeButton = ResolveActiveNavButton();
        UpdateNavButtonTags(activeButton);

        if (activeButton is null || !activeButton.IsVisible || activeButton.ActualHeight <= 0)
        {
            AnimateIndicatorOpacity(0, animate);
            return;
        }

        // Verify activeButton is currently inside SidebarRootGrid visual tree
        if (!SidebarRootGrid.IsAncestorOf(activeButton))
        {
            AnimateIndicatorOpacity(0, animate);
            return;
        }

        var topLeft = activeButton.TransformToAncestor(SidebarRootGrid).Transform(new Point(0, 0));
        var targetY = topLeft.Y;
        var targetHeight = activeButton.ActualHeight;

        if (!_hasInitializedIndicator || !animate)
        {
            ActiveNavIndicatorTransform.BeginAnimation(TranslateTransform.YProperty, null);
            ActiveNavIndicatorTransform.Y = targetY;

            ActiveNavIndicatorScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            ActiveNavIndicatorScale.ScaleY = 1.0;

            ActiveNavIndicator.Height = targetHeight;
            ActiveNavIndicatorScale.CenterY = targetHeight * 0.5;

            ActiveNavIndicator.BeginAnimation(OpacityProperty, null);
            ActiveNavIndicator.Opacity = 1;
            _hasInitializedIndicator = true;
            return;
        }

        // Update height directly without animating HeightProperty (avoids per-frame layout pass)
        if (Math.Abs(ActiveNavIndicator.Height - targetHeight) > 0.5)
        {
            ActiveNavIndicator.Height = targetHeight;
            ActiveNavIndicatorScale.CenterY = targetHeight * 0.5;
        }

        var distance = Math.Abs(targetY - ActiveNavIndicatorTransform.Y);
        var durationMs = Math.Clamp(320 + distance * 0.25, 340, 480);

        var slideAnimation = new DoubleAnimation
        {
            To = targetY,
            Duration = TimeSpan.FromMilliseconds(durationMs),
            EasingFunction = new ExponentialEase
            {
                EasingMode = EasingMode.EaseOut,
                Exponent = 5.0
            }
        };
        Timeline.SetDesiredFrameRate(slideAnimation, 120);
        ActiveNavIndicatorTransform.BeginAnimation(TranslateTransform.YProperty, slideAnimation);

        // Subtle liquid stretch during glide (pure RenderTransform, zero layout cost)
        if (distance > 12)
        {
            var stretchAmount = Math.Min(1.0 + distance * 0.00045, 1.12);
            var stretchAnimation = new DoubleAnimationUsingKeyFrames();
            stretchAnimation.KeyFrames.Add(new EasingDoubleKeyFrame(stretchAmount, KeyTime.FromPercent(0.28),
                new CubicEase { EasingMode = EasingMode.EaseOut }));
            stretchAnimation.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromPercent(1.0),
                new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 4.0 }));
            stretchAnimation.Duration = TimeSpan.FromMilliseconds(durationMs);
            Timeline.SetDesiredFrameRate(stretchAnimation, 120);
            ActiveNavIndicatorScale.BeginAnimation(ScaleTransform.ScaleYProperty, stretchAnimation);
        }

        AnimateIndicatorOpacity(1, animate: true);
    }

    private void AnimateIndicatorOpacity(double targetOpacity, bool animate)
    {
        if (!animate)
        {
            ActiveNavIndicator.BeginAnimation(OpacityProperty, null);
            ActiveNavIndicator.Opacity = targetOpacity;
            return;
        }

        if (Math.Abs(ActiveNavIndicator.Opacity - targetOpacity) < 0.01)
        {
            return;
        }

        var fadeAnimation = new DoubleAnimation
        {
            To = targetOpacity,
            Duration = TimeSpan.FromMilliseconds(160),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        ActiveNavIndicator.BeginAnimation(OpacityProperty, fadeAnimation);
    }

    private Wpf.Ui.Controls.Button? ResolveActiveNavButton()
    {
        if (_viewModel.IsHomeActive)
        {
            return HomeNavButton;
        }

        if (_viewModel.IsSettingsActive)
        {
            return SettingsNavButton;
        }

        if (_viewModel.SelectedTool is { } selectedTool)
        {
            foreach (var button in FindVisualChildren<Wpf.Ui.Controls.Button>(ToolsGroupsItemsControl))
            {
                if (ReferenceEquals(button.CommandParameter, selectedTool)
                    || (button.CommandParameter is ToolMenuItem item && string.Equals(item.Id, selectedTool.Id, StringComparison.OrdinalIgnoreCase)))
                {
                    return button;
                }
            }
        }

        return null;
    }

    private void UpdateNavButtonTags(Wpf.Ui.Controls.Button? activeButton)
    {
        HomeNavButton.Tag = ReferenceEquals(HomeNavButton, activeButton) ? "Active" : null;
        SettingsNavButton.Tag = ReferenceEquals(SettingsNavButton, activeButton) ? "Active" : null;

        foreach (var button in FindVisualChildren<Wpf.Ui.Controls.Button>(ToolsGroupsItemsControl))
        {
            button.Tag = ReferenceEquals(button, activeButton) ? "Active" : null;
        }
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject root) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T typed)
            {
                yield return typed;
            }

            foreach (var descendant in FindVisualChildren<T>(child))
            {
                yield return descendant;
            }
        }
    }
}
