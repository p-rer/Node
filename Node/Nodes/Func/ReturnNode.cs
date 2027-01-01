using System.Diagnostics;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Graph.Port;
using Node.Localize;

namespace Node.Nodes.Func;

/// <summary>
///     グラフの出力を受け取るノード。
///     ノードエディタ上では出力端子として機能し、グラフの評価結果をまとめて返す。
/// </summary>
[Node(typeof(FunctionCategory), nameof(TextNode.ReturnNode), nameof(TextNode.ReturnNodeDescription), typeof(TextNode))]
public class ReturnNode : NodeLogic, IPortDefinitionNode
{
    private PortDefinition[] _portDefinitions = Array.Empty<PortDefinition>();

    public ReturnNode()
    {
    }

    public ReturnNode(params PortDefinition[] returnPorts)
    {
        Initialize(returnPorts);
    }

    public void Initialize(PortDefinition[] returnPorts)
    {
        _portDefinitions = returnPorts;
        Inputs.Clear();

        foreach (var portDef in returnPorts)
        {
            var port = new InputPort(this, portDef.ValueType, portDef.Context);
            Inputs.Add(portDef.Name, port);
            if (portDef.DefaultValue != null) port.SetValue(portDef.DefaultValue);
        }
    }

    public PortDefinition[] GetPortDefinitions()
    {
        return _portDefinitions;
    }

    bool IPortDefinitionNode.IsValidPortSet(PortDefinition[] definitions)
    {
        return definitions.Select(d => d.Name).Distinct().Count() == definitions.Length;
    }

    bool IPortDefinitionNode.DynamicPortsAreOutputs => false;

    DynamicPortKind IPortDefinitionNode.DynamicPortKind => DynamicPortKind.Default;

    void IPortDefinitionNode.NotifyPortDefinitionsChanged()
    {
    }

    public async Task<Dictionary<string, object?>> ExtractReturns(
        EvaluationContext? context = null,
        bool evaluatePreviews = true,
        Action<string>? reportProgress = null)
    {
        var results = new Dictionary<string, object?>();
        foreach (var (name, port) in Inputs)
        {
            reportProgress?.Invoke($"reading return port '{name}'");
            var started = Stopwatch.GetTimestamp();
            results[name] = await port.GetValue(context).ConfigureAwait(false);
            var elapsed = Stopwatch.GetElapsedTime(started);
            if (elapsed >= TimeSpan.FromMilliseconds(100))
                Debug.WriteLine(
                    $"[ReturnNode] Port '{name}' completed in {elapsed.TotalMilliseconds:F0} ms; " +
                    $"context={context is not null}.");
        }

        if (evaluatePreviews && OwnerGraph is { } graph)
        {
            reportProgress?.Invoke("evaluating editor preview nodes");
            var started = Stopwatch.GetTimestamp();
            await graph.EvaluatePreviewNodes(context).ConfigureAwait(false);
            var elapsed = Stopwatch.GetElapsedTime(started);
            if (elapsed >= TimeSpan.FromMilliseconds(100))
                Debug.WriteLine(
                    $"[ReturnNode] Editor preview-node evaluation completed in {elapsed.TotalMilliseconds:F0} ms.");
        }

        return results;
    }

    public async Task<object?> ExtractReturn(string name, EvaluationContext? context = null)
    {
        if (Inputs.TryGetValue(name, out var port))
            return await port.GetValue(context).ConfigureAwait(false);
        return null;
    }

    protected override Task Calculate()
    {
        return Task.CompletedTask;
    }
}