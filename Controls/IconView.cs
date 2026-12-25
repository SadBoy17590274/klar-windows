using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KlarPrototype.Controls;

/// <summary>
/// Zeichnet ein 24×24-Linienicon. Die Linienfarbe kommt aus Foreground und kann
/// deshalb überall denselben Akzentverlauf oder eine Themenfarbe annehmen.
/// </summary>
public sealed class IconView : Control
{
    static IconView()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(IconView), new FrameworkPropertyMetadata(typeof(IconView)));
    }

    public static readonly DependencyProperty DataProperty =
        DependencyProperty.Register(nameof(Data), typeof(Geometry), typeof(IconView), new PropertyMetadata(null));

    public Geometry? Data
    {
        get => (Geometry?)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public static readonly DependencyProperty StrokeThicknessProperty =
        DependencyProperty.Register(nameof(StrokeThickness), typeof(double), typeof(IconView), new PropertyMetadata(1.8));

    public double StrokeThickness
    {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    public static readonly DependencyProperty IsFilledProperty =
        DependencyProperty.Register(nameof(IsFilled), typeof(bool), typeof(IconView), new PropertyMetadata(false));

    public bool IsFilled
    {
        get => (bool)GetValue(IsFilledProperty);
        set => SetValue(IsFilledProperty, value);
    }
}
