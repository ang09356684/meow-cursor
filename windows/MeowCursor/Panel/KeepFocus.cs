using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MeowCursor.Panel;

/// <summary>
/// A page is built again when something else is picked on it. Without this, people who use the keyboard would start again at
/// the first button after every choice.
/// </summary>
internal static class KeepFocus
{
    /// <param name="place">The part of the window that is built again.</param>
    /// <param name="build">Builds it.</param>
    public static void Around(Visual place, Action build)
    {
        var name = Keyboard.FocusedElement is Visual focused && place.IsAncestorOf(focused) ? AutomationProperties.GetName(focused) : "";
        build();
        if (name.Length == 0) return;
        // The new buttons only exist after the next layout.
        place.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (Find(place, name) is { } same) same.Focus();
            else (place as FrameworkElement)?.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        });
    }

    private static UIElement? Find(DependencyObject place, string name)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(place); i++)
        {
            var child = VisualTreeHelper.GetChild(place, i);
            if (child is UIElement { Focusable: true, IsEnabled: true } element && AutomationProperties.GetName(element) == name) return element;
            if (Find(child, name) is { } inner) return inner;
        }
        return null;
    }
}
