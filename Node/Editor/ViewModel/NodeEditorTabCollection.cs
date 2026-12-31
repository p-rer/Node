using System.Collections.ObjectModel;
using Node.Graph;
using YukkuriMovieMaker.Commons;

namespace Node.Editor.ViewModel;

/// <summary>
///     Owns editor-tab lifecycle and identity binding independently of the
///     NodeEditorViewModel's command and persistence responsibilities.
/// </summary>
public sealed class NodeEditorTabCollection
{
    private readonly NodeEditorViewModel _owner;
    private readonly Action<TabViewModel?> _selectionChanged;

    public NodeEditorTabCollection(
        NodeEditorViewModel owner,
        Action<TabViewModel?> selectionChanged)
    {
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        _selectionChanged = selectionChanged ?? throw new ArgumentNullException(nameof(selectionChanged));
    }

    public ObservableCollection<TabViewModel> Tabs { get; } = [];

    public TabViewModel? SelectedTab { get; private set; }

    public void Select(TabViewModel? tab)
    {
        if (tab != null && !Tabs.Contains(tab))
            throw new ArgumentException("The selected tab must belong to this collection.", nameof(tab));

        SetSelectedTab(tab);
    }

    public void OpenGraph(
        NodeGraph graph,
        string title = "Main",
        IEditorInfo? editorInfo = null,
        Guid? graphId = null,
        GraphLibraryViewModel? library = null)
    {
        ArgumentNullException.ThrowIfNull(graph);

        // A shared graph is identified by its project-scoped library plus GraphId,
        // not by the NodeGraph object instance owned by a particular effect.
        var existing = FindTab(graph, graphId, library);
        if (existing != null)
        {
            if (editorInfo != null)
                existing.SetEditorInfo(editorInfo);

            existing.SetGraphIdentity(graphId, title, library);
            SetSelectedTab(existing);
            return;
        }

        var tab = new TabViewModel(graph, title, _owner, CloseTab, editorInfo, graphId, library);
        Tabs.Add(tab);
        SetSelectedTab(tab);
    }

    public void UpdateGraphIdentity(
        NodeGraph graph,
        string title,
        Guid? graphId,
        GraphLibraryViewModel? library = null)
    {
        FindTab(graph, graphId, library)?.SetGraphIdentity(graphId, title, library);
    }

    /// <summary>
    ///     Refreshes an already-open tab without selecting it or reopening a tab
    ///     that the user has closed.
    /// </summary>
    public void RefreshGraph(
        NodeGraph graph,
        string title,
        IEditorInfo? editorInfo,
        Guid? graphId,
        GraphLibraryViewModel? library = null)
    {
        var tab = FindTab(graph, graphId, library);
        if (tab == null) return;

        tab.SetGraphIdentity(graphId, title, library);
        tab.SetEditorInfo(editorInfo);
        tab.GraphViewModel.Refresh();
    }

    public void RefreshGraph(NodeGraph graph, IEditorInfo? editorInfo)
    {
        var tab = Tabs.FirstOrDefault(candidate => ReferenceEquals(candidate.Graph, graph));
        if (tab == null) return;

        tab.SetEditorInfo(editorInfo);
        tab.GraphViewModel.Refresh();
    }

    public void UpdateEditorInfo(NodeGraph graph, IEditorInfo? editorInfo)
    {
        Tabs.FirstOrDefault(tab => ReferenceEquals(tab.Graph, graph))
            ?.SetEditorInfo(editorInfo);
    }

    public void RefreshAllOpenGraphs()
    {
        foreach (var tab in Tabs)
            tab.GraphViewModel.Refresh();
    }

    public void CloseGraphTab(NodeGraph graph)
    {
        var tab = Tabs.FirstOrDefault(candidate => ReferenceEquals(candidate.Graph, graph));
        if (tab != null)
            CloseTab(tab);
    }

    public void CloseTab(TabViewModel tab)
    {
        var index = Tabs.IndexOf(tab);
        if (index < 0) return;

        Tabs.RemoveAt(index);
        tab.Dispose();

        if (ReferenceEquals(SelectedTab, tab))
        {
            var next = Tabs.Count == 0
                ? null
                : Tabs[Math.Max(0, Math.Min(index, Tabs.Count - 1))];
            SetSelectedTab(next);
        }
    }

    private TabViewModel? FindTab(
        NodeGraph graph, Guid? graphId, GraphLibraryViewModel? library)
    {
        if (graphId is { } id && library != null)
        {
            var shared = Tabs.FirstOrDefault(tab => tab.GraphId == id &&
                                                    ReferenceEquals(tab.Library, library));
            if (shared != null) return shared;
        }

        return Tabs.FirstOrDefault(tab => ReferenceEquals(tab.Graph, graph));
    }

    private void SetSelectedTab(TabViewModel? tab)
    {
        if (ReferenceEquals(SelectedTab, tab)) return;
        SelectedTab = tab;
        _selectionChanged(tab);
    }
}