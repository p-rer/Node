using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using Node.Coordinator;
using Node.Editor.ViewModel;
using Node.Utility;

namespace Node;

/// <summary>
///     Resolves the YMM4 project scope at runtime. YMM4 has no documented project-session
///     token for plugins, so the active timeline object is resolved through guarded reflection.
/// </summary>
internal static class ProjectSessionResolver
{
    private static readonly ConditionalWeakTable<object, SessionState> Sessions = new();

    public static bool TryGetProjectSession(Window? ownerWindow, out ProjectSessionId session)
    {
        return TryGetProjectSession(ownerWindow, out session, out _);
    }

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
        if (mainViewModel is null || !IsMainViewModel(mainViewModel))
        {
            session = default;
            return false;
        }

        var viewModel = mainViewModel;
        var timeline = ResolveTimelineIdentity(viewModel);
        var projectPath = ResolveProjectPath(viewModel);

        var state = Sessions.GetValue(viewModel, _ => new SessionState());
        var previousSession = state.Tracker.Session;

        // The tracker is scoped by this exact main-view-model instance. Do not
        // substitute the owner object for a temporarily missing timeline: doing
        // so changes the identity source from timeline to main-view-model and
        // falsely invalidates every bound effect.
        if (!state.Tracker.TryResolve(timeline, projectPath, viewModel, out session))
            return false;

        if (timeline == null && string.IsNullOrWhiteSpace(projectPath))
            Debug.WriteLine(
                "[Node] Timeline and project path are temporarily unavailable; retaining the current project session.");

        if (previousSession is { } previous && previous != session)
            GraphLibraryViewModel.ReleaseProjectSession(previous, session);

        state.LastSession = session;
        return true;
    }

    private static object? ResolveTimelineIdentity(object viewModel)
    {
        // Prefer the actual timeline object. The nested path used by current
        // YMM4 builds is retained, with alternate public/private member names
        // for version tolerance.
        var direct = GetMember(viewModel, "Timeline") ??
                     GetMember(viewModel, "CurrentTimeline");
        if (direct != null) return direct;

        var area = GetMember(viewModel, "TimelineAreaViewModel");
        if (area == null) return null;

        var areaViewModel = GetMember(area, "ViewModel") ?? area;
        var value = GetMember(areaViewModel, "Value");
        return GetMember(value, "timeline") ??
               GetMember(value, "Timeline") ??
               GetMember(areaViewModel, "Timeline") ??
               GetMember(areaViewModel, "CurrentTimeline") ??
               GetMember(area, "Timeline");
    }

    private static string? ResolveProjectPath(object viewModel)
    {
        foreach (var name in new[]
                 {
                     "ProjectFilePath", "ProjectPath", "CurrentProjectPath",
                     "CurrentProjectFilePath", "FilePath"
                 })
            if (GetMember(viewModel, name) is string path &&
                !string.IsNullOrWhiteSpace(path))
                return path;

        return null;
    }

    private static bool IsMainViewModel(object? value)
    {
        if (value == null) return false;

        if (value.GetType().GetInterfaces().Any(type => type.Name == "IMainViewModel"))
            return true;

        // The node-editor launch path already consumes these two members from
        // the owning Window.DataContext. Accept that same host contract when a
        // YMM4 build does not expose the interface under the expected name.
        return GetMember(value, "AnchorableAreaViewModels") is IEnumerable &&
               GetMember(value, "LayoutService") != null;
    }

    private static object? FindMainViewModel(Window? ownerWindow)
    {
        static bool IsMain(object? value)
        {
            return IsMainViewModel(value);
        }

        if (ownerWindow != null)
            for (var current = ownerWindow; current != null; current = current.Owner)
                if (IsMain(current.DataContext))
                    return current.DataContext;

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
        catch (TargetInvocationException)
        {
            return null;
        }
        catch (AmbiguousMatchException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
        {
            return null;
        }
    }

    private sealed class SessionState
    {
        public ProjectSessionId? LastSession;
        public ProjectSessionIdentityTracker Tracker { get; } = new();

        ~SessionState()
        {
            if (LastSession is { } session)
                GraphLibraryViewModel.ReleaseProjectSession(session);
        }
    }
}