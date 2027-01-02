using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Node.Editor.View;
using Node.Editor.ViewModel;

internal static class GraphNodePanelRegression
{
    public const int TestCount = 24;

    public static int Run()
    {
        var failures = 0;
        RunCase("graph viewport virtualizes distant node controls", TestViewportCulling, ref failures);
        RunCase("focused node remains realized after viewport movement", TestFocusedNodePinning, ref failures);
        RunCase("connection crossing viewport realizes both endpoint nodes", TestCrossingConnection, ref failures);
        RunCase("reverse-direction curve overshoot realizes offscreen endpoints", TestReverseConnectionCurve, ref failures);
        RunCase("port structure changes refresh estimated node bounds", TestPortStructureInvalidation, ref failures);
        RunCase("mouse-captured node remains realized after viewport movement", TestCapturedNodePinning, ref failures);
        RunCase("z-order changes preserve existing item containers", TestZOrderRetainsContainer, ref failures);
        RunCase("large preview content updates the indexed node bounds", TestPreviewBoundsInvalidation, ref failures);
        RunCase("connection bounds follow endpoint movement", TestConnectionIndexTracksNodeMovement, ref failures);
        RunCase("new connections invalidate the route spatial index", TestConnectionCollectionInvalidation, ref failures);
        RunCase("adding a node preserves active control capture", TestNodeAdditionPreservesCapture, ref failures);
        RunCase("unrealized nodes expose nonzero layout dimensions", TestUnrealizedNodeDimensions, ref failures);
        RunCase("offscreen connections are excluded from both render layers", TestVisibleConnectionCulling, ref failures);
        RunCase("small pan and zoom changes do not trigger layout passes", TestCameraChangesUseRenderTransform, ref failures);
        RunCase("long connections use a coarse spatial index instead of overflow scans", TestLongConnectionUsesCoarseIndex, ref failures);
        RunCase("camera idle performs one deferred culling refresh", TestCameraIdleRefresh, ref failures);
        RunCase("visible edges retain the graph's canonical order", TestVisibleConnectionOrder, ref failures);
        RunCase("many permanent edges share one retained drawing visual", TestConnectionRendererBatching, ref failures);
        RunCase("viewport indexing does not materialize offscreen node port collections", TestLazyNodeViewData, ref failures);
        RunCase("cached long-range edge endpoints do not realize remote node views", TestCachedEndpointVirtualization, ref failures);
        RunCase("virtualized nodes release view collections without panel rehydration", TestViewDataRelease, ref failures);
        RunCase("long-range connection endpoints are realized in bounded frame batches", TestEndpointRealizationIsBudgeted, ref failures);
        RunCase("nonvisual connection endpoints are not retried indefinitely", TestUnrealizableEndpointIsNotRetried, ref failures);
        RunCase("visible edge updates compare only the visible connection set", TestVisibleEdgeSetComparison, ref failures);
        return failures;
    }

    private static void RunCase(string name, Action test, ref int failures)
    {
        try
        {
            test();
            Console.WriteLine($"PASS {name}");
        }
        catch (Exception ex)
        {
            failures++;
            Console.Error.WriteLine($"FAIL {name}: {ex}");
        }
    }

    private static void TestViewportCulling()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var visible = CreateNode(30, 40);
        var distant = CreateNode(6000, 6000);
        graph.Nodes.Add(visible);
        graph.Nodes.Add(distant);

        using var fixture = new Fixture(graph);
        Check(fixture.ContainerFor(visible) != null, "visible node was not realized");
        Check(fixture.ContainerFor(distant) == null, "distant node was realized unnecessarily");
        Check(fixture.Panel.RealizedItemCount == 1, "unexpected realized node count");

