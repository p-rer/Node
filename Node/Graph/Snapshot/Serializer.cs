using System.Diagnostics;
using System.Reflection;
using Node.Graph.Attributes;
using Node.Nodes.Effect.DynamicLoaded;
using Node.Nodes.Func;
using Node.Nodes.Generator.Brush;
using Node.Utility;
using PortDefinition = Node.Graph.Port.PortDefinition;

namespace Node.Graph.Snapshot;

public static class Serializer
{
    public static GraphSnapshot Create(NodeGraph graph)
    {
        return CreateAsync(graph).GetAwaiter().GetResult();
    }

    public static async Task<GraphSnapshot> CreateAsync(NodeGraph graph)
    {
        var snapshot = new GraphSnapshot();

        foreach (var node in graph.Nodes.Values)
        {
            node.UpdateSubGraphs();

            var snap = new NodeSnapshot
            {
                Id = node.Id,
                TypeName = node.GetType().AssemblyQualifiedName ?? node.GetType().Name,
                X = graph.GetVisualState(node.Id)?.X ?? 0,
                Y = graph.GetVisualState(node.Id)?.Y ?? 0,
                CustomData = (node as ISerializableNode)?.SerializeCustomData() ?? new Dictionary<string, object?>()
            };

            foreach (var input in node.Inputs)
                if (!input.Value.IsConnected)
                    snap.InputsValues[input.Key] = await input.Value.GetValue();
            foreach (var subGraph in node.SubGraphs) snap.SubGraphs[subGraph.Key] = await CreateAsync(subGraph.Value);

            switch (node)
            {
                case ArgumentsNode argsNode:
                    SerializePortDefinitions(snap, argsNode.GetPortDefinitions());
                    break;
                case ReturnNode retNode:
                    SerializePortDefinitions(snap, retNode.GetPortDefinitions());
                    break;
                case IPortDefinitionNode dynamicPortNode:
                    SerializePortDefinitions(snap, dynamicPortNode.GetPortDefinitions());
                    break;
            }

            snapshot.Nodes.Add(snap);
        }

        snapshot.Connections.AddRange(
            graph.Connections.Select(c => new ConnectionSnapshot
            {
                FromId = c.FromId,
                ToId = c.ToId,
                FromPort = c.FromPort,
                ToPort = c.ToPort
            }));

        snapshot.Nodes.AddRange(graph.UnresolvedNodes);
        snapshot.Connections.AddRange(graph.UnresolvedConnections);

        foreach (var nodeSnap in snapshot.Nodes)
        {
            var typeName = nodeSnap.TypeName;
            var effectName = EffectNodeFactory.GetEffectName(typeName);
            if (effectName != null)
                snapshot.EffectTypeNames[typeName] = effectName;
            var brushName = DynamicBrushNodeFactory.GetBrushName(typeName);
            if (brushName != null)
                snapshot.BrushTypeNames[typeName] = brushName;
        }

        foreach (var (typeName, effectName) in graph.UnresolvedEffectTypeNames)
            snapshot.EffectTypeNames.TryAdd(typeName, effectName);
        foreach (var (typeName, brushName) in graph.UnresolvedBrushTypeNames)
            snapshot.BrushTypeNames.TryAdd(typeName, brushName);

        return snapshot;

        void SerializePortDefinitions(NodeSnapshot snap, PortDefinition[] portDefs)
        {
            foreach (var portDef in portDefs)
                snap.PortDefinitions[portDef.Name] = new PortDefinitionSnapshot
                {
                    Name = portDef.Name,
                    TypeName = portDef.ValueType.AssemblyQualifiedName ?? portDef.ValueType.Name,
                    Label = portDef.Label,
                    Description = portDef.Description,
                    DefaultValue = portDef.DefaultValue,
                    IsCustom = portDef.IsCustom,
                    Settings = portDef.Settings,
                    Context = portDef.Context
                };
        }
    }

    public static NodeGraph Restore(GraphSnapshot snapshot)
    {
        return Restore(snapshot, true, null, null);
    }

