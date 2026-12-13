

namespace Node.Graph.Port;

public abstract class Port
{
    protected Port(NodeLogic owner, Type valueType)
        : this(owner, valueType, null)
    {
    }

    protected Port(NodeLogic owner, Type valueType, PortContext? portContext)
    {
        PortValueAdapterRegistry.ValidatePort(valueType, portContext);
        Owner = owner;
        ValueType = valueType;
        Context = portContext;
    }

    public NodeLogic Owner { get; }
    public Type ValueType { get; }
    public PortContext? Context { get; internal set; }
}
