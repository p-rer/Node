using System.ComponentModel.DataAnnotations;
using System.Numerics;
using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.ValueTypes;
using SkiaSharp;

namespace Node.Nodes.Generator.Outline;

public enum PointSamplingMode
{
    [Display(Name = nameof(TextNode.SamplingSpacing), ResourceType = typeof(TextNode))]
    Spacing,

    [Display(Name = nameof(TextNode.SamplingCount), ResourceType = typeof(TextNode))]
    Count,

    [Display(Name = nameof(TextNode.SamplingVertices), ResourceType = typeof(TextNode))]
    Vertices
}

/// <summary>
///     アウトラインに沿って点を並べ、位置と向き（輪郭の接線方向）を持つ点群を作る。
///     点のIDは並べた順の連番（0始まり）、パラメーターは輪郭に沿った位置（0～1）になる。
/// </summary>
[Node(
    typeof(OutlineCategory),
    nameof(TextNode.OutlineToPointCloudNode),
    nameof(TextNode.OutlineToPointCloudNodeDescription), typeof(TextNode))]
public class OutlineToPointCloudNode : NodeLogic
{
    /// <summary>1回の生成で作る点の上限。間隔が極端に小さい場合などに、メモリと計算時間が際限なく増えるのを防ぐ。</summary>
    private const int MaxPoints = 100_000;

    private const float Epsilon = 1e-3f;

    [InputPort(nameof(TextNode.OutlineLabel), nameof(TextNode.OutlineToPointCloudInputDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Outline
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.SamplingModeLabel), nameof(TextNode.SamplingModeDescription),
        typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(PointSamplingMode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public PointSamplingMode Mode
    {
        get => GetInput<PointSamplingMode>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.SpacingLabel), nameof(TextNode.SpacingDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.01f, Max = 40000, Default = 20)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Spacing
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.PointCountLabel), nameof(TextNode.PointCountDescription),
        typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = MaxPoints, Digits = 0, Default = 32)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Count
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.PointCloudLabel), nameof(TextNode.OutlineToPointCloudOutputDescription),
        typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Teal))]
    public PointCloudWrapper? Output
    {
        get => GetOutput<PointCloudWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var path = Outline?.Path;
        if (path is null)
        {
            Output = null;
            return Task.CompletedTask;
        }

        var elements = new List<GeometryElement>();
        var mode = Mode;
        if (mode == PointSamplingMode.Vertices)
        {
            SampleVertices(path, elements);
        }
        else
        {
            var spacing = Spacing;
            if (!float.IsFinite(spacing) || spacing < 0.01f) spacing = 0.01f;
            SampleAlongContours(path, mode, spacing, Math.Max(1, Count), elements);
        }

        Output = new PointCloudWrapper { Elements = elements.ToArray() };
        return Task.CompletedTask;
    }

    private static void SampleAlongContours(
        SKPath path, PointSamplingMode mode, float spacing, int count, List<GeometryElement> elements)
    {
        using var measure = new SKPathMeasure(path);
        do
        {
            var length = measure.Length;
            if (length <= 0f) continue;
            var closed = measure.IsClosed;

            if (mode == PointSamplingMode.Count)
                for (var i = 0; i < count; i++)
                {
                    // 閉じた輪郭は始点と終点が重なるため、終点の位置には点を置かない。
                    var t = closed ? i / (float)count : count == 1 ? 0f : i / (float)(count - 1);
                    if (!AddPoint(measure, t * length, length, elements)) return;
                }
            else
                for (var k = 0;; k++)
                {
                    var distance = k * spacing;
                    if (closed ? distance >= length - Epsilon : distance > length + Epsilon) break;
                    if (!AddPoint(measure, Math.Min(distance, length), length, elements)) return;
                }
        } while (measure.NextContour());
    }

    /// <returns>続けて点を追加できる場合は true。上限に達した場合は false。</returns>
    private static bool AddPoint(SKPathMeasure measure, float distance, float length, List<GeometryElement> elements)
    {
        if (elements.Count >= MaxPoints) return false;
        if (!measure.GetPositionAndTangent(distance, out var position, out var tangent)) return true;

        var angle = MathF.Atan2(tangent.Y, tangent.X);
        var transform = Matrix3x2.CreateRotation(angle) * Matrix3x2.CreateTranslation(position.X, position.Y);
        elements.Add(new GeometryElement(elements.Count, transform, null, distance / length));
        return true;
    }

    private static void SampleVertices(SKPath path, List<GeometryElement> elements)
    {
        var contour = new List<SKPoint>();
        var closed = false;
        var points = new SKPoint[4];
        using var iterator = path.CreateIterator(false);
        SKPathVerb verb;

        while ((verb = iterator.Next(points)) != SKPathVerb.Done)
            switch (verb)
            {
                case SKPathVerb.Move:
                    AddContourVertices(contour, closed, elements);
                    contour.Clear();
                    closed = false;
                    contour.Add(points[0]);
                    break;
                case SKPathVerb.Line:
                    contour.Add(points[1]);
                    break;
                case SKPathVerb.Quad:
                case SKPathVerb.Conic:
                    contour.Add(points[2]);
                    break;
                case SKPathVerb.Cubic:
                    contour.Add(points[3]);
                    break;
                case SKPathVerb.Close:
                    closed = true;
                    break;
            }

        AddContourVertices(contour, closed, elements);
    }

    /// <summary>
    ///     1本の輪郭の頂点を点として追加する。向きは次の頂点へ向かう方向（最後の頂点は直前からの方向）、
    ///     パラメーターは頂点を結んだ折れ線に沿った位置（0～1）。
    /// </summary>
    private static void AddContourVertices(List<SKPoint> contour, bool closed, List<GeometryElement> elements)
    {
        // 閉じた輪郭は、終点を始点へ戻す線分によって始点と同じ頂点が末尾に付くことがある。
        if (closed && contour.Count > 1 && Distance(contour[^1], contour[0]) < Epsilon)
            contour.RemoveAt(contour.Count - 1);

        var n = contour.Count;
        if (n == 0) return;

        var cumulative = new float[n];
        for (var i = 1; i < n; i++)
            cumulative[i] = cumulative[i - 1] + Distance(contour[i - 1], contour[i]);
        var total = cumulative[n - 1] + (closed && n > 1 ? Distance(contour[n - 1], contour[0]) : 0f);

        for (var i = 0; i < n; i++)
        {
            if (elements.Count >= MaxPoints) return;

            var angle = 0f;
            if (n > 1)
            {
                float dx, dy;
                if (i + 1 < n)
                {
                    dx = contour[i + 1].X - contour[i].X;
                    dy = contour[i + 1].Y - contour[i].Y;
                }
                else if (closed)
                {
                    dx = contour[0].X - contour[i].X;
                    dy = contour[0].Y - contour[i].Y;
                }
                else
                {
                    dx = contour[i].X - contour[i - 1].X;
                    dy = contour[i].Y - contour[i - 1].Y;
                }

                if (dx != 0f || dy != 0f) angle = MathF.Atan2(dy, dx);
            }

            var transform = Matrix3x2.CreateRotation(angle) *
                            Matrix3x2.CreateTranslation(contour[i].X, contour[i].Y);
            var parameter = total > 0f ? cumulative[i] / total : 0f;
            elements.Add(new GeometryElement(elements.Count, transform, null, parameter));
        }
    }

    private static float Distance(SKPoint a, SKPoint b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return MathF.Sqrt(dx * dx + dy * dy);
    }
}