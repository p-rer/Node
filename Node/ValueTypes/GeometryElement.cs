using System.Numerics;
using SkiaSharp;

namespace Node.ValueTypes;

/// <summary>
///     ジオメトリ群の1要素。点群の1点、またはアウトライン群の1つの配置を表す。
/// </summary>
/// <param name="Id">要素の識別子。生成したノードが付ける連番で、座標変換を経ても変わらない。</param>
/// <param name="Transform">
///     要素のローカル座標からグループ座標への変換（System.Numerics の行ベクトル規約。a * b は a を先に適用する）。
///     平行移動成分が要素の位置、回転・拡大縮小・せん断の成分が要素の向きと大きさを表す。
/// </param>
/// <param name="Outline">
///     ローカル座標のアウトライン。点群の要素では null。
///     パスの所有者は生成したノードであり、要素は参照するだけで破棄しない。読み取り専用として扱うこと。
/// </param>
/// <param name="Parameter">生成元での位置を表す 0～1 の値（アウトラインから点群を作った場合は輪郭に沿った位置）。</param>
public readonly record struct GeometryElement(
    int Id,
    Matrix3x2 Transform,
    SKPath? Outline = null,
    float Parameter = 0f)
{
    /// <summary>グループ座標での要素の位置。</summary>
    public Vector2 Position => Transform.Translation;

    /// <summary>要素の回転角（度）。</summary>
    public float RotationDegrees => MathF.Atan2(Transform.M12, Transform.M11) * (180f / MathF.PI);

    /// <summary>要素のX軸・Y軸方向の拡大率（符号を除いた大きさ）。</summary>
    public Vector2 Scale => new(
        new Vector2(Transform.M11, Transform.M12).Length(),
        new Vector2(Transform.M21, Transform.M22).Length());

    /// <summary>Transform を Skia の行列へ変換する。</summary>
    public SKMatrix SkiaTransform => ToSkiaMatrix(Transform);

    public static SKMatrix ToSkiaMatrix(Matrix3x2 matrix)
    {
        return new SKMatrix
        {
            ScaleX = matrix.M11,
            SkewX = matrix.M21,
            TransX = matrix.M31,
            SkewY = matrix.M12,
            ScaleY = matrix.M22,
            TransY = matrix.M32,
            Persp0 = 0f,
            Persp1 = 0f,
            Persp2 = 1f
        };
    }
}