using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using Node.ValueTypes;
using SkiaSharp;
using Vortice;
using Vortice.Direct2D1;
using Vortice.DXGI;
using Vortice.Mathematics;
using AlphaMode = Vortice.DCommon.AlphaMode;
using Color = System.Windows.Media.Color;
using PixelFormat = Vortice.DCommon.PixelFormat;

namespace Node.Graph.Port;

/// <summary>
///     Creates bounded CPU snapshots from evaluated Direct2D outputs.
///     This is called from the normal evaluation path, never from tooltip interaction.
/// </summary>
internal static class OutputPreviewRenderer
{
    private const int MaximumWidth = 240;
    private const int MaximumHeight = 144;

    private static readonly PixelFormat PreviewPixelFormat =
        new(Format.B8G8R8A8_UNorm, AlphaMode.Premultiplied);

    public static OutputPreviewData? Create(object? value, EvaluationContext? evaluationContext)
    {
        if (evaluationContext?.CreateOutputPreviews == false)
            return null;

        try
        {
            if (value is OutlineWrapper { Path: { } outline })
                return RenderOutline(outline);
            if (evaluationContext is null) return null;

            return value switch
            {
                ImageWrapper { Image: { } image } when image.NativePointer != nint.Zero =>
                    RenderImage(evaluationContext, image),
                MaskWrapper { Mask: { } mask } when mask.NativePointer != nint.Zero =>
                    RenderImage(evaluationContext, mask),
                BrushWrapper { Brush: { } brush } when brush.NativePointer != nint.Zero =>
                    RenderBrush(evaluationContext, brush),
                _ => null
            };
        }
        catch (Exception exception)
        {
            // A preview is an optional UI branch and must not fail the graph evaluation.
            Debug.WriteLine($"Output preview failed: {exception}");
            return null;
        }
    }

    private static OutputPreviewData? RenderOutline(SKPath path)
    {
        var bounds = path.Bounds;
        if (!float.IsFinite(bounds.Left) || !float.IsFinite(bounds.Top) ||
            !float.IsFinite(bounds.Right) || !float.IsFinite(bounds.Bottom))
            return null;

        const float padding = 10f;
        var sourceWidth = Math.Max(bounds.Width, 1f);
        var sourceHeight = Math.Max(bounds.Height, 1f);
        var scale = Math.Min(
            (MaximumWidth - padding * 2f) / sourceWidth,
            (MaximumHeight - padding * 2f) / sourceHeight);
        if (!float.IsFinite(scale) || scale <= 0) return null;

        var width = Math.Clamp((int)Math.Ceiling(sourceWidth * scale + padding * 2f), 1, MaximumWidth);
        var height = Math.Clamp((int)Math.Ceiling(sourceHeight * scale + padding * 2f), 1, MaximumHeight);
        var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(info);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.Translate(padding - bounds.Left * scale, padding - bounds.Top * scale);
        canvas.Scale(scale);

        using var paint = new SKPaint
        {
            Color = ToSkColor(SystemColors.ControlTextColor),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2f / scale,
            StrokeCap = SKStrokeCap.Round,
            StrokeJoin = SKStrokeJoin.Round,
            IsAntialias = true
        };
        canvas.DrawPath(path, paint);
        canvas.Flush();

        var stride = bitmap.RowBytes;
        var pixels = new byte[checked(stride * height)];
        Marshal.Copy(bitmap.GetPixels(), pixels, 0, pixels.Length);
        return new OutputPreviewData(width, height, stride, pixels);
    }

    private static SKColor ToSkColor(Color color)
    {
        return new SKColor(color.R, color.G, color.B, color.A);
    }