    /// <summary>
    ///     既存グラフと直前のスナップショットを使い、状態が一致するノード実体を維持しながら復元する。
    ///     位置だけが変化したノードも再利用対象とする。
    /// </summary>
    internal static NodeGraph Restore(
        GraphSnapshot snapshot,
        NodeGraph existingGraph,
        GraphSnapshot previousSnapshot)
    {
        return Restore(snapshot, true, existingGraph, previousSnapshot);
    }

    /// <param name="snapshot">復元するスナップショット</param>
    /// <param name="isRoot">
    ///     ノードエフェクトのルートのグラフかどうか。ルートのグラフの ArgumentsNode だけ、
    ///     引数ポートの自由追加（AllowCustomPorts）に対応させる。サブグラフは false。
    /// </param>
    private static NodeGraph Restore(
        GraphSnapshot snapshot,
        bool isRoot,
        NodeGraph? existingGraph,
        GraphSnapshot? previousSnapshot)
    {
        var graph = new NodeGraph();
        var nodeMap = new Dictionary<Guid, NodeLogic>();
        var reusedNodeIds = new HashSet<Guid>();
        var previousNodeSnapshots = previousSnapshot?.Nodes
            .GroupBy(node => node.Id)
            .ToDictionary(group => group.Key, group => group.First())
            ?? new Dictionary<Guid, NodeSnapshot>();
        var canReuseNodes = existingGraph is not null && previousSnapshot is not null;

        foreach (var (_, effectName) in snapshot.EffectTypeNames)
        {
            var nodeType = EffectNodeFactory.GetOrCreate(effectName);
            if (nodeType != null)
                Registry.RegisterType(nodeType);
        }

        foreach (var (_, brushName) in snapshot.BrushTypeNames)
        {
            var nodeType = DynamicBrushNodeFactory.GetOrCreate(brushName);
            if (nodeType != null)
                Registry.RegisterType(nodeType);
        }

        foreach (var nodeSnap in snapshot.Nodes)
        {
            if (canReuseNodes &&
                previousNodeSnapshots.TryGetValue(nodeSnap.Id, out var previousNodeSnapshot) &&
                existingGraph!.Nodes.TryGetValue(nodeSnap.Id, out var existingNode) &&
                CanReuseNode(
                    nodeSnap,
                    previousNodeSnapshot,
                    existingNode,
                    snapshot,
                    previousSnapshot!))
            {
                graph.AddRestoredNode(existingNode);
                graph.SetVisualState(nodeSnap.Id, nodeSnap.X, nodeSnap.Y);
                nodeMap[nodeSnap.Id] = existingNode;
                reusedNodeIds.Add(nodeSnap.Id);
                continue;
            }

            var type = Registry.AllNodes.GetValueOrDefault(nodeSnap.TypeName)
                       ?? Type.GetType(nodeSnap.TypeName);
            if (type == null)
            {
                // 外部エフェクト・ブラシが一時的に利用できない環境等で型解決に失敗したノード。
                // ここで捨てずに退避し、再保存時にそのまま書き戻せるようにする。
                Debug.WriteLine(
                    $"[Serializer] Type not found for node {nodeSnap.Id} ({nodeSnap.TypeName}); preserving snapshot as unresolved.");
                graph.UnresolvedNodes.Add(nodeSnap);
                if (snapshot.EffectTypeNames.TryGetValue(nodeSnap.TypeName, out var effectName))
                    graph.UnresolvedEffectTypeNames[nodeSnap.TypeName] = effectName;
                if (snapshot.BrushTypeNames.TryGetValue(nodeSnap.TypeName, out var brushName))
                    graph.UnresolvedBrushTypeNames[nodeSnap.TypeName] = brushName;
                continue;
            }

            try
            {
                var node = (NodeLogic)Activator.CreateInstance(type)!;
                node.Id = nodeSnap.Id;

                if (node is ArgumentsNode rootArgumentsNode)
                    rootArgumentsNode.AllowCustomPorts = isRoot;

                switch (node)
                {
                    case ArgumentsNode argsNode when nodeSnap.PortDefinitions.Count != 0:
                    {
                        var portDefs = RestorePortDefinitions(nodeSnap.PortDefinitions);
                        argsNode.Initialize(portDefs);
                        break;
                    }
                    case ReturnNode retNode when nodeSnap.PortDefinitions.Count != 0:
                    {
                        var portDefs = RestorePortDefinitions(nodeSnap.PortDefinitions);
                        retNode.Initialize(portDefs);
                        break;
                    }
                    case IPortDefinitionNode dynamicPortNode when nodeSnap.PortDefinitions.Count != 0:
                    {
                        var portDefs = RestorePortDefinitions(nodeSnap.PortDefinitions);
                        dynamicPortNode.Initialize(portDefs);
                        break;
                    }
                }

                if (node is ISerializableNode serializable && nodeSnap.CustomData.Any())
                    serializable.DeserializeCustomData(nodeSnap.CustomData);

                graph.AddNode(node);
                graph.SetVisualState(node.Id, nodeSnap.X, nodeSnap.Y);
                nodeMap[node.Id] = node;
            }
            catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
            {
                // 型不整合や壊れたカスタムデータでノード単体の復元が失敗しても、
                // 他のノードは復元を継続する（プロジェクト全体のロード失敗を避ける）。
                Debug.WriteLine($"[Serializer] Failed to restore node {nodeSnap.Id} ({nodeSnap.TypeName}): {ex}");
            }
        }

        foreach (var nodeSnap in snapshot.Nodes)
        {
            if (!nodeMap.TryGetValue(nodeSnap.Id, out var node) ||
                reusedNodeIds.Contains(nodeSnap.Id)) continue;

            try
            {
                node.SyncDynamicInputs();

                // サブグラフの引数・戻り値の定義からノードの端子が決まるノードがあるため、
                // 入力値の復元より先にサブグラフを復元して端子を確定させる。
                foreach (var subGraphKvp in nodeSnap.SubGraphs)
                {
                    // 親ノードが変更された場合はそのサブグラフも新しい実体として復元する。
                    // 既存サブグラフを別の仮グラフへ移すと、開いているサブグラフタブの参照を切断するため、
                    // サブグラフ単位の差分適用は別の管理境界として扱う。
                    var subGraph = Restore(subGraphKvp.Value, false, null, null);
                    graph.SetSubgraph(node.Id, subGraphKvp.Key, subGraph);

                    AutoBindSubGraphNodes(node, subGraphKvp.Key, subGraph);
                }

                foreach (var input in nodeSnap.InputsValues)
                {
                    if (!node.Inputs.TryGetValue(input.Key, out var port))
                    {
                        node.QueuePendingDynamicValue(input.Key, input.Value);
                        continue;
                    }

                    var restoredValue = RestoreInputValue(port.ValueType, input.Value);
                    graph.SetInputValue(node.Id, input.Key, restoredValue);
                }
            }
            catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
            {
                Debug.WriteLine($"[Serializer] Failed to restore inputs/subgraphs for node {nodeSnap.Id}: {ex}");
            }
        }

        var unresolvedNodeIds = new HashSet<Guid>(graph.UnresolvedNodes.Select(n => n.Id));

        foreach (var conn in snapshot.Connections)
        {
            if (nodeMap.ContainsKey(conn.FromId) && nodeMap.ContainsKey(conn.ToId))
            {
                if (canReuseNodes)
                {
                    if (graph.GetConnectionRejection(conn.FromId, conn.FromPort, conn.ToId, conn.ToPort) ==
                        ConnectionRejection.None)
                    {
                        // 既存 NodeLogic の InputPort を復元用グラフ構築中に変更しない。
                        // 実際の接続は NodeGraph.UpdateGraph が保持可能なリンクを判定した後に再構成する。
                        graph.Connections.RemoveAll(existing =>
                            existing.ToId == conn.ToId && existing.ToPort == conn.ToPort);
                        graph.Connections.Add(new NodeConnection
                        {
                            FromId = conn.FromId,
                            FromPort = conn.FromPort,
                            ToId = conn.ToId,
                            ToPort = conn.ToPort
                        });
                    }
                }
                else
                {
                    graph.Connect(
                        conn.FromId, conn.FromPort,
                        conn.ToId, conn.ToPort);
                }

                continue;
            }

            // 未解決ノードに繋がる接続は、再保存時に失われないよう退避する。
            if (unresolvedNodeIds.Contains(conn.FromId) || unresolvedNodeIds.Contains(conn.ToId))
                graph.UnresolvedConnections.Add(conn);
        }

        return graph;

        object? RestoreInputValue(Type targetType, object? rawValue)
        {
            try
            {
                return PropertyValueTypeConverter.ConvertRestoredValue(targetType, rawValue);
            }
            catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
            {
                Debug.WriteLine(
                    $"[Serializer] Failed to convert restored input value to {targetType}: {ex}");
                return null;
            }
        }

        PortDefinition[] RestorePortDefinitions(Dictionary<string, PortDefinitionSnapshot> snapshots)
        {
            return snapshots.Values.Select(snap => snap.ToDefinition()).ToArray();
        }

        void AutoBindSubGraphNodes(NodeLogic node, string subGraphPropName, NodeGraph subGraph)
        {
            var nodeType = node.GetType();
            var subGraphProp = nodeType.GetProperty(subGraphPropName);

            if (subGraphProp == null) return;

            var attr = subGraphProp.GetCustomAttribute<SubGraphAttribute>();
            if (attr == null) return;

            if (!string.IsNullOrEmpty(attr.ArgumentsNodeProperty))
            {
                var argumentsNode = subGraph.Nodes.Values.OfType<ArgumentsNode>().FirstOrDefault();
                if (argumentsNode != null)
                {
                    var argsProp = nodeType.GetProperty(attr.ArgumentsNodeProperty);
                    argsProp?.SetValue(node, argumentsNode);
                }
            }

            if (!string.IsNullOrEmpty(attr.ReturnNodeProperty))
            {
                var returnNode = subGraph.Nodes.Values.OfType<ReturnNode>().FirstOrDefault();
                if (returnNode != null)
                {
                    var retProp = nodeType.GetProperty(attr.ReturnNodeProperty);
                    retProp?.SetValue(node, returnNode);
                }
            }
        }
    }

