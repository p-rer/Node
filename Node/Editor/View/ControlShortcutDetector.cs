using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Node.Editor.View;

internal static class ControlShortcutDetector
{
    public static bool HasMatchingAction(IInputElement? focusedElement, UIElement editor, KeyEventArgs keyArgs)
    {
        if (focusedElement is not DependencyObject focused) return false;

        // Text editors handle these gestures through WPF class handlers rather than instance InputBindings.
        if ((focused is TextBoxBase or PasswordBox) && IsTextEditingAction(keyArgs.Key, Keyboard.Modifiers))
            return true;

        for (DependencyObject? current = focused; current != null && !ReferenceEquals(current, editor); current = GetParent(current))
        {
            if (current is UIElement ui && HasMatchingBinding(ui.InputBindings, focusedElement, keyArgs)) return true;
            if (current is ContentElement content && HasMatchingBinding(content.InputBindings, focusedElement, keyArgs)) return true;
        }

        return false;
    }

    internal static bool IsTextEditingAction(Key key, ModifierKeys modifiers)
    {
        return (modifiers == ModifierKeys.Control && key is Key.A or Key.C or Key.X or Key.V or Key.Z or Key.Y) ||
               (modifiers == ModifierKeys.None && key is Key.Delete or Key.Back);
    }

    private static bool HasMatchingBinding(InputBindingCollection bindings, IInputElement target, KeyEventArgs keyArgs)
    {
        foreach (InputBinding binding in bindings)
        {
            if (binding.Command == null || binding.Gesture?.Matches(target, keyArgs) != true) continue;
            var commandTarget = binding.CommandTarget ?? target;
            var canExecute = binding.Command is RoutedCommand routedCommand
                ? routedCommand.CanExecute(binding.CommandParameter, commandTarget)
                : binding.Command.CanExecute(binding.CommandParameter);
            if (canExecute) return true;
        }
        return false;
    }

    private static DependencyObject? GetParent(DependencyObject element)
    {
        if (element is Visual or Visual3D)
        {
            var parent = VisualTreeHelper.GetParent(element);
            return parent ?? LogicalTreeHelper.GetParent(element);
        }
        if (element is ContentElement content)
            return ContentOperations.GetParent(content) ?? LogicalTreeHelper.GetParent(element);
        return LogicalTreeHelper.GetParent(element);
    }
}