    private static OutputPreviewData? RenderImage(EvaluationContext evaluationContext, ID2D1Image image)
    {
        using var context = CreateOffscreenContext(evaluationContext);
        var bounds = context.GetImageLocalBounds(image);
        var sourceWidth = bounds.Right - bounds.Left;
        var sourceHeight = bounds.Bottom - bounds.Top;
        if (!float.IsFinite(sourceWidth) || !float.IsFinite(sourceHeight) ||
            sourceWidth <= 0 || sourceHeight <= 0)
            return null;

        var scale = Math.Min(1f, Math.Min(MaximumWidth / sourceWidth, MaximumHeight / sourceHeight));
        var width = Math.Clamp((int)Math.Ceiling(sourceWidth * scale), 1, MaximumWidth);
        var height = Math.Clamp((int)Math.Ceiling(sourceHeight * scale), 1, MaximumHeight);
        using var target = CreateTarget(context, width, height);
        DrawCheckerboard(context, width, height);
        context.Transform = Matrix3x2.CreateTranslation(-bounds.Left, -bounds.Top) *
                            Matrix3x2.CreateScale(scale);
        context.DrawImage(image, null, null, InterpolationMode.HighQualityCubic, CompositeMode.SourceOver);
        context.Transform = Matrix3x2.Identity;
        context.EndDraw();
        return ReadBack(context, target, width, height);
    }

    private static OutputPreviewData? RenderBrush(EvaluationContext evaluationContext, ID2D1Brush brush)
    {
        using var context = CreateOffscreenContext(evaluationContext);
        const int width = 180;
        const int height = 96;
        using var target = CreateTarget(context, width, height);
        DrawCheckerboard(context, width, height);
        context.FillRectangle(new RawRectF(8, 8, width - 16, height - 16), brush);
        context.EndDraw().CheckError();
        return ReadBack(context, target, width, height);
    }

    private static ID2D1DeviceContext CreateOffscreenContext(EvaluationContext evaluationContext)
    {
        using var device = evaluationContext.Devices.DeviceContext.Device;
        return device.CreateDeviceContext();
    }

    private static ID2D1Bitmap1 CreateTarget(ID2D1DeviceContext context, int width, int height)
    {
        var properties = new BitmapProperties1(
            PreviewPixelFormat, 96, 96, BitmapOptions.Target);
        var target = context.CreateBitmap(new SizeI(width, height), properties);
        context.Target = target;
        context.BeginDraw();
        context.Clear(new Color4(0, 0, 0, 0));
        return target;
    }

    private static void DrawCheckerboard(ID2D1DeviceContext context, int width, int height)
    {
        using var light = context.CreateSolidColorBrush(new Color4(0.72f, 0.72f, 0.72f, 1));
        using var dark = context.CreateSolidColorBrush(new Color4(0.42f, 0.42f, 0.42f, 1));
        const int cell = 6;
        for (var y = 0; y < height; y += cell)
        for (var x = 0; x < width; x += cell)
        {
            var brush = ((x / cell + y / cell) & 1) == 0 ? light : dark;
            context.FillRectangle(
                new RawRectF(x, y, x + Math.Min(cell, width - x), y + Math.Min(cell, height - y)),
                brush);
        }
    }

    private static OutputPreviewData ReadBack(
        ID2D1DeviceContext context, ID2D1Bitmap1 target, int width, int height)
    {
        context.Target = null;
        using var readable = context.CreateBitmap(
            new SizeI(width, height),
            new BitmapProperties1(
                PreviewPixelFormat, 96, 96, BitmapOptions.CpuRead | BitmapOptions.CannotDraw));
        readable.CopyFromBitmap(target);
        var mapped = readable.Map(MapOptions.Read);
        try
        {
            var stride = checked(width * 4);
            var pixels = new byte[checked(stride * height)];
            for (var y = 0; y < height; y++)
                Marshal.Copy(IntPtr.Add(mapped.Bits, checked(y * mapped.Pitch)), pixels, y * stride, stride);
            return new OutputPreviewData(width, height, stride, pixels);
        }
        finally
        {
            readable.Unmap();
        }
    }
}