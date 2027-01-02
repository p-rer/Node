using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Node.Coordinator;
using Node.Editor.ViewModel;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Graph.Events;
using Node.Graph.Port;
using Node.Graph.Snapshot;
using Node.Nodes.Effect.Transform;
using Node.Nodes.Func;
using Node.Nodes.Shader;
using Node.ValueTypes;
using Expression = Node.ValueTypes.Expression;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        _ = new Application();

        var passed = 0;

        void Check(string name, Action test)
        {
            GraphLibraryViewModel.ResetSharedState();
            test();
            Console.WriteLine($"PASS {name}");
            passed++;
        }

        void Equal<T>(T expected, T actual)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception($"Expected {expected}; actual {actual}");
        }

        Check("shader expression trees compile to Direct2D DXBC", () =>
        {
            var u = Expression.Variable("u");
            var v = Expression.Variable("v");
            var red = Expression.Rational(1, 2) +
                      Expression.Rational(1, 2) * Expression.Sin(
                          Expression.Rational(14) * u + Expression.Rational(4) * v);
            var green = Expression.Rational(1, 2) +
                        Expression.Rational(1, 2) * Expression.Cos(
                            Expression.Rational(5) * u - Expression.Rational(17) * v);
            var blue = Expression.Rational(1, 2) +
                       Expression.Rational(1, 2) * Expression.Sin(
                           Expression.Rational(22) * (u - v) +
                           Expression.Rational(2) * Expression.Sin(
                               Expression.Rational(9) * u + Expression.Rational(6) * v));

            if (!ShaderHlslCompiler.TryCompile(
                    [red, green, blue, Expression.Rational(1)],
                    out var bytecode,
                    out var shaderConstants,
                    out var error))
                throw new Exception($"GPU shader compilation failed: {error}");

            if (shaderConstants.Length == 0)
                throw new Exception("Expression constants were not emitted as GPU uniforms.");

            var repeated = Expression.Rational(7) * u + Expression.Rational(7) * v;
            if (!ShaderHlslCompiler.TryCompile(
                    [repeated, repeated, repeated, Expression.Rational(1)],
                    out _,
                    out var repeatedConstants,
                    out error))
                throw new Exception($"Repeated-constant shader compilation failed: {error}");
            if (repeatedConstants.Length != 2 ||
                repeatedConstants[0] != 7f ||
                repeatedConstants[1] != 1f)
                throw new Exception("Repeated scalar literals were not deduplicated into shared uniforms.");

            var alternateRed = Expression.Rational(1, 2) +
                               Expression.Rational(1, 2) * Expression.Sin(
                                   Expression.Rational(15) * u + Expression.Rational(4) * v);
            if (!ShaderHlslCompiler.TryCompile(
                    [alternateRed, green, blue, Expression.Rational(1)],
                    out var alternateBytecode,
                    out var alternateConstants,
                    out error))
                throw new Exception($"GPU shader recompilation failed: {error}");

            if (!bytecode.SequenceEqual(alternateBytecode))
                throw new Exception("Changing only expression constants generated a new GPU shader variant.");
            if (shaderConstants.SequenceEqual(alternateConstants))
                throw new Exception("Changing an expression constant did not update its GPU uniform value.");

            if (bytecode.Length < 4 ||
                bytecode[0] != (byte)'D' ||
                bytecode[1] != (byte)'X' ||
                bytecode[2] != (byte)'B' ||
                bytecode[3] != (byte)'C')
                throw new Exception("The HLSL compiler did not return DXBC bytecode.");

            // Uniform constants are packed four per Vector4 effect property.
            // This must exceed the previous 256-scalar limit without growing the
            // Direct2D property count one-for-one with the number of literals.
            Expression manyUniforms = Expression.Variable("uniform-0", 0.125);
            const int uniformCount = 300;
            for (var i = 1; i < uniformCount; i++)
            {
                manyUniforms = Expression.Restore(
                    ExpressionKind.Add,
                    0,
                    null,
                    manyUniforms,
                    Expression.Variable($"uniform-{i}", i + 0.125),
                    0,
                    false,
                    null,
                    null);
            }

            if (!ShaderHlslCompiler.TryCompile(
                    [manyUniforms, Expression.Rational(0), Expression.Rational(0), Expression.Rational(1)],
                    out var manyUniformBytecode,
                    out var manyUniformValues,
                    out error))
                throw new Exception($"Shader with more than 256 uniforms failed GPU compilation: {error}");
            if (manyUniformValues.Length != uniformCount ||
                manyUniformBytecode.Length < 4 ||
                !manyUniformBytecode.AsSpan(0, 4).SequenceEqual("DXBC"u8))
                throw new Exception("Packed shader uniforms were not compiled and retained correctly.");

            // Build a compact DAG whose naïve recursive string expansion is exponential.
            // The shader source should contain one temporary per shared object, not one
            // copy per path through the expression graph.
            var sharedDag = Expression.Sin(u + v);
            for (var i = 0; i < 20; i++)
                sharedDag = Expression.Restore(
                    ExpressionKind.Multiply,
                    0,
                    null,
                    sharedDag,
                    sharedDag,
                    0,
                    false,
                    null,
                    null);

            if (!ShaderHlslCompiler.TryCompile(
                    [sharedDag, Expression.Rational(0), Expression.Rational(0), Expression.Rational(1)],
                    out var sharedDagBytecode,
                    out _,
                    out error))
                throw new Exception($"Shared expression DAG failed GPU compilation: {error}");
            if (sharedDagBytecode.Length < 4 ||
                sharedDagBytecode[0] != (byte)'D' ||
                sharedDagBytecode[1] != (byte)'X' ||
                sharedDagBytecode[2] != (byte)'B' ||
                sharedDagBytecode[3] != (byte)'C')
                throw new Exception("The shared expression DAG did not produce DXBC bytecode.");

            if (ShaderExpressionCompiler.TryMeasureEvaluationComplexity(
                    sharedDag,
                    65536,
                    256,
                    out _,
                    out _))
                throw new Exception("The CPU fallback complexity estimator did not detect the expanded DAG workload.");

            if (!ShaderExpressionCompiler.TryMeasureEvaluationComplexity(
                    repeated,
                    65536,
                    256,
                    out var repeatedNodeCount,
                    out var repeatedDepth) ||
                repeatedNodeCount == 0 ||
                repeatedDepth == 0)
                throw new Exception("The CPU fallback complexity estimator rejected a small supported expression.");

            var oversizedTree = u;
            for (var i = 0; i < 4096; i++)
                oversizedTree = Expression.Restore(
                    ExpressionKind.Multiply,
                    0,
                    null,
                    oversizedTree,
                    v,
                    0,
                    false,
                    null,
                    null);
            if (!ShaderHlslCompiler.TryCompile(
                    [oversizedTree, Expression.Rational(0), Expression.Rational(0), Expression.Rational(1)],
                    out var largeShaderBytecode,
                    out _,
                    out error))
                throw new Exception($"A shader with more than 4,096 expression nodes failed GPU compilation: {error}");
            if (largeShaderBytecode.Length < 4 ||
                !largeShaderBytecode.AsSpan(0, 4).SequenceEqual("DXBC"u8))
                throw new Exception("A shader larger than the previous node limit did not produce DXBC.");
        });
        Check("unsupported shader expressions remain eligible for CPU fallback", () =>
        {
            var expression = Expression.Apply(
                "FloatCurve",
                Expression.Variable("u"),
                Expression.Rational(1),
                Expression.Rational(0.5m),
                Expression.Rational(0.5m),
                Expression.Rational(0));
            if (ShaderHlslCompiler.TryCompile(
                    [expression, Expression.Rational(0), Expression.Rational(0), Expression.Rational(1)],
                    out _,
                    out _,
                    out _))
                throw new Exception("An unsupported expression was incorrectly accepted by the GPU compiler.");
        });

        Check("node evaluation notifications schedule one dispatcher refresh per node", () =>
        {
            var graph = new NodeGraph();
            var node = new SnapshotInputTestNode { Id = Guid.NewGuid() };
            graph.AddNode(node);
            using var graphViewModel = new GraphViewModel(graph, new NodeEditorViewModel());

            var dispatcher = Application.Current.Dispatcher;
            var postedRefreshes = 0;
            EventHandler<DispatcherHookEventArgs> onOperationPosted = (_, args) =>
            {
                if (args.Operation.Priority == DispatcherPriority.Background)
                    postedRefreshes++;
            };

            dispatcher.Hooks.OperationPosted += onOperationPosted;
            try
            {
                for (var i = 0; i < 32; i++)
                    node.ForceInvalidate();
            }
            finally
            {
                dispatcher.Hooks.OperationPosted -= onOperationPosted;
            }

            Equal(1, postedRefreshes);

            var frame = new DispatcherFrame();
            dispatcher.BeginInvoke(
                DispatcherPriority.ApplicationIdle,
                new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        });

        Check("snapshot restoration reuses unchanged nodes and reconnects only changed endpoints", () =>
        {
            GraphSnapshot CopySnapshot(
                GraphSnapshot source,
                Func<NodeSnapshot, NodeSnapshot> copyNode)
            {
                return new GraphSnapshot
                {
                    Nodes = source.Nodes.Select(copyNode).ToList(),
                    Connections = source.Connections.ToList(),
                    EffectTypeNames = new Dictionary<string, string>(source.EffectTypeNames),
                    BrushTypeNames = new Dictionary<string, string>(source.BrushTypeNames)
                };
            }

            NodeSnapshot CopyNodeSnapshot(
                NodeSnapshot node,
                double? x = null,
                double? y = null,
                Dictionary<string, PortDefinitionSnapshot>? portDefinitions = null)
            {
                return new NodeSnapshot
                {
                    Id = node.Id,
                    TypeName = node.TypeName,
                    InputsValues = new Dictionary<string, object?>(node.InputsValues),
                    SubGraphs = new Dictionary<string, GraphSnapshot>(node.SubGraphs),
                    PortDefinitions = portDefinitions ??
                                     new Dictionary<string, PortDefinitionSnapshot>(node.PortDefinitions),
                    CustomData = new Dictionary<string, object?>(node.CustomData),
                    X = x ?? node.X,
                    Y = y ?? node.Y
                };
            }

            var graph = new NodeGraph();
            var definitions = new[] { new PortDefinition("Value", typeof(float), DefaultValue: 3f) };
            var arguments = new ArgumentsNode(definitions) { Id = Guid.NewGuid() };
            var returns = new ReturnNode(definitions) { Id = Guid.NewGuid() };
            graph.AddNode(arguments);
            graph.AddNode(returns);
            Equal(true, graph.Connect(arguments.Id, "Value", returns.Id, "Value"));

            var initial = Serializer.Create(graph);
            var positionOnly = CopySnapshot(initial, node => CopyNodeSnapshot(
                node,
                x: node.Id == arguments.Id ? node.X + 24 : null,
                y: node.Id == arguments.Id ? node.Y + 12 : null));

            var positionRestore = Serializer.Restore(positionOnly, graph, initial);
            graph.UpdateGraph(positionRestore);

            if (!ReferenceEquals(graph.GetNode(arguments.Id), arguments) ||
                !ReferenceEquals(graph.GetNode(returns.Id), returns))
                throw new Exception("A position-only snapshot recreated an unchanged NodeLogic instance.");
            Equal(24d, graph.GetVisualState(arguments.Id)!.X);
            Equal(12d, graph.GetVisualState(arguments.Id)!.Y);
            Equal(1, graph.Connections.Count);
            Equal(true, returns.Inputs["Value"].IsConnected);

            var originalDefinition = positionOnly.Nodes.Single(node => node.Id == arguments.Id)
                .PortDefinitions["Value"];
            var changedDefinitions = new Dictionary<string, PortDefinitionSnapshot>(
                positionOnly.Nodes.Single(node => node.Id == arguments.Id).PortDefinitions)
            {
                ["Value"] = new PortDefinitionSnapshot
                {
                    Name = originalDefinition.Name,
                    TypeName = originalDefinition.TypeName,
                    Label = originalDefinition.Label + " changed",
                    Description = originalDefinition.Description,
                    DefaultValue = originalDefinition.DefaultValue,
                    IsCustom = originalDefinition.IsCustom,
                    Settings = originalDefinition.Settings,
                    Context = originalDefinition.Context
                }
            };
            var changedNodeSnapshot = CopySnapshot(positionOnly, node =>
                node.Id == arguments.Id
                    ? CopyNodeSnapshot(node, portDefinitions: changedDefinitions)
                    : CopyNodeSnapshot(node));

            var changedRestore = Serializer.Restore(changedNodeSnapshot, graph, positionOnly);
            graph.UpdateGraph(changedRestore);

            var restoredArguments = graph.GetNode(arguments.Id)!;
            if (ReferenceEquals(restoredArguments, arguments))
                throw new Exception("A node with changed port definitions was incorrectly reused.");
            if (!ReferenceEquals(graph.GetNode(returns.Id), returns))
                throw new Exception("An unchanged downstream node was unnecessarily recreated.");
            if (!ReferenceEquals(arguments.OwnerGraph, null))
                throw new Exception("A replaced NodeLogic retained its old OwnerGraph.");
            if (!ReferenceEquals(restoredArguments.OwnerGraph, graph) ||
                !ReferenceEquals(returns.OwnerGraph, graph))
                throw new Exception("Restored or reused nodes have an incorrect OwnerGraph.");
            Equal(1, graph.Connections.Count);
            Equal(true, returns.Inputs["Value"].IsConnected);

            var withoutDynamicOutput = CopySnapshot(changedNodeSnapshot, node =>
                node.Id == arguments.Id
                    ? CopyNodeSnapshot(node, portDefinitions: new Dictionary<string, PortDefinitionSnapshot>())
                    : CopyNodeSnapshot(node));
            var withoutConnection = new GraphSnapshot
            {
                Nodes = withoutDynamicOutput.Nodes,
                Connections = [],
                EffectTypeNames = withoutDynamicOutput.EffectTypeNames,
                BrushTypeNames = withoutDynamicOutput.BrushTypeNames
            };
            graph.UpdateGraph(Serializer.Restore(withoutConnection, graph, changedNodeSnapshot));
            var argumentsWithoutPort = graph.GetNode(arguments.Id)!;
            if (ReferenceEquals(argumentsWithoutPort, restoredArguments) ||
                argumentsWithoutPort.Outputs.ContainsKey("Value"))
                throw new Exception("Removing a dynamic output definition did not replace the node port set.");
            Equal(0, graph.Connections.Count);
            Equal(false, returns.Inputs["Value"].IsConnected);
            if (!ReferenceEquals(graph.GetNode(returns.Id), returns))
                throw new Exception("Removing a connected dynamic port unnecessarily replaced its destination node.");
        });

        Check("graph view synchronization preserves unchanged node and connection view models", () =>
        {
            GraphSnapshot CopySnapshot(
                GraphSnapshot source,
                Func<NodeSnapshot, NodeSnapshot> copyNode)
            {
                return new GraphSnapshot
                {
                    Nodes = source.Nodes.Select(copyNode).ToList(),
                    Connections = source.Connections.ToList(),
                    EffectTypeNames = new Dictionary<string, string>(source.EffectTypeNames),
                    BrushTypeNames = new Dictionary<string, string>(source.BrushTypeNames)
                };
            }

            NodeSnapshot CopyNodeSnapshot(
                NodeSnapshot node,
                double? x = null,
                double? y = null,
                Dictionary<string, PortDefinitionSnapshot>? portDefinitions = null)
            {
                return new NodeSnapshot
                {
                    Id = node.Id,
                    TypeName = node.TypeName,
                    InputsValues = new Dictionary<string, object?>(node.InputsValues),
                    SubGraphs = new Dictionary<string, GraphSnapshot>(node.SubGraphs),
                    PortDefinitions = portDefinitions ??
                                     new Dictionary<string, PortDefinitionSnapshot>(node.PortDefinitions),
                    CustomData = new Dictionary<string, object?>(node.CustomData),
                    X = x ?? node.X,
                    Y = y ?? node.Y
                };
            }

            void DrainDispatcher()
            {
                var frame = new DispatcherFrame();
                Application.Current.Dispatcher.BeginInvoke(
                    DispatcherPriority.ApplicationIdle,
                    new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
            }

            var graph = new NodeGraph();
            var definitions = new[] { new PortDefinition("Value", typeof(float), DefaultValue: 3f) };
            var arguments = new ArgumentsNode(definitions) { Id = Guid.NewGuid() };
            var returns = new ReturnNode(definitions) { Id = Guid.NewGuid() };
            graph.AddNode(arguments);
            graph.AddNode(returns);
            Equal(true, graph.Connect(arguments.Id, "Value", returns.Id, "Value"));

            var editor = new NodeEditorViewModel();
            using var graphViewModel = new GraphViewModel(graph, editor);
            var argumentViewModel = graphViewModel.Nodes.Single(node => node.Id == arguments.Id);
            var returnViewModel = graphViewModel.Nodes.Single(node => node.Id == returns.Id);
            var connectionViewModel = graphViewModel.Connections.Single();

            var initial = Serializer.Create(graph);
            var positionOnly = CopySnapshot(initial, node => CopyNodeSnapshot(
                node,
                x: node.Id == arguments.Id ? 18 : null,
                y: node.Id == arguments.Id ? 36 : null));
            graph.UpdateGraph(Serializer.Restore(positionOnly, graph, initial));
            editor.OnGraphUpdated();
            DrainDispatcher();

            if (!ReferenceEquals(graphViewModel.Nodes.Single(node => node.Id == arguments.Id), argumentViewModel) ||
                !ReferenceEquals(graphViewModel.Nodes.Single(node => node.Id == returns.Id), returnViewModel))
                throw new Exception("A position-only restore recreated an unchanged NodeViewModel.");
            if (!ReferenceEquals(graphViewModel.Connections.Single(), connectionViewModel))
                throw new Exception("A position-only restore recreated an unchanged ConnectionViewModel.");
            Equal(18d, argumentViewModel.X);
            Equal(36d, argumentViewModel.Y);

            var originalDefinition = positionOnly.Nodes.Single(node => node.Id == arguments.Id)
                .PortDefinitions["Value"];
            var changedDefinitions = new Dictionary<string, PortDefinitionSnapshot>(
                positionOnly.Nodes.Single(node => node.Id == arguments.Id).PortDefinitions)
            {
                ["Value"] = new PortDefinitionSnapshot
                {
                    Name = originalDefinition.Name,
                    TypeName = originalDefinition.TypeName,
                    Label = originalDefinition.Label + " updated",
                    Description = originalDefinition.Description,
                    DefaultValue = originalDefinition.DefaultValue,
                    IsCustom = originalDefinition.IsCustom,
                    Settings = originalDefinition.Settings,
                    Context = originalDefinition.Context
                }
            };
            var changed = CopySnapshot(positionOnly, node =>
                node.Id == arguments.Id
                    ? CopyNodeSnapshot(node, portDefinitions: changedDefinitions)
                    : CopyNodeSnapshot(node));

            graph.UpdateGraph(Serializer.Restore(changed, graph, positionOnly));
            editor.OnGraphUpdated();
            DrainDispatcher();

            var updatedArgumentViewModel = graphViewModel.Nodes.Single(node => node.Id == arguments.Id);
            var updatedReturnViewModel = graphViewModel.Nodes.Single(node => node.Id == returns.Id);
            var updatedConnectionViewModel = graphViewModel.Connections.Single();
            if (ReferenceEquals(updatedArgumentViewModel, argumentViewModel))
                throw new Exception("A changed node retained its old NodeViewModel.");
            if (!ReferenceEquals(updatedReturnViewModel, returnViewModel))
                throw new Exception("An unchanged downstream node lost its NodeViewModel.");
            if (ReferenceEquals(updatedConnectionViewModel, connectionViewModel))
                throw new Exception("A connection with replaced endpoint ports retained its old ConnectionViewModel.");
        });

        Check("snapshot restoration reconnects a reused input to a different source", () =>
        {
            var graph = new NodeGraph();
            var definitions = new[] { new PortDefinition("Value", typeof(float), DefaultValue: 0f) };
            var firstSource = new ArgumentsNode(definitions) { Id = Guid.NewGuid() };
            var secondSource = new ArgumentsNode(definitions) { Id = Guid.NewGuid() };
            var returns = new ReturnNode(definitions) { Id = Guid.NewGuid() };
            graph.AddNode(firstSource);
            graph.AddNode(secondSource);
            graph.AddNode(returns);
            Equal(true, graph.Connect(firstSource.Id, "Value", returns.Id, "Value"));

            firstSource.InjectArgument("Value", 11f);
            secondSource.InjectArgument("Value", 22f);
            var initialValue = returns.Inputs["Value"].GetValue().GetAwaiter().GetResult();
            Equal(11f, (float)initialValue!);

            var previous = Serializer.Create(graph);
            var changed = new GraphSnapshot
            {
                Nodes = previous.Nodes.ToList(),
                Connections =
                [
                    new ConnectionSnapshot
                    {
                        FromId = secondSource.Id,
                        FromPort = "Value",
                        ToId = returns.Id,
                        ToPort = "Value"
                    }
                ],
                EffectTypeNames = new Dictionary<string, string>(previous.EffectTypeNames),
                BrushTypeNames = new Dictionary<string, string>(previous.BrushTypeNames)
            };

            graph.UpdateGraph(Serializer.Restore(changed, graph, previous));

            if (!ReferenceEquals(graph.GetNode(firstSource.Id), firstSource) ||
                !ReferenceEquals(graph.GetNode(secondSource.Id), secondSource) ||
                !ReferenceEquals(graph.GetNode(returns.Id), returns))
                throw new Exception("Changing a connection unnecessarily recreated one of its endpoint nodes.");
            Equal(1, graph.Connections.Count);
            Equal(secondSource.Id, graph.Connections[0].FromId);
            var restoredValue = returns.Inputs["Value"].GetValue().GetAwaiter().GetResult();
            Equal(22f, (float)restoredValue!);
        });

        Check("snapshot restoration adds and removes nodes without replacing retained nodes", () =>
        {
            var graph = new NodeGraph();
            var definitions = new[] { new PortDefinition("Value", typeof(float), DefaultValue: 0f) };
            var removedSource = new ArgumentsNode(definitions) { Id = Guid.NewGuid() };
            var returns = new ReturnNode(definitions) { Id = Guid.NewGuid() };
            graph.AddNode(removedSource);
            graph.AddNode(returns);
            Equal(true, graph.Connect(removedSource.Id, "Value", returns.Id, "Value"));
            var previous = Serializer.Create(graph);

            var addedSource = new ArgumentsNode(definitions) { Id = Guid.NewGuid() };
            var addedSourceGraph = new NodeGraph();
            addedSourceGraph.AddNode(addedSource);
            var addedSourceSnapshot = Serializer.Create(addedSourceGraph).Nodes.Single();
            var retainedReturnSnapshot = previous.Nodes.Single(node => node.Id == returns.Id);
            var changed = new GraphSnapshot
            {
                Nodes = [retainedReturnSnapshot, addedSourceSnapshot],
                Connections =
                [
                    new ConnectionSnapshot
                    {
                        FromId = addedSource.Id,
                        FromPort = "Value",
                        ToId = returns.Id,
                        ToPort = "Value"
                    }
                ],
                EffectTypeNames = new Dictionary<string, string>(previous.EffectTypeNames),
                BrushTypeNames = new Dictionary<string, string>(previous.BrushTypeNames)
            };

            graph.UpdateGraph(Serializer.Restore(changed, graph, previous));
            var restoredSource = graph.GetNode(addedSource.Id) as ArgumentsNode
                                 ?? throw new Exception("The added node was not restored.");
            if (graph.GetNode(removedSource.Id) is not null)
                throw new Exception("The removed node remained in the graph.");
            if (!ReferenceEquals(graph.GetNode(returns.Id), returns))
                throw new Exception("The retained node was unnecessarily recreated.");
            if (!ReferenceEquals(removedSource.OwnerGraph, null))
                throw new Exception("The removed node retained its old OwnerGraph.");
            if (!ReferenceEquals(restoredSource.OwnerGraph, graph))
                throw new Exception("The added node was not assigned to the live graph.");
            Equal(1, graph.Connections.Count);
            Equal(addedSource.Id, graph.Connections[0].FromId);
            restoredSource.InjectArgument("Value", 37f);
            var restoredValue = returns.Inputs["Value"].GetValue().GetAwaiter().GetResult();
            Equal(37f, (float)restoredValue!);
        });

        Check("snapshot restoration recreates nodes whose unconnected input values changed", () =>
        {
            var graph = new NodeGraph();
            var node = new SnapshotInputTestNode { Id = Guid.NewGuid() };
            graph.AddNode(node);
            graph.SetInputValue(node.Id, "Input", 2f);

            var previous = Serializer.Create(graph);
            var changed = new GraphSnapshot
            {
                Nodes = previous.Nodes.Select(snapshot => new NodeSnapshot
                {
                    Id = snapshot.Id,
                    TypeName = snapshot.TypeName,
                    InputsValues = new Dictionary<string, object?>(snapshot.InputsValues)
                    {
                        ["Input"] = 5f
                    },
                    SubGraphs = new Dictionary<string, GraphSnapshot>(snapshot.SubGraphs),
                    PortDefinitions = new Dictionary<string, PortDefinitionSnapshot>(snapshot.PortDefinitions),
                    CustomData = new Dictionary<string, object?>(snapshot.CustomData),
                    X = snapshot.X,
                    Y = snapshot.Y
                }).ToList(),
                Connections = previous.Connections.ToList(),
                EffectTypeNames = new Dictionary<string, string>(previous.EffectTypeNames),
                BrushTypeNames = new Dictionary<string, string>(previous.BrushTypeNames)
            };

            var restored = Serializer.Restore(changed, graph, previous);
            graph.UpdateGraph(restored);
            var restoredNode = graph.GetNode(node.Id)!;
            if (ReferenceEquals(restoredNode, node))
                throw new Exception("A node with a changed local input value was incorrectly reused.");
            Equal(5f, (float)restoredNode.Inputs["Input"].LocalValue!);
            if (!ReferenceEquals(node.OwnerGraph, null))
                throw new Exception("The replaced input node retained its old graph owner.");
        });

        Check("argument node outputs survive graph invalidation and preserve every port value", () =>
        {
            var graph = new NodeGraph();
            var definitions = new[]
            {
                new PortDefinition("Number", typeof(float), DefaultValue: 1f),
                new PortDefinition("Boolean", typeof(bool), DefaultValue: false),
                new PortDefinition("Color", typeof(System.Windows.Media.Color), DefaultValue: System.Windows.Media.Colors.White),
                new PortDefinition("Text", typeof(string), DefaultValue: "default")
            };
            var arguments = new ArgumentsNode(definitions) { Id = Guid.NewGuid() };
            var returns = new ReturnNode(definitions.Select(d =>
                new PortDefinition(d.Name, d.ValueType)).ToArray()) { Id = Guid.NewGuid() };
            graph.AddNode(arguments);
            graph.AddNode(returns);

            foreach (var definition in definitions)
                Equal(true, graph.Connect(arguments.Id, definition.Name, returns.Id, definition.Name));

            var defaults = returns.ExtractReturns().GetAwaiter().GetResult();
            Equal(1f, (float)defaults["Number"]!);
            Equal(false, (bool)defaults["Boolean"]!);
            Equal(System.Windows.Media.Colors.White, (System.Windows.Media.Color)defaults["Color"]!);
            Equal("default", (string)defaults["Text"]!);

            var injectedColor = System.Windows.Media.Colors.CornflowerBlue;
            var executor = new Executor(graph, arguments, returns);
            var results = executor.ExecuteAsync(new Dictionary<string, object?>
            {
                ["Number"] = 12.5f,
                ["Boolean"] = true,
                ["Color"] = injectedColor,
                ["Text"] = "injected"
            }).GetAwaiter().GetResult();
            Equal(12.5f, (float)results["Number"]!);
            Equal(true, (bool)results["Boolean"]!);
            Equal(injectedColor, (System.Windows.Media.Color)results["Color"]!);
            Equal("injected", (string)results["Text"]!);

            arguments.InjectArgument("Text", "updated");
            graph.InvalidateAll();
            results = returns.ExtractReturns().GetAwaiter().GetResult();
            Equal(12.5f, (float)results["Number"]!);
            Equal(true, (bool)results["Boolean"]!);
            Equal(injectedColor, (System.Windows.Media.Color)results["Color"]!);
            Equal("updated", (string)results["Text"]!);
        });
        Check("switch discards delayed update from old graph", () =>
        {
            var a = Guid.NewGuid();
            var b = Guid.NewGuid();
            var state = new SharedGraphUpdateState<string>(a);
            state.Queue(a, "A1");
            state.Reset(b);
            Equal(null, state.TakePending(b));
            Equal(false, state.Queue(a, "A2"));
            Equal(true, state.Queue(b, "B1"));
            Equal("B1", state.TakePending(b));
        });
        Check("newest received snapshot wins and is consumed once", () =>
        {
            var id = Guid.NewGuid();
            var state = new SharedGraphUpdateState<string>(id);
            state.Queue(id, "old");
            state.Queue(id, "new");
            Equal("new", state.TakePending(id));
            Equal(null, state.TakePending(id));
        });
        Check("switch rejects a suspended asynchronous save", () =>
        {
            var state = new SharedGraphUpdateState<string>(Guid.NewGuid());
            var stamp = state.BeginSave();
            state.Reset(Guid.NewGuid());
            Equal(false, state.IsCurrent(stamp));
        });
        Check("external update rejects a suspended save on the same graph", () =>
        {
            var id = Guid.NewGuid();
            var state = new SharedGraphUpdateState<string>(id);
            var stamp = state.BeginSave();
            state.Queue(id, "remote");
            Equal(false, state.IsCurrent(stamp));
        });
        Check("out of order local saves retain the latest request", () =>
        {
            var state = new SharedGraphUpdateState<string>(Guid.NewGuid());
            var older = state.BeginSave();
            var newer = state.BeginSave();
            Equal(false, state.IsCurrent(older));
            Equal(true, state.IsCurrent(newer));
        });
        Check("same graph reset also rejects a save (Undo / reload)", () =>
        {
            var id = Guid.NewGuid();
            var state = new SharedGraphUpdateState<string>(id);
            var stamp = state.BeginSave();
            state.Reset(id);
            Equal(false, state.IsCurrent(stamp));
        });
        Check("pending remote update blocks saves of the old live graph", () =>
        {
            var id = Guid.NewGuid();
            var state = new SharedGraphUpdateState<string>(id);
            state.Queue(id, "remote");
            var stamp = state.BeginSave();
            Equal(false, state.IsCurrent(stamp));
            Equal("remote", state.TakePending(id));
            Equal(true, state.IsCurrent(state.BeginSave()));
        });
        Check("image outputs with multiple consumers require a shared Direct2D boundary", () =>
        {
            var graph = new NodeGraph();
            var source = new TranslateNode { Id = Guid.NewGuid() };
            var firstConsumer = new TranslateNode { Id = Guid.NewGuid() };
            var secondConsumer = new TranslateNode { Id = Guid.NewGuid() };

            graph.AddNode(source);
            graph.AddNode(firstConsumer);
            graph.AddNode(secondConsumer);

            var output = source.Outputs["Output"];
            Equal(false, output.RequiresSharedImageBuffer);

            Equal(true, graph.Connect(source.Id, "Output", firstConsumer.Id, "Input"));
            Equal(false, output.RequiresSharedImageBuffer);

            Equal(true, graph.Connect(source.Id, "Output", secondConsumer.Id, "Input"));
            Equal(true, output.RequiresSharedImageBuffer);

            graph.Disconnect(source.Id, "Output", secondConsumer.Id, "Input");
            Equal(false, output.RequiresSharedImageBuffer);
        });

        Check("node evaluation duration excludes upstream evaluation", () =>
        {
            var graph = new NodeGraph();
            var source = new DelayedSourceNode(200) { Id = Guid.NewGuid() };
            var sink = new DelayedSinkNode(20) { Id = Guid.NewGuid() };
            graph.AddNode(source);
            graph.AddNode(sink);
            Equal(true, graph.Connect(source.Id, "Output", sink.Id, "Input"));

            _ = graph.GetOutputValue(sink.Id, "Output").GetAwaiter().GetResult();

            Equal(true, source.HasEvaluationDuration);
            Equal(true, sink.HasEvaluationDuration);
            if (source.LastEvaluationDuration < TimeSpan.FromMilliseconds(180))
                throw new Exception($"Expected source duration to include its own delay; actual {source.LastEvaluationDuration}.");
            if (sink.LastEvaluationDuration.TotalMilliseconds >= source.LastEvaluationDuration.TotalMilliseconds * 0.75)
                throw new Exception($"Expected sink duration to exclude the source evaluation; source {source.LastEvaluationDuration}, sink {sink.LastEvaluationDuration}.");
        });
        Check("parallel upstream evaluations are excluded without summing their durations", () =>
        {
            var graph = new NodeGraph();
            var first = new DelayedSourceNode(180) { Id = Guid.NewGuid() };
            var second = new DelayedSourceNode(180) { Id = Guid.NewGuid() };
            var sink = new ParallelDelayedSinkNode(20) { Id = Guid.NewGuid() };
            graph.AddNode(first);
            graph.AddNode(second);
            graph.AddNode(sink);
            Equal(true, graph.Connect(first.Id, "Output", sink.Id, "InputA"));
            Equal(true, graph.Connect(second.Id, "Output", sink.Id, "InputB"));

            _ = graph.GetOutputValue(sink.Id, "Output").GetAwaiter().GetResult();

            var longestSourceDuration = new[] { first.LastEvaluationDuration, second.LastEvaluationDuration }.Max();
            if (sink.LastEvaluationDuration.TotalMilliseconds >= longestSourceDuration.TotalMilliseconds * 0.75)
                throw new Exception($"Expected parallel source evaluations to be excluded; longest source {longestSourceDuration}, sink {sink.LastEvaluationDuration}.");
        });

        Check("return extraction does not reacquire the graph lock after async upstream evaluation", () =>
        {
            var graph = new NodeGraph();
            var source = new DelayedSourceNode(80) { Id = Guid.NewGuid() };
            var preview = new PreviewNode { Id = Guid.NewGuid() };
            var returns = new ReturnNode(new PortDefinition("Output", typeof(float))) { Id = Guid.NewGuid() };
            graph.AddNode(source);
            graph.AddNode(preview);
            graph.AddNode(returns);
            Equal(true, graph.Connect(source.Id, "Output", returns.Id, "Output"));
            Equal(true, graph.Connect(source.Id, "Output", preview.Id, "Value"));

            Task<Dictionary<string, object?>> extraction;
            lock (graph.GraphLock)
            {
                extraction = returns.ExtractReturns(evaluatePreviews: false);
                if (!extraction.Wait(TimeSpan.FromSeconds(5)))
                    throw new Exception("Return extraction waited on a graph lock held by the synchronous processor caller.");
            }

            Equal(1f, (float)extraction.Result["Output"]!);
            Equal(false, preview.HasPreview);
        });

        Check("runtime evaluation context disables intermediate output preview materialization", () =>
        {
            var context = new EvaluationContext(null!, default!, createOutputPreviews: false);
            Equal(false, context.CreateOutputPreviews);
            var editorContext = new EvaluationContext(null!, default!);
            Equal(true, editorContext.CreateOutputPreviews);
        });

        Check("concurrent output readers share one evaluation and cannot observe a partial cached result", () =>
        {
            var source = new CountingDelayedSourceNode(180) { Id = Guid.NewGuid() };
            var first = source.Outputs["Output"].GetValue();
            if (!source.OutputPublished.Wait(TimeSpan.FromSeconds(2)))
                throw new Exception("The source did not publish its output before the evaluation delay.");

            // SetOutput has already populated the port cache, but Calculate is
            // deliberately still running. A cached read must wait for its gate.
            var cachedRead = source.Outputs["Output"].GetValue();
            if (cachedRead.Wait(TimeSpan.FromMilliseconds(30)))
                throw new Exception("A cached read returned before the owning calculation completed.");

            var remaining = Enumerable.Range(0, 7)
                .Select(_ => source.Outputs["Output"].GetValue())
                .ToArray();
            var reads = new[] { first, cachedRead }.Concat(remaining).ToArray();
            if (!Task.WaitAll(reads, TimeSpan.FromSeconds(5)))
                throw new Exception("Concurrent output reads did not complete within the timeout.");
            Equal(1, source.CalculationCount);
            foreach (var read in reads)
                Equal(1f, (float)read.Result!);
        });

        Check("synchronous input getters do not deadlock async upstream evaluation on a dispatcher context", () =>
        {
            var graph = new NodeGraph();
            var source = new DispatcherCapturingSourceNode(80) { Id = Guid.NewGuid() };
            var sink = new SynchronousInputSinkNode { Id = Guid.NewGuid() };
            graph.AddNode(source);
            graph.AddNode(sink);
            Equal(true, graph.Connect(source.Id, "Output", sink.Id, "Input"));

            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(
                new System.Windows.Threading.DispatcherSynchronizationContext(System.Windows.Threading.Dispatcher.CurrentDispatcher));
            try
            {
                var pending = sink.Outputs["Output"].GetValue();
                if (!pending.Wait(TimeSpan.FromSeconds(5)))
                    throw new Exception("A synchronous input getter blocked the dispatcher needed by an upstream async calculation.");
                Equal(1f, (float)pending.Result!);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        });

        Check("input port edits commit when standalone and only once inside an explicit edit", () =>
        {
            var graph = new NodeGraph();
            var node = new TranslateNode { Id = Guid.NewGuid() };
            graph.AddNode(node);

            var commits = 0;
            var finishingNotifications = 0;
            var nonUndoableNotifications = 0;
            graph.Committed += (_, _) => commits++;
            graph.GraphChanged += (_, args) =>
            {
                if (graph.IsFinishingEdit)
                    finishingNotifications++;
                if (args.IsNonUndoable)
                    nonUndoableNotifications++;
            };

            // Editor-created defaults are hydrated without an undo commit or a
            // persistence broadcast, while UI subscribers still receive the event.
            graph.SetInputValueWithoutCommit(node.Id, "X", 2f);
            Equal(0, commits);
            Equal(0, finishingNotifications);
            Equal(1, nonUndoableNotifications);
            Equal(2f, node.Inputs["X"].LocalValue);

            // A standalone value change owns and closes its own edit transaction.
            graph.SetInputValue(node.Id, "X", 5f);
            Equal(1, commits);
            Equal(1, finishingNotifications);
            Equal(5f, node.Inputs["X"].LocalValue);

            graph.BeginEdit();
            graph.SetInputValue(node.Id, "X", 10f);
            Equal(1, commits);
            graph.EndEdit();

            Equal(2, commits);
            Equal(2, finishingNotifications);
            Equal(10f, node.Inputs["X"].LocalValue);
        });

        Check("graph-owned dynamic container changes commit as input edits", () =>
        {
            var graph = new NodeGraph();
            var node = new DynamicContainerTestNode { Id = Guid.NewGuid() };
            graph.AddNode(node);

            var commits = 0;
            var changed = 0;
            graph.Committed += (_, _) => commits++;
            graph.GraphChanged += (_, args) =>
            {
                if (args is ValueChangedEventArgs valueChanged && valueChanged.NodeId == node.Id)
                    changed++;
            };

            node.Parameters.Amount = 4.5f;

            Equal(1, commits);
            Equal(1, changed);
            Equal(4.5f, node.Inputs["Parameters.Amount"].LocalValue);
        });

        Check("standalone visual-state edits and explicit drag edits commit once", () =>
        {
            var graph = new NodeGraph();
            var nodeId = Guid.NewGuid();
            var commits = 0;
            graph.Committed += (_, _) => commits++;

            graph.SetVisualState(nodeId, 12, 34);
            Equal(1, commits);

            graph.BeginEdit();
            graph.SetVisualState(nodeId, 56, 78);
            Equal(1, commits);
            graph.EndEdit();
            Equal(2, commits);
        });

        Check("tab rebinding follows B renames and ignores A renames", () =>
        {
            var library = new GraphLibraryViewModel();
            var a = library.CreateNew("A");
            var b = library.CreateNew("B");
            using var tab = new TabViewModel(new NodeGraph(), "A", new NodeEditorViewModel(), graphId: a.Id,
                library: library);
            tab.SetGraphIdentity(b.Id, "B", library);
            library.Rename(b.Id, "B2");
            Equal("B2", tab.Title);
            library.Rename(a.Id, "A2");
            Equal("B2", tab.Title);
        });
        Check("reused editor tab is rebound when the graph identity changes", () =>
        {
            var library = new GraphLibraryViewModel();
            var a = library.CreateNew("A");
            var b = library.CreateNew("B");
            var editorOwner = new NodeEditorViewModel();
            var editor = new NodeEditorTabCollection(editorOwner, _ => { });
            var graph = new NodeGraph();

            editor.OpenGraph(graph, "A", graphId: a.Id, library: library);
            editor.OpenGraph(graph, "B", graphId: b.Id, library: library);

            Equal(1, editor.Tabs.Count);
            library.Rename(b.Id, "B2");
            Equal("B2", editor.Tabs[0].Title);
            library.Rename(a.Id, "A2");
            Equal("B2", editor.Tabs[0].Title);
        });
        Check("shared graph opens only one tab per project-scoped identity", () =>
        {
            var library = new GraphLibraryViewModel();
            var shared = library.CreateNew("Shared");
            var other = library.CreateNew("Other");
            var editor = new NodeEditorTabCollection(new NodeEditorViewModel(), _ => { });
            var firstGraph = new NodeGraph();
            var secondGraph = new NodeGraph();

            editor.OpenGraph(firstGraph, "Shared", graphId: shared.Id, library: library);
            var sharedTab = editor.SelectedTab!;
            editor.OpenGraph(secondGraph, "Shared", graphId: shared.Id, library: library);

            Equal(1, editor.Tabs.Count);
            Equal(sharedTab, editor.SelectedTab);
            Equal(true, ReferenceEquals(firstGraph, sharedTab.Graph));

            editor.OpenGraph(secondGraph, "Other", graphId: other.Id, library: library);
            Equal(2, editor.Tabs.Count);
            library.Rename(shared.Id, "Shared renamed");
            Equal("Shared renamed", sharedTab.Title);
        });
        Check("same GraphId in another project library remains a separate tab", () =>
        {
            var firstLibrary = new GraphLibraryViewModel();
            var secondLibrary = new GraphLibraryViewModel();
            var id = Guid.NewGuid();
            firstLibrary.Entries.Add(new NamedGraphSnapshot { Id = id, Name = "First" });
            secondLibrary.Entries.Add(new NamedGraphSnapshot { Id = id, Name = "Second" });
            var editor = new NodeEditorTabCollection(new NodeEditorViewModel(), _ => { });

            editor.OpenGraph(new NodeGraph(), "First", graphId: id, library: firstLibrary);
            var firstTab = editor.SelectedTab!;
            editor.OpenGraph(new NodeGraph(), "Second", graphId: id, library: secondLibrary);

            Equal(2, editor.Tabs.Count);
            Equal("First", firstTab.Title);
            Equal("Second", editor.SelectedTab!.Title);
        });
        Check("background refresh preserves selection and does not reopen closed tabs", () =>
        {
            var editorOwner = new NodeEditorViewModel();
            var selectedTabChanges = new List<TabViewModel?>();
            var editor = new NodeEditorTabCollection(editorOwner, selectedTabChanges.Add);
            var a = new NodeGraph();
            var b = new NodeGraph();

            editor.OpenGraph(a, "A");
            var tabA = editor.SelectedTab!;
            editor.OpenGraph(b, "B");
            var tabB = editor.SelectedTab!;

            editor.RefreshGraph(a, "A2", null, null);
            Equal("A2", tabA.Title);
            Equal(tabB, editor.SelectedTab);

            editor.CloseGraphTab(a);
            editor.RefreshGraph(a, "A3", null, null);
            Equal(1, editor.Tabs.Count);
            Equal(tabB, editor.SelectedTab);
            Equal(true, tabA.GraphViewModel.IsDisposed);
            Equal(true, selectedTabChanges.Count >= 2);
        });
        Check("closing the selected tab chooses the adjacent tab and disposes its view", () =>
        {
            var editor = new NodeEditorTabCollection(new NodeEditorViewModel(), _ => { });
            var firstGraph = new NodeGraph();
            var secondGraph = new NodeGraph();
            var thirdGraph = new NodeGraph();

            editor.OpenGraph(firstGraph, "First");
            var first = editor.SelectedTab!;
            editor.OpenGraph(secondGraph, "Second");
            var second = editor.SelectedTab!;
            editor.OpenGraph(thirdGraph, "Third");
            var third = editor.SelectedTab!;

            editor.Select(second);
            editor.CloseGraphTab(secondGraph);
            Equal(third, editor.SelectedTab);
            Equal(true, second.GraphViewModel.IsDisposed);

            editor.CloseGraphTab(thirdGraph);
            Equal(first, editor.SelectedTab);
            editor.CloseGraphTab(firstGraph);
            Equal(null, editor.SelectedTab);
            Equal(0, editor.Tabs.Count);
        });

        Check("disposed tabs unsubscribe from rename notifications", () =>
        {
            var library = new GraphLibraryViewModel();
            var a = library.CreateNew("A");
            var tab = new TabViewModel(new NodeGraph(), "A", new NodeEditorViewModel(), graphId: a.Id,
                library: library);
            tab.Dispose();
            library.Rename(a.Id, "A2");
            Equal("A", tab.Title);
            Equal(true, tab.GraphViewModel.IsDisposed);
        });
        Check("deleted referenced entry is restored with identity, name and tab subscription", () =>
        {
            var library = new GraphLibraryViewModel();
            var a = library.CreateNew("Named A");
            using var tab = new TabViewModel(new NodeGraph(), a.Name, new NodeEditorViewModel(), graphId: a.Id,
                library: library);
            library.Delete(a.Id);
            Equal(false, library.TryGetEntry(a.Id, out _));
            var restoredSnapshot = new GraphSnapshot();
            library.PropagateChange(a.Id, new RecordingGraphSubscriber(), restoredSnapshot);
            Equal(true, library.TryGetEntry(a.Id, out var restored));
            Equal(true, ReferenceEquals(a, restored));
            Equal("Named A", restored.Name);
            Equal(true, ReferenceEquals(restoredSnapshot, restored.Graph));
            library.Rename(a.Id, "renamed after restore");
            Equal("renamed after restore", tab.Title);
        });
        Check("propagation carries graph identity and excludes origin", () =>
        {
            var library = new GraphLibraryViewModel();
            var a = library.CreateNew("A");
            var origin = new RecordingGraphSubscriber();
            var peer = new RecordingGraphSubscriber();
            library.Subscribe(a.Id, origin);
            library.Subscribe(a.Id, peer);
            var snapshot = new GraphSnapshot();
            library.PropagateChange(a.Id, origin, snapshot);
            Equal(0, origin.Received.Count);
            Equal(1, peer.Received.Count);
            Equal(a.Id, peer.Received[0].Id);
            Equal(true, ReferenceEquals(snapshot, peer.Received[0].Snapshot));
            library.Unsubscribe(a.Id, peer);
            library.PropagateChange(a.Id, origin, snapshot);
            Equal(1, peer.Received.Count);
        });
        Check("project session identity survives complete timeline gaps and tracks real timeline replacements", () =>
        {
            var tracker = new ProjectSessionIdentityTracker();
            var timelineA = new object();
            var timelineB = new object();
            var timelineC = new object();

            Equal(true, tracker.TryResolve(timelineA, @"C:\Projects\A.ymmp", out var sessionA));
            Equal(true, tracker.TryResolve(null, @"C:\Projects\A.ymmp", out var duringGap));
            Equal(sessionA, duringGap);
            Equal(true, tracker.TryResolve(null, @"C:\Projects\A-copy.ymmp", out var saveAsDuringGap));
            Equal(sessionA, saveAsDuringGap);
            Equal(true, tracker.TryResolve(null, null, out var completeGap));
            Equal(sessionA, completeGap);
            Equal(true, tracker.TryResolve(timelineA, @"C:\Projects\A-copy.ymmp", out var resumed));
            Equal(sessionA, resumed);
            Equal(true, tracker.TryResolve(timelineA, @"C:\Projects\A-copy.ymmp", out var afterSaveAs));
            Equal(sessionA, afterSaveAs);

            Equal(true, tracker.TryResolve(timelineB, @"C:\Projects\A-copy.ymmp", out var sessionB));
            Equal(false, sessionA == sessionB);

            Equal(true, tracker.TryResolve(null, @"C:\Projects\A-copy.ymmp", out var fallbackGap));
            Equal(sessionB, fallbackGap);
            // A changed path during a temporary timeline gap is ambiguous with Save As;
            // the last resolved timeline object remains authoritative.
            Equal(true, tracker.TryResolve(null, @"C:\Projects\B.ymmp", out var stillSessionB));
            Equal(sessionB, stillSessionB);
            Equal(true, tracker.TryResolve(null, @"c:\projects\b.ymmp", out var samePath));
            Equal(sessionB, samePath);
            Equal(true, tracker.TryResolve(timelineB, @"C:\Projects\B.ymmp", out var restored));
            Equal(sessionB, restored);
            Equal(true, tracker.TryResolve(timelineC, @"C:\Projects\B.ymmp", out var sessionC));
            Equal(false, sessionB == sessionC);
            Equal(true, tracker.TryResolve(null, null, out var finalGap));
            Equal(sessionC, finalGap);
        });
        Check("owner-scoped session survives missing identity and upgrades to the first timeline", () =>
        {
            var tracker = new ProjectSessionIdentityTracker();
            var mainViewModel = new object();
            var timelineA = new object();
            var timelineB = new object();

            Equal(true, tracker.TryResolve(null, null, mainViewModel, out var ownerFallback));
            Equal(true, tracker.TryResolve(null, null, mainViewModel, out var stillFallback));
            Equal(ownerFallback, stillFallback);
            Equal(true, tracker.TryResolve(timelineA, null, mainViewModel, out var adoptedTimeline));
            Equal(ownerFallback, adoptedTimeline);
            Equal(true, tracker.TryResolve(null, null, mainViewModel, out var timelineGap));
            Equal(ownerFallback, timelineGap);
            Equal(true, tracker.TryResolve(timelineB, null, mainViewModel, out var replacement));
            Equal(false, ownerFallback == replacement);
        });

        Check("owner-scoped path fallback detects replacement until timeline identity is available", () =>
        {
            var tracker = new ProjectSessionIdentityTracker();
            var mainViewModel = new object();
            var timelineB = new object();

            Equal(true, tracker.TryResolve(null, @"C:\Projects\A.ymmp", mainViewModel, out var sessionA));
            Equal(true, tracker.TryResolve(null, @"C:\Projects\B.ymmp", mainViewModel, out var sessionB));
            Equal(false, sessionA == sessionB);
            Equal(true, tracker.TryResolve(timelineB, @"C:\Projects\B.ymmp", mainViewModel, out var adopted));
            Equal(sessionB, adopted);
            Equal(true, tracker.TryResolve(null, null, mainViewModel, out var duringGap));
            Equal(sessionB, duringGap);
        });

        Check("separate main-view-model lifetimes receive isolated owner-fallback sessions", () =>
        {
            var tracker = new ProjectSessionIdentityTracker();
            var mainViewModel = new object();
            var otherMainViewModel = new object();

            Equal(true, tracker.TryResolve(null, null, mainViewModel, out var first));
            Equal(true, tracker.TryResolve(null, null, mainViewModel, out var repeated));
            Equal(first, repeated);

            var otherTracker = new ProjectSessionIdentityTracker();
            Equal(true, otherTracker.TryResolve(null, null, otherMainViewModel, out var other));
            Equal(false, first == other);
        });
        Check("project session affinity rejects stale effects after a project switch", () =>
        {
            var affinity = new ProjectSessionAffinity();
            var sessionA = ProjectSessionId.Create();
            var sessionB = ProjectSessionId.Create();
            Equal(true, affinity.TryValidate(sessionA));
            Equal(true, affinity.TryValidate(sessionA));
            Equal(false, affinity.TryValidate(sessionB));
            Equal(true, affinity.IsInvalidated);
            Equal(false, affinity.TryValidate(sessionA));
            affinity.Bind(sessionB);
            Equal(false, affinity.IsInvalidated);
            Equal(true, affinity.TryGetSession(out var rebound));
            Equal(sessionB, rebound);
        });
        Check("unscoped graph-library state moves into the resolved project session", () =>
        {
            var viewModel = new GraphLibraryViewModel();
            var restored = viewModel.CreateNew("restored before owner resolution");
            var session = ProjectSessionId.Create();

            viewModel.UseProjectSession(session);

            Equal(session, GraphLibraryViewModel.CurrentProjectSession);
            Equal(1, viewModel.Entries.Count);
            Equal(restored.Id, viewModel.Entries[0].Id);
            Equal("restored before owner resolution", GraphLibraryViewModel.ForProjectSession(session).Entries[0].Name);
        });
        Check("effect graph registration applies pending metadata and preserves existing snapshots", () =>
        {
            var library = new GraphLibraryViewModel();
            var id = Guid.NewGuid();
            var initial = new GraphSnapshot();

            library.RestoreEntryMetadata(id, "Pending name", 3);
            Equal(true, library.EnsureEntry(id, initial, "Serialized name", 1));
            Equal(true, library.TryGetEntry(id, out var entry));
            Equal("Pending name", entry.Name);
            Equal(3, entry.Order);
            Equal(true, ReferenceEquals(initial, entry.Graph));

            var stale = new GraphSnapshot();
            Equal(false, library.EnsureEntry(id, stale, "Stale name", 8));
            Equal("Pending name", entry.Name);
            Equal(3, entry.Order);
            Equal(true, ReferenceEquals(initial, entry.Graph));
        });

        Check("released project session clears the global tool view when no replacement exists", () =>
        {
            var session = ProjectSessionId.Create();
            var toolView = new GraphLibraryViewModel();
            toolView.UseProjectSession(session);
            toolView.CreateNew("old project entry");

            GraphLibraryViewModel.ReleaseProjectSession(session);

            Equal(null, GraphLibraryViewModel.CurrentProjectSession);
            Equal(0, toolView.Entries.Count);
            Equal(0, GraphLibraryViewModel.ForProjectSession(session).Entries.Count);
        });
        Check("releasing a project session detaches every live participant", () =>
        {
            var session = ProjectSessionId.Create();
            var otherSession = ProjectSessionId.Create();
            var toolView = new GraphLibraryViewModel();
            toolView.UseProjectSession(session);
            var library = GraphLibraryViewModel.ForProjectSession(session);
            var otherLibrary = GraphLibraryViewModel.ForProjectSession(otherSession);
            var entry = library.CreateNew("session graph");
            var otherEntry = otherLibrary.CreateNew("other session graph");
            var first = new RecordingGraphSubscriber { ActiveSession = session };
            var second = new RecordingGraphSubscriber { ActiveSession = session };
            var other = new RecordingGraphSubscriber { ActiveSession = otherSession };
            library.Subscribe(entry.Id, first);
            library.Subscribe(entry.Id, second);
            otherLibrary.Subscribe(otherEntry.Id, other);

            GraphLibraryViewModel.ReleaseProjectSession(session, otherSession);

            Equal(otherSession, GraphLibraryViewModel.CurrentProjectSession);
            Equal(1, toolView.Entries.Count);
            Equal(otherEntry.Id, toolView.Entries[0].Id);
            Equal(1, first.DetachCount);
            Equal(1, second.DetachCount);
            Equal(null, first.ActiveSession);
            Equal(null, second.ActiveSession);
            Equal(0, other.DetachCount);
            var stillActiveSnapshot = new GraphSnapshot();
            otherLibrary.PropagateChange(otherEntry.Id, new RecordingGraphSubscriber(), stillActiveSnapshot);
            Equal(1, other.Received.Count);
            Equal(true, ReferenceEquals(stillActiveSnapshot, other.Received[0].Snapshot));

            var recreated = GraphLibraryViewModel.ForProjectSession(session);
            Equal(0, recreated.Entries.Count);
        });

        Check("library state and subscribers are isolated by project session", () =>
        {
            var library = new GraphLibraryViewModel();
            var sessionA = ProjectSessionId.Create();
            var sessionB = ProjectSessionId.Create();
            library.UseProjectSession(sessionA);
            var entryA = library.CreateNew("A only");
            var subscriberA = new RecordingGraphSubscriber { ActiveSession = sessionA };
            library.Subscribe(entryA.Id, subscriberA);

            library.UseProjectSession(sessionB);
            Equal(0, library.Entries.Count);
            var entryB = new NamedGraphSnapshot { Id = entryA.Id, Name = "B only" };
            library.Entries.Add(entryB);
            var bUpdate = new GraphSnapshot();
            library.PropagateChange(entryB.Id, new RecordingGraphSubscriber(), bUpdate);
            Equal(1, library.Entries.Count);
            Equal(entryA.Id, library.Entries[0].Id);
            Equal(true, ReferenceEquals(bUpdate, entryB.Graph));
            Equal(0, subscriberA.Received.Count);

            library.UseProjectSession(sessionA);
            Equal(1, library.Entries.Count);
            Equal("A only", library.Entries[0].Name);
            var aUpdate = new GraphSnapshot();
            library.PropagateChange(entryA.Id, new RecordingGraphSubscriber(), aUpdate);
            Equal(1, subscriberA.Received.Count);
            Equal(true, ReferenceEquals(aUpdate, subscriberA.Received[0].Snapshot));

            var isolatedFacade = GraphLibraryViewModel.ForProjectSession(sessionB);
            Equal(false, ReferenceEquals(library, isolatedFacade));
            Equal(1, isolatedFacade.Entries.Count);
            Equal(true, ReferenceEquals(bUpdate, isolatedFacade.Entries[0].Graph));

            var subscriberB = new RecordingGraphSubscriber { ActiveSession = sessionB };
            isolatedFacade.Subscribe(entryA.Id, subscriberB);
            isolatedFacade.Rename(entryA.Id, "B renamed");
            Equal("A only", subscriberA.GraphName);
            Equal("B renamed", subscriberB.GraphName);

            // A delayed event from A must not overwrite metadata after a participant
            // has been rebound to the same GUID in B.
            subscriberA.ActiveSession = sessionB;
            library.Rename(entryA.Id, "late A rename");
            Equal("A only", subscriberA.GraphName);
            Equal("B renamed", subscriberB.GraphName);

            GraphLibraryViewModel.ReleaseProjectSession(sessionB);
            var recreatedSessionB = GraphLibraryViewModel.ForProjectSession(sessionB);
            Equal(0, recreatedSessionB.Entries.Count);
        });
        Check("duplicate display names retain separate graph identities", () =>
        {
            var library = new GraphLibraryViewModel();
            var a = library.CreateNew("same");
            var b = library.CreateNew("same");
            Equal(false, a.Id == b.Id);
            library.Rename(a.Id, "A");
            Equal("same", b.Name);
        });
        Check("reordered library survives JSON save and reload", () =>
        {
            var library = new GraphLibraryViewModel();
            var a = library.CreateNew("A");
            var b = library.CreateNew("B");
            library.Move(b.Id, -1);
            var saved = library.SaveState();
            GraphLibraryViewModel.ResetSharedState();
            var restored = new GraphLibraryViewModel();
            restored.LoadState(saved);
            Equal(b.Id, restored.Entries[0].Id);
            Equal(a.Id, restored.Entries[1].Id);
        });
        Check("cloned entry gets a new identity and later snapshot replacements remain independent", () =>
        {
            var library = new GraphLibraryViewModel();
            var a = library.CreateNew("A");
            var b = library.Clone(a.Id, "B", a.Graph);
            Equal(false, a.Id == b.Id);
            var original = a.Graph;
            var cloneSnapshot = new GraphSnapshot();
            library.PropagateChange(b.Id, new RecordingGraphSubscriber(), cloneSnapshot);
            Equal(true, ReferenceEquals(original, a.Graph));
            Equal(true, ReferenceEquals(cloneSnapshot, b.Graph));
        });
        Check("all production C# files parse with the C# compiler", () =>
        {
            var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
            foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "Node"), "*.cs",
                         SearchOption.AllDirectories))
            {
                var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file),
                    new CSharpParseOptions(LanguageVersion.Preview), file);
                var errors = tree.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
                if (errors.Length != 0)
                    throw new Exception(string.Join(Environment.NewLine, errors.Select(e => e.ToString())));
            }
        });
        Console.WriteLine($"{passed} regression checks passed.");
    }
}

