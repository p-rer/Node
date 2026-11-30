using System.ComponentModel.DataAnnotations;
using System.Numerics;
using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Graph.Context;
using Node.Localize;
using Node.ValueTypes;
using SkiaSharp;

namespace Node.Nodes.Generator.Outline;

public enum OutlinePlacementMode
{
    [Display(Name = nameof(TextNode.PlacementFull), ResourceType = typeof(TextNode))]
    Full,

    [Display(Name = nameof(TextNode.PlacementPositionRotation), ResourceType = typeof(TextNode))]
    PositionAndRotation,

    [Display(Name = nameof(TextNode.PlacementPositionOnly), ResourceType = typeof(TextNode))]
    PositionOnly
}

/// <summary>
///     ジオメトリ群の各要素にアウトラインを1つずつ配置し、アウトライン群として出力する。
///     要素のIDとパラメーターは引き継ぐ。
///     アウトラインの端子に、コンテキストを取り出すノード（<see cref="IContextReaderNode" />）から計算した値が上流でつながっている場合は、
///     要素ごとに評価中コンテキストのスコープを開き（<see cref="GeometryContextKeys" /> の値を設定）、
///     コンテキストに依存する上流ノードだけを再評価して、要素ごとのアウトラインを求める。出力の要素は、要素ごとの複製をそれぞれ参照する。
///     つながっていない場合、またはコンテキストに依存しない場合は、このノードが保持する1つの複製を全要素で共有して参照する。
/// </summary>
[Node(
    typeof(OutlineCategory),
    nameof(TextNode.PlaceOutlineNode),
    nameof(TextNode.PlaceOutlineNodeDescription), typeof(TextNode))]
public class PlaceOutlineOnPointsNode : NodeLogic
{
    private List<SKPath>? _elementPaths;
    private SKPath? _path;

    [InputPort(nameof(TextNode.PointCloudLabel), nameof(TextNode.PlacePointsDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Teal))]
    public GeometryGroupWrapper? Points
    {
        get => GetInput<GeometryGroupWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OutlineLabel), nameof(TextNode.PlaceOutlineInputDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Outline
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.PlacementModeLabel), nameof(TextNode.PlacementModeDescription),
        typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(OutlinePlacementMode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public OutlinePlacementMode Mode
    {
        get => GetInput<OutlinePlacementMode>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlineGroupLabel), nameof(TextNode.PlaceOutlineOutputDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Teal))]
    public OutlineGroupWrapper? Output
    {
        get => GetOutput<OutlineGroupWrapper>();
        set => SetOutput(value);
    }

    protected override async Task Calculate()
    {
        ReleasePaths();

        var points = await GetInputAsync<GeometryGroupWrapper>(nameof(Points)).ConfigureAwait(false);
        if (points is null)
        {
            Output = null;
            return;
        }

        var mode = await GetInputAsync<OutlinePlacementMode>(nameof(Mode)).ConfigureAwait(false);
        var source = points.Elements;
        var placed = new GeometryElement[source.Count];

        // 要素ごとに値が変わりうるのは、アウトラインの上流にコンテキストに依存するノードがある場合だけ。
        var graph = OwnerGraph;
        IReadOnlyList<NodeLogic> scopeNodes = [];
        if (graph is not null && source.Count > 0 && Inputs[nameof(Outline)].IsConnected)
            scopeNodes = ContextScopeAnalyzer.FindPerElementNodes(
                graph, this, [nameof(Outline)], [nameof(Points), nameof(Mode)]);

        if (graph is null || scopeNodes.Count == 0)
        {
            var outline = (await GetInputAsync<OutlineWrapper>(nameof(Outline)).ConfigureAwait(false))?.Path;
            if (outline is null)
            {
                Output = null;
                return;
            }

            // 上流のノードがパスを破棄しても出力が壊れないよう、このノードが複製を保持する。
            _path = new SKPath(outline);
            for (var i = 0; i < placed.Length; i++)
            {
                var element = source[i];
                placed[i] = new GeometryElement(element.Id, Place(element, mode), _path, element.Parameter);
            }
        }
        else
        {
            var paths = new List<SKPath>(source.Count);
            _elementPaths = paths;
            try
            {
                for (var i = 0; i < source.Count; i++)
                {
                    var element = source[i];
                    using var scope = graph.Contexts.BeginScope();
                    GeometryContextKeys.Publish(scope, element, i, source.Count);

                    // 前の要素（または以前の評価）で評価済みのキャッシュを捨て、今の要素のコンテキストで再評価させる。
                    foreach (var node in scopeNodes) node.ForceInvalidate();

                    // 上流のノードは次の要素の評価でパスを破棄するため、要素ごとにこのノードが複製を保持する。
                    var outline = (await GetInputAsync<OutlineWrapper>(nameof(Outline)).ConfigureAwait(false))?.Path;
                    SKPath? owned = null;
                    if (outline is not null)
                    {
                        owned = new SKPath(outline);
                        paths.Add(owned);
                    }

                    placed[i] = new GeometryElement(element.Id, Place(element, mode), owned, element.Parameter);
                }
            }
            catch
            {
                ReleasePaths();
                throw;
            }
            finally
            {
                // 最後の要素の値を残さない。スコープの外から評価されたときは、コンテキストなしの値になる。
                foreach (var node in scopeNodes) node.ForceInvalidate();
            }

            // 未評価のノードは Invalidate を下流へ伝えないため、上流が未評価のままだと、フレーム番号などの引数が変わっても
            // このノードが再評価されず、結果が固定される。スコープの外でもう一度評価し、上流を評価済みの状態に戻す。
            await GetInputAsync<OutlineWrapper>(nameof(Outline)).ConfigureAwait(false);

            // どの要素もアウトラインを得られなかった場合は、共通のアウトラインが無い場合と同じく出力しない。
            if (paths.Count == 0)
            {
                Output = null;
                return;
            }
        }

        Output = new OutlineGroupWrapper { Elements = placed };
    }

    private void ReleasePaths()
    {
        _path?.Dispose();
        _path = null;

        if (_elementPaths is null) return;
        foreach (var path in _elementPaths) path.Dispose();
        _elementPaths = null;
    }

    private static Matrix3x2 Place(in GeometryElement element, OutlinePlacementMode mode)
    {
        return mode switch
        {
            OutlinePlacementMode.PositionOnly => Matrix3x2.CreateTranslation(element.Position),
            OutlinePlacementMode.PositionAndRotation =>
                Matrix3x2.CreateRotation(element.RotationDegrees * (MathF.PI / 180f)) *
                Matrix3x2.CreateTranslation(element.Position),
            _ => element.Transform
        };
    }

    public override void Dispose()
    {
        ReleasePaths();
        base.Dispose();
    }
}