using System.Numerics;
using System.Windows;
using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Graph.Context;
using Node.Localize;
using Node.ValueTypes;
using SkiaSharp;

namespace Node.Nodes.Generator.Outline;

// ジオメトリ群を要素ごとに処理するノード（ジオメトリ群に座標変換を適用）が、評価中コンテキスト（NodeGraph.Contexts）へ
// 保存した「処理中の要素」の値を、意味ごとのノードで取り出す。
// 取り出すキーは GeometryContextKeys の定数でノードごとに固定されており、ユーザーが名前を入力することはない。
// コンテキストが無い場合は、既定値（既定値の端子の値）を出力し、「取得できた」を偽にする。
// 値はスコープの外では保持されないため、スコープの外で評価されたときは常に既定値になる。

internal static class ContextValueReader
{
    /// <summary>座標として扱える型（Vector2、SKPoint、System.Windows.Point）から X・Y を取り出す。</summary>
    public static bool TryReadPoint(object? raw, out Vector2 point)
    {
        switch (raw)
        {
            case Vector2 vector:
                point = vector;
                return true;
            case SKPoint skPoint:
                point = new Vector2(skPoint.X, skPoint.Y);
                return true;
            case Point wpfPoint:
                point = new Vector2((float)wpfPoint.X, (float)wpfPoint.Y);
                return true;
            default:
                point = default;
                return false;
        }
    }
}

[Node(
    typeof(OutlineCategory),
    nameof(TextNode.GeometryIdNode),
    nameof(TextNode.GeometryIdNodeDescription), typeof(TextNode))]
