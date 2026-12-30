using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using Node.Editor.Command;
using Node.Editor.View;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Graph.Snapshot;
using Node.Localize;
using Node.Nodes.Effect.DynamicLoaded;
using Node.Nodes.Func;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Plugin;

namespace Node.Editor.ViewModel;

public sealed class NodeEditorViewModel : IToolViewModel
{
    private readonly Dictionary<string, List<NodeTypeInfo>> _nodeCategories;
    private AddNodePopup? _addNodePopup;

    private GraphSnapshot? _clipboard;

    public NodeEditorViewModel()
    {
        Tabs = [];

        _nodeCategories = CollectNodeTypes();

        // コマンド初期化
        AddNodeCommand = new RelayCommand<Point?>(ShowAddNodeMenu, _ => SelectedTab != null);
        FitToScreenCommand = new RelayCommand(FitToScreen, () => SelectedTab != null);
        ResetZoomCommand = new RelayCommand(ResetZoom, () => SelectedTab != null);
        ZoomUpCommand = new RelayCommand(ZoomUp, () => SelectedTab != null);
        ZoomDownCommand = new RelayCommand(ZoomDown, () => SelectedTab != null);
        SelectAllCommand = new RelayCommand(() => SelectedTab?.GraphViewModel.SelectAll(), () => SelectedTab != null);
        CopyCommand = new RelayCommand(Copy, () => SelectedTab?.GraphViewModel.SelectedNodes.Count > 0);
        CutCommand = new RelayCommand(Cut, () => SelectedTab?.GraphViewModel.SelectedNodes.Count > 0);
        PasteCommand = new RelayCommand(Paste, () => _clipboard != null);
        DeleteSelectedCommand =
            new RelayCommand(DeleteSelected, () =>
                SelectedTab?.GraphViewModel.SelectedNodes.Any(n =>
                    n.NodeLogic.GetType() != typeof(ArgumentsNode) && n.NodeLogic.GetType() != typeof(ReturnNode))
                == true);
        EditArgumentCommand = new RelayCommand(EditSelectedNodePort, () =>
            SelectedTab?.GraphViewModel.SelectedNodes.Count == 1 &&
            (SelectedTab?.GraphViewModel.SelectedNodes.First().CanEditPorts ?? false));
    }

    public ObservableCollection<TabViewModel> Tabs { get; }

    public TabViewModel? SelectedTab
    {
        get;
        set => SetField(ref field, value);
    }

    public ICommand AddNodeCommand { get; private set; }
    public ICommand FitToScreenCommand { get; private set; }
    public ICommand ResetZoomCommand { get; private set; }
    public ICommand ZoomUpCommand { get; private set; }
    public ICommand ZoomDownCommand { get; private set; }
    public ICommand SelectAllCommand { get; private set; }
    public ICommand CopyCommand { get; private set; }
    public ICommand CutCommand { get; private set; }
    public ICommand PasteCommand { get; private set; }
    public ICommand DeleteSelectedCommand { get; private set; }
    public ICommand EditArgumentCommand { get; private set; }

    public GraphControlMode CurrentMode
    {
        get;
        set => SetField(ref field, value);
    } = GraphControlMode.RectSelection;

    public event PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler<CreateNewToolViewRequestedEventArgs>? CreateNewToolViewRequested;

    public string? Title => TextUi.Node;

    public bool CanSuspend => true;

    public ToolState SaveState()
    {
        var tabs = Tabs.Select((tab, index) => new SavedTabState(
            index,
            tab.Title,
            tab.GraphViewModel.Zoom,
            tab.GraphViewModel.PanX,
            tab.GraphViewModel.PanY,
            tab.GraphViewModel.SelectedNodes.Select(node => node.Id).ToArray()
        )).ToList();

        var state = new ToolState
        {
            ProjectTemporaryState = new ProjectState(
                Tabs.Select(tab => tab.Graph).ToArray(),
                Tabs.Select(tab => tab.GraphViewModel.EditorInfo).ToArray())
        };

        return state.WithSavedState(new SavedState(
            SelectedTab is null ? -1 : Tabs.IndexOf(SelectedTab),
            CurrentMode,
            tabs));
    }

    public void LoadState(ToolState stateData)
    {
        if (stateData.GetSavedState<SavedState>() is not { } savedState ||
            stateData.ProjectTemporaryState is not ProjectState projectState)
            return;

        foreach (var tab in Tabs)
            tab.Dispose();
        Tabs.Clear();
        SelectedTab = null;

        TabViewModel? selectedTab = null;
        foreach (var tabState in savedState.Tabs)
        {
            if (tabState.GraphIndex < 0 || tabState.GraphIndex >= projectState.Graphs.Length)
                continue;

            var graph = projectState.Graphs[tabState.GraphIndex];

            var editorInfo = tabState.GraphIndex < projectState.EditorInfos.Length
                ? projectState.EditorInfos[tabState.GraphIndex]
                : null;
            var tab = new TabViewModel(graph, tabState.Title, this, CloseTab, editorInfo);
            tab.GraphViewModel.Zoom = tabState.Zoom;
            tab.GraphViewModel.PanX = tabState.PanX;
            tab.GraphViewModel.PanY = tabState.PanY;

            tab.GraphViewModel.RestoreSelection(tabState.SelectedNodeIds);

            Tabs.Add(tab);
            if (tabState.GraphIndex == savedState.SelectedTabIndex)
                selectedTab = tab;
        }

        CurrentMode = savedState.CurrentMode;
        SelectedTab = selectedTab;
    }

