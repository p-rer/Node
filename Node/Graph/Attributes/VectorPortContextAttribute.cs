using Node.Graph.Port;
using Node.ValueTypes;

namespace Node.Graph.Attributes;

/// <summary>
///     VectorValue / Vector2 / Vector3 ポートに宣言時の意味コンテキストを付与する属性。
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class VectorPortContextAttribute(VectorContextKind kind, string identifier)
    : Attribute, IPortContextAttribute
{
    public int ComponentCount { get; set; }
    public string? Unit { get; set; }
    public string? CoordinateSystem { get; set; }
    public string? Encoding { get; set; }
    public string? WhitePoint { get; set; }

    public PortContext CreatePortContext()
    {
        return VectorValuePortAdapter.Encode(CreateContext());
    }

    public VectorContext CreateContext()
    {
        return new VectorContext(kind, identifier,
            ComponentCount > 0 ? ComponentCount : null,
            Unit, CoordinateSystem, Encoding, WhitePoint);
    }
}