internal sealed class RecordingGraphSubscriber : IGraphLibrarySubscriber
{
    public ProjectSessionId? ActiveSession { get; set; }
    public string? GraphName { get; private set; }
    public int? GraphOrder { get; private set; }
    public int DetachCount { get; private set; }
    public List<(Guid Id, GraphSnapshot Snapshot)> Received { get; } = [];

    public void DetachProjectSession(ProjectSessionId session)
    {
        if (ActiveSession != session) return;
        ActiveSession = null;
        DetachCount++;
    }

    public void ApplyExternalGraphUpdate(Guid id, GraphSnapshot snapshot)
    {
        Received.Add((id, snapshot));
    }

    public void ApplyLibraryMetadata(string? name, int? order, ProjectSessionId? sourceSession = null)
    {
        if (ActiveSession != sourceSession) return;
        GraphName = name;
        GraphOrder = order;
    }
}

internal sealed class DelayedSourceNode(int delayMilliseconds) : NodeLogic
{
    [OutputPort("Output", "")]
    public float Output { get; set; }

    protected override async Task Calculate()
    {
        await Task.Delay(delayMilliseconds);
        SetOutput(1f, nameof(Output));
    }
}

internal sealed class DelayedSinkNode(int delayMilliseconds) : NodeLogic
{
    [InputPort("Input", "")]
    public float Input { get; set; }

