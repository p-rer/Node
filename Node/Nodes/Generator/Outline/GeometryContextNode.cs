using System.Numerics;
using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Graph.Context;
using Node.Localize;
using Node.ValueTypes;

namespace Node.Nodes.Generator.Outline;

/// <summary>
///     ジオメトリ群を要素ごとに処理するノード（ジオメトリ群に座標変換を適用）が、
///     要素を処理している間だけ評価中コンテキストへ設定する値（<see cref="GeometryContextKeys" />）を、
///     辞書のように引いて端子から出力する。スコープの外で評価されたときは、すべて既定値を出力する。
///     値ごとに取り出す、ジオメトリID・ジオメトリ位置などの意味ごとのノードも同じキーを引く。
/// </summary>
[Node(
    typeof(OutlineCategory),
    nameof(TextNode.GeometryContextNode),
    nameof(TextNode.GeometryContextNodeDescription), typeof(TextNode))]
public class GeometryContextNode : NodeLogic, IContextReaderNode
{
    [OutputPort(nameof(TextNode.ContextFoundLabel), nameof(TextNode.ContextFoundDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Found
    {
        get => GetOutput<bool>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.GeometryIdLabel), nameof(TextNode.GeometryIdDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int GeometryId
    {
        get => GetOutput<int>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.GeometryIndexLabel), nameof(TextNode.GeometryIndexDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int GeometryIndex
    {
        get => GetOutput<int>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.GeometryCountLabel), nameof(TextNode.GeometryCountDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int GeometryCount
    {
        get => GetOutput<int>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.GeometryPositionXLabel), nameof(TextNode.GeometryPositionXDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float PositionX
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.GeometryPositionYLabel), nameof(TextNode.GeometryPositionYDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float PositionY
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.RotationLabel), nameof(TextNode.GeometryRotationDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float GeometryRotation
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.GeometryScaleXLabel), nameof(TextNode.GeometryScaleXDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float GeometryScaleX
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.GeometryScaleYLabel), nameof(TextNode.GeometryScaleYDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float GeometryScaleY
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.GeometryParameterLabel), nameof(TextNode.GeometryParameterDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float GeometryParameter
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.OutlineLabel), nameof(TextNode.GeometryOutlineOutputDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? GeometryOutline
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var contexts = OwnerGraph?.Contexts;

        Found = contexts?.Contains(GeometryContextKeys.Index) ?? false;
        GeometryId = Read(contexts, GeometryContextKeys.Id, 0);
        GeometryIndex = Read(contexts, GeometryContextKeys.Index, 0);
        GeometryCount = Read(contexts, GeometryContextKeys.Count, 0);

        var position = Read(contexts, GeometryContextKeys.Position, Vector2.Zero);
        PositionX = position.X;
        PositionY = position.Y;

        GeometryRotation = Read(contexts, GeometryContextKeys.Rotation, 0f);

        var scale = Read(contexts, GeometryContextKeys.Scale, Vector2.One);
        GeometryScaleX = scale.X;
        GeometryScaleY = scale.Y;

        GeometryParameter = Read(contexts, GeometryContextKeys.Parameter, 0f);
        GeometryOutline = Read<OutlineWrapper?>(contexts, GeometryContextKeys.Outline, null);
        return Task.CompletedTask;
    }

    private static T Read<T>(GraphContext? contexts, string name, T fallback)
    {
        return contexts is not null && contexts.TryGet<T>(name, out var value) && value is not null
            ? value
            : fallback;
    }
}