using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using Node.Coordinator;
using Node.Editor.ViewModel;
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
        var previousSession = state.Tracker.Session;
        if (!state.Tracker.TryResolve(timeline, projectPath, out session))
            return false;

        if (previousSession is { } previous && previous != session)
            GraphLibraryViewModel.ReleaseProjectSession(previous, session);

        state.LastSession = session;
        return true;
    }

    private static object? FindMainViewModel(Window? ownerWindow)
    {
        static bool IsMain(object? value) =>
            value != null && value.GetType().GetInterfaces().Any(type => type.Name == "IMainViewModel");

        if (ownerWindow != null)
        {
            for (var current = ownerWindow; current != null; current = current.Owner)
                if (IsMain(current.DataContext))
                    return current.DataContext;
        }

        var candidates = Application.Current?.Windows.OfType<Window>()
            .Select(window => window.DataContext)
            .Where(IsMain)
            .Distinct(ReferenceEqualityComparer.Instance)
            .ToArray() ?? Array.Empty<object>();

        // With multiple YMM main windows, choosing MainWindow or the first
        // enumerated window can bind an effect to the wrong project. Require
        // an owner-window association in that case.
        return candidates.Length == 1 ? candidates[0] : null;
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
        public ProjectSessionId? LastSession;

        ~SessionState()
        {
            if (LastSession is { } session)
                GraphLibraryViewModel.ReleaseProjectSession(session);
        }
    }
}
