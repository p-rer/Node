using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Node.Editor.View;

internal static class ControlShortcutDetector
{
    public static bool TryExecuteAction(IInputElement? focusedElement, UIElement editor, KeyEventArgs keyArgs,
        ModifierKeys? modifiers = null)
    {
        if (focusedElement is not DependencyObject focused) return false;

        var activeModifiers = modifiers ?? keyArgs.KeyboardDevice.Modifiers;
        for (DependencyObject? current = focused; current != null && !ReferenceEquals(current, editor); current = GetParent(current))
        {
            if (current is UIElement ui && TryExecuteBinding(ui.InputBindings, focusedElement, keyArgs)) return true;
            if (current is ContentElement content && TryExecuteBinding(content.InputBindings, focusedElement, keyArgs)) return true;

            if (current is TextBoxBase or PasswordBox &&
                TryGetTextEditingCommand(keyArgs.Key, activeModifiers) is { } command)
            {
                // TextBox commands are normally translated later during routed input.
                // The host may consume the key earlier in InputManager.PreProcessInput,
                // so execute the focused control's routed command here and cancel further input.
                if (command.CanExecute(null, focusedElement))
                    command.Execute(null, focusedElement);
                return true;
            }
        }

        return false;
    }

    private static RoutedCommand? TryGetTextEditingCommand(Key key, ModifierKeys modifiers)
    {
        if (modifiers == ModifierKeys.Control)
        {
            return key switch
            {
                Key.A => ApplicationCommands.SelectAll,
                Key.C => ApplicationCommands.Copy,
                Key.X => ApplicationCommands.Cut,
                Key.V => ApplicationCommands.Paste,
                Key.Z => ApplicationCommands.Undo,
                Key.Y => ApplicationCommands.Redo,
                _ => null
            };
        }

        if (modifiers == ModifierKeys.None)
        {
            return key switch
            {
                Key.Delete => EditingCommands.Delete,
                Key.Back => EditingCommands.Backspace,
                _ => null
            };
        }

        return null;
    }

    private static bool TryExecuteBinding(InputBindingCollection bindings, IInputElement target, KeyEventArgs keyArgs)
    {
        foreach (InputBinding binding in bindings)
        {
            if (binding.Command == null || binding.Gesture?.Matches(target, keyArgs) != true) continue;

            var commandTarget = binding.CommandTarget ?? target;
            if (binding.Command is RoutedCommand routedCommand)
            {
                if (!routedCommand.CanExecute(binding.CommandParameter, commandTarget)) continue;
                routedCommand.Execute(binding.CommandParameter, commandTarget);
            }
            else
            {
                if (!binding.Command.CanExecute(binding.CommandParameter)) continue;
                binding.Command.Execute(binding.CommandParameter);
            }

            return true;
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