    private static bool CanReuseNode(
        NodeSnapshot target,
        NodeSnapshot previous,
        NodeLogic existingNode,
        GraphSnapshot targetGraph,
        GraphSnapshot previousGraph)
    {
        if (existingNode.GetType().AssemblyQualifiedName != target.TypeName ||
            !AreNodeSnapshotsEquivalent(target, previous))
            return false;

        return string.Equals(
                   targetGraph.EffectTypeNames.GetValueOrDefault(target.TypeName),
                   previousGraph.EffectTypeNames.GetValueOrDefault(target.TypeName),
                   StringComparison.Ordinal) &&
               string.Equals(
                   targetGraph.BrushTypeNames.GetValueOrDefault(target.TypeName),
                   previousGraph.BrushTypeNames.GetValueOrDefault(target.TypeName),
                   StringComparison.Ordinal);
    }

    private static bool AreNodeSnapshotsEquivalent(NodeSnapshot left, NodeSnapshot right)
    {
        // X/Y は NodeLogic の演算状態ではなくグラフの表示状態なので、VMを保持したまま反映する。
        return left.Id == right.Id &&
               string.Equals(left.TypeName, right.TypeName, StringComparison.Ordinal) &&
               AreObjectDictionariesEquivalent(left.InputsValues, right.InputsValues) &&
               AreObjectDictionariesEquivalent(left.CustomData, right.CustomData) &&
               ArePortDefinitionDictionariesEquivalent(left.PortDefinitions, right.PortDefinitions) &&
               AreSubGraphsEquivalent(left.SubGraphs, right.SubGraphs);
    }

