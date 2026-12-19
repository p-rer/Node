using System.ComponentModel.DataAnnotations;
using System.Numerics;
using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.ValueTypes;

namespace Node.Nodes.MathCalc;

public enum WaveFunctionKind
{
    [Display(Name = nameof(TextNode.WaveSine), ResourceType = typeof(TextNode))]
    Sine,

    [Display(Name = nameof(TextNode.WaveTriangle), ResourceType = typeof(TextNode))]
    Triangle,

    [Display(Name = nameof(TextNode.WaveSawtooth), ResourceType = typeof(TextNode))]
    Sawtooth,

    [Display(Name = nameof(TextNode.WaveSquare), ResourceType = typeof(TextNode))]
    Square
}

internal static class ProceduralNoiseUtility
{
    public static uint HashUint(uint x)
    {
        x ^= x >> 16;
        x *= 0x7feb352du;
        x ^= x >> 15;
        x *= 0x846ca68bu;
        x ^= x >> 16;
        return x;
    }

    public static uint Hash2D(int x, int y, int seed)
    {
        return HashUint((uint)x ^ HashUint((uint)y ^ HashUint((uint)seed)));
    }

    public static float Hash2DFloat01(int x, int y, int seed)
    {
        return (Hash2D(x, y, seed) & 0x00FFFFFFu) / 16777215f;
    }

    private static float Fade(float t)
    {
        return t * t * t * (t * (t * 6f - 15f) + 10f);
    }

    private static float Grad2D(int ix, int iy, float dx, float dy, int seed)
    {
        var angle = Hash2DFloat01(ix, iy, seed) * MathF.Tau;
        return MathF.Cos(angle) * dx + MathF.Sin(angle) * dy;
    }

    public static float Perlin2D(float x, float y, int seed)
    {
        var x0 = (int)MathF.Floor(x);
        var y0 = (int)MathF.Floor(y);
        var fx = x - x0;
        var fy = y - y0;
        var u = Fade(fx);
        var v = Fade(fy);

        var n00 = Grad2D(x0, y0, fx, fy, seed);
        var n10 = Grad2D(x0 + 1, y0, fx - 1f, fy, seed);
        var n01 = Grad2D(x0, y0 + 1, fx, fy - 1f, seed);
        var n11 = Grad2D(x0 + 1, y0 + 1, fx - 1f, fy - 1f, seed);

        var nx0 = n00 + (n10 - n00) * u;
        var nx1 = n01 + (n11 - n01) * u;
        return (nx0 + (nx1 - nx0) * v) * 0.5f + 0.5f;
    }

    public static float Fbm2D(float x, float y, int seed, int octaves, float roughness)
    {
        octaves = Math.Clamp(octaves, 1, 10);
        roughness = Math.Clamp(roughness, 0f, 1f);
        var sum = 0f;
        var amp = 1f;
        var freq = 1f;
        var norm = 0f;
        for (var i = 0; i < octaves; i++)
        {
            sum += Perlin2D(x * freq, y * freq, seed + i * 1013) * amp;
            norm += amp;
            amp *= roughness;
            freq *= 2f;
        }

        return norm > 0f ? sum / norm : 0.5f;
    }

    public static float Fbm1D(float t, int seed, int octaves, float lacunarity, float gain)
    {
        octaves = Math.Clamp(octaves, 1, 10);
        var sum = 0f;
        var amp = 1f;
        var freq = 1f;
        var norm = 0f;
        for (var i = 0; i < octaves; i++)
        {
            sum += NoiseUtility.Noise01(seed + i * 7919, t * freq) * amp;
            norm += amp;
            amp *= gain;
            freq *= lacunarity;
        }

        return norm > 0f ? sum / norm : 0.5f;
    }
}

[Node(typeof(MathNoiseCategory), nameof(TextNode.PerlinNoise2DNode), nameof(TextNode.PerlinNoise2DNodeDescription),
    typeof(TextNode))]
public class PerlinNoise2DNode : NodeLogic
{
    [InputPort(nameof(TextNode.XValue), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float X
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.YValue), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Y
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ScaleLabel), nameof(TextNode.ScaleDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.0001f, Max = 10000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Scale
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OctavesLabel), nameof(TextNode.OctavesDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8, Digits = 0, Default = 3)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Detail
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RoughnessLabel), nameof(TextNode.RoughnessDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1, Default = 0.5f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Roughness
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Seed), nameof(TextNode.SeedDescription), typeof(TextNode))]
    [NumberPortControl(Min = int.MinValue, Max = int.MaxValue, Digits = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Seed
    {
        get => GetInput<int>();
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
        Result = ProceduralNoiseUtility.Fbm2D(X * Scale, Y * Scale, Seed, Detail, Roughness);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathNoiseCategory), nameof(TextNode.FbmNoise1DNode), nameof(TextNode.FbmNoise1DNodeDescription),
    typeof(TextNode))]
