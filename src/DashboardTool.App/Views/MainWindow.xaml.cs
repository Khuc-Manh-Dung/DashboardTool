using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DashboardTool.App.Services;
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
            ApplyAmbientGlowFallback();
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

    private void ApplyAmbientGlowFallback()
    {
        var visibility = ThemeService.IsTransparencyEnabled() ? Visibility.Visible : Visibility.Collapsed;
        AmbientGlowTop.Visibility = visibility;
        AmbientGlowMid.Visibility = visibility;
        AmbientGlowBottom.Visibility = visibility;
    }

    private void UpdateActiveNavIndicator(bool animate)
    {
        animate = animate && ThemeService.AreAnimationsEnabled();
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

            ActiveNavIndicatorScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            ActiveNavIndicatorScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            ActiveNavIndicatorScale.ScaleX = 1.0;
            ActiveNavIndicatorScale.ScaleY = 1.0;

            ActiveNavIndicator.Height = targetHeight;

            ActiveNavIndicator.BeginAnimation(OpacityProperty, null);
            ActiveNavIndicator.Opacity = 1;
            _hasInitializedIndicator = true;
            return;
        }

        // Update height directly without animating HeightProperty (avoids per-frame layout pass)
        if (Math.Abs(ActiveNavIndicator.Height - targetHeight) > 0.5)
        {
            ActiveNavIndicator.Height = targetHeight;
        }

        var distance = Math.Abs(targetY - ActiveNavIndicatorTransform.Y);
        var durationMs = Math.Clamp(340 + distance * 0.30, 380, 560);

        // Fluid Apple-like spring glide using cubic bezier spline (fast launch, silky deceleration)
        var slideAnimation = new DoubleAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromMilliseconds(durationMs)
        };
        slideAnimation.KeyFrames.Add(new SplineDoubleKeyFrame(
            targetY,
            KeyTime.FromPercent(1.0),
            new KeySpline(0.22, 1.0, 0.36, 1.0)));
        Timeline.SetDesiredFrameRate(slideAnimation, 120);
        ActiveNavIndicatorTransform.BeginAnimation(TranslateTransform.YProperty, slideAnimation);

        // Subtle liquid droplet stretch & volume conservation (pure GPU RenderTransform, zero layout cost)
        if (distance > 10)
        {
            var stretchY = Math.Min(1.0 + distance * 0.0005, 1.14);
            var squashX = Math.Max(1.0 - distance * 0.00006, 0.98);

            var scaleYAnim = new DoubleAnimationUsingKeyFrames
            {
                Duration = TimeSpan.FromMilliseconds(durationMs)
            };
            scaleYAnim.KeyFrames.Add(new SplineDoubleKeyFrame(stretchY, KeyTime.FromPercent(0.24), new KeySpline(0.2, 0.9, 0.35, 1.0)));
            scaleYAnim.KeyFrames.Add(new SplineDoubleKeyFrame(0.975, KeyTime.FromPercent(0.68), new KeySpline(0.35, 0.0, 0.25, 1.0)));
            scaleYAnim.KeyFrames.Add(new SplineDoubleKeyFrame(1.0, KeyTime.FromPercent(1.0), new KeySpline(0.25, 1.0, 0.4, 1.0)));
            Timeline.SetDesiredFrameRate(scaleYAnim, 120);
            ActiveNavIndicatorScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleYAnim);

            var scaleXAnim = new DoubleAnimationUsingKeyFrames
            {
                Duration = TimeSpan.FromMilliseconds(durationMs)
            };
            scaleXAnim.KeyFrames.Add(new SplineDoubleKeyFrame(squashX, KeyTime.FromPercent(0.24), new KeySpline(0.2, 0.9, 0.35, 1.0)));
            scaleXAnim.KeyFrames.Add(new SplineDoubleKeyFrame(1.008, KeyTime.FromPercent(0.68), new KeySpline(0.35, 0.0, 0.25, 1.0)));
            scaleXAnim.KeyFrames.Add(new SplineDoubleKeyFrame(1.0, KeyTime.FromPercent(1.0), new KeySpline(0.25, 1.0, 0.4, 1.0)));
            Timeline.SetDesiredFrameRate(scaleXAnim, 120);
            ActiveNavIndicatorScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleXAnim);
        }

        AnimateIndicatorOpacity(1, animate: true);
    }

    private void AnimateIndicatorOpacity(double targetOpacity, bool animate)
    {
        if (!animate || !ThemeService.AreAnimationsEnabled())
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
