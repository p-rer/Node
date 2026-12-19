using System.Numerics;
using Vortice.Direct2D1;
using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Plugin;
using YukkuriMovieMaker.Plugin.FileSource;

namespace Node.Utility;

public static class ImageLoader
{
    public static ID2D1Image LoadImage(IGraphicsDevicesAndContext context, string filePath)
    {
        var device = context.CreateContext();
        var dc = device.DeviceContext;
        using var source = ImageFileSourceFactory.Create(device, filePath) ??
                           new ImageFileSource(dc.CreateEmptyBitmap());
        var commandList = dc.CreateCommandList();
        try
        {
            using var previousTarget = dc.Target;
            try
            {
                dc.Target = commandList;
                dc.BeginDraw();
                try
                {
                    var size = source.Output.Size;
                    dc.DrawImage(source.Output,
                        new Vector2((int)((0f - size.Width) / 2f), (int)((0f - size.Height) / 2f)));
                }
                finally
                {
                    dc.EndDraw();
                }
            }
            finally
            {
                dc.Target = previousTarget;
            }

            commandList.Close();
            return commandList;
        }
        catch
        {
            commandList.Dispose();
            throw;
        }
    }

    public static VideoLoader? CreateVideoLoader(IGraphicsDevicesAndContext context, string filePath)
    {
        var device = context.CreateContext();

        var source = VideoFileSourceFactory.Create(device, filePath);
        if (source == null) return null;

        var length = source.Duration;
        var frameCount = source.GetFrameIndex(length);
        var fps = length.TotalSeconds > 0 ? frameCount / length.TotalSeconds : 0.0;
        return new VideoLoader(source, frameCount, fps);
    }

    public class VideoLoader(IVideoFileSource source, int length, double fps) : IDisposable
    {
        public double Fps => fps;
        public int Length => length;

        public void Dispose()
        {
            source.Dispose();
        }

        public ID2D1Image LoadImage(int frame)
        {
            var seconds = fps > 0 && double.IsFinite(fps) ? frame / fps : 0.0;
            var time = TimeSpan.FromSeconds(Math.Max(0.0, seconds));
            source.Update(time);
            return source.Output;
        }
    }
}