public class FbmNoise1DNode : NodeLogic
{
    [InputPort(nameof(TextNode.Parameter), nameof(TextNode.ParameterDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Parameter
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ScaleLabel), nameof(TextNode.ScaleDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.0001f, Max = 10000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Scale
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OctavesLabel), nameof(TextNode.OctavesDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 8, Digits = 0, Default = 4)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Octaves
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.LacunarityLabel), nameof(TextNode.LacunarityDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 6, Default = 2f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Lacunarity
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RoughnessLabel), nameof(TextNode.RoughnessDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1, Default = 0.5f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Gain
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Seed), nameof(TextNode.SeedDescription), typeof(TextNode))]
    [NumberPortControl(Min = int.MinValue, Max = int.MaxValue, Digits = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Seed
    {
        get => GetInput<int>();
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
        Result = ProceduralNoiseUtility.Fbm1D(Parameter * Scale, Seed, Octaves, MathF.Max(1f, Lacunarity),
            Math.Clamp(Gain, 0f, 1f));
        return Task.CompletedTask;
    }
}

[Node(typeof(MathNoiseCategory), nameof(TextNode.VoronoiNoise2DNode), nameof(TextNode.VoronoiNoise2DNodeDescription),
    typeof(TextNode))]
public class VoronoiNoise2DNode : NodeLogic
{
    [InputPort(nameof(TextNode.XValue), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float X
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.YValue), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Y
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ScaleLabel), nameof(TextNode.ScaleDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.0001f, Max = 10000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Scale
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RandomnessLabel), nameof(TextNode.RandomnessDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Randomness
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Seed), nameof(TextNode.SeedDescription), typeof(TextNode))]
    [NumberPortControl(Min = int.MinValue, Max = int.MaxValue, Digits = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Seed
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.DistanceLabel), nameof(TextNode.DistanceDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Distance
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.CellPositionLabel), nameof(TextNode.CellPositionDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue CellPosition
    {
        get => GetOutput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.CellIdLabel), nameof(TextNode.CellIdDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float CellId
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var sx = X * Scale;
        var sy = Y * Scale;
        var ix = (int)MathF.Floor(sx);
        var iy = (int)MathF.Floor(sy);
        var rand = Math.Clamp(Randomness, 0f, 1f);

        var minDist = float.MaxValue;
        var bestPos = Vector2.Zero;
        var bestId = 0f;

        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            var cx = ix + dx;
            var cy = iy + dy;
            var ox = ProceduralNoiseUtility.Hash2DFloat01(cx, cy, Seed) * rand;
            var oy = ProceduralNoiseUtility.Hash2DFloat01(cx, cy, Seed + 31337) * rand;
            var px = cx + ox;
            var py = cy + oy;
            var dist = MathF.Sqrt((px - sx) * (px - sx) + (py - sy) * (py - sy));
            if (dist < minDist)
            {
                minDist = dist;
                bestPos = new Vector2(px, py);
                bestId = ProceduralNoiseUtility.Hash2DFloat01(cx, cy, Seed + 99991);
            }
        }

        Distance = minDist;
        CellPosition = VectorValue.From(bestPos);
        CellId = bestId;
        return Task.CompletedTask;
    }
}

[Node(typeof(MathNoiseCategory), nameof(TextNode.WhiteNoise2DNode), nameof(TextNode.WhiteNoise2DNodeDescription),
    typeof(TextNode))]
public class WhiteNoise2DNode : NodeLogic
{
    [InputPort(nameof(TextNode.XValue), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float X
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.YValue), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Y
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Seed), nameof(TextNode.SeedDescription), typeof(TextNode))]
    [NumberPortControl(Min = int.MinValue, Max = int.MaxValue, Digits = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Seed
    {
        get => GetInput<int>();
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
        var bx = BitConverter.SingleToInt32Bits(X);
        var by = BitConverter.SingleToInt32Bits(Y);
        Result = ProceduralNoiseUtility.Hash2DFloat01(bx, by, Seed);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathNoiseCategory), nameof(TextNode.WaveFunctionNode), nameof(TextNode.WaveFunctionNodeDescription),
    typeof(TextNode))]