    public event EventHandler? GraphUpdated;

    public void OnGraphUpdated()
    {
        GraphUpdated?.Invoke(this, EventArgs.Empty);
    }

    public void OpenGraph(NodeGraph graph, string title = "Main", IEditorInfo? editorInfo = null,
        Guid? graphId = null, GraphLibraryViewModel? library = null)
    {
        if (Tabs.Any(tab => tab.Graph == graph))
        {
            var existing = Tabs.First(tab => tab.Graph == graph);
            if (editorInfo != null)
                existing.SetEditorInfo(editorInfo);
            existing.SetGraphIdentity(graphId, title, library);
            SelectedTab = existing;
            return;
        }

        var mainTab = new TabViewModel(graph, title, this, CloseTab, editorInfo, graphId, library);
        Tabs.Add(mainTab);
        SelectedTab = mainTab;
    }

    public void UpdateGraphIdentity(
        NodeGraph graph, string title, Guid? graphId, GraphLibraryViewModel? library = null)
    {
        Tabs.FirstOrDefault(tab => tab.Graph == graph)?.SetGraphIdentity(graphId, title, library);
    }

    // 背景からの更新では、タブを選択したり、閉じたタブを開き直したりしない。
    public void RefreshGraph(
        NodeGraph graph, string title, IEditorInfo? editorInfo, Guid? graphId,
        GraphLibraryViewModel? library = null)
    {
        var tab = Tabs.FirstOrDefault(t => t.Graph == graph);
        if (tab == null) return;
        tab.SetGraphIdentity(graphId, title, library);
        tab.SetEditorInfo(editorInfo);
        tab.GraphViewModel.Refresh();
    }

    public void RefreshGraph(NodeGraph graph, IEditorInfo? editorInfo)
    {
        var tab = Tabs.FirstOrDefault(t => t.Graph == graph);
        if (tab == null) return;
        tab.SetEditorInfo(editorInfo);
        tab.GraphViewModel.Refresh();
    }

    public void UpdateEditorInfo(NodeGraph graph, IEditorInfo? editorInfo)
    {
        var tab = Tabs.FirstOrDefault(t => t.Graph == graph);
        tab?.SetEditorInfo(editorInfo);
    }

    public void RefreshAllOpenGraphs()
    {
        foreach (var tab in Tabs)
            tab.GraphViewModel.Refresh();
    }

    public void CloseGraphTab(NodeGraph graph)
    {
        var tab = Tabs.FirstOrDefault(t => t.Graph == graph);
        if (tab != null)
            CloseTab(tab);
    }

    private void ShowAddNodeMenu(Point? mousePosition)
    {
        if (SelectedTab == null)
            return;

        if (_addNodePopup is { IsOpen: true })
            _addNodePopup.IsOpen = false;

        var tab = SelectedTab;
        _addNodePopup = new AddNodePopup(_nodeCategories, type => tab.GraphViewModel.AddNodeCommand.Execute(type))
        {
            IsOpen = true
        };
    }

