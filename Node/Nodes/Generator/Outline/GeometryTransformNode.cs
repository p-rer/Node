using System.ComponentModel.DataAnnotations;
using System.Numerics;
using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Graph.Context;
using Node.Localize;
using Node.ValueTypes;

namespace Node.Nodes.Generator.Outline;

public enum GeometryTransformSpace
{
    [Display(Name = nameof(TextNode.TransformSpaceGroup), ResourceType = typeof(TextNode))]
    Group,

    [Display(Name = nameof(TextNode.TransformSpaceLocal), ResourceType = typeof(TextNode))]
    Local
}

/// <summary>
///     ジオメトリ群の各要素へ座標変換を適用する。
///     変換の値の端子に、コンテキストを取り出すノード（<see cref="IContextReaderNode" />）から計算した値がつながっている場合は、
///     要素ごとに評価中コンテキストのスコープを開き（<see cref="GeometryContextKeys" /> の値を設定）、
///     コンテキストに依存する上流ノードだけを再評価して、要素ごとの変換を求める。
///     つながっていない場合、またはコンテキストに依存しない値がつながっている場合は、全要素に同じ変換を適用する。
///     変換は「基準点を原点へ → 拡大縮小 → せん断 → 回転 → 基準点を戻す → 移動」の順に合成する。
/// </summary>
[Node(
    typeof(OutlineCategory),
    nameof(TextNode.GeometryTransformNode),
    nameof(TextNode.GeometryTransformNodeDescription), typeof(TextNode))]
public class GeometryTransformNode : NodeLogic
{
    /// <summary>要素ごとに値を変えられる端子。</summary>
    private static readonly string[] PerElementPorts =
    [
        nameof(TranslateX), nameof(TranslateY), nameof(ScaleX), nameof(ScaleY), nameof(Rotation),
        nameof(SkewX), nameof(SkewY), nameof(OriginX), nameof(OriginY)
    ];

