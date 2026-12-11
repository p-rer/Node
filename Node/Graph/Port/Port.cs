using System.Numerics;
using Node.ValueTypes;

namespace Node.Graph.Port;

public abstract class Port
{
    protected Port(NodeLogic owner, Type valueType)
        : this(owner, valueType, null)
    {
    }

    protected Port(NodeLogic owner, Type valueType, VectorContext? vectorContext)
    {
        if (vectorContext is not null)
        {
            if (!VectorValueConversion.IsVectorType(valueType))
                throw new ArgumentException("A vector context can only be assigned to a vector port.", nameof(vectorContext));

            var fixedCount = valueType == typeof(Vector2) ? 2 :
                valueType == typeof(Vector3) ? 3 : (int?)null;
            if (fixedCount.HasValue && vectorContext.ComponentCount.HasValue &&
                vectorContext.ComponentCount != fixedCount)
                throw new ArgumentException("The vector context component count does not match the port type.",
                    nameof(vectorContext));
        }

        Owner = owner;
        ValueType = valueType;
        VectorContext = vectorContext;
    }

    public NodeLogic Owner { get; }
    public Type ValueType { get; }
    public VectorContext? VectorContext { get; }
}
