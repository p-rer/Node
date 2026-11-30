namespace Node.ValueTypes;

/// <summary>
///     アウトライン群。各要素が、ローカル座標のアウトラインと、それをグループ座標へ置く変換を持つ。
///     アウトラインはまだ実体化されておらず、1つのアウトラインにまとめるには「アウトライン群を実体化」を使う。
/// </summary>
public sealed class OutlineGroupWrapper : GeometryGroupWrapper
{
    public override GeometryGroupWrapper WithElements(IReadOnlyList<GeometryElement> elements)
    {
        return new OutlineGroupWrapper { Elements = elements };
    }

    public override string ToString()
    {
        return $"{Elements.Count}outlines";
    }
}