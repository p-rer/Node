using System.ComponentModel.DataAnnotations;
using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;

namespace Node.Nodes.Value;

public enum ColorMixMode
{
    [Display(Name = nameof(TextNode.ColorMixNormal), ResourceType = typeof(TextNode))]
    Mix,

    [Display(Name = nameof(TextNode.ColorMixAdd), ResourceType = typeof(TextNode))]
    Add,

    [Display(Name = nameof(TextNode.ColorMixMultiply), ResourceType = typeof(TextNode))]
    Multiply,

    [Display(Name = nameof(TextNode.ColorMixScreen), ResourceType = typeof(TextNode))]
    Screen,

    [Display(Name = nameof(TextNode.ColorMixOverlay), ResourceType = typeof(TextNode))]
    Overlay,

    [Display(Name = nameof(TextNode.ColorMixDifference), ResourceType = typeof(TextNode))]
    Difference,

    [Display(Name = nameof(TextNode.ColorMixDarken), ResourceType = typeof(TextNode))]
    Darken,

    [Display(Name = nameof(TextNode.ColorMixLighten), ResourceType = typeof(TextNode))]
    Lighten
}

public enum ColorRampInterpolation
{
    [Display(Name = nameof(TextNode.MapRangeLinear), ResourceType = typeof(TextNode))]
    Linear,

    [Display(Name = nameof(TextNode.MapRangeSmoothStep), ResourceType = typeof(TextNode))]
    Ease,

    [Display(Name = nameof(TextNode.ColorRampConstant), ResourceType = typeof(TextNode))]
    Constant
}

