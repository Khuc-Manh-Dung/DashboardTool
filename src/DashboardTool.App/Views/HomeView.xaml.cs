using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DashboardTool.App.Services;

namespace DashboardTool.App.Views;

public partial class HomeView : UserControl
{
    private UniformGrid? _toolsUniformGrid;

    public HomeView()
    {
        InitializeComponent();
    }

    private void ToolsUniformGrid_OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is UniformGrid grid)
        {
            _toolsUniformGrid = grid;
            UpdateGridColumns();
        }
    }

    private void HomeView_OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateGridColumns();
    }

    private void UpdateGridColumns()
    {
        if (_toolsUniformGrid is null)
        {
            return;
        }

        var width = ActualWidth;
        _toolsUniformGrid.Columns = width switch
        {
            < 640 => 2,
            < 1040 => 3,
            _ => 4
        };
    }

    private void GlassCard_OnMouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is not Button card)
        {
            return;
        }

        SetCardVisualState(card, isHovered: true);
        AnimateCardLift(card, targetY: -3.0, durationMs: 200);
    }

    private void GlassCard_OnMouseLeave(object sender, MouseEventArgs e)
    {
        if (sender is not Button card)
        {
            return;
        }

        SetCardVisualState(card, isHovered: false);
        AnimateCardLift(card, targetY: 0.0, durationMs: 200);
        AnimateCardScale(card, targetScale: 1.0, durationMs: 160);
    }

    private void GlassCard_OnMouseMove(object sender, MouseEventArgs e)
    {
        if (sender is not Button card || card.ActualWidth <= 0 || card.ActualHeight <= 0)
        {
            return;
        }

        var brush = EnsureMutableSpotlightBrush(card);
        if (brush is null)
        {
            return;
        }

        var pos = e.GetPosition(card);
        var normalized = new Point(
            Math.Clamp(pos.X / card.ActualWidth, 0.0, 1.0),
            Math.Clamp(pos.Y / card.ActualHeight, 0.0, 1.0));
        brush.Center = normalized;
        brush.GradientOrigin = normalized;
    }

    private void GlassCard_OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is Button card)
        {
            AnimateCardScale(card, targetScale: 0.98, durationMs: 150);
        }
    }

    private void GlassCard_OnPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is Button card)
        {
            AnimateCardScale(card, targetScale: 1.0, durationMs: 180);
        }
    }

    private void SetCardVisualState(Button card, bool isHovered)
    {
        if (card.Template.FindName("CardSurface", card) is Border surface)
        {
            var borderKey = isHovered ? "Glass.CardHoverBorderBrush" : "Glass.BorderBrush";
            if (TryFindResource(borderKey) is Brush borderBrush)
            {
                surface.BorderBrush = borderBrush;
            }

            var bgKey = isHovered ? "Glass.CardHoverBackgroundBrush" : "Glass.CardBackgroundBrush";
            if (TryFindResource(bgKey) is Brush bgBrush)
            {
                surface.Background = bgBrush;
            }
        }

        if (isHovered)
        {
            EnsureMutableSpotlightBrush(card, refreshThemeColor: true);
        }

        if (card.Template.FindName("SpotlightLayer", card) is Border spotlight)
        {
            var targetOpacity = isHovered ? 1.0 : 0.0;
            if (!ThemeService.AreAnimationsEnabled())
            {
                spotlight.BeginAnimation(OpacityProperty, null);
                spotlight.Opacity = targetOpacity;
                return;
            }

            var fade = new DoubleAnimation(targetOpacity, TimeSpan.FromMilliseconds(200))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            spotlight.BeginAnimation(OpacityProperty, fade);
        }
    }

    private RadialGradientBrush? EnsureMutableSpotlightBrush(Button card, bool refreshThemeColor = false)
    {
        if (card.Template.FindName("SpotlightLayer", card) is not Border spotlight)
        {
            return null;
        }

        RadialGradientBrush? brush = spotlight.Background as RadialGradientBrush;
        if (brush is null || brush.IsFrozen)
        {
            brush = new RadialGradientBrush
            {
                Center = new Point(0.5, 0.5),
                GradientOrigin = new Point(0.5, 0.5),
                RadiusX = 0.65,
                RadiusY = 0.65
            };
            var spotlightColor = TryFindResource("Glass.SpotlightColor") is Color c
                ? c
                : Color.FromArgb(0x59, 0xFF, 0xFF, 0xFF);
            brush.GradientStops.Add(new GradientStop(spotlightColor, 0.0));
            brush.GradientStops.Add(new GradientStop(Colors.Transparent, 1.0));
            spotlight.Background = brush;
        }
        else if (refreshThemeColor && brush.GradientStops.Count > 0 && TryFindResource("Glass.SpotlightColor") is Color themeColor)
        {
            brush.GradientStops[0].Color = themeColor;
        }

        return brush;
    }

    private static (ScaleTransform Scale, TranslateTransform Translate) EnsureMutableTransforms(Button card)
    {
        var visualLayer = card.Template.FindName("CardVisualLayer", card) as FrameworkElement ?? card;

        if (visualLayer.RenderTransform is TransformGroup group
            && !group.IsFrozen
            && group.Children.Count >= 2
            && group.Children[0] is ScaleTransform existingScale
            && !existingScale.IsFrozen
            && group.Children[1] is TranslateTransform existingTranslate
            && !existingTranslate.IsFrozen)
        {
            return (existingScale, existingTranslate);
        }

        var scale = new ScaleTransform(1.0, 1.0);
        var translate = new TranslateTransform(0.0, 0.0);
        var mutableGroup = new TransformGroup();
        mutableGroup.Children.Add(scale);
        mutableGroup.Children.Add(translate);
        visualLayer.RenderTransform = mutableGroup;
        visualLayer.RenderTransformOrigin = new Point(0.5, 0.5);
        return (scale, translate);
    }

    private static void AnimateCardLift(Button card, double targetY, int durationMs)
    {
        var (_, translate) = EnsureMutableTransforms(card);

        if (!ThemeService.AreAnimationsEnabled())
        {
            translate.BeginAnimation(TranslateTransform.YProperty, null);
            translate.Y = targetY;
            return;
        }

        var anim = new DoubleAnimation(targetY, TimeSpan.FromMilliseconds(durationMs))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        translate.BeginAnimation(TranslateTransform.YProperty, anim);
    }

    private static void AnimateCardScale(Button card, double targetScale, int durationMs)
    {
        var (scale, _) = EnsureMutableTransforms(card);

        if (!ThemeService.AreAnimationsEnabled())
        {
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            scale.ScaleX = targetScale;
            scale.ScaleY = targetScale;
            return;
        }

        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
        var animX = new DoubleAnimation(targetScale, TimeSpan.FromMilliseconds(durationMs)) { EasingFunction = easing };
        var animY = new DoubleAnimation(targetScale, TimeSpan.FromMilliseconds(durationMs)) { EasingFunction = easing };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, animX);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, animY);
    }
}
