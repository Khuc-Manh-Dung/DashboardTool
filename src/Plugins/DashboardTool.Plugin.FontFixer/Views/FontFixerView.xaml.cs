using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DashboardTool.Plugin.FontFixer.ViewModels;

namespace DashboardTool.Plugin.FontFixer.Views;

public partial class FontFixerView : UserControl
{
    private readonly FontFixerViewModel _viewModel;
    private bool _hasInitializedIndicator;

    public FontFixerView()
    {
        InitializeComponent();
        _viewModel = new FontFixerViewModel();
        DataContext = _viewModel;

        ColTime.Header = _viewModel.TimeHeader;
        ColFileName.Header = _viewModel.FileNameHeader;
        ColOutputPath.Header = _viewModel.OutputPathHeader;
        ColActions.Header = _viewModel.ActionsHeader;

        Loaded += (_, _) =>
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => UpdateTabIndicator(animate: false));
        };

        TabSwitcherGrid.SizeChanged += (_, _) =>
        {
            if (_hasInitializedIndicator)
            {
                UpdateTabIndicator(animate: false);
            }
        };
    }

    private void ModeTab_OnChecked(object sender, RoutedEventArgs e)
    {
        if (TextModePanel is null || FileModePanel is null)
        {
            return;
        }

        var isTextMode = TextModeTab.IsChecked == true;
        TextModePanel.Visibility = isTextMode ? Visibility.Visible : Visibility.Collapsed;
        FileModePanel.Visibility = isTextMode ? Visibility.Collapsed : Visibility.Visible;

        if (_hasInitializedIndicator)
        {
            UpdateTabIndicator(animate: true);
        }
    }

    private void UpdateTabIndicator(bool animate)
    {
        var activeTab = TextModeTab.IsChecked == true ? TextModeTab : FileModeTab;
        if (activeTab is null || !activeTab.IsVisible || activeTab.ActualWidth <= 0 || !TabSwitcherGrid.IsAncestorOf(activeTab))
        {
            return;
        }

        var topLeft = activeTab.TransformToAncestor(TabSwitcherGrid).Transform(new Point(0, 0));
        var targetX = topLeft.X;
        var targetWidth = activeTab.ActualWidth;

        animate = animate && SystemParameters.ClientAreaAnimation;

        if (!_hasInitializedIndicator || !animate)
        {
            ActiveTabIndicatorTransform.BeginAnimation(TranslateTransform.XProperty, null);
            ActiveTabIndicatorTransform.X = targetX;

            ActiveTabIndicatorScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            ActiveTabIndicatorScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            ActiveTabIndicatorScale.ScaleX = 1.0;
            ActiveTabIndicatorScale.ScaleY = 1.0;

            ActiveTabIndicator.Width = targetWidth;
            ActiveTabIndicator.Opacity = 1;
            _hasInitializedIndicator = true;
            return;
        }

        var distance = Math.Abs(targetX - ActiveTabIndicatorTransform.X);
        var durationMs = Math.Clamp(280 + distance * 0.45, 300, 420);

        // Animate Width smoothly so pill adapts between short "Văn bản" and wider "Tệp Word / Excel"
        var widthAnim = new DoubleAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromMilliseconds(durationMs)
        };
        widthAnim.KeyFrames.Add(new SplineDoubleKeyFrame(
            targetWidth,
            KeyTime.FromPercent(1.0),
            new KeySpline(0.22, 1.0, 0.36, 1.0)));
        Timeline.SetDesiredFrameRate(widthAnim, 120);
        ActiveTabIndicator.BeginAnimation(WidthProperty, widthAnim);

        // Silky Apple-like spring slide
        var slideAnim = new DoubleAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromMilliseconds(durationMs)
        };
        slideAnim.KeyFrames.Add(new SplineDoubleKeyFrame(
            targetX,
            KeyTime.FromPercent(1.0),
            new KeySpline(0.22, 1.0, 0.36, 1.0)));
        Timeline.SetDesiredFrameRate(slideAnim, 120);
        ActiveTabIndicatorTransform.BeginAnimation(TranslateTransform.XProperty, slideAnim);

        // Subtle liquid droplet stretch on horizontal glide
        var scaleXAnim = new DoubleAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromMilliseconds(durationMs)
        };
        scaleXAnim.KeyFrames.Add(new SplineDoubleKeyFrame(1.045, KeyTime.FromPercent(0.26), new KeySpline(0.2, 0.9, 0.35, 1.0)));
        scaleXAnim.KeyFrames.Add(new SplineDoubleKeyFrame(0.99, KeyTime.FromPercent(0.70), new KeySpline(0.35, 0.0, 0.25, 1.0)));
        scaleXAnim.KeyFrames.Add(new SplineDoubleKeyFrame(1.0, KeyTime.FromPercent(1.0), new KeySpline(0.25, 1.0, 0.4, 1.0)));
        Timeline.SetDesiredFrameRate(scaleXAnim, 120);
        ActiveTabIndicatorScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleXAnim);

        var scaleYAnim = new DoubleAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromMilliseconds(durationMs)
        };
        scaleYAnim.KeyFrames.Add(new SplineDoubleKeyFrame(0.96, KeyTime.FromPercent(0.26), new KeySpline(0.2, 0.9, 0.35, 1.0)));
        scaleYAnim.KeyFrames.Add(new SplineDoubleKeyFrame(1.01, KeyTime.FromPercent(0.70), new KeySpline(0.35, 0.0, 0.25, 1.0)));
        scaleYAnim.KeyFrames.Add(new SplineDoubleKeyFrame(1.0, KeyTime.FromPercent(1.0), new KeySpline(0.25, 1.0, 0.4, 1.0)));
        Timeline.SetDesiredFrameRate(scaleYAnim, 120);
        ActiveTabIndicatorScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleYAnim);
    }
}
