using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using KlarPrototype.Models;

namespace KlarPrototype.Controls;

public static class Motion
{
    // ---------------------------------------------------------------- Reveal

    public static readonly DependencyProperty RevealProperty =
        DependencyProperty.RegisterAttached("Reveal", typeof(bool), typeof(Motion), new PropertyMetadata(false));

    public static bool GetReveal(DependencyObject obj) => (bool)obj.GetValue(RevealProperty);
    public static void SetReveal(DependencyObject obj, bool value) => obj.SetValue(RevealProperty, value);

    // ------------------------------------------------------------ HoverRotate

    public static readonly DependencyProperty HoverRotateProperty =
        DependencyProperty.RegisterAttached("HoverRotate", typeof(double), typeof(Motion), new PropertyMetadata(0d, OnHoverRotateChanged));

    public static double GetHoverRotate(DependencyObject obj) => (double)obj.GetValue(HoverRotateProperty);
    public static void SetHoverRotate(DependencyObject obj, double value) => obj.SetValue(HoverRotateProperty, value);

    private static void OnHoverRotateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement host) return;

        host.MouseEnter -= Host_MouseEnter;
        host.MouseLeave -= Host_MouseLeave;

        if ((double)e.NewValue != 0)
        {
            host.MouseEnter += Host_MouseEnter;
            host.MouseLeave += Host_MouseLeave;
        }
    }

    private static void Host_MouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is FrameworkElement host)
        {
            AnimateRotation(host, GetHoverRotate(host));
        }
    }

    private static void Host_MouseLeave(object sender, MouseEventArgs e)
    {
        if (sender is FrameworkElement host)
        {
            AnimateRotation(host, 0);
        }
    }

    public static void AnimateRotation(FrameworkElement host, double targetAngle, double milliseconds = 260)
    {
        var icon = FindRotateTarget(host);
        if (icon is null) return;

        if (icon.RenderTransform is not RotateTransform rotate || rotate.IsFrozen)
        {
            rotate = new RotateTransform(0);
            icon.RenderTransform = rotate;
            icon.RenderTransformOrigin = new Point(0.5, 0.5);
        }

        if (!AppState.AnimationsEnabled)
        {
            rotate.BeginAnimation(RotateTransform.AngleProperty, null);
            rotate.Angle = targetAngle;
            return;
        }

        // Von der aktuell sichtbaren Drehung starten. So bleiben schnelle
        // Wechsel zwischen Hover und Verlassen des Buttons unterbrechungsfrei.
        var from = rotate.Angle;
        rotate.BeginAnimation(RotateTransform.AngleProperty, null);
        rotate.Angle = targetAngle;
        var animation = new DoubleAnimation
        {
            From = from,
            To = targetAngle,
            Duration = TimeSpan.FromMilliseconds(milliseconds),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };
        rotate.BeginAnimation(RotateTransform.AngleProperty, animation);
    }

    private static FrameworkElement? FindRotateTarget(DependencyObject root)
    {
        if (root is FrameworkElement fe && Equals(fe.Tag, "rotate-icon")) return fe;

        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var result = FindRotateTarget(VisualTreeHelper.GetChild(root, i));
            if (result is not null) return result;
        }
        return null;
    }

    // ---------------------------------------------------------------- Helpers

    /// <summary>
    /// Stellt eine TransformGroup mit Scale- und Translate-Transform bereit.
    /// Beide werden für Hover- bzw. Eingangsanimationen gebraucht.
    /// </summary>
    public static (ScaleTransform Scale, TranslateTransform Translate) EnsureMotionTransforms(FrameworkElement element)
    {
        if (element.RenderTransform is TransformGroup group && !group.IsFrozen)
        {
            var existingScale = group.Children.OfType<ScaleTransform>().FirstOrDefault();
            var existingTranslate = group.Children.OfType<TranslateTransform>().FirstOrDefault();
            if (existingScale is null)
            {
                existingScale = new ScaleTransform(1, 1);
                group.Children.Insert(0, existingScale);
            }
            if (existingTranslate is null)
            {
                existingTranslate = new TranslateTransform();
                group.Children.Add(existingTranslate);
            }
            return (existingScale, existingTranslate);
        }

        var newGroup = new TransformGroup();
        var previous = element.RenderTransform;
        if (previous is TransformGroup frozenGroup)
        {
            // Die Kinder eines eingefrorenen Gruppen-Transforms dürfen in eine
            // neue, veränderbare Gruppe übernommen werden.
            foreach (var child in frozenGroup.Children) newGroup.Children.Add(child);
        }
        else if (previous is not null && previous != Transform.Identity
                 && !(previous is MatrixTransform mt && mt.Matrix.IsIdentity))
        {
            newGroup.Children.Add(previous);
        }

        var scale = newGroup.Children.OfType<ScaleTransform>().FirstOrDefault();
        var translate = newGroup.Children.OfType<TranslateTransform>().FirstOrDefault();
        if (scale is null)
        {
            scale = new ScaleTransform(1, 1);
            newGroup.Children.Insert(0, scale);
        }
        if (translate is null)
        {
            translate = new TranslateTransform();
            newGroup.Children.Add(translate);
        }
        element.RenderTransform = newGroup;
        return (scale, translate);
    }

    public static IEnumerable<T> FindVisualChildren<T>(DependencyObject root) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T typed) yield return typed;
            foreach (var nested in FindVisualChildren<T>(child)) yield return nested;
        }
    }
}
