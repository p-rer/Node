using System.ComponentModel.DataAnnotations;
using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.ValueTypes;
using SkiaSharp;

namespace Node.Nodes.Generator.Outline;

public enum OutlineRealizeMode
{
    [Display(Name = nameof(TextNode.RealizeMerge), ResourceType = typeof(TextNode))]
    Merge,

    [Display(Name = nameof(TextNode.RealizeUnion), ResourceType = typeof(TextNode))]
    Union
}

/// <summary>
///     アウトライン群の各アウトラインに要素の変換を適用し、1つのアウトラインにまとめる。
///     アウトラインを持たない要素（点群の要素など）は無視する。
/// </summary>
[Node(
    typeof(OutlineCategory),
    nameof(TextNode.RealizeOutlineGroupNode),
    nameof(TextNode.RealizeOutlineGroupNodeDescription), typeof(TextNode))]
public class RealizeOutlineGroupNode : NodeLogic
{
    private SKPath? _path;

    [InputPort(nameof(TextNode.OutlineGroupLabel), nameof(TextNode.RealizeInputDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Teal))]
    public GeometryGroupWrapper? Geometry
    {
        get => GetInput<GeometryGroupWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RealizeModeLabel), nameof(TextNode.RealizeModeDescription),
        typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(OutlineRealizeMode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public OutlineRealizeMode Mode
    {
        get => GetInput<OutlineRealizeMode>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlineLabel), nameof(TextNode.RealizeOutputDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        _path?.Dispose();
        _path = null;

        var geometry = Geometry;
        if (geometry is null)
        {
            Output = null;
            return Task.CompletedTask;
        }

        var union = Mode == OutlineRealizeMode.Union;
        var result = new SKPath();
        foreach (var element in geometry.Elements)
        {
            if (element.Outline is null) continue;

            using var placed = new SKPath(element.Outline);
            placed.Transform(element.SkiaTransform);

            if (union)
            {
                var merged = new SKPath();
                if (result.Op(placed, SKPathOp.Union, merged))
                {
                    result.Dispose();
                    result = merged;
                    continue;
                }

                // 合成に失敗した場合は、そのまま連結する。
                merged.Dispose();
            }

            result.AddPath(placed);
        }

        _path = result;
        Output = new OutlineWrapper { Path = _path };
        return Task.CompletedTask;
    }

    public override void Dispose()
    {
        _path?.Dispose();
        _path = null;
        base.Dispose();
    }
}