    private static Dictionary<string, List<NodeTypeInfo>> CollectNodeTypes()
    {
        var categories = new Dictionary<string, List<NodeTypeInfo>>();

        var assembly = Assembly.GetExecutingAssembly();
        var nodeTypes = assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(NodeLogic)) && !t.IsAbstract)
            .Where(t => t != typeof(ArgumentsNode) && t != typeof(ReturnNode))
            .Select(t => new
            {
                Type = t,
                Attr = t.GetCustomAttribute<NodeAttribute>()
            })
            .Where(x => x.Attr != null)
            .Select(x => new
            {
                x.Type,
                x.Attr
            })
            .Select(x => new NodeTypeInfo
            {
                Type = x.Type,
                Category = x.Attr!.GetCategoryName(),
                Label = x.Attr!.GetLabel(),
                Description = x.Attr!.GetDescription(),
                Color = x.Attr!.GetCategoryColor()
            });

        foreach (var nodeInfo in nodeTypes)
        {
            if (!categories.TryGetValue(nodeInfo.Category, out var value))
            {
                value = [];
                categories[nodeInfo.Category] = value;
            }

            value.Add(nodeInfo);
        }

        return categories;
    }

    public void AddDynamicNodeTypes(IEnumerable<Type> types)
    {
        foreach (var t in types)
        {
            var attrs = EffectNodeFactory.GetMenuCategoryAttributes(t);
            if (attrs is not { Length: > 0 })
            {
                var attr = t.GetCustomAttribute<NodeAttribute>();
                if (attr == null) continue;
                attrs = [attr];
            }

            foreach (var attr in attrs)
            {
                NodeTypeInfo info;
                try
                {
                    info = new NodeTypeInfo
                    {
                        Type = t,
                        Category = attr.GetCategoryName(),
                        Label = attr.GetLabel(),
                        Description = attr.GetDescription(),
                        Color = attr.GetCategoryColor()
                    };
                }
                catch
                {
                    continue;
                }

                if (!_nodeCategories.TryGetValue(info.Category, out var list))
                {
                    list = [];
                    _nodeCategories[info.Category] = list;
                }

                if (list.All(n => n.Type != info.Type))
                    list.Add(info);
            }
        }
    }

    private void CloseTab(TabViewModel tab)
    {
        var index = Tabs.IndexOf(tab);
        Tabs.Remove(tab);
        tab.Dispose();

        if (SelectedTab == tab)
        {
            if (Tabs.Count > 0)
            {
                var newIndex = Math.Max(0, Math.Min(index, Tabs.Count - 1));
                SelectedTab = Tabs[newIndex];
            }
            else
            {
                SelectedTab = null;
            }
        }
    }

    private void FitToScreen()
    {
        if (SelectedTab == null)
            return;

        var graphVm = SelectedTab.GraphViewModel;

        if (graphVm.Nodes.Count == 0)
        {
            ResetZoom();
            return;
        }

        var minX = graphVm.Nodes.Min(n => n.X);
        var minY = graphVm.Nodes.Min(n => n.Y);
        var maxX = graphVm.Nodes.Max(n => n.X + n.Width);
        var maxY = graphVm.Nodes.Max(n => n.Y + n.Height);

        var width = maxX - minX;
        var height = maxY - minY;

        const double padding = 50;
        var paddedWidth = width + padding * 2;
        var paddedHeight = height + padding * 2;

        var viewportWidth = graphVm.Width;
        var viewportHeight = graphVm.Height;

        var zoomX = viewportWidth / paddedWidth;
        var zoomY = viewportHeight / paddedHeight;
        var zoom = Math.Min(zoomX, zoomY);

        zoom = Math.Max(0.1, Math.Min(5.0, zoom));

        graphVm.Zoom = zoom;

        graphVm.PanX = (viewportWidth - width * zoom) / 2 - minX * zoom;
        graphVm.PanY = (viewportHeight - height * zoom) / 2 - minY * zoom;
    }

    private void ResetZoom()
    {
        if (SelectedTab == null)
            return;

        var graphVm = SelectedTab.GraphViewModel;
        graphVm.Zoom = 1.0;
        graphVm.PanX = 0;
        graphVm.PanY = 0;
    }

    private void ZoomUp()
    {
        if (SelectedTab == null)
            return;

        var graphVm = SelectedTab.GraphViewModel;
        var oldZoom = graphVm.Zoom;
        var newZoom = oldZoom * 1.1;

        if (newZoom < 0.1) newZoom = 0.1;
        if (newZoom > 5.0) newZoom = 5.0;

        var cx = graphVm.Width / 2;
        var cy = graphVm.Height / 2;

        graphVm.Zoom = newZoom;
        graphVm.PanX = cx - (cx - graphVm.PanX) * (newZoom / oldZoom);
        graphVm.PanY = cy - (cy - graphVm.PanY) * (newZoom / oldZoom);
    }

    private void ZoomDown()
    {
        if (SelectedTab == null)
            return;

        var graphVm = SelectedTab.GraphViewModel;
        var oldZoom = graphVm.Zoom;
        var newZoom = oldZoom / 1.1;

        if (newZoom < 0.1) newZoom = 0.1;
        if (newZoom > 5.0) newZoom = 5.0;

        var cx = graphVm.Width / 2;
        var cy = graphVm.Height / 2;

        graphVm.Zoom = newZoom;
        graphVm.PanX = cx - (cx - graphVm.PanX) * (newZoom / oldZoom);
        graphVm.PanY = cy - (cy - graphVm.PanY) * (newZoom / oldZoom);
    }

    private void Copy()
    {
        if (SelectedTab == null) return;
        SelectedTab.GraphViewModel.Copy(out var clipboard);
        if (clipboard != null)
            _clipboard = clipboard;
    }

    private void Paste()
    {
        SelectedTab?.GraphViewModel.ClearSelection();
        SelectedTab?.GraphViewModel.Paste(_clipboard);
    }

    private void Cut()
    {
        Copy();
        DeleteSelected();
    }

    private void DeleteSelected()
    {
        SelectedTab?.GraphViewModel.DeleteSelectedNode();
    }

    private void EditSelectedNodePort()
    {
        SelectedTab?.GraphViewModel.SelectedNodes.First().EditArgumentPortsCommand.Execute(null);
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private sealed record SavedState(
        int SelectedTabIndex,
        GraphControlMode CurrentMode,
        List<SavedTabState> Tabs);

    private sealed record SavedTabState(
        int GraphIndex,
        string Title,
        double Zoom,
        double PanX,
        double PanY,
        Guid[] SelectedNodeIds);

    private sealed record ProjectState(NodeGraph[] Graphs, IEditorInfo?[] EditorInfos);
}