    [OutputPort("Output", "")]
    public float Output { get; set; }

    protected override async Task Calculate()
    {
        var input = await GetInputAsync<float>();
        await Task.Delay(delayMilliseconds);
        SetOutput(input, nameof(Output));
    }
}

internal sealed class ParallelDelayedSinkNode(int delayMilliseconds) : NodeLogic
{
    [InputPort("Input A", "")]
    public float InputA { get; set; }

    [InputPort("Input B", "")]
    public float InputB { get; set; }

    [OutputPort("Output", "")]
    public float Output { get; set; }

    protected override async Task Calculate()
    {
        var inputs = await Task.WhenAll(
            GetInputAsync<float>(nameof(InputA)),
            GetInputAsync<float>(nameof(InputB)));
        await Task.Delay(delayMilliseconds);
        SetOutput(inputs.Sum(value => value), nameof(Output));
    }
}

internal sealed class CountingDelayedSourceNode(int delayMilliseconds) : NodeLogic
{
    private int _calculationCount;
    internal int CalculationCount => Volatile.Read(ref _calculationCount);
    internal ManualResetEventSlim OutputPublished { get; } = new(false);

    [OutputPort("Output", "")]
    public float Output { get; set; }

    protected override async Task Calculate()
    {
        Interlocked.Increment(ref _calculationCount);
        SetOutput(1f, nameof(Output));
        OutputPublished.Set();
        await Task.Delay(delayMilliseconds);
    }
}

