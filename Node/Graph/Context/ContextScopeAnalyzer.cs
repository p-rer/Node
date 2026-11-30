namespace Node.Graph.Context;

/// <summary>
///     評価中コンテキスト（<see cref="GraphContext" />）の値を読み取るノードの目印。
///     このノードと、その下流のノードの出力は、コンテキストの内容によって変わる。
/// </summary>
public interface IContextReaderNode
{
}

/// <summary>
///     コンテキストのスコープ内で、要素ごとに再評価すべきノードを求める。
///     スコープを開いて値を差し替えながら、同じグラフの上流ノードを繰り返し評価する側のノード
///     （ジオメトリ群に座標変換を適用するノードなど）が使う。
/// </summary>
public static class ContextScopeAnalyzer
{
    /// <summary>
    ///     consumer の要素ごと入力（perElementInputs）につながる上流のうち、
    ///     コンテキスト読み取りノード（<see cref="IContextReaderNode" />）自身、またはその下流にあたるノードを返す。
    ///     返したノードは、要素ごとのスコープの中で ForceInvalidate してから再評価してよい。
    ///     consumer の固定入力（staticInputs）の上流にあるノードは、consumer がすでに保持している値の
    ///     元データ（ノードが破棄する可能性のあるパスなど）を持つため、対象から除く。
    ///     そのため、固定入力の上流に置いたコンテキスト読み取りは、スコープの外で評価され、既定値を返す。
    /// </summary>
    public static IReadOnlyList<NodeLogic> FindPerElementNodes(
        NodeGraph graph,
        NodeLogic consumer,
        IEnumerable<string> perElementInputs,
        IEnumerable<string> staticInputs)
    {
        var connections = graph.Connections.ToList();
        var perElementPorts = perElementInputs.ToHashSet(StringComparer.Ordinal);
        var staticPorts = staticInputs.ToHashSet(StringComparer.Ordinal);

        var perElementSources = connections
            .Where(c => c.ToId == consumer.Id && perElementPorts.Contains(c.ToPort))
            .Select(c => c.FromId);
        var ancestors = CollectAncestors(connections, perElementSources, consumer.Id);
        if (ancestors.Count == 0) return [];

        var staticSources = connections
            .Where(c => c.ToId == consumer.Id && staticPorts.Contains(c.ToPort))
            .Select(c => c.FromId);
        var staticAncestors = CollectAncestors(connections, staticSources, consumer.Id);

        var dependents = new HashSet<Guid>();
        var queue = new Queue<Guid>();
        foreach (var id in ancestors)
        {
            if (staticAncestors.Contains(id)) continue;
            if (!graph.Nodes.TryGetValue(id, out var node) || node is not IContextReaderNode) continue;
            if (dependents.Add(id)) queue.Enqueue(id);
        }

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var connection in connections)
            {
                if (connection.FromId != current) continue;
                var next = connection.ToId;
                if (!ancestors.Contains(next) || staticAncestors.Contains(next)) continue;
                if (dependents.Add(next)) queue.Enqueue(next);
            }
        }

        var result = new List<NodeLogic>(dependents.Count);
        foreach (var id in dependents)
            if (graph.Nodes.TryGetValue(id, out var node))
                result.Add(node);
        return result;
    }

    /// <summary>
    ///     start から入力側へさかのぼって到達できるノード（start 自身を含む）を集める。stop には入らない。
    /// </summary>
    private static HashSet<Guid> CollectAncestors(
        IReadOnlyList<NodeConnection> connections, IEnumerable<Guid> start, Guid stop)
    {
        var visited = new HashSet<Guid>();
        var stack = new Stack<Guid>();
        foreach (var id in start)
            if (id != stop && visited.Add(id))
                stack.Push(id);

        while (stack.Count > 0)
        {
            var current = stack.Pop();
            foreach (var connection in connections)
            {
                if (connection.ToId != current) continue;
                var from = connection.FromId;
                if (from != stop && visited.Add(from)) stack.Push(from);
            }
        }

        return visited;
    }
}