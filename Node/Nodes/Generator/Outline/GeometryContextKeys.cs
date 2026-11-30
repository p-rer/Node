using Node.Graph.Context;
using Node.ValueTypes;

namespace Node.Nodes.Generator.Outline;

/// <summary>
///     ジオメトリ群を要素ごとに処理するノードが、評価中コンテキストへ設定する名前と値の型。
///     「ジオメトリコンテキスト」ノードと、ジオメトリID・ジオメトリ位置などの意味ごとのノードは、
///     いずれもこの名前でコンテキストを引く。ユーザーが名前を入力することはない。
/// </summary>
public static class GeometryContextKeys
{
    /// <summary>要素の識別子（int）。</summary>
    public const string Id = "GeometryId";

    /// <summary>処理中の要素の、0から数える順序（int）。</summary>
    public const string Index = "GeometryIndex";

    /// <summary>ジオメトリ群の要素数（int）。</summary>
    public const string Count = "GeometryCount";

    /// <summary>座標変換前のグループ座標での要素の位置（Vector2）。</summary>
    public const string Position = "GeometryPosition";

    /// <summary>座標変換前の要素の回転角・度（float）。</summary>
    public const string Rotation = "GeometryRotation";

    /// <summary>座標変換前の要素のX軸・Y軸方向の拡大率（Vector2）。</summary>
    public const string Scale = "GeometryScale";

    /// <summary>要素の生成元での位置を表す 0～1 の値（float）。</summary>
    public const string Parameter = "GeometryParameter";

    /// <summary>座標変換前の要素のローカル→グループ座標の変換（Matrix3x2）。</summary>
    public const string Transform = "GeometryTransform";

    /// <summary>要素のアウトライン（OutlineWrapper）。アウトラインを持たない要素では設定されない。</summary>
    public const string Outline = "GeometryOutline";

    /// <summary>
    ///     要素を処理している間の標準のコンテキストを、スコープへ設定する。
    /// </summary>
    public static void Publish(GraphContext.Scope scope, in GeometryElement element, int index, int count)
    {
        scope.Set(Id, element.Id);
        scope.Set(Index, index);
        scope.Set(Count, count);
        scope.Set(Position, element.Position);
        scope.Set(Rotation, element.RotationDegrees);
        scope.Set(Scale, element.Scale);
        scope.Set(Parameter, element.Parameter);
        scope.Set(Transform, element.Transform);
        if (element.Outline is not null)
            scope.Set(Outline, new OutlineWrapper { Path = element.Outline });
    }
}