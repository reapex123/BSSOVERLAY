using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace BssOverlay;

/// <summary>En skyder, der fyldes som en quest. Man kan trykke og trække hvor som helst på den, og er den på det højeste, er den helt fuld.</summary>
public sealed class BarSlider : Slider
{
    private const double Ends = 8; // de yderste pixels giver altid det laveste og det højeste tal
    private FrameworkElement? _fill;

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _fill = GetTemplateChild("PART_Fill") as FrameworkElement;
        ShowFill();
    }

    protected override void OnValueChanged(double oldValue, double newValue) { base.OnValueChanged(oldValue, newValue); ShowFill(); }
    protected override void OnRenderSizeChanged(SizeChangedInfo info) { base.OnRenderSizeChanged(info); ShowFill(); }

    private void ShowFill()
    {
        if (_fill is not null) _fill.Width = Maximum > Minimum ? ActualWidth * Math.Clamp((Value - Minimum) / (Maximum - Minimum), 0, 1) : 0;
    }

    internal double Filled => _fill is null || ActualWidth <= 0 ? 0 : _fill.Width / ActualWidth;

    /// <summary>Sætter tallet efter, hvor musen er.</summary>
    internal void DragTo(double x)
    {
        double part = Math.Clamp((x - Ends) / Math.Max(1, ActualWidth - 2 * Ends), 0, 1);
        double step = TickFrequency > 0 ? TickFrequency : 1;
        Value = Math.Clamp(Minimum + Math.Round(part * (Maximum - Minimum) / step) * step, Minimum, Maximum);
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        if (CaptureMouse()) DragTo(e.GetPosition(this).X);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed) DragTo(e.GetPosition(this).X);
    }

    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (IsMouseCaptured) { ReleaseMouseCapture(); e.Handled = true; }
    }
}
