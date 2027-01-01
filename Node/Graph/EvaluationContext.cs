using YukkuriMovieMaker.Commons;
using YukkuriMovieMaker.Player.Video;

namespace Node.Graph;

public class EvaluationContext
{
    public EvaluationContext(
        IGraphicsDevicesAndContext devices,
        EffectDescription desc,
        bool createOutputPreviews = true)
    {
        Devices = devices;
        EffectDescription = desc;
        CreateOutputPreviews = createOutputPreviews;
    }

    public IGraphicsDevicesAndContext Devices { get; }
    public EffectDescription EffectDescription { get; }

    /// <summary>
    ///     Whether optional CPU-readable editor previews may be materialized during this evaluation.
    ///     Video-effect rendering disables this to avoid synchronously reading every intermediate
    ///     Direct2D image back to the CPU on each frame.
    /// </summary>
    public bool CreateOutputPreviews { get; }
}