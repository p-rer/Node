namespace Node.ValueTypes;

/// <summary>
///     点群。各要素は位置と向きだけを持ち、アウトラインは持たない。
/// </summary>
public sealed class PointCloudWrapper : GeometryGroupWrapper
{
    public override GeometryGroupWrapper WithElements(IReadOnlyList<GeometryElement> elements)
    {
        return new PointCloudWrapper { Elements = elements };
    }

    public override string ToString()
    {
        return $"{Elements.Count}pts";
    }
}