[Node(typeof(ColorCategory), nameof(TextNode.MixColorNode), nameof(TextNode.MixColorNodeDescription), typeof(TextNode))]
public class MixColorNode : NodeLogic
{
    [InputPort(nameof(TextNode.ColorALabel), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FF000000")]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color ColorA
    {
        get => GetInput<Color>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ColorBLabel), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FFFFFFFF")]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color ColorB
    {
        get => GetInput<Color>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.InterpolationFactor), nameof(TextNode.InterpolationFactorDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1, Default = 0.5f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Factor
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OperationLabel), nameof(TextNode.OperationDescription), typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(ColorMixMode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Mode
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.ColorValue), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Result
    {
        get => GetOutput<Color>();
        set => SetOutput(value);
    }

    private static double BlendChannel(double a, double b, ColorMixMode mode)
    {
        return mode switch
        {
            ColorMixMode.Add => Math.Clamp(a + b, 0, 1),
            ColorMixMode.Multiply => a * b,
            ColorMixMode.Screen => 1 - (1 - a) * (1 - b),
            ColorMixMode.Overlay => a < 0.5 ? 2 * a * b : 1 - 2 * (1 - a) * (1 - b),
            ColorMixMode.Difference => Math.Abs(a - b),
            ColorMixMode.Darken => Math.Min(a, b),
            ColorMixMode.Lighten => Math.Max(a, b),
            _ => b
        };
    }

    protected override Task Calculate()
    {
        var t = Math.Clamp((double)Factor, 0, 1);
        var mode = (ColorMixMode)Mode;
        double ar = ColorA.R / 255.0, ag = ColorA.G / 255.0, ab = ColorA.B / 255.0, aa = ColorA.A / 255.0;
        double br = ColorB.R / 255.0, bg = ColorB.G / 255.0, bb = ColorB.B / 255.0, ba = ColorB.A / 255.0;

        var rr = ar + (BlendChannel(ar, br, mode) - ar) * t;
        var rg = ag + (BlendChannel(ag, bg, mode) - ag) * t;
        var rb = ab + (BlendChannel(ab, bb, mode) - ab) * t;
        var ra = aa + (ba - aa) * t;

        Result = Color.FromArgb(
            ColorConversionUtility.ToByte(ra),
            ColorConversionUtility.ToByte(rr),
            ColorConversionUtility.ToByte(rg),
            ColorConversionUtility.ToByte(rb));
        return Task.CompletedTask;
    }
}

[Node(typeof(ColorCategory), nameof(TextNode.ColorRampNode), nameof(TextNode.ColorRampNodeDescription),
    typeof(TextNode))]
public class ColorRampNode : NodeLogic
{
    [InputPort(nameof(TextNode.InterpolationFactor), nameof(TextNode.InterpolationFactorDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1, Default = 0.5f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Factor
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Color0Label), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FF000000")]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Color0
    {
        get => GetInput<Color>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Pos0Label), nameof(TextNode.StopPositionDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Pos0
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Color1Label), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FF808080")]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Color1
    {
        get => GetInput<Color>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Pos1Label), nameof(TextNode.StopPositionDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1, Default = 0.5f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Pos1
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Color2Label), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FFFFFFFF")]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Color2
    {
        get => GetInput<Color>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Pos2Label), nameof(TextNode.StopPositionDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Pos2
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.InterpolationModeLabel), nameof(TextNode.InterpolationModeDescription),
        typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(ColorRampInterpolation))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Interpolation
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.ColorValue), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Result
    {
        get => GetOutput<Color>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var stops = new (float pos, Color col)[]
        {
            (Math.Clamp(Pos0, 0f, 1f), Color0),
            (Math.Clamp(Pos1, 0f, 1f), Color1),
            (Math.Clamp(Pos2, 0f, 1f), Color2)
        };
        Array.Sort(stops, (a, b) => a.pos.CompareTo(b.pos));

        var f = Math.Clamp(Factor, 0f, 1f);
        if (f <= stops[0].pos)
        {
            Result = stops[0].col;
            return Task.CompletedTask;
        }

        if (f >= stops[2].pos)
        {
            Result = stops[2].col;
            return Task.CompletedTask;
        }

        var idx = f < stops[1].pos ? 0 : 1;
        var a = stops[idx];
        var b = stops[idx + 1];
        if ((ColorRampInterpolation)Interpolation == ColorRampInterpolation.Constant)
        {
            Result = a.col;
            return Task.CompletedTask;
        }

        var span = b.pos - a.pos;
        var t = span < 1e-6f || !float.IsFinite(f) ? 0f : Math.Clamp((f - a.pos) / span, 0f, 1f);
        if ((ColorRampInterpolation)Interpolation == ColorRampInterpolation.Ease)
            t = t * t * (3f - 2f * t);

        Result = Color.FromArgb(
            (byte)Math.Clamp(Math.Round(a.col.A + (b.col.A - a.col.A) * t), 0, 255),
            (byte)Math.Clamp(Math.Round(a.col.R + (b.col.R - a.col.R) * t), 0, 255),
            (byte)Math.Clamp(Math.Round(a.col.G + (b.col.G - a.col.G) * t), 0, 255),
            (byte)Math.Clamp(Math.Round(a.col.B + (b.col.B - a.col.B) * t), 0, 255));
        return Task.CompletedTask;
    }
}

[Node(typeof(ColorCategory), nameof(TextNode.CombineRGBANode), nameof(TextNode.CombineRGBANodeDescription),
    typeof(TextNode))]
public class CombineRGBANode : NodeLogic
{
    [InputPort(nameof(TextNode.Red), nameof(TextNode.RedDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 255, Digits = 0, Default = 255)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float R
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Green), nameof(TextNode.GreenDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 255, Digits = 0, Default = 255)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float G
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Blue), nameof(TextNode.BlueDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 255, Digits = 0, Default = 255)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float B
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ChannelAlpha), nameof(TextNode.AlphaChannelDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 255, Digits = 0, Default = 255)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float A
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.ColorValue), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Result
    {
        get => GetOutput<Color>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Color.FromArgb(
            ColorConversionUtility.ToByte(A / 255.0),
            ColorConversionUtility.ToByte(R / 255.0),
            ColorConversionUtility.ToByte(G / 255.0),
            ColorConversionUtility.ToByte(B / 255.0));
        return Task.CompletedTask;
    }
}

[Node(typeof(ColorCategory), nameof(TextNode.SeparateRGBANode), nameof(TextNode.SeparateRGBANodeDescription),
    typeof(TextNode))]
