using Node.Graph;
using Node.Graph.Attributes;
using Node.Graph.Port;
using Node.Localize;

namespace Node.Nodes.Func;

[Node(typeof(FunctionCategory), nameof(TextNode.ArgumentsNode), nameof(TextNode.ArgumentsNodeDescription),
    typeof(TextNode))]
public class ArgumentsNode : NodeLogic, IPortDefinitionNode
{
    private PortDefinition[] _portDefinitions = Array.Empty<PortDefinition>();
    private readonly Dictionary<string, object?> _argumentValues = new();

    public ArgumentsNode()
    {
    }

    public ArgumentsNode(params PortDefinition[] argumentPorts)
    {
        Initialize(argumentPorts);
    }

    public bool AllowCustomPorts { get; set; }

    public void Initialize(PortDefinition[] argumentPorts)
    {
        _portDefinitions = argumentPorts;
        Outputs.Clear();
        _argumentValues.Clear();

        foreach (var portDef in argumentPorts)
        {
            Outputs.Add(portDef.Name, new OutputPort(this, portDef.ValueType, portDef.Context));

            var defaultValue = portDef.DefaultValue;
            if (defaultValue != null && portDef.IsCustom &&
                ArgumentPortKinds.TryGetKind(portDef.ValueType, out var kind))
                defaultValue = ArgumentPortKinds.ToPortValue(kind, defaultValue);

            _argumentValues.Add(portDef.Name, defaultValue);
        }

        InvalidateForce();
    }

    public PortDefinition[] GetPortDefinitions()
    {
        return _portDefinitions;
    }

    bool IPortDefinitionNode.IsValidPortSet(PortDefinition[] definitions)
    {
        return definitions.Select(d => d.Name).Distinct().Count() == definitions.Length;
    }

    bool IPortDefinitionNode.DynamicPortsAreOutputs => true;

    DynamicPortKind IPortDefinitionNode.DynamicPortKind => DynamicPortKind.Default;

    void IPortDefinitionNode.NotifyPortDefinitionsChanged()
    {
    }

    public void InjectArguments(Dictionary<string, object?> arguments)
    {
        foreach (var (name, value) in arguments)
            if (Outputs.ContainsKey(name))
                _argumentValues[name] = value;

        InvalidateForce();
    }

    public void InjectArgument(string name, object? value)
    {
        if (Outputs.ContainsKey(name))
        {
            _argumentValues[name] = value;
            InvalidateForce();
        }
    }

    protected override Task Calculate()
    {
        foreach (var (name, port) in Outputs)
            port.SetValue(_argumentValues.GetValueOrDefault(name), EvaluationContext);

        return Task.CompletedTask;
    }
}