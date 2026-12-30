using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using Node.Coordinator;

namespace Node;

/// <summary>
/// Resolves the YMM4 project scope at runtime. YMM4 has no documented project-session
/// token for plugins, so the active timeline object is resolved through guarded reflection.
/// </summary>
internal static class ProjectSessionResolver
{
    private static readonly ConditionalWeakTable<object, SessionState> Sessions = new();

    public static bool TryGetProjectSession(Window? ownerWindow, out ProjectSessionId session)
    {
        var viewModel = FindMainViewModel(ownerWindow);
        if (viewModel == null)
        {
            session = default;
            return false;
        }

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
        lock (state.Gate)
        {
            var hasTimelineIdentity = timeline != null || state.Timeline != null;
            var changed = !state.Initialized ||
                          (hasTimelineIdentity
                              ? !ReferenceEquals(timeline, state.Timeline)
                              : !string.Equals(projectPath, state.ProjectPath,
                                  StringComparison.OrdinalIgnoreCase));

            if (changed) state.Id = ProjectSessionId.Create();
            state.Timeline = timeline;
            state.ProjectPath = projectPath;
            state.Initialized = true;
            session = state.Id;
            return true;
        }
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
    }

    private sealed class SessionState
    {
        public readonly object Gate = new();
        public ProjectSessionId Id;
        public object? Timeline;
        public string? ProjectPath;
        public bool Initialized;
    }
}
