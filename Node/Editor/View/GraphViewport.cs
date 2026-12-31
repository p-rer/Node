using System.Windows;

namespace Node.Editor.View;

/// <summary>
/// Converts the screen-space graph viewport into canvas coordinates for node culling.
/// The overscan keeps nearby nodes realized while panning and avoids edge pop-in.
/// </summary>
internal static class GraphViewport
{
    internal static Rect GetVisibleCanvasBounds(
        double viewportWidth,
        double viewportHeight,
        double zoom,
        double panX,
        double panY,
        double overscanPixels = 320)
    {
        if (!double.IsFinite(viewportWidth) || !double.IsFinite(viewportHeight) ||
            !double.IsFinite(zoom) || !double.IsFinite(panX) || !double.IsFinite(panY) ||
            viewportWidth <= 0 || viewportHeight <= 0 || zoom <= 0 ||
            !double.IsFinite(overscanPixels) || overscanPixels < 0)
            return Rect.Empty;

        var left = -panX / zoom;
        var top = -panY / zoom;
        var bounds = new Rect(left, top, viewportWidth / zoom, viewportHeight / zoom);
        var overscan = overscanPixels / zoom;
        bounds.Inflate(overscan, overscan);
        return bounds;
    }

    internal static bool Intersects(Rect nodeBounds, Rect visibleBounds)
    {
        return !nodeBounds.IsEmpty && !visibleBounds.IsEmpty &&
               nodeBounds.Width >= 0 && nodeBounds.Height >= 0 &&
               visibleBounds.IntersectsWith(nodeBounds);
    }
}
