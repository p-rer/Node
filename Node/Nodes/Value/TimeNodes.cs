using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;

namespace Node.Nodes.Value;

[Node(typeof(TimeCategory), nameof(TextNode.SceneTimeNode), nameof(TextNode.SceneTimeNodeDescription),
    typeof(TextNode))]
public class SceneTimeNode : NodeLogic
{
    [OutputPort(nameof(TextNode.FrameIndexLabel), nameof(TextNode.SceneFrameDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Frame
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.SecondsLabel), nameof(TextNode.SceneSecondsDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Seconds
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.DurationFramesLabel), nameof(TextNode.DurationFramesDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float DurationFrames
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.DurationSecondsLabel), nameof(TextNode.DurationSecondsDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float DurationSeconds
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ProgressLabel), nameof(TextNode.SceneProgressDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Progress
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.FpsLabel), nameof(TextNode.FpsDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Fps
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var desc = EvaluationContext?.EffectDescription;
        if (desc is null)
        {
            Frame = 0f;
            Seconds = 0f;
            DurationFrames = 0f;
            DurationSeconds = 0f;
            Progress = 0f;
            Fps = 60f;
            return Task.CompletedTask;
        }

        var fps = desc.FPS > 0 ? desc.FPS : 60;
        var frame = desc.ItemPosition.Frame;
        var length = desc.ItemDuration.Frame;
        Frame = frame;
        Seconds = (float)(frame / (double)fps);
        DurationFrames = length;
        DurationSeconds = (float)(length / (double)fps);
        Progress = length > 0 ? Math.Clamp((float)(frame / (double)length), 0f, 1f) : 0f;
        Fps = fps;
        return Task.CompletedTask;
    }
}

[Node(typeof(TimeCategory), nameof(TextNode.BeatClockNode), nameof(TextNode.BeatClockNodeDescription),
    typeof(TextNode))]
public class BeatClockNode : NodeLogic
{
    [InputPort(nameof(TextNode.SecondsLabel), nameof(TextNode.TimeSecondsInputDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Seconds
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.BpmLabel), nameof(TextNode.BpmDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 600, Default = 120f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Bpm
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OffsetLabel), nameof(TextNode.OffsetDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1000, Max = 1000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float OffsetSeconds
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.SubdivisionLabel), nameof(TextNode.SubdivisionDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.0625f, Max = 32f, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Subdivision
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.BeatLabel), nameof(TextNode.BeatDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Beat
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.BeatIndexLabel), nameof(TextNode.BeatIndexDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int BeatIndex
    {
        get => GetOutput<int>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.BeatPhaseLabel), nameof(TextNode.BeatPhaseDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float BeatPhase
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.BeatPulseLabel), nameof(TextNode.BeatPulseDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float BeatPulse
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var bpm = MathF.Max(1f, Bpm);
        var sub = MathF.Max(0.01f, Subdivision);
        var beat = (Seconds - OffsetSeconds) * (bpm / 60f) * sub;
        var floor = MathF.Floor(beat);
        var phase = beat - floor;
        Beat = beat;
        BeatIndex = (int)floor;
        BeatPhase = phase;
        BeatPulse = MathF.Pow(1f - phase, 4f);
        return Task.CompletedTask;
    }
}

[Node(typeof(TimeCategory), nameof(TextNode.TimeLoopNode), nameof(TextNode.TimeLoopNodeDescription), typeof(TextNode))]
public class TimeLoopNode : NodeLogic
{
    [InputPort(nameof(TextNode.TimeParameterLabel), nameof(TextNode.TimeParameterDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1000000, Max = 1000000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Time
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.PeriodLabel), nameof(TextNode.PeriodDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.001f, Max = 100000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Period
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.PingPongModeLabel), nameof(TextNode.PingPongModeDescription), typeof(TextNode))]
    [BoolPortControl(Default = false)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool PingPong
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float LoopedTime
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.LoopIndexLabel), nameof(TextNode.LoopIndexDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int LoopIndex
    {
        get => GetOutput<int>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ProgressLabel), nameof(TextNode.ProgressDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Progress
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var p = float.IsFinite(Period) ? MathF.Max(0.0001f, Period) : 1f;
        var t = float.IsFinite(Time) ? Time : 0f;
        var cycles = Math.Floor(t / (double)p);
        var idx = (int)Math.Clamp(cycles, int.MinValue, int.MaxValue);
        var rem = (float)(t - cycles * p);
        if (PingPong && (idx & 1) != 0)
            rem = p - rem;

        LoopedTime = rem;
        LoopIndex = idx;
        Progress = Math.Clamp(rem / p, 0f, 1f);
        return Task.CompletedTask;
    }
}

[Node(typeof(TimeCategory), nameof(TextNode.PulseWaveNode), nameof(TextNode.PulseWaveNodeDescription),
    typeof(TextNode))]
public class PulseWaveNode : NodeLogic
{
    [InputPort(nameof(TextNode.TimeParameterLabel), nameof(TextNode.TimeParameterDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1000000, Max = 1000000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Time
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.PeriodLabel), nameof(TextNode.PeriodDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.001f, Max = 100000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Period
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.DutyCycleLabel), nameof(TextNode.DutyCycleDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1, Default = 0.5f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float DutyCycle
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.PhaseLabel), nameof(TextNode.PhaseDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100, Max = 100, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Phase
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Value
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.BoolValueLabel), nameof(TextNode.BoolValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Active
    {
        get => GetOutput<bool>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var p = MathF.Max(0.0001f, Period);
        var x = Time / p + Phase;
        var frac = x - MathF.Floor(x);
        Active = frac < Math.Clamp(DutyCycle, 0f, 1f);
        Value = Active ? 1f : 0f;
        return Task.CompletedTask;
    }
}

[Node(typeof(TimeCategory), nameof(TextNode.DampedOscillatorNode), nameof(TextNode.DampedOscillatorNodeDescription),
    typeof(TextNode))]
public class DampedOscillatorNode : NodeLogic
{
    [InputPort(nameof(TextNode.TimeParameterLabel), nameof(TextNode.TimeParameterDescription), typeof(TextNode))]
    [NumberPortControl(Min = -10000, Max = 10000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Time
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FrequencyLabel), nameof(TextNode.FrequencyDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 100, Default = 3f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Frequency
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.DampingLabel), nameof(TextNode.DampingDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 100, Default = 4f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Damping
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.AmplitudeLabel), nameof(TextNode.AmplitudeDescription), typeof(TextNode))]
    [NumberPortControl(Min = -10000, Max = 10000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Amplitude
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Result
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (Time <= 0f)
        {
            Result = 0f;
            return Task.CompletedTask;
        }

        Result = Amplitude * MathF.Exp(-MathF.Max(0f, Damping) * Time) * MathF.Sin(Frequency * MathF.Tau * Time);
        return Task.CompletedTask;
    }
}

[Node(typeof(TimeCategory), nameof(TextNode.FrameDelayProgressNode), nameof(TextNode.FrameDelayProgressNodeDescription),
    typeof(TextNode))]
public class FrameDelayProgressNode : NodeLogic
{
    [InputPort(nameof(TextNode.TimeParameterLabel), nameof(TextNode.TimeParameterDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Time
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Index), nameof(TextNode.IndexDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 10000, Digits = 0, Default = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Index
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.DelayLabel), nameof(TextNode.DelayDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 10000, Default = 0.1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float DelayPerItem
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.DurationLabel), nameof(TextNode.DurationDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.0001f, Max = 10000, Default = 0.5f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Duration
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.ProgressLabel), nameof(TextNode.ProgressDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Progress
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var dur = MathF.Max(0.0001f, Duration);
        var local = Time - Index * DelayPerItem;
        Progress = Math.Clamp(local / dur, 0f, 1f);
        return Task.CompletedTask;
    }
}