public class GeometryIdNode : NodeLogic, IContextReaderNode
{
    [InputPort(nameof(TextNode.ContextFallbackLabel), nameof(TextNode.ContextFallbackDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = int.MinValue, Max = int.MaxValue, Digits = 0, Default = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Fallback
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.GeometryIdLabel), nameof(TextNode.GeometryIdDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Value
    {
        get => GetOutput<int>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ContextFoundLabel), nameof(TextNode.ContextFoundDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Found
    {
        get => GetOutput<bool>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var contexts = OwnerGraph?.Contexts;
        if (contexts is not null && contexts.TryGet<int>(GeometryContextKeys.Id, out var value))
        {
            Value = value;
            Found = true;
        }
        else
        {
            Value = Fallback;
            Found = false;
        }

        return Task.CompletedTask;
    }
}

[Node(
    typeof(OutlineCategory),
    nameof(TextNode.GeometryIndexNode),
    nameof(TextNode.GeometryIndexNodeDescription), typeof(TextNode))]
public class GeometryIndexNode : NodeLogic, IContextReaderNode
{
    [InputPort(nameof(TextNode.ContextFallbackLabel), nameof(TextNode.ContextFallbackDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = int.MinValue, Max = int.MaxValue, Digits = 0, Default = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Fallback
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.GeometryIndexLabel), nameof(TextNode.GeometryIndexDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Value
    {
        get => GetOutput<int>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ContextFoundLabel), nameof(TextNode.ContextFoundDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Found
    {
        get => GetOutput<bool>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var contexts = OwnerGraph?.Contexts;
        if (contexts is not null && contexts.TryGet<int>(GeometryContextKeys.Index, out var value))
        {
            Value = value;
            Found = true;
        }
        else
        {
            Value = Fallback;
            Found = false;
        }

        return Task.CompletedTask;
    }
}

[Node(
    typeof(OutlineCategory),
    nameof(TextNode.GeometryCountNode),
    nameof(TextNode.GeometryCountNodeDescription), typeof(TextNode))]
public class GeometryCountNode : NodeLogic, IContextReaderNode
{
    [InputPort(nameof(TextNode.ContextFallbackLabel), nameof(TextNode.ContextFallbackDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = int.MinValue, Max = int.MaxValue, Digits = 0, Default = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Fallback
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.GeometryCountLabel), nameof(TextNode.GeometryCountDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Value
    {
        get => GetOutput<int>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ContextFoundLabel), nameof(TextNode.ContextFoundDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Found
    {
        get => GetOutput<bool>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var contexts = OwnerGraph?.Contexts;
        if (contexts is not null && contexts.TryGet<int>(GeometryContextKeys.Count, out var value))
        {
            Value = value;
            Found = true;
        }
        else
        {
            Value = Fallback;
            Found = false;
        }

        return Task.CompletedTask;
    }
}

[Node(
    typeof(OutlineCategory),
    nameof(TextNode.GeometryPositionNode),
    nameof(TextNode.GeometryPositionNodeDescription), typeof(TextNode))]
public class GeometryPositionNode : NodeLogic, IContextReaderNode
{
    [InputPort(nameof(TextNode.ContextFallbackXLabel), nameof(TextNode.ContextFallbackDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float FallbackX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ContextFallbackYLabel), nameof(TextNode.ContextFallbackDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = -40000, Max = 40000, Default = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float FallbackY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.GeometryPositionXLabel), nameof(TextNode.GeometryPositionXDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float X
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.GeometryPositionYLabel), nameof(TextNode.GeometryPositionYDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Y
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ContextFoundLabel), nameof(TextNode.ContextFoundDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Found
    {
        get => GetOutput<bool>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var contexts = OwnerGraph?.Contexts;
        if (contexts is not null && contexts.TryGetValue(GeometryContextKeys.Position, out var raw) &&
            ContextValueReader.TryReadPoint(raw, out var point))
        {
            X = point.X;
            Y = point.Y;
            Found = true;
        }
        else
        {
            X = FallbackX;
            Y = FallbackY;
            Found = false;
        }

        return Task.CompletedTask;
    }
}

[Node(
    typeof(OutlineCategory),
    nameof(TextNode.GeometryRotationNode),
    nameof(TextNode.GeometryRotationNodeDescription), typeof(TextNode))]
public class GeometryRotationNode : NodeLogic, IContextReaderNode
{
    [InputPort(nameof(TextNode.ContextFallbackLabel), nameof(TextNode.ContextFallbackDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = -3600, Max = 3600, Default = 0, Unit = "deg")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Fallback
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.RotationLabel), nameof(TextNode.GeometryRotationDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Value
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ContextFoundLabel), nameof(TextNode.ContextFoundDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Found
    {
        get => GetOutput<bool>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var contexts = OwnerGraph?.Contexts;
        if (contexts is not null && contexts.TryGet<float>(GeometryContextKeys.Rotation, out var value))
        {
            Value = value;
            Found = true;
        }
        else
        {
            Value = Fallback;
            Found = false;
        }

        return Task.CompletedTask;
    }
}

[Node(
    typeof(OutlineCategory),
    nameof(TextNode.GeometryScaleNode),
    nameof(TextNode.GeometryScaleNodeDescription), typeof(TextNode))]
public class GeometryScaleNode : NodeLogic, IContextReaderNode
{
    [InputPort(nameof(TextNode.ContextFallbackXLabel), nameof(TextNode.ContextFallbackDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = -100, Max = 100, Default = 1)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float FallbackX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ContextFallbackYLabel), nameof(TextNode.ContextFallbackDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = -100, Max = 100, Default = 1)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float FallbackY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.GeometryScaleXLabel), nameof(TextNode.GeometryScaleXDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float X
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.GeometryScaleYLabel), nameof(TextNode.GeometryScaleYDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Y
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ContextFoundLabel), nameof(TextNode.ContextFoundDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Found
    {
        get => GetOutput<bool>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var contexts = OwnerGraph?.Contexts;
        if (contexts is not null && contexts.TryGetValue(GeometryContextKeys.Scale, out var raw) &&
            ContextValueReader.TryReadPoint(raw, out var scale))
        {
            X = scale.X;
            Y = scale.Y;
            Found = true;
        }
        else
        {
            X = FallbackX;
            Y = FallbackY;
            Found = false;
        }

        return Task.CompletedTask;
    }
}

[Node(
    typeof(OutlineCategory),
    nameof(TextNode.GeometryParameterNode),
    nameof(TextNode.GeometryParameterNodeDescription), typeof(TextNode))]
public class GeometryParameterNode : NodeLogic, IContextReaderNode
{
    [InputPort(nameof(TextNode.ContextFallbackLabel), nameof(TextNode.ContextFallbackDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = -1000000, Max = 1000000, Default = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Fallback
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.GeometryParameterLabel), nameof(TextNode.GeometryParameterDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Value
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ContextFoundLabel), nameof(TextNode.ContextFoundDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Found
    {
        get => GetOutput<bool>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var contexts = OwnerGraph?.Contexts;
        if (contexts is not null && contexts.TryGet<float>(GeometryContextKeys.Parameter, out var value))
        {
            Value = value;
            Found = true;
        }
        else
        {
            Value = Fallback;
            Found = false;
        }

        return Task.CompletedTask;
    }
}

[Node(
    typeof(OutlineCategory),
    nameof(TextNode.GeometryOutlineNode),
    nameof(TextNode.GeometryOutlineNodeDescription), typeof(TextNode))]
public class GeometryOutlineNode : NodeLogic, IContextReaderNode
{
    [OutputPort(nameof(TextNode.OutlineLabel), nameof(TextNode.GeometryOutlineOutputDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Output
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ContextFoundLabel), nameof(TextNode.ContextFoundDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Found
    {
        get => GetOutput<bool>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var contexts = OwnerGraph?.Contexts;
        OutlineWrapper? outline = null;
        if (contexts is not null && contexts.TryGetValue(GeometryContextKeys.Outline, out var raw))
            outline = raw switch
            {
                OutlineWrapper wrapper => wrapper,
                SKPath path => new OutlineWrapper { Path = path },
                _ => null
            };

        // コンテキストが保持しているパスの所有者は設定した側。ここでは参照を渡すだけで破棄しない。
        Output = outline;
        Found = outline is not null;
        return Task.CompletedTask;
    }
}