        graph.PanX = -6000;
        graph.PanY = -6000;
        Pump();
        Check(fixture.ContainerFor(visible) == null, "previous viewport node stayed realized");
        Check(fixture.ContainerFor(distant) != null, "panned-to node was not realized");
    }

    private static void TestFocusedNodePinning()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var active = CreateNode(20, 20);
        var destination = CreateNode(6000, 6000);
        graph.Nodes.Add(active);
        graph.Nodes.Add(destination);

        using var fixture = new Fixture(graph);
        var border = Find<Border>(fixture.ContainerFor(active) ?? throw new InvalidOperationException("active node container missing"));
        Check(Keyboard.Focus(border) != null, "node did not accept keyboard focus");

        graph.PanX = -6000;
        graph.PanY = -6000;
        Pump();

        Check(fixture.ContainerFor(active) != null, "focused node was virtualized");
        Check(fixture.ContainerFor(destination) != null, "destination node was not realized");
    }

    private static void TestCrossingConnection()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var left = CreateNode(-200000, 50);
        var right = CreateNode(200000, 50);
        var unrelated = CreateNode(9000, 9000);
        graph.Nodes.Add(left);
        graph.Nodes.Add(right);
        graph.Nodes.Add(unrelated);
        graph.Connections.Add(new ConnectionViewModel { FromNodeId = left.Id, ToNodeId = right.Id });

        using var fixture = new Fixture(graph);
        Check(fixture.ContainerFor(left) != null, "offscreen source node was not realized for crossing edge");
        Check(fixture.ContainerFor(right) != null, "offscreen target node was not realized for crossing edge");
        Check(fixture.ContainerFor(unrelated) == null, "unrelated node was realized");
    }

    private static void TestReverseConnectionCurve()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var source = CreateNode(1500, 50);
        var target = CreateNode(700, 50);
        graph.Nodes.Add(source);
        graph.Nodes.Add(target);
        graph.Connections.Add(new ConnectionViewModel { FromNodeId = source.Id, ToNodeId = target.Id });

        using var fixture = new Fixture(graph);
        Check(fixture.ContainerFor(source) != null, "reverse edge source was not realized for its overshooting curve");
        Check(fixture.ContainerFor(target) != null, "reverse edge target was not realized for its overshooting curve");
    }

    private static void TestPortStructureInvalidation()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var node = CreateNode(30, -460);
        graph.Nodes.Add(node);

        using var fixture = new Fixture(graph);
        Check(fixture.ContainerFor(node) == null, "node should initially be outside the overscan region");
        for (var i = 0; i < 6; i++)
            node.InputPorts.Add(new object());
        Pump();
        Check(fixture.ContainerFor(node) != null, "port-count change did not expand the indexed node bounds");
    }

    private static void TestCapturedNodePinning()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var active = CreateNode(20, 20);
        var destination = CreateNode(6000, 6000);
        graph.Nodes.Add(active);
        graph.Nodes.Add(destination);

        using var fixture = new Fixture(graph);
        var border = Find<Border>(fixture.ContainerFor(active) ?? throw new InvalidOperationException("active node container missing"));
        Check(border.CaptureMouse(), "node did not accept mouse capture");
        active.ZOrder = 100;
        Pump();
        Check(ReferenceEquals(Mouse.Captured, border), "z-order update interrupted mouse capture");

        graph.PanX = -6000;
        graph.PanY = -6000;
        Pump();

        Check(ReferenceEquals(Mouse.Captured, border), "viewport virtualization stole mouse capture");
        Check(fixture.ContainerFor(active) != null, "captured node was virtualized");
        Check(fixture.ContainerFor(destination) != null, "destination node was not realized");
    }

    private static void TestCameraChangesUseRenderTransform()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        graph.Nodes.Add(CreateNode(20, 20));

        using var fixture = new Fixture(graph);
        var initialMeasureCount = fixture.Panel.ViewportMeasurePassCount;

        graph.PanX = -8;
        graph.PanY = -4;
        graph.Zoom = 1.05;
        Pump();

        Check(fixture.Panel.ViewportMeasurePassCount == initialMeasureCount,
            "a small camera change caused a graph layout pass");

        graph.PanX = -2000;
        graph.PanY = -2000;
        Pump();

        Check(fixture.Panel.ViewportMeasurePassCount > initialMeasureCount,
            "crossing the realization boundary did not refresh virtualized items");
    }

    private static void TestCameraIdleRefresh()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        graph.Nodes.Add(CreateNode(20, 20));

        using var fixture = new Fixture(graph);
        var initialMeasureCount = fixture.Panel.ViewportMeasurePassCount;
        graph.Zoom = 1.5;
        Pump(60);
        Check(fixture.Panel.ViewportMeasurePassCount == initialMeasureCount,
            "zoom-in did not stay on the render-transform path during interaction");

        Pump(240);
        Check(fixture.Panel.ViewportMeasurePassCount == initialMeasureCount + 1,
            "camera idle did not schedule exactly one culling refresh");
    }

    private static void TestLongConnectionUsesCoarseIndex()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var source = CreateNode(-200000, -200000);
        var target = CreateNode(200000, 200000);
        graph.Nodes.Add(source);
        graph.Nodes.Add(target);
        graph.Connections.Add(new ConnectionViewModel
        {
            FromNodeId = source.Id,
            ToNodeId = target.Id
        });

        using var fixture = new Fixture(graph);
        Check(fixture.Panel.MaxConnectionIndexLevel > 0,
            "long route was not moved to a coarser spatial-index level");
        Check(fixture.ContainerFor(source) != null && fixture.ContainerFor(target) != null,
            "long connection crossing the viewport did not realize both endpoints");
    }

    private static void TestVisibleEdgeSetComparison()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var source = CreateNode(20, 20);
        var target = CreateNode(280, 20);
        graph.Nodes.Add(source);
        graph.Nodes.Add(target);
        var visible = new ConnectionViewModel
        {
            FromNodeId = source.Id,
            ToNodeId = target.Id,
            FromPortName = "out",
            ToPortName = "in"
        };
        graph.Connections.Add(visible);

        using var fixture = new Fixture(graph);
        Pump();
        Check(graph.VisibleConnections.Count == 1 && ReferenceEquals(graph.VisibleConnections[0], visible),
            "initial visible edge was not synchronized");

        var measureCount = fixture.Panel.ViewportMeasurePassCount;
        graph.PanX = -2;
        Pump(50);
        Check(fixture.Panel.ViewportMeasurePassCount >= measureCount,
            "viewport measure counter became inconsistent");
        Check(graph.VisibleConnections.Count == 1 && ReferenceEquals(graph.VisibleConnections[0], visible),
            "unchanged visible edge membership/order was not preserved");
    }

    private static void TestUnrealizableEndpointIsNotRetried()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var source = CreateNode(-200000, 50);
        var target = CreateNode(200000, 50);
        graph.Nodes.Add(source);
        graph.Nodes.Add(target);
        graph.Connections.Add(new ConnectionViewModel
        {
            FromNodeId = source.Id,
            ToNodeId = target.Id,
            FromPortName = "out",
            ToPortName = "in",
            FromEndpoint = new PortEndpointState(),
            ToEndpoint = new PortEndpointState()
        });

        using var fixture = new Fixture(graph);
        Pump(600);
        Check(fixture.Panel.PendingEndpointRealizationCount == 0,
            "nonvisual endpoints remained in the progressive realization queue");
        var measureCount = fixture.Panel.ViewportMeasurePassCount;
        Pump(240);
        Check(fixture.Panel.ViewportMeasurePassCount == measureCount,
            "nonvisual endpoints kept forcing viewport layout passes");
    }

    private static void TestEndpointRealizationIsBudgeted()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        for (var i = 0; i < 48; i++)
        {
            var source = CreateNode(-200000, 24 + i * 2);
            var target = CreateNode(200000, 24 + i * 2);
            graph.Nodes.Add(source);
            graph.Nodes.Add(target);
            graph.Connections.Add(new ConnectionViewModel
            {
                FromNodeId = source.Id,
                ToNodeId = target.Id,
                FromPortName = "out",
                ToPortName = "in",
                FromEndpoint = new PortEndpointState(),
                ToEndpoint = new PortEndpointState()
            });
        }

        using var fixture = new Fixture(graph);
        Check(fixture.Panel.LastEndpointRealizationBatchSize <= 2,
            "endpoint hydration exceeded its per-frame realization budget");
        Check(fixture.Panel.PendingEndpointRealizationCount > 0,
            "all remote endpoints were realized synchronously instead of being queued");
        Check(fixture.Panel.RealizedItemCount < graph.Nodes.Count,
            "the initial measure realized every remote endpoint node");
    }

    private static void TestViewDataRelease()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var node = CreateNode(20, 20);
        graph.Nodes.Add(node);

        using var fixture = new Fixture(graph);
        Check(fixture.ContainerFor(node) != null, "visible node was not realized");
        Check(!node.ThrowOnPortAccess, "node view data was not initially materialized");

        node.DeactivateView();
        Pump();
        Check(node.ThrowOnPortAccess, "node view data was not released on virtualization");
        Check(fixture.ContainerFor(node) != null, "releasing view data unexpectedly removed the node container");

        node.ActivateView();
        Pump();
        Check(!node.ThrowOnPortAccess, "node view data was not materialized again");
    }

    private static void TestCachedEndpointVirtualization()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var source = CreateNode(-200000, 50);
        var target = CreateNode(200000, 50);
        graph.Nodes.Add(source);
        graph.Nodes.Add(target);

        var sourcePort = new PortEndpointState();
        sourcePort.SetPosition(new Point(-199780, 80));
        var targetPort = new PortEndpointState();
        targetPort.SetPosition(new Point(200000, 80));
        var edge = new ConnectionViewModel
        {
            FromNodeId = source.Id,
            ToNodeId = target.Id,
            FromPortName = "out",
            ToPortName = "in",
            FromEndpoint = sourcePort,
            ToEndpoint = targetPort
        };
        graph.Connections.Add(edge);

        using var fixture = new Fixture(graph);
        Pump();

        Check(graph.VisibleConnections.Contains(edge), "long-range crossing edge was not retained");
        Check(fixture.ContainerFor(source) == null && fixture.ContainerFor(target) == null,
            "nodes with cached port coordinates were realized only to redraw their connection");
    }

    private static void TestLazyNodeViewData()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var visible = CreateNode(20, 20);
        var offscreen = CreateNode(8000, 8000);
        visible.ThrowOnPortAccess = true;
        offscreen.ThrowOnPortAccess = true;
        graph.Nodes.Add(visible);
        graph.Nodes.Add(offscreen);

        using var fixture = new Fixture(graph);

        Check(fixture.ContainerFor(visible) != null, "visible node was not realized");
        Check(fixture.ContainerFor(offscreen) == null, "offscreen node was realized");
        Check(visible.ThrowOnPortAccess && offscreen.ThrowOnPortAccess,
            "viewport indexing eagerly accessed port collections");
        Check(fixture.Panel.RealizedItemCount == 1, "unexpected realized node count");
    }

    private static void TestConnectionRendererBatching()
    {
        var layer = new GraphConnectionLayer();
        var connections = Enumerable.Range(0, 1000)
            .Select(_ => new ConnectionViewModel())
            .ToArray();

        layer.Connections = connections;
        Check(VisualTreeHelper.GetChildrenCount(layer) == 1,
            "the edge renderer created more than one retained visual for 1000 connections");
    }

    private static void TestVisibleConnectionOrder()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var firstSource = CreateNode(700, 80);
        var firstTarget = CreateNode(500, 80);
        var secondSource = CreateNode(-400, 80);
        var secondTarget = CreateNode(-600, 80);
        graph.Nodes.Add(firstSource);
        graph.Nodes.Add(firstTarget);
        graph.Nodes.Add(secondSource);
        graph.Nodes.Add(secondTarget);

        var first = new ConnectionViewModel { FromNodeId = firstSource.Id, ToNodeId = firstTarget.Id };
        var second = new ConnectionViewModel { FromNodeId = secondSource.Id, ToNodeId = secondTarget.Id };
        graph.Connections.Add(first);
        graph.Connections.Add(second);

        using var fixture = new Fixture(graph);
        Pump();

        Check(graph.VisibleConnections.Count == 2, "both intersecting connections were not made visible");
        Check(ReferenceEquals(graph.VisibleConnections[0], first) &&
              ReferenceEquals(graph.VisibleConnections[1], second),
            "spatial-index traversal changed the graph's connection order");
    }

    private static void TestVisibleConnectionCulling()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var visibleSource = CreateNode(1500, 50);
        var visibleTarget = CreateNode(700, 50);
        var hiddenSource = CreateNode(20000, 50);
        var hiddenTarget = CreateNode(21000, 50);
        graph.Nodes.Add(visibleSource);
        graph.Nodes.Add(visibleTarget);
        graph.Nodes.Add(hiddenSource);
        graph.Nodes.Add(hiddenTarget);
        var visible = new ConnectionViewModel
        {
            FromNodeId = visibleSource.Id, ToNodeId = visibleTarget.Id, HasProblem = true
        };
        var hidden = new ConnectionViewModel
        {
            FromNodeId = hiddenSource.Id, ToNodeId = hiddenTarget.Id
        };
        graph.Connections.Add(visible);
        graph.Connections.Add(hidden);

        using var fixture = new Fixture(graph);
        Pump();

        Check(graph.VisibleConnections.Count == 1 && ReferenceEquals(graph.VisibleConnections[0], visible),
            "offscreen edge was passed to the retained connection renderer");
        Check(graph.VisibleProblemConnections.Count == 1 &&
              ReferenceEquals(graph.VisibleProblemConnections[0], visible),
            "offscreen edges were passed to the problem-edge tooltip layer");
    }

    private static void TestUnrealizedNodeDimensions()
    {
        var node = new NodeViewModel { X = 6000, Y = 6000 };
        Check(node.Width > 0, "unrealized node width was zero");
        Check(node.Height > 0, "unrealized node height was zero");
        node.InputPorts.Add(new object());
        Check(node.Height >= 120, "unrealized node height did not account for its ports");
    }

    private static void TestNodeAdditionPreservesCapture()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var active = CreateNode(20, 20);
        graph.Nodes.Add(active);

        using var fixture = new Fixture(graph);
        var border = Find<Border>(fixture.ContainerFor(active)
            ?? throw new InvalidOperationException("active node container missing"));
        Check(border.CaptureMouse(), "node did not accept mouse capture");

        graph.Nodes.Add(CreateNode(6000, 6000));
        Pump();

        Check(ReferenceEquals(Mouse.Captured, border), "adding a graph node interrupted existing mouse capture");
        Check(ReferenceEquals(fixture.ContainerFor(active), VisualTreeHelper.GetParent(border)),
            "adding a graph node replaced the existing visual subtree");
    }

    private static void TestPreviewBoundsInvalidation()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var node = CreateNode(40, -1000);
        graph.Nodes.Add(node);

        using var fixture = new Fixture(graph);
        Check(fixture.ContainerFor(node) == null, "node should initially be above the viewport");

        node.HasPreview = true;
        node.PreviewText = new string('x', 3000);
        Pump();

        Check(fixture.ContainerFor(node) != null, "expanded preview bounds did not realize the node");
    }

    private static void TestZOrderRetainsContainer()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var first = CreateNode(20, 20);
        var second = CreateNode(280, 20);
        var third = CreateNode(20, 240);
        graph.Nodes.Add(first);
        graph.Nodes.Add(second);
        graph.Nodes.Add(third);

        using var fixture = new Fixture(graph);
        var originalContainer = fixture.ContainerFor(first);
        Check(originalContainer != null, "first node container was not realized");

        first.ZOrder = 10;
        Pump();

        Check(ReferenceEquals(originalContainer, fixture.ContainerFor(first)),
            "changing z-order replaced the existing node container");
        Check(fixture.ContainerFor(first) != null, "z-ordered node disappeared from the panel");
        Check(Panel.GetZIndex((UIElement)originalContainer!) == 10,
            "node z-order was not applied to its existing container");
    }

    private static void TestConnectionIndexTracksNodeMovement()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var source = CreateNode(1500, 50);
        var target = CreateNode(700, 50);
        graph.Nodes.Add(source);
        graph.Nodes.Add(target);
        graph.Connections.Add(new ConnectionViewModel { FromNodeId = source.Id, ToNodeId = target.Id });

        using var fixture = new Fixture(graph);
        Check(fixture.ContainerFor(source) != null && fixture.ContainerFor(target) != null,
            "reverse edge endpoints were not initially realized");

        source.X = 5000;
        target.X = 2500;
        Pump();

        Check(fixture.ContainerFor(source) == null && fixture.ContainerFor(target) == null,
            "moving both endpoints did not remove the now-offscreen edge's node realizations");
    }

    private static void TestConnectionCollectionInvalidation()
    {
        var graph = new GraphViewModel { Width = 420, Height = 320, Zoom = 1 };
        var source = CreateNode(1500, 50);
        var target = CreateNode(700, 50);
        graph.Nodes.Add(source);
        graph.Nodes.Add(target);

        using var fixture = new Fixture(graph);
        Check(fixture.ContainerFor(source) == null && fixture.ContainerFor(target) == null,
            "unconnected endpoints should remain virtualized");

        graph.Connections.Add(new ConnectionViewModel { FromNodeId = source.Id, ToNodeId = target.Id });
        Pump();

        Check(fixture.ContainerFor(source) != null && fixture.ContainerFor(target) != null,
            "adding a crossing connection did not invalidate the route index");
    }

    private static NodeViewModel CreateNode(double x, double y)
    {
        return new NodeViewModel { X = x, Y = y, Width = 220, Height = 120 };
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static T Find<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T match)
            return match;

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            if (Find<T>(VisualTreeHelper.GetChild(root, i)) is { } child)
                return child;

        throw new InvalidOperationException($"Could not find {typeof(T).Name}");
    }

    private static void Pump(int durationMs = 50)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(durationMs) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private sealed class Fixture : IDisposable
    {
        private readonly Window _window;
        private readonly ItemsControl _items;
        public GraphNodePanel Panel { get; }

        public Fixture(GraphViewModel graph)
        {
            var factory = new FrameworkElementFactory(typeof(Border));
            factory.SetValue(FrameworkElement.WidthProperty, 220d);
            factory.SetValue(FrameworkElement.HeightProperty, 120d);
            factory.SetValue(FrameworkElement.FocusableProperty, true);

            var items = new ItemsControl
            {
                DataContext = graph,
                ItemsSource = graph.Nodes,
                ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(GraphNodePanel))),
                ItemTemplate = new DataTemplate { VisualTree = factory }
            };
            _items = items;
            _window = new Window
            {
                Content = items,
                Width = graph.Width,
                Height = graph.Height,
                Left = 40,
                Top = 40,
                ShowInTaskbar = false
            };
            _window.Show();
            _window.Activate();
            Pump();

            Panel = Find<GraphNodePanel>(_items);
            Pump();
        }

        public DependencyObject? ContainerFor(NodeViewModel node) =>
            _items.ItemContainerGenerator.ContainerFromItem(node) as DependencyObject;

        public void Dispose()
        {
            Mouse.Capture(null);
            Keyboard.ClearFocus();
            _window.Close();
            Pump();
        }
    }
}
