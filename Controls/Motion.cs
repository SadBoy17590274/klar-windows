using System.Windows;
using System.Windows.Media;

namespace KlarPrototype.Controls;

public static class Motion
{
    // ---------------------------------------------------------------- Reveal

    public static readonly DependencyProperty RevealProperty =
        DependencyProperty.RegisterAttached("Reveal", typeof(bool), typeof(Motion), new PropertyMetadata(false));

    public static bool GetReveal(DependencyObject obj) => (bool)obj.GetValue(RevealProperty);
    public static void SetReveal(DependencyObject obj, bool value) => obj.SetValue(RevealProperty, value);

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