    private static bool AreSubGraphsEquivalent(
        IReadOnlyDictionary<string, GraphSnapshot> left,
        IReadOnlyDictionary<string, GraphSnapshot> right)
    {
        if (left.Count != right.Count) return false;

        foreach (var (name, leftGraph) in left)
        {
            if (!right.TryGetValue(name, out var rightGraph) ||
                !AreGraphSnapshotsEquivalent(leftGraph, rightGraph))
                return false;
        }

        return true;
    }

    private static bool AreGraphSnapshotsEquivalent(GraphSnapshot left, GraphSnapshot right)
    {
        if (left.Nodes.Count != right.Nodes.Count ||
            left.Connections.Count != right.Connections.Count ||
            !AreStringDictionariesEquivalent(left.EffectTypeNames, right.EffectTypeNames) ||
            !AreStringDictionariesEquivalent(left.BrushTypeNames, right.BrushTypeNames))
            return false;

        var rightNodes = right.Nodes.GroupBy(node => node.Id).ToDictionary(group => group.Key, group => group.First());
        if (rightNodes.Count != right.Nodes.Count) return false;
        foreach (var leftNode in left.Nodes)
            if (!rightNodes.TryGetValue(leftNode.Id, out var rightNode) ||
                leftNode.X != rightNode.X ||
                leftNode.Y != rightNode.Y ||
                !AreNodeSnapshotsEquivalent(leftNode, rightNode))
                return false;

        return left.Connections
            .Select(ToConnectionKey)
            .ToHashSet()
            .SetEquals(right.Connections.Select(ToConnectionKey));
    }

