using System.ComponentModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AvalonDock;
using AvalonDock.Layout;
using Node.Editor.View;
using Node.Editor.ViewModel;
using Node.Graph;
using Node.Graph.Events;
using Node.Graph.Port;
using Node.Graph.Snapshot;
using Node.Localize;
using Node.Nodes.Effect.DynamicLoaded;
using Node.Nodes.Func;
using Node.Nodes.Generator.Brush;
using Node.Utility;
using Node.ValueTypes;
using YukkuriMovieMaker.Commons;
using PortDefinition = Node.Graph.Port.PortDefinition;

namespace Node;

public partial class OpenNodeEditorButton : IPropertyEditorControl2
{
    private Window? _boundWindow;
    private EventHandler<CommittedEventArgs>? _committedHandler;
    private IEditorInfo? _editorInfo;
    private EventHandler? _graphUpdatedHandler;
    private ItemProperty[]? _itemProperties;
    private NodeEditorViewModel? _lastResolvedViewModel;
    private EventHandler? _layoutIsActiveChangedHandler;
    private EventHandler? _layoutIsSelectedChangedHandler;
    private KeyBinding[]? _nodeBindings;
    private NodeGraph? _subscribedGraph;
    private LayoutAnchorable? _subscribedLayout;
    private NodeEffect? _subscribedNodeEffect;
    private bool _suppressSelectionChanged;

    private NodeEffect? _selectionEffect;
    private GraphLibraryViewModel? _selectionLibrary;

