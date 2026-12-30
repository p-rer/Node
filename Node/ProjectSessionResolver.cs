using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using Node.Coordinator;
using Node.Utility;

namespace Node;

/// <summary>
/// Resolves the YMM4 project scope at runtime. YMM4 has no documented project-session
/// token for plugins, so the active timeline object is resolved through guarded reflection.
/// </summary>
internal static class ProjectSessionResolver
{
    private static readonly ConditionalWeakTable<object, SessionState> Sessions = new();

    public static bool TryGetProjectSession(Window? ownerWindow, out ProjectSessionId session) =>
        TryGetProjectSession(ownerWindow, out session, out _);

    public static bool TryGetProjectSession(
        Window? ownerWindow,
        out ProjectSessionId session,
        out object? mainViewModel)
    {
        mainViewModel = FindMainViewModel(ownerWindow);
        return TryGetProjectSessionForViewModel(mainViewModel, out session);
    }

    public static bool TryGetProjectSessionForViewModel(
        object? mainViewModel, out ProjectSessionId session)
    {
        if (mainViewModel == null ||
            !mainViewModel.GetType().GetInterfaces().Any(type => type.Name == "IMainViewModel"))
        {
            session = default;
            return false;
        }

        var viewModel = mainViewModel;
        var area = GetMember(viewModel, "TimelineAreaViewModel");
        var areaViewModel = GetMember(area, "ViewModel");
        var areaValue = GetMember(areaViewModel, "Value");
        var timeline = GetMember(areaValue, "timeline");
        var projectPath = GetMember(viewModel, "ProjectFilePath") as string;

        if (timeline == null && string.IsNullOrWhiteSpace(projectPath))
        {
            session = default;
            return false;
        }

        var state = Sessions.GetValue(viewModel, _ => new SessionState());
        return state.Tracker.TryResolve(timeline, projectPath, out session);
    }

    private static object? FindMainViewModel(Window? ownerWindow)
    {
        static bool IsMain(object? value) =>
            value != null && value.GetType().GetInterfaces().Any(type => type.Name == "IMainViewModel");

        if (IsMain(ownerWindow?.DataContext))
            return ownerWindow!.DataContext;

        var windows = Application.Current?.Windows.OfType<Window>().ToArray()
                      ?? Array.Empty<Window>();
        var mainWindow = Application.Current?.MainWindow;
        if (mainWindow != null && IsMain(mainWindow.DataContext))
            return mainWindow.DataContext;

        return windows.Select(window => window.DataContext).FirstOrDefault(IsMain);
    }

    private static object? GetMember(object? instance, string name)
    {
        if (instance == null) return null;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        try
        {
            var type = instance.GetType();
            var property = type.GetProperty(name, flags);
            if (property != null && property.GetIndexParameters().Length == 0)
                return property.GetValue(instance);
            return type.GetField(name, flags)?.GetValue(instance);
        }
        catch (TargetInvocationException) { return null; }
        catch (AmbiguousMatchException) { return null; }
        catch (ArgumentException) { return null; }
        catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex)) { return null; }
    }

    private sealed class SessionState
    {
        public ProjectSessionIdentityTracker Tracker { get; } = new();
    }
}