internal sealed class DispatcherCapturingSourceNode(int delayMilliseconds) : NodeLogic
{
    [OutputPort("Output", "")]
    public float Output { get; set; }

    protected override async Task Calculate()
    {
        // Deliberately omit ConfigureAwait(false): EvaluateInternal must prevent
        // accidental capture of the caller's dispatcher for graph computation.
        await Task.Delay(delayMilliseconds);
        SetOutput(1f, nameof(Output));
    }
}

internal sealed class SynchronousInputSinkNode : NodeLogic
{
    [InputPort("Input", "")]
    public float Input
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort("Output", "")]
    public float Output { get; set; }

    protected override Task Calculate()
    {
        SetOutput(Input, nameof(Output));
        return Task.CompletedTask;
    }
}

internal sealed class DynamicContainerTestNode : NodeLogic
{
    [InputPort("Parameters", "", null, true)]
    public DynamicContainerTestInputs Parameters { get; set; } = new();

    protected override Task Calculate()
    {
        return Task.CompletedTask;
    }
}

public sealed class SnapshotInputTestNode : NodeLogic
{
    [InputPort("Input", "")]
    public float Input
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort("Output", "")]
    public float Output { get; set; }

    protected override Task Calculate()
    {
        SetOutput(Input, nameof(Output));
        return Task.CompletedTask;
    }
}

internal sealed class DynamicContainerTestInputs : InputsContainer
{
    private float _amount;

    [InputPort("Amount", "")]
    public float Amount
    {
        get => _amount;
        set => Set(ref _amount, value);
    }
}