    [InputPort(nameof(TextNode.GeometryGroupLabel), nameof(TextNode.GeometryTransformInputDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Teal))]
    public GeometryGroupWrapper? Geometry
    {
        get => GetInput<GeometryGroupWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TransformSpaceLabel), nameof(TextNode.TransformSpaceDescription),
        typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(GeometryTransformSpace))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public GeometryTransformSpace Space
    {
        get => GetInput<GeometryTransformSpace>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TransformMoveXLabel), nameof(TextNode.TransformMoveXDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float TranslateX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TransformMoveYLabel), nameof(TextNode.TransformMoveYDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float TranslateY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TransformScaleXLabel), nameof(TextNode.TransformScaleXDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = -100, Max = 100, Default = 1)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float ScaleX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TransformScaleYLabel), nameof(TextNode.TransformScaleYDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = -100, Max = 100, Default = 1)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float ScaleY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RotationLabel), nameof(TextNode.TransformRotationDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = -3600, Max = 3600, Default = 0, Unit = "deg")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Rotation
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TransformSkewXLabel), nameof(TextNode.TransformSkewXDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = -10, Max = 10, Default = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float SkewX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TransformSkewYLabel), nameof(TextNode.TransformSkewYDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = -10, Max = 10, Default = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float SkewY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TransformOriginXLabel), nameof(TextNode.TransformOriginXDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float OriginX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TransformOriginYLabel), nameof(TextNode.TransformOriginYDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float OriginY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.GeometryGroupLabel), nameof(TextNode.GeometryTransformOutputDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Teal))]
    public GeometryGroupWrapper? Output
    {
        get => GetOutput<GeometryGroupWrapper>();
        set => SetOutput(value);
    }

    protected override async Task Calculate()
    {
        var geometry = await GetInputAsync<GeometryGroupWrapper>(nameof(Geometry)).ConfigureAwait(false);
        if (geometry is null)
        {
            Output = null;
            return;
        }

        var space = await GetInputAsync<GeometryTransformSpace>(nameof(Space)).ConfigureAwait(false);
        var elements = geometry.Elements;
        var result = new GeometryElement[elements.Count];

        // 要素ごとに値が変わりうるのは、変換の端子にコンテキストに依存するノードがつながっている場合だけ。
        var graph = OwnerGraph;
        IReadOnlyList<NodeLogic> scopeNodes = [];
        if (graph is not null && elements.Count > 0 && PerElementPorts.Any(name => Inputs[name].IsConnected))
            scopeNodes = ContextScopeAnalyzer.FindPerElementNodes(graph, this, PerElementPorts, [nameof(Geometry)]);

        if (graph is null || scopeNodes.Count == 0)
        {
            var matrix = await ReadMatrixAsync().ConfigureAwait(false);
            for (var i = 0; i < result.Length; i++)
                result[i] = Apply(elements[i], matrix, space);
        }
        else
        {
            try
            {
                for (var i = 0; i < elements.Count; i++)
                {
                    var element = elements[i];
                    using var scope = graph.Contexts.BeginScope();
                    GeometryContextKeys.Publish(scope, element, i, elements.Count);

                    // 前の要素（または以前の評価）で評価済みのキャッシュを捨て、今の要素のコンテキストで再評価させる。
                    foreach (var node in scopeNodes) node.ForceInvalidate();

                    var matrix = await ReadMatrixAsync().ConfigureAwait(false);
                    result[i] = Apply(element, matrix, space);
                }
            }
            finally
            {
                // 最後の要素の値を残さない。スコープの外から評価されたときは、コンテキストなしの値になる。
                foreach (var node in scopeNodes) node.ForceInvalidate();
            }

            // 未評価のノードは Invalidate を下流へ伝えないため、上流が未評価のままだと、フレーム番号などの引数が変わっても
            // このノードが再評価されず、結果が固定される。スコープの外でもう一度評価し、上流を評価済みの状態に戻す。
            await ReadMatrixAsync().ConfigureAwait(false);
        }

        Output = geometry.WithElements(result);
    }

    private async Task<Matrix3x2> ReadMatrixAsync()
    {
        var translateX = await GetInputAsync<float>(nameof(TranslateX)).ConfigureAwait(false);
        var translateY = await GetInputAsync<float>(nameof(TranslateY)).ConfigureAwait(false);
        var scaleX = await GetInputAsync<float>(nameof(ScaleX)).ConfigureAwait(false);
        var scaleY = await GetInputAsync<float>(nameof(ScaleY)).ConfigureAwait(false);
        var rotation = await GetInputAsync<float>(nameof(Rotation)).ConfigureAwait(false);
        var skewX = await GetInputAsync<float>(nameof(SkewX)).ConfigureAwait(false);
        var skewY = await GetInputAsync<float>(nameof(SkewY)).ConfigureAwait(false);
        var originX = await GetInputAsync<float>(nameof(OriginX)).ConfigureAwait(false);
        var originY = await GetInputAsync<float>(nameof(OriginY)).ConfigureAwait(false);

        // System.Numerics は行ベクトル規約で、a * b は a を先に適用する。
        // せん断は Skia の SKMatrix.CreateSkew と同じく x' = x + skewX * y、y' = y + skewY * x。
        return Matrix3x2.CreateTranslation(-originX, -originY)
               * Matrix3x2.CreateScale(scaleX, scaleY)
               * new Matrix3x2(1f, skewY, skewX, 1f, 0f, 0f)
               * Matrix3x2.CreateRotation(rotation * (MathF.PI / 180f))
               * Matrix3x2.CreateTranslation(originX, originY)
               * Matrix3x2.CreateTranslation(translateX, translateY);
    }

    private static GeometryElement Apply(in GeometryElement element, Matrix3x2 matrix, GeometryTransformSpace space)
    {
        // グループ座標: 要素をグループ座標へ置いたあとで変換する。ローカル座標: 要素自身の座標系で変換してから置く。
        var transform = space == GeometryTransformSpace.Local
            ? matrix * element.Transform
            : element.Transform * matrix;
        return element with { Transform = transform };
    }
}