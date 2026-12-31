namespace Node.Graph.Port;

/// <summary>
///     Immutable CPU-side snapshot of a small output preview.
/// </summary>
internal sealed record OutputPreviewData(int Width, int Height, int Stride, byte[] Pixels);