public class SeparateRGBANode : NodeLogic
{
    [InputPort(nameof(TextNode.ColorValue), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FFFFFFFF")]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Input
    {
        get => GetInput<Color>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Red), nameof(TextNode.RedDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float R
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.Green), nameof(TextNode.GreenDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float G
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.Blue), nameof(TextNode.BlueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float B
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ChannelAlpha), nameof(TextNode.AlphaChannelDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float A
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        R = Input.R;
        G = Input.G;
        B = Input.B;
        A = Input.A;
        return Task.CompletedTask;
    }
}

[Node(typeof(ColorCategory), nameof(TextNode.HueSaturationValueNode),
    nameof(TextNode.HueSaturationValueNodeDescription), typeof(TextNode))]
public class HueSaturationValueNode : NodeLogic
{
    [InputPort(nameof(TextNode.ColorValue), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FFFFFFFF")]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Input
    {
        get => GetInput<Color>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Hue), nameof(TextNode.HueShiftDescription), typeof(TextNode))]
    [NumberPortControl(Min = -360, Max = 360, Default = 0f, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float HueShift
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Saturation), nameof(TextNode.SaturationScaleDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 4, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float SatScale
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Brightness), nameof(TextNode.BrightnessScaleDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 4, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float ValScale
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.ColorValue), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Result
    {
        get => GetOutput<Color>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var (h, s, v) = ColorConversionUtility.RgbToHsv(Input.R / 255.0, Input.G / 255.0, Input.B / 255.0);
        var (r, g, b) = ColorConversionUtility.HsvToRgb(h + HueShift, Math.Clamp(s * SatScale, 0, 1),
            Math.Clamp(v * ValScale, 0, 1));
        Result = Color.FromArgb(Input.A, ColorConversionUtility.ToByte(r), ColorConversionUtility.ToByte(g),
            ColorConversionUtility.ToByte(b));
        return Task.CompletedTask;
    }
}

[Node(typeof(ColorCategory), nameof(TextNode.InvertColorValueNode), nameof(TextNode.InvertColorValueNodeDescription),
    typeof(TextNode))]
public class InvertColorValueNode : NodeLogic
{
    [InputPort(nameof(TextNode.ColorValue), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FFFFFFFF")]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Input
    {
        get => GetInput<Color>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.InterpolationFactor), nameof(TextNode.InterpolationFactorDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Factor
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.ColorValue), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Result
    {
        get => GetOutput<Color>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var t = Math.Clamp(Factor, 0f, 1f);

        byte Lerp(byte a, byte b)
        {
            return (byte)Math.Round(a + (b - a) * t);
        }

        Result = Color.FromArgb(Input.A, Lerp(Input.R, (byte)(255 - Input.R)), Lerp(Input.G, (byte)(255 - Input.G)),
            Lerp(Input.B, (byte)(255 - Input.B)));
        return Task.CompletedTask;
    }
}

[Node(typeof(ColorCategory), nameof(TextNode.ColorLuminanceNode), nameof(TextNode.ColorLuminanceNodeDescription),
    typeof(TextNode))]
public class ColorLuminanceNode : NodeLogic
{
    [InputPort(nameof(TextNode.ColorValue), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FFFFFFFF")]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Input
    {
        get => GetInput<Color>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Luma), nameof(TextNode.LuminanceOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Luminance
    {
        get => GetOutput<float>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ColorValue), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Grayscale
    {
        get => GetOutput<Color>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var luma = 0.2126f * (Input.R / 255f) + 0.7152f * (Input.G / 255f) + 0.0722f * (Input.B / 255f);
        Luminance = luma;
        var b = ColorConversionUtility.ToByte(luma);
        Grayscale = Color.FromArgb(Input.A, b, b, b);
        return Task.CompletedTask;
    }
}

[Node(typeof(ColorCategory), nameof(TextNode.BlackbodyColorNode), nameof(TextNode.BlackbodyColorNodeDescription),
    typeof(TextNode))]
public class BlackbodyColorNode : NodeLogic
{
    [InputPort(nameof(TextNode.TemperatureLabel), nameof(TextNode.TemperatureKelvinDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1000, Max = 40000, Digits = 0, Default = 6500f, Unit = "K")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Temperature
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.ColorValue), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Result
    {
        get => GetOutput<Color>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var temp = Math.Clamp(Temperature, 1000f, 40000f) / 100.0;
        double r, g, b;
        if (temp <= 66)
        {
            r = 255;
            g = 99.4708025861 * Math.Log(temp) - 161.1195681661;
            b = temp <= 19 ? 0 : 138.5177312231 * Math.Log(temp - 10) - 305.0447927307;
        }
        else
        {
            r = 329.698727446 * Math.Pow(temp - 60, -0.1332047592);
            g = 288.1221695283 * Math.Pow(temp - 60, -0.0755148492);
            b = 255;
        }

        Result = Color.FromRgb(
            (byte)Math.Clamp(Math.Round(r), 0, 255),
            (byte)Math.Clamp(Math.Round(g), 0, 255),
            (byte)Math.Clamp(Math.Round(b), 0, 255));
        return Task.CompletedTask;
    }
}

[Node(typeof(ColorCategory), nameof(TextNode.WavelengthColorNode), nameof(TextNode.WavelengthColorNodeDescription),
    typeof(TextNode))]
public class WavelengthColorNode : NodeLogic
{
    [InputPort(nameof(TextNode.WavelengthLabel), nameof(TextNode.WavelengthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 380, Max = 780, Digits = 0, Default = 550f, Unit = "nm")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Wavelength
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.ColorValue), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Result
    {
        get => GetOutput<Color>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var wl = Wavelength;
        double r = 0, g = 0, b = 0;
        if (wl is >= 380 and < 440)
        {
            r = -(wl - 440) / 60.0;
            b = 1.0;
        }
        else if (wl is >= 440 and < 490)
        {
            g = (wl - 440) / 50.0;
            b = 1.0;
        }
        else if (wl is >= 490 and < 510)
        {
            g = 1.0;
            b = -(wl - 510) / 20.0;
        }
        else if (wl is >= 510 and < 580)
        {
            r = (wl - 510) / 70.0;
            g = 1.0;
        }
        else if (wl is >= 580 and < 645)
        {
            r = 1.0;
            g = -(wl - 645) / 65.0;
        }
        else if (wl is >= 645 and <= 780)
        {
            r = 1.0;
        }

        var factor = wl switch
        {
            >= 380 and < 420 => 0.3 + 0.7 * (wl - 380) / 40.0,
            >= 420 and <= 700 => 1.0,
            > 700 and <= 780 => 0.3 + 0.7 * (780 - wl) / 80.0,
            _ => 0.0
        };

        Result = Color.FromRgb(
            ColorConversionUtility.ToByte(Math.Pow(r * factor, 0.8)),
            ColorConversionUtility.ToByte(Math.Pow(g * factor, 0.8)),
            ColorConversionUtility.ToByte(Math.Pow(b * factor, 0.8)));
        return Task.CompletedTask;
    }
}

[Node(typeof(ColorCategory), nameof(TextNode.ColorHarmonyNode), nameof(TextNode.ColorHarmonyNodeDescription),
    typeof(TextNode))]
public class ColorHarmonyNode : NodeLogic
{
    [InputPort(nameof(TextNode.ColorValue), nameof(TextNode.ColorValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FF3388FF")]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Input
    {
        get => GetInput<Color>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.ComplementaryLabel), nameof(TextNode.ComplementaryDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Complementary
    {
        get => GetOutput<Color>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.Analogous1Label), nameof(TextNode.AnalogousDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Analogous1
    {
        get => GetOutput<Color>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.Analogous2Label), nameof(TextNode.AnalogousDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Analogous2
    {
        get => GetOutput<Color>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.Triad1Label), nameof(TextNode.TriadDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Triad1
    {
        get => GetOutput<Color>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.Triad2Label), nameof(TextNode.TriadDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Triad2
    {
        get => GetOutput<Color>();
        set => SetOutput(value);
    }

    private static Color ShiftHue(Color c, double deltaDeg)
    {
        var (h, s, v) = ColorConversionUtility.RgbToHsv(c.R / 255.0, c.G / 255.0, c.B / 255.0);
        var (r, g, b) = ColorConversionUtility.HsvToRgb(h + deltaDeg, s, v);
        return Color.FromArgb(c.A, ColorConversionUtility.ToByte(r), ColorConversionUtility.ToByte(g),
            ColorConversionUtility.ToByte(b));
    }

    protected override Task Calculate()
    {
        Complementary = ShiftHue(Input, 180);
        Analogous1 = ShiftHue(Input, -30);
        Analogous2 = ShiftHue(Input, 30);
        Triad1 = ShiftHue(Input, 120);
        Triad2 = ShiftHue(Input, 240);
        return Task.CompletedTask;
    }
}