using System.ComponentModel.DataAnnotations;
using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.ValueTypes;

namespace Node.Nodes.MathCalc;

public enum MapRangeInterpolation
{
    [Display(Name = nameof(TextNode.MapRangeLinear), ResourceType = typeof(TextNode))]
    Linear,

    [Display(Name = nameof(TextNode.MapRangeStepped), ResourceType = typeof(TextNode))]
    Stepped,

    [Display(Name = nameof(TextNode.MapRangeSmoothStep), ResourceType = typeof(TextNode))]
    SmoothStep,

    [Display(Name = nameof(TextNode.MapRangeSmootherStep), ResourceType = typeof(TextNode))]
    SmootherStep
}

public enum HyperbolicKind
{
    [Display(Name = nameof(TextNode.HyperbolicSinh), ResourceType = typeof(TextNode))]
    Sinh,

    [Display(Name = nameof(TextNode.HyperbolicCosh), ResourceType = typeof(TextNode))]
    Cosh,

    [Display(Name = nameof(TextNode.HyperbolicTanh), ResourceType = typeof(TextNode))]
    Tanh
}

[Node(typeof(MathAdvancedCategory), nameof(TextNode.MapRangeNode), nameof(TextNode.MapRangeNodeDescription),
    typeof(TextNode))]
public class MapRangeNode : NodeLogic
{
    [InputPort(nameof(TextNode.Value), nameof(TextNode.ValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 0.5f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Value
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FromMinLabel), nameof(TextNode.FromMinDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression FromMin
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FromMaxLabel), nameof(TextNode.FromMaxDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression FromMax
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ToMinLabel), nameof(TextNode.ToMinDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression ToMin
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ToMaxLabel), nameof(TextNode.ToMaxDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression ToMax
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.StepsLabel), nameof(TextNode.StepsDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 1000, Digits = 0, Default = 4f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Steps
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.InterpolationModeLabel), nameof(TextNode.InterpolationModeDescription),
        typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(MapRangeInterpolation))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Interpolation
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ClampLabel), nameof(TextNode.ClampFlagDescription), typeof(TextNode))]
    [BoolPortControl(Default = true)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Clamp
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Result
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Expression.Apply("MapRange", Value, FromMin, FromMax, ToMin, ToMax, Steps,
            Expression.Constant(Interpolation), Expression.Constant(Clamp ? 1 : 0));
        return Task.CompletedTask;
    }
}

[Node(typeof(MathAdvancedCategory), nameof(TextNode.FloatCurveNode), nameof(TextNode.FloatCurveNodeDescription),
    typeof(TextNode))]