    public OpenNodeEditorButton()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // YMM4 can assign ItemProperties before this control is attached to its
        // owning Window. Retry session resolution once the visual-tree owner is
        // available, otherwise the graph selector remains permanently empty.
        BindProjectSession();
        SyncComboBox();
    }

    private void BindProjectSession()
    {
        if (_selectionEffect == null) return;

        if (ProjectSessionResolver.TryGetProjectSession(
                Window.GetWindow(this), out var projectSession, out var mainViewModel))
        {
            _selectionEffect.SetProjectSession(projectSession, mainViewModel);
        }
        else
        {
            Debug.WriteLine("[OpenNodeEditorButton] The owning YMM4 project session could not be resolved yet.");
        }
    }

    public ItemProperty[]? ItemProperties
    {
        get => _itemProperties;
        set
        {
            var nextEffect = value is { Length: > 0 } ? value[0].Item as NodeEffect : null;
            if (!ReferenceEquals(_selectionEffect, nextEffect)) ReleaseSubscriptions();
            GraphLibraryViewModel.CurrentChanged -= OnLibraryAvailable;
            if (_selectionEffect != null) ((INotifyPropertyChanged)_selectionEffect).PropertyChanged -= OnSelectionEffectChanged;
            if (_selectionLibrary != null) _selectionLibrary.Entries.CollectionChanged -= OnLibraryEntriesChanged;
            _itemProperties = value;
            _selectionEffect = nextEffect;
            _selectionLibrary = null;

            if (_selectionEffect != null)
            {
                ((INotifyPropertyChanged)_selectionEffect).PropertyChanged += OnSelectionEffectChanged;
                GraphLibraryViewModel.CurrentChanged += OnLibraryAvailable;

                BindProjectSession();
            }
            SyncComboBox();
        }
    }

    public event EventHandler? BeginEdit;
    public event EventHandler? EndEdit;

    public void SetEditorInfo(IEditorInfo? info)
    {
        _editorInfo = info;

        if (_lastResolvedViewModel == null) return;
        if (ItemProperties is not { Length: > 0 } || ItemProperties[0].Item is not NodeEffect pluginItem) return;
        if (pluginItem.InternalGraph is not { } graph) return;

        _lastResolvedViewModel.UpdateEditorInfo(graph, info);
    }

    public void ReleaseSubscriptions()
    {
        if (_subscribedGraph != null && _committedHandler != null)
            _subscribedGraph.Committed -= _committedHandler;
        if (_subscribedNodeEffect != null && _graphUpdatedHandler != null)
            _subscribedNodeEffect.GraphUpdated -= _graphUpdatedHandler;
        ReleaseShortcutBindings();

        _committedHandler = null;
        _graphUpdatedHandler = null;
        _subscribedGraph = null;
        _subscribedNodeEffect = null;
        _lastResolvedViewModel = null;
    }

    private void ReleaseShortcutBindings()
    {
        if (_subscribedLayout != null && _layoutIsActiveChangedHandler != null)
            _subscribedLayout.IsActiveChanged -= _layoutIsActiveChangedHandler;
        if (_subscribedLayout != null && _layoutIsSelectedChangedHandler != null)
            _subscribedLayout.IsSelectedChanged -= _layoutIsSelectedChangedHandler;

        if (_boundWindow != null && _nodeBindings != null)
            foreach (var kb in _nodeBindings)
                _boundWindow.InputBindings.Remove(kb);

        _subscribedLayout = null;
        _layoutIsActiveChangedHandler = null;
        _layoutIsSelectedChangedHandler = null;
        _nodeBindings = null;
        _boundWindow = null;
    }

    private void OnLibraryAvailable(object? sender, EventArgs e) => Dispatcher.BeginInvoke(SyncComboBox);

    private void OnSelectionEffectChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(NodeEffect.GraphId) or null or "")
            Dispatcher.BeginInvoke(SyncComboBox);
    }

    private void OnLibraryEntriesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Dispatcher.BeginInvoke(SyncComboBox);
    }

    private void SyncComboBox()
    {
        _suppressSelectionChanged = true;
        try
        {
            var library = _selectionEffect?.GetProjectLibrary();
            if (!ReferenceEquals(library, _selectionLibrary))
            {
                if (_selectionLibrary != null) _selectionLibrary.Entries.CollectionChanged -= OnLibraryEntriesChanged;
                _selectionLibrary = _selectionEffect == null ? null : library;
                if (_selectionLibrary != null) _selectionLibrary.Entries.CollectionChanged += OnLibraryEntriesChanged;
            }
            GraphComboBox.ItemsSource = _selectionLibrary?.Entries;

            if (ItemProperties is not { Length: > 0 } || ItemProperties[0].Item is not NodeEffect pluginItem)
            {
                GraphComboBox.SelectedValue = null;
                return;
            }

            GraphComboBox.SelectedValue = pluginItem.GraphId;

            library?.Subscribe(pluginItem.GraphId, pluginItem);
            if (pluginItem.InternalGraph is { } graph && library != null &&
                library.TryGetEntry(pluginItem.GraphId, out var entry))
                _lastResolvedViewModel?.UpdateGraphIdentity(graph, entry.Name, pluginItem.GraphId, library);
        }
        finally
        {
            _suppressSelectionChanged = false;
        }
    }

    private void GraphComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionChanged) return;
        if (ItemProperties is not { Length: > 0 } || ItemProperties[0].Item is not NodeEffect pluginItem) return;
        if (GraphComboBox.SelectedValue is not Guid newGraphId) return;
        if (newGraphId == pluginItem.GraphId) return;

        BeginEdit?.Invoke(this, EventArgs.Empty);
        try
        {
            pluginItem.SwitchGraph(newGraphId);
        }
        catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
        {
            Debug.WriteLine($"[OpenNodeEditorButton] Failed to switch graph: {ex}");
        }
        finally
        {
            EndEdit?.Invoke(this, EventArgs.Empty);
            SyncComboBox();
        }
    }

    private void NewButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ItemProperties is not { Length: > 0 } || ItemProperties[0].Item is not NodeEffect pluginItem) return;
            var library = pluginItem.GetProjectLibrary();
            if (library is null) return;

            var parentWindow = Window.GetWindow(this);
            if (parentWindow is null) return;

            if (!GraphNameInputWindow.TryGetName(parentWindow, TextUi.NewGraphNamePrompt,
                    $"Graph {library.Entries.Count + 1}", out var name))
                return;

            var entry = library.CreateNew(name);

            BeginEdit?.Invoke(this, EventArgs.Empty);
            try
            {
                pluginItem.SwitchGraph(entry.Id);
            }
            finally
            {
                EndEdit?.Invoke(this, EventArgs.Empty);
            }

            SyncComboBox();
        }
        catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
        {
            Debug.WriteLine($"[OpenNodeEditorButton] Failed to create new graph: {ex}");
        }
    }

    private void RenameButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ItemProperties is not { Length: > 0 } || ItemProperties[0].Item is not NodeEffect pluginItem) return;
            var library = pluginItem.GetProjectLibrary();
            if (library is null || !library.TryGetEntry(pluginItem.GraphId, out var entry)) return;

            var parentWindow = Window.GetWindow(this);
            if (parentWindow is null) return;

            if (!GraphNameInputWindow.TryGetName(parentWindow, TextUi.RenameGraphNamePrompt, entry.Name,
                    out var name))
                return;

            library.Rename(pluginItem.GraphId, name);
        }
        catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
        {
            Debug.WriteLine($"[OpenNodeEditorButton] Failed to rename graph: {ex}");
        }
    }

    private void CloneButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ItemProperties is not { Length: > 0 } || ItemProperties[0].Item is not NodeEffect pluginItem) return;
            var library = pluginItem.GetProjectLibrary();
            if (library is null) return;

            var parentWindow = Window.GetWindow(this);
            if (parentWindow is null) return;

            var currentName =
                library.TryGetEntry(pluginItem.GraphId, out var currentEntry) ? currentEntry.Name : "Graph";

            if (!GraphNameInputWindow.TryGetName(parentWindow, TextUi.CloneGraphNamePrompt, $"{currentName} Copy",
                    out var name))
                return;

            var cloned = library.Clone(pluginItem.GraphId, name, pluginItem.Graph);

            BeginEdit?.Invoke(this, EventArgs.Empty);
            try
            {
                pluginItem.SwitchGraph(cloned.Id);
            }
            finally
            {
                EndEdit?.Invoke(this, EventArgs.Empty);
            }

            SyncComboBox();
        }
        catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
        {
            Debug.WriteLine($"[OpenNodeEditorButton] Failed to clone graph: {ex}");
        }
    }

    private void ManageButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ItemProperties is not { Length: > 0 } || ItemProperties[0].Item is not NodeEffect pluginItem || pluginItem.GetProjectLibrary() is null) return;

            var library = pluginItem.GetProjectLibrary();
            if (library == null) return;

            var parentWindow = Window.GetWindow(this);
            var window = new GraphLibraryManageWindow(library) { Owner = parentWindow };
            window.ShowDialog();
        }
        catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
        {
            Debug.WriteLine($"[OpenNodeEditorButton] Failed to open manage window: {ex}");
        }
    }

    private static void EnsureInternalGraph(NodeEffect pluginItem, Window? ownerWindow)
    {
        if (ProjectSessionResolver.TryGetProjectSession(
                ownerWindow, out var projectSession, out var mainViewModel))
            pluginItem.SetProjectSession(projectSession, mainViewModel);

        pluginItem.EnsureCoordinatorSynchronized();
        if (pluginItem.InternalGraph is not null) return;

        lock (pluginItem.ProcessorInitializationLock)
        {
            if (pluginItem.InternalGraph is not null) return;

            if (pluginItem.Graph.Nodes.Count > 0)
            {
                pluginItem.InternalGraph = Serializer.Restore(pluginItem.Graph);
            }
            else
            {
                var graph = new NodeGraph();

                var inputNode = new ArgumentsNode(
                    new PortDefinition("InputImage", typeof(ImageWrapper)),
                    new PortDefinition("FrameIndex", typeof(int))
                )
                {
                    Id = Guid.NewGuid()
                };

                var outputNode = new ReturnNode(
                    new PortDefinition("OutputImage", typeof(ImageWrapper))
                )
                {
                    Id = Guid.NewGuid()
                };

                graph.AddNode(inputNode);
                graph.AddNode(outputNode);
                graph.SetVisualState(inputNode.Id, 100, 100);
                graph.SetVisualState(outputNode.Id, 500, 100);
                graph.Connect(inputNode.Id, "InputImage", outputNode.Id, "OutputImage");

                pluginItem.InternalGraph = graph;
                pluginItem.Graph = Serializer.Create(graph);
            }

            pluginItem.InvokeGraphUpdated();
        }
    }

    private void EditButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            EditButton_Click_Core();
        }
        catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
        {
            Debug.WriteLine($"[OpenNodeEditorButton] Failed to open node editor: {ex}");
        }
    }

    private void EditButton_Click_Core()
    {
        if (ItemProperties is null) throw new InvalidOperationException(TextUi.ItemPropertiesNotSet);

        var pluginItem = (NodeEffect)ItemProperties[0].Item;

        var parentWindow = Window.GetWindow(this)!;
        var mainViewModel = parentWindow.DataContext!;

        var toolAreaViewModels =
            mainViewModel.GetType().GetProperty("AnchorableAreaViewModels")!.GetValue(mainViewModel) as
                System.Collections.IEnumerable;
        var toolAreaViewModel =
            toolAreaViewModels
                ?.Cast<object>()
                .FirstOrDefault(x => (string)x.GetType().GetProperty("Title")?.GetValue(x)! == TextUi.Node);

        var layoutService = mainViewModel.GetType().GetProperty("LayoutService")!.GetValue(mainViewModel);
        var dockingManager = layoutService?.GetType().GetProperty("Manager")!.GetValue(layoutService) as DockingManager;
        var layout = dockingManager!.Layout.Descendents().OfType<LayoutAnchorable>().FirstOrDefault(anchorable =>
        {
            var id = toolAreaViewModel?.GetType().GetProperty("Id")!.GetValue(toolAreaViewModel) as string;
            return anchorable.ContentId == id;
        });

        toolAreaViewModel?.GetType().GetProperty("IsVisible")?.SetValue(toolAreaViewModel, true);
        toolAreaViewModel?.GetType().GetProperty("IsSelected")?.SetValue(toolAreaViewModel, true);
        toolAreaViewModel?.GetType().GetProperty("IsActive")?.SetValue(toolAreaViewModel, true);
        var vm =
            toolAreaViewModel?.GetType().GetProperty("ViewModel")?.GetValue(toolAreaViewModel) as NodeEditorViewModel;

        _lastResolvedViewModel = vm;

        EnsureInternalGraph(pluginItem, parentWindow);
        if (pluginItem.InternalGraph is null)
            throw new InvalidOperationException("グラフの解決に失敗しました。");

        var title = pluginItem.GetProjectLibrary() is { } library &&
                    library.TryGetEntry(pluginItem.GraphId, out var entry)
            ? entry.Name
            : "Main";

        vm?.OpenGraph(
            pluginItem.InternalGraph!, title, _editorInfo, pluginItem.GraphId,
            pluginItem.GetProjectLibrary());

        if (vm != null)
        {
            var dynamicTypes = EffectNodeFactory.Create();
            vm.AddDynamicNodeTypes(dynamicTypes);
            var dynamicBrushTypes = DynamicBrushNodeFactory.Create();
            vm.AddDynamicNodeTypes(dynamicBrushTypes);
        }

        if (_subscribedGraph != null && _committedHandler != null)
            _subscribedGraph.Committed -= _committedHandler;
        if (_subscribedNodeEffect != null && _graphUpdatedHandler != null)
            _subscribedNodeEffect.GraphUpdated -= _graphUpdatedHandler;

        _committedHandler = async void (sender, _) =>
        {
            try
            {
                if (pluginItem.IsApplyingExternalUpdate ||
                    sender is not NodeGraph graph ||
                    !ReferenceEquals(pluginItem.InternalGraph, graph))
                    return;
                var stamp = pluginItem.CaptureGraphStamp();
                BeginEdit?.Invoke(this, EventArgs.Empty);
                try
                {
                    var snapshot = await Serializer.CreateAsync(graph);
                    if (ReferenceEquals(_subscribedNodeEffect, pluginItem))
                        pluginItem.TryCommitSnapshot(graph, stamp, snapshot);
                }
                finally
                {
                    EndEdit?.Invoke(this, EventArgs.Empty);
                }
            }
            catch (Exception exception)
            {
                Debug.WriteLine(exception.Message);
            }
        };

        var previousGraph = pluginItem.InternalGraph;
        _graphUpdatedHandler = (_, _) =>
        {
            try
            {
                var newGraph = pluginItem.InternalGraph;
                if (newGraph == null!) return;

                if (_committedHandler != null)
                {
                    newGraph.Committed -= _committedHandler;
                    newGraph.Committed += _committedHandler;
                }

                _subscribedGraph = newGraph;

                if (!ReferenceEquals(previousGraph, newGraph))
                {
                    if (previousGraph != null)
                    {
                        if (_committedHandler != null) previousGraph.Committed -= _committedHandler;
                        vm?.CloseGraphTab(previousGraph);
                    }
                    previousGraph = newGraph;
                }

                var newTitle = pluginItem.GetProjectLibrary() is { } lib &&
                               lib.TryGetEntry(pluginItem.GraphId, out var newEntry)
                    ? newEntry.Name
                    : "Main";

                vm?.RefreshGraph(
                    newGraph, newTitle, _editorInfo, pluginItem.GraphId,
                    pluginItem.GetProjectLibrary());

                SyncComboBox();
            }
            catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
            {
                Debug.WriteLine($"[OpenNodeEditorButton] GraphUpdated handler failed: {ex}");
            }
        };

        pluginItem.InternalGraph!.Committed += _committedHandler;
        pluginItem.GraphUpdated += _graphUpdatedHandler;
        _subscribedGraph = pluginItem.InternalGraph;
        _subscribedNodeEffect = pluginItem;

        if (vm is null) return;
        if (layout is null) return;

        // 既存のショートカット登録・ハンドラを解除してから積み直す。
        ReleaseShortcutBindings();

        var nodeBindings = new[]
        {
            new KeyBinding(vm.ZoomUpCommand, Key.Add, ModifierKeys.Control),
            new KeyBinding(vm.ZoomUpCommand, Key.OemPlus, ModifierKeys.Control),
            new KeyBinding(vm.ZoomDownCommand, Key.Subtract, ModifierKeys.Control),
            new KeyBinding(vm.ZoomDownCommand, Key.OemMinus, ModifierKeys.Control),
            new KeyBinding(vm.ResetZoomCommand, Key.D0, ModifierKeys.Control),
            new KeyBinding(vm.DeleteSelectedCommand, Key.Delete, ModifierKeys.None),
            new KeyBinding(vm.DeleteSelectedCommand, Key.Back, ModifierKeys.None),
            new KeyBinding(vm.CopyCommand, Key.C, ModifierKeys.Control),
            new KeyBinding(vm.CutCommand, Key.X, ModifierKeys.Control),
            new KeyBinding(vm.PasteCommand, Key.V, ModifierKeys.Control)
        };

        _nodeBindings = nodeBindings;
        _boundWindow = parentWindow;
        _subscribedLayout = layout;

        _layoutIsSelectedChangedHandler = (_, _) =>
        {
            try
            {
                if (!layout.IsSelected)
                    toolAreaViewModel?.GetType().GetProperty("ViewModel")?.SetValue(toolAreaViewModel, vm);
                else
                    vm.RefreshAllOpenGraphs();
            }
            catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
            {
                Debug.WriteLine($"[OpenNodeEditorButton] IsSelectedChanged handler failed: {ex}");
            }
        };
        layout.IsSelectedChanged += _layoutIsSelectedChangedHandler;

        _layoutIsActiveChangedHandler = (_, _) =>
        {
            try
            {
                if (layout.IsActive)
                {
                    foreach (var kb in nodeBindings)
                        parentWindow.InputBindings.Add(kb);
                    // フォーカスを取り戻したタイミングでも同様に再同期しておく。
                    vm.RefreshAllOpenGraphs();
                }
                else
                {
                    foreach (var kb in nodeBindings)
                        parentWindow.InputBindings.Remove(kb);
                }
            }
            catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
            {
                Debug.WriteLine($"[OpenNodeEditorButton] IsActiveChanged handler failed: {ex}");
            }
        };
        layout.IsActiveChanged += _layoutIsActiveChangedHandler;

        if (layout.IsActive)
        {
            foreach (var kb in nodeBindings)
                parentWindow.InputBindings.Add(kb);

            vm.RefreshAllOpenGraphs();
        }
    }
}