    private static (Guid FromId, string FromPort, Guid ToId, string ToPort) ToConnectionKey(
        ConnectionSnapshot connection)
    {
        return (connection.FromId, connection.FromPort, connection.ToId, connection.ToPort);
    }

    private static bool AreStringDictionariesEquivalent(
        IReadOnlyDictionary<string, string> left,
        IReadOnlyDictionary<string, string> right)
    {
        if (left.Count != right.Count) return false;
        foreach (var (key, value) in left)
            if (!right.TryGetValue(key, out var other) ||
                !string.Equals(value, other, StringComparison.Ordinal))
                return false;
        return true;
    }

    private static bool AreObjectDictionariesEquivalent(
        IReadOnlyDictionary<string, object?> left,
        IReadOnlyDictionary<string, object?> right)
    {
        if (left.Count != right.Count) return false;
        foreach (var (key, value) in left)
            if (!right.TryGetValue(key, out var other) ||
                !AreObjectValuesEquivalent(value, other))
                return false;
        return true;
    }

    private static bool ArePortDefinitionDictionariesEquivalent(
        IReadOnlyDictionary<string, PortDefinitionSnapshot> left,
        IReadOnlyDictionary<string, PortDefinitionSnapshot> right)
    {
        if (left.Count != right.Count) return false;
        foreach (var (key, definition) in left)
        {
            if (!right.TryGetValue(key, out var other) ||
                !string.Equals(definition.Name, other.Name, StringComparison.Ordinal) ||
                !string.Equals(definition.TypeName, other.TypeName, StringComparison.Ordinal) ||
                !string.Equals(definition.Label, other.Label, StringComparison.Ordinal) ||
                !string.Equals(definition.Description, other.Description, StringComparison.Ordinal) ||
                !AreObjectValuesEquivalent(definition.DefaultValue, other.DefaultValue) ||
                definition.IsCustom != other.IsCustom ||
                !string.Equals(definition.Settings, other.Settings, StringComparison.Ordinal) ||
                !AreObjectValuesEquivalent(definition.Context, other.Context))
                return false;
        }

        return true;
    }

    private static bool AreObjectValuesEquivalent(object? left, object? right)
    {
        if (ReferenceEquals(left, right)) return true;
        if (left is null || right is null) return false;
        if (left.GetType() == right.GetType() && left.Equals(right)) return true;

        try
        {
            return System.Text.Json.JsonSerializer.Serialize(left) ==
                   System.Text.Json.JsonSerializer.Serialize(right);
        }
        catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
        {
            try
            {
                return Newtonsoft.Json.Linq.JToken.DeepEquals(
                    Newtonsoft.Json.Linq.JToken.FromObject(left),
                    Newtonsoft.Json.Linq.JToken.FromObject(right));
            }
            catch (Exception comparisonException) when (!ExceptionPolicy.IsFatal(comparisonException))
            {
                // 比較できない値は安全側に倒し、そのノードを再生成する。
                return false;
            }
        }
    }

}