public class FloatCurveNode : NodeLogic
{
    [InputPort(nameof(TextNode.Value), nameof(TextNode.ValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1, Default = 0.5f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Value
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.GammaLabel), nameof(TextNode.GammaDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.01f, Max = 20f, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Gamma
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.BiasLabel), nameof(TextNode.BiasDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.01f, Max = 0.99f, Default = 0.5f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Bias
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.GainLabel), nameof(TextNode.GainDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.01f, Max = 0.99f, Default = 0.5f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Gain
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.InvertPortLabel), nameof(TextNode.InvertValueDescription), typeof(TextNode))]
    [BoolPortControl(Default = false)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Invert
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Result
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    private static float ApplyBias(float t, float b)
    {
        b = Math.Clamp(b, 0.001f, 0.999f);
        return t / ((1f / b - 2f) * (1f - t) + 1f);
    }

    private static float ApplyGain(float t, float g)
    {
        return t < 0.5f ? ApplyBias(t * 2f, g) * 0.5f : ApplyBias(t * 2f - 1f, 1f - g) * 0.5f + 0.5f;
    }

    protected override Task Calculate()
    {
        Result = Expression.Apply("FloatCurve", Value, Gamma, Bias, Gain, Expression.Constant(Invert ? 1 : 0));
        return Task.CompletedTask;
    }
}

[Node(typeof(MathFunctionsCategory), nameof(TextNode.SnapNode), nameof(TextNode.SnapNodeDescription), typeof(TextNode))]
public class SnapNode : NodeLogic
{
    [InputPort(nameof(TextNode.Value), nameof(TextNode.ValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Value
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.IncrementLabel), nameof(TextNode.IncrementDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0.0001f, Max = 100000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Increment
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Result
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Expression.Apply("Snap", Value, Increment);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathFunctionsCategory), nameof(TextNode.TruncateNode), nameof(TextNode.TruncateNodeDescription),
    typeof(TextNode))]
public class TruncateNode : NodeLogic
{
    [InputPort(nameof(TextNode.Value), nameof(TextNode.ValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Value
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Result
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Expression.Apply("Truncate", Value);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathFunctionsCategory), nameof(TextNode.HypotNode), nameof(TextNode.HypotNodeDescription),
    typeof(TextNode))]
public class HypotNode : NodeLogic
{
    [InputPort(nameof(TextNode.XValue), nameof(TextNode.XValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression X
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.YValue), nameof(TextNode.YValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Y
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Result
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Expression.Apply("Hypot", X, Y);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathFunctionsCategory), nameof(TextNode.CbrtNode), nameof(TextNode.CbrtNodeDescription), typeof(TextNode))]
public class CbrtNode : NodeLogic
{
    [InputPort(nameof(TextNode.Value), nameof(TextNode.ValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Value
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Result
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Expression.Apply("Cbrt", Value);
        return Task.CompletedTask;
    }
}

[Node(typeof(MathAdvancedCategory), nameof(TextNode.HyperbolicNode), nameof(TextNode.HyperbolicNodeDescription),
    typeof(TextNode))]
public class HyperbolicNode : NodeLogic
{
    [InputPort(nameof(TextNode.Value), nameof(TextNode.ValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -20, Max = 20)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Value
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OperationLabel), nameof(TextNode.OperationDescription), typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(HyperbolicKind))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Mode
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Result
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Expression.Apply("Hyperbolic", Value, Expression.Constant(Mode));
        return Task.CompletedTask;
    }
}

[Node(typeof(MathAdvancedCategory), nameof(TextNode.SmoothMinMaxNode), nameof(TextNode.SmoothMinMaxNodeDescription),
    typeof(TextNode))]
public class SmoothMinMaxNode : NodeLogic
{
    [InputPort(nameof(TextNode.LeftOperand), nameof(TextNode.LeftOperandDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression A
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RightOperand), nameof(TextNode.RightOperandDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression B
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.SmoothnessLabel), nameof(TextNode.SmoothnessDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1000, Default = 0.5f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Smoothness
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.UseMaxLabel), nameof(TextNode.UseMaxDescription), typeof(TextNode))]
    [BoolPortControl(Default = false)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool IsMax
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Result
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Expression.Apply(IsMax ? "SmoothMax" : "SmoothMin", A, B, Smoothness);

        return Task.CompletedTask;
    }
}

[Node(typeof(MathBasicCategory), nameof(TextNode.MathConstantsNode), nameof(TextNode.MathConstantsNodeDescription),
    typeof(TextNode))]
public class MathConstantsNode : NodeLogic
{
    [OutputPort(nameof(TextNode.ConstPiLabel), nameof(TextNode.ConstPiDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Pi
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ConstTauLabel), nameof(TextNode.ConstTauDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Tau
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ConstELabel), nameof(TextNode.ConstEDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression E
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ConstPhiLabel), nameof(TextNode.ConstPhiDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Phi
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.ConstSqrt2Label), nameof(TextNode.ConstSqrt2Description), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Sqrt2
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Pi = Expression.Constant(Math.PI);
        Tau = Expression.Constant(Math.Tau);
        E = Expression.Constant(Math.E);
        Phi = Expression.Constant(1.61803398875);
        Sqrt2 = Expression.Constant(Math.Sqrt(2));
        return Task.CompletedTask;
    }
}

[Node(typeof(MathFunctionsCategory), nameof(TextNode.RemapAngleNode), nameof(TextNode.RemapAngleNodeDescription),
    typeof(TextNode))]
public class RemapAngleNode : NodeLogic
{
    [InputPort(nameof(TextNode.Angle), nameof(TextNode.AngleDescription), typeof(TextNode))]
    [NumberPortControl(Min = -360000, Max = 360000, Unit = "°")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Angle
    {
        get => GetInput<Expression>()!;
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.SignedRangeLabel), nameof(TextNode.SignedRangeDescription), typeof(TextNode))]
    [BoolPortControl(Default = true)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool SignedRange
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public Expression Result
    {
        get => GetOutput<Expression>()!;
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Expression.Apply(SignedRange ? "RemapAngleSigned" : "RemapAngleUnsigned", Angle);
        return Task.CompletedTask;
    }
}