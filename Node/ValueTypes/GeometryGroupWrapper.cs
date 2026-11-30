using Newtonsoft.Json;

namespace Node.ValueTypes;

/// <summary>
///     ジオメトリ群（<see cref="GeometryElement" /> の並び）を端子で受け渡すための入れ物。
///     点群（<see cref="PointCloudWrapper" />）とアウトライン群（<see cref="OutlineGroupWrapper" />）の共通の基底で、
///     ジオメトリ群を受け取るノードはこの型で入力を宣言する。
///     要素の並びは不変として扱い、変更するときは <see cref="WithElements" /> で新しい入れ物を作る。
/// </summary>
public class GeometryGroupWrapper
{
    [JsonIgnore] public IReadOnlyList<GeometryElement> Elements { get; init; } = [];

    [JsonIgnore] public int Count => Elements.Count;

    /// <summary>同じ種類（点群ならば点群）のまま、要素だけを差し替えた新しい入れ物を返す。</summary>
    public virtual GeometryGroupWrapper WithElements(IReadOnlyList<GeometryElement> elements)
    {
        return new GeometryGroupWrapper { Elements = elements };
    }

    public override string ToString()
    {
        return $"{Elements.Count}items";
    }
}