public class WaveFunctionNode : NodeLogic
{
    [InputPort(nameof(TextNode.Parameter), nameof(TextNode.ParameterDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float T
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.WaveTypeLabel), nameof(TextNode.WaveTypeDescription), typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(WaveFunctionKind))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int WaveType
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FrequencyLabel), nameof(TextNode.FrequencyDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Frequency
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.PhaseLabel), nameof(TextNode.PhaseDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1000, Max = 1000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Phase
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

    [InputPort(nameof(TextNode.OffsetLabel), nameof(TextNode.OffsetDescription), typeof(TextNode))]
    [NumberPortControl(Min = -10000, Max = 10000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Offset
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
        var x = T * Frequency + Phase;
        var frac = x - MathF.Floor(x);
        var raw = (WaveFunctionKind)WaveType switch
        {
            WaveFunctionKind.Sine => MathF.Sin(x * MathF.Tau),
            WaveFunctionKind.Triangle => 1f - 4f * MathF.Abs(frac - 0.5f),
            WaveFunctionKind.Sawtooth => 2f * frac - 1f,
            WaveFunctionKind.Square => frac < 0.5f ? 1f : -1f,
            _ => MathF.Sin(x * MathF.Tau)
        };
        Result = raw * Amplitude + Offset;
        return Task.CompletedTask;
    }
}

[Node(typeof(MathNoiseCategory), nameof(TextNode.RandomRangeNode), nameof(TextNode.RandomRangeNodeDescription),
    typeof(TextNode))]
public class RandomRangeNode : NodeLogic
{
    [InputPort(nameof(TextNode.Seed), nameof(TextNode.SeedDescription), typeof(TextNode))]
    [NumberPortControl(Min = int.MinValue, Max = int.MaxValue, Digits = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Seed
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Index), nameof(TextNode.IndexDescription), typeof(TextNode))]
    [NumberPortControl(Min = int.MinValue, Max = int.MaxValue, Digits = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Index
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Minimum), nameof(TextNode.MinimumDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Min
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Maximum), nameof(TextNode.MaximumDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Max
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

    [OutputPort(nameof(TextNode.IntValueLabel), nameof(TextNode.IntValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int IntValue
    {
        get => GetOutput<int>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.BoolValueLabel), nameof(TextNode.BoolValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Green))]
    public bool BoolValue
    {
        get => GetOutput<bool>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var r = NoiseUtility.Random01(Seed, Index);
        Value = Min + (Max - Min) * r;
        IntValue = (int)MathF.Floor(Value);
        BoolValue = r >= 0.5f;
        return Task.CompletedTask;
    }
}

[Node(typeof(MathNoiseCategory), nameof(TextNode.RandomVector2Node), nameof(TextNode.RandomVector2NodeDescription),
    typeof(TextNode))]
public class RandomVector2Node : NodeLogic
{
    [InputPort(nameof(TextNode.Seed), nameof(TextNode.SeedDescription), typeof(TextNode))]
    [NumberPortControl(Min = int.MinValue, Max = int.MaxValue, Digits = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Seed
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Index), nameof(TextNode.IndexDescription), typeof(TextNode))]
    [NumberPortControl(Min = int.MinValue, Max = int.MaxValue, Digits = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Index
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.MinXLabel), nameof(TextNode.MinimumDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = -100f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float MinX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.MaxXLabel), nameof(TextNode.MaximumDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 100f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float MaxX
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.MinYLabel), nameof(TextNode.MinimumDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = -100f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float MinY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.MaxYLabel), nameof(TextNode.MaximumDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 100f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float MaxY
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.VectorPortLabel), nameof(TextNode.VectorPortDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Vector
    {
        get => GetOutput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var rx = NoiseUtility.Random01(Seed, Index * 2);
        var ry = NoiseUtility.Random01(Seed + 104729, Index * 2 + 1);
        Vector = VectorValue.From(new Vector2(MinX + (MaxX - MinX) * rx, MinY + (MaxY - MinY) * ry));
        return Task.CompletedTask;
    }
}

[Node(typeof(MathNoiseCategory), nameof(TextNode.HashValueNode), nameof(TextNode.HashValueNodeDescription),
    typeof(TextNode))]
public class HashValueNode : NodeLogic
{
    [InputPort(nameof(TextNode.Value), nameof(TextNode.ValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1000000, Max = 1000000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Value
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Seed), nameof(TextNode.SeedDescription), typeof(TextNode))]
    [NumberPortControl(Min = int.MinValue, Max = int.MaxValue, Digits = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Seed
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.IntValueLabel), nameof(TextNode.IntValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int IntHash
    {
        get => GetOutput<int>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Float01
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var h = ProceduralNoiseUtility.HashUint((uint)BitConverter.SingleToInt32Bits(Value) ^
                                                ProceduralNoiseUtility.HashUint((uint)Seed));
        IntHash = unchecked((int)h);
        Float01 = (h & 0x00FFFFFFu) / 16777215f;
        return Task.CompletedTask;
    }
}