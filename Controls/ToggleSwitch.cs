using System.Windows.Controls.Primitives;

namespace KlarPrototype.Controls;

/// <summary>Schalter mit einfarbiger Akzent-Spur; das Aussehen liegt in Styles/Controls.xaml.</summary>
public sealed class ToggleSwitch : ToggleButton
{
    static ToggleSwitch()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(ToggleSwitch),
            new System.Windows.FrameworkPropertyMetadata(typeof(ToggleSwitch)));
    }
}
