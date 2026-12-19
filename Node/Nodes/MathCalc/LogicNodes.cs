using System.ComponentModel.DataAnnotations;
using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.ValueTypes;

namespace Node.Nodes.MathCalc;

public enum BooleanMathOp
{
    [Display(Name = nameof(TextNode.BoolOpAnd), ResourceType = typeof(TextNode))]
    And,

    [Display(Name = nameof(TextNode.BoolOpOr), ResourceType = typeof(TextNode))]
    Or,

    [Display(Name = nameof(TextNode.BoolOpNot), ResourceType = typeof(TextNode))]
    Not,

    [Display(Name = nameof(TextNode.BoolOpNand), ResourceType = typeof(TextNode))]
    Nand,

    [Display(Name = nameof(TextNode.BoolOpNor), ResourceType = typeof(TextNode))]
    Nor,

    [Display(Name = nameof(TextNode.BoolOpXor), ResourceType = typeof(TextNode))]
    Xor,

    [Display(Name = nameof(TextNode.BoolOpXnor), ResourceType = typeof(TextNode))]
    Xnor,

    [Display(Name = nameof(TextNode.BoolOpImply), ResourceType = typeof(TextNode))]
    Imply,

    [Display(Name = nameof(TextNode.BoolOpNimply), ResourceType = typeof(TextNode))]
    Nimply
}

public enum IntegerMathOp
{
    [Display(Name = nameof(TextNode.IntOpAdd), ResourceType = typeof(TextNode))]
    Add,

    [Display(Name = nameof(TextNode.IntOpSubtract), ResourceType = typeof(TextNode))]
    Subtract,

    [Display(Name = nameof(TextNode.IntOpMultiply), ResourceType = typeof(TextNode))]
    Multiply,

    [Display(Name = nameof(TextNode.IntOpDivide), ResourceType = typeof(TextNode))]
    Divide,

    [Display(Name = nameof(TextNode.IntOpModulo), ResourceType = typeof(TextNode))]
    Modulo,

    [Display(Name = nameof(TextNode.IntOpMin), ResourceType = typeof(TextNode))]
    Min,

    [Display(Name = nameof(TextNode.IntOpMax), ResourceType = typeof(TextNode))]
    Max,

    [Display(Name = nameof(TextNode.IntOpAbs), ResourceType = typeof(TextNode))]
    Abs,

    [Display(Name = nameof(TextNode.IntOpGcd), ResourceType = typeof(TextNode))]
    Gcd,

    [Display(Name = nameof(TextNode.IntOpLcm), ResourceType = typeof(TextNode))]
    Lcm
}

[Node(typeof(MathLogicCategory), nameof(TextNode.BooleanMathNode), nameof(TextNode.BooleanMathNodeDescription),
    typeof(TextNode))]
public class BooleanMathNode : NodeLogic
{
    [InputPort(nameof(TextNode.OperationLabel), nameof(TextNode.OperationDescription), typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(BooleanMathOp))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Operation
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.LeftOperand), nameof(TextNode.LeftOperandDescription), typeof(TextNode))]
    [BoolPortControl(Default = false)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool A
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RightOperand), nameof(TextNode.RightOperandDescription), typeof(TextNode))]
    [BoolPortControl(Default = false)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool B
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Result
    {
        get => GetOutput<bool>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = (BooleanMathOp)Operation switch
        {
            BooleanMathOp.And => A && B,
            BooleanMathOp.Or => A || B,
            BooleanMathOp.Not => !A,
            BooleanMathOp.Nand => !(A && B),
            BooleanMathOp.Nor => !(A || B),
            BooleanMathOp.Xor => A ^ B,
            BooleanMathOp.Xnor => A == B,
            BooleanMathOp.Imply => !A || B,
            BooleanMathOp.Nimply => A && !B,
            _ => A && B
        };
        return Task.CompletedTask;
    }
}

[Node(typeof(MathLogicCategory), nameof(TextNode.SwitchFloatNode), nameof(TextNode.SwitchFloatNodeDescription),
    typeof(TextNode))]
public class SwitchFloatNode : NodeLogic
{
    [InputPort(nameof(TextNode.Condition), nameof(TextNode.ConditionDescription), typeof(TextNode))]
    [BoolPortControl(Default = false)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Switch
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FalseValue), nameof(TextNode.FalseValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float FalseValue
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TrueValue), nameof(TextNode.TrueValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000, Default = 1f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float TrueValue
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
        Result = Switch ? TrueValue : FalseValue;
        return Task.CompletedTask;
    }
}

[Node(typeof(MathLogicCategory), nameof(TextNode.SwitchIntNode), nameof(TextNode.SwitchIntNodeDescription),
    typeof(TextNode))]
public class SwitchIntNode : NodeLogic
{
    [InputPort(nameof(TextNode.Condition), nameof(TextNode.ConditionDescription), typeof(TextNode))]
    [BoolPortControl(Default = false)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Switch
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FalseValue), nameof(TextNode.FalseValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1000000, Max = 1000000, Digits = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int FalseValue
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TrueValue), nameof(TextNode.TrueValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1000000, Max = 1000000, Digits = 0, Default = 1)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int TrueValue
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Result
    {
        get => GetOutput<int>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Switch ? TrueValue : FalseValue;
        return Task.CompletedTask;
    }
}

[Node(typeof(MathLogicCategory), nameof(TextNode.SwitchStringNode), nameof(TextNode.SwitchStringNodeDescription),
    typeof(TextNode))]
public class SwitchStringNode : NodeLogic
{
    [InputPort(nameof(TextNode.Condition), nameof(TextNode.ConditionDescription), typeof(TextNode))]
    [BoolPortControl(Default = false)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Switch
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FalseValue), nameof(TextNode.FalseValueDescription), typeof(TextNode))]
    [TextPortControl(Default = "")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string FalseValue
    {
        get => GetInput<string>() ?? "";
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TrueValue), nameof(TextNode.TrueValueDescription), typeof(TextNode))]
    [TextPortControl(Default = "")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string TrueValue
    {
        get => GetInput<string>() ?? "";
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Result
    {
        get => GetOutput<string>() ?? "";
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Switch ? TrueValue : FalseValue;
        return Task.CompletedTask;
    }
}

[Node(typeof(MathLogicCategory), nameof(TextNode.SwitchColorNode), nameof(TextNode.SwitchColorNodeDescription),
    typeof(TextNode))]
public class SwitchColorNode : NodeLogic
{
    [InputPort(nameof(TextNode.Condition), nameof(TextNode.ConditionDescription), typeof(TextNode))]
    [BoolPortControl(Default = false)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Switch
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FalseValue), nameof(TextNode.FalseValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FF000000")]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color FalseValue
    {
        get => GetInput<Color>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TrueValue), nameof(TextNode.TrueValueDescription), typeof(TextNode))]
    [ColorPortControl(DefaultColor = "#FFFFFFFF")]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color TrueValue
    {
        get => GetInput<Color>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Gold))]
    public Color Result
    {
        get => GetOutput<Color>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Switch ? TrueValue : FalseValue;
        return Task.CompletedTask;
    }
}

[Node(typeof(MathLogicCategory), nameof(TextNode.SwitchVector2Node), nameof(TextNode.SwitchVector2NodeDescription),
    typeof(TextNode))]
public class SwitchVector2Node : NodeLogic
{
    [InputPort(nameof(TextNode.Condition), nameof(TextNode.ConditionDescription), typeof(TextNode))]
    [BoolPortControl(Default = false)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Switch
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FalseValue), nameof(TextNode.FalseValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue FalseValue
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TrueValue), nameof(TextNode.TrueValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue TrueValue
    {
        get => GetInput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumSlateBlue))]
    [VectorPortContext(VectorContextKind.Generic, "generic")]
    public VectorValue Result
    {
        get => GetOutput<VectorValue>() ?? VectorValueMath.Zero(2);
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Switch ? TrueValue : FalseValue;
        return Task.CompletedTask;
    }
}

[Node(typeof(MathLogicCategory), nameof(TextNode.SwitchOutlineNode), nameof(TextNode.SwitchOutlineNodeDescription),
    typeof(TextNode))]
public class SwitchOutlineNode : NodeLogic
{
    [InputPort(nameof(TextNode.Condition), nameof(TextNode.ConditionDescription), typeof(TextNode))]
    [BoolPortControl(Default = false)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Switch
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FalseValue), nameof(TextNode.FalseValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? FalseValue
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TrueValue), nameof(TextNode.TrueValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? TrueValue
    {
        get => GetInput<OutlineWrapper>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutlinePortLabel), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.MediumPurple))]
    public OutlineWrapper? Result
    {
        get => GetOutput<OutlineWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Switch ? TrueValue : FalseValue;
        return Task.CompletedTask;
    }
}

[Node(typeof(MathLogicCategory), nameof(TextNode.SwitchImageNode), nameof(TextNode.SwitchImageNodeDescription),
    typeof(TextNode))]
public class SwitchImageNode : NodeLogic
{
    [InputPort(nameof(TextNode.Condition), nameof(TextNode.ConditionDescription), typeof(TextNode))]
    [BoolPortControl(Default = false)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Switch
    {
        get => GetInput<bool>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FalseValue), nameof(TextNode.FalseValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.CornflowerBlue))]
    public ImageWrapper? FalseValue
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.TrueValue), nameof(TextNode.TrueValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.CornflowerBlue))]
    public ImageWrapper? TrueValue
    {
        get => GetInput<ImageWrapper>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.CornflowerBlue))]
    public ImageWrapper? Result
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Result = Switch ? TrueValue : FalseValue;
        return Task.CompletedTask;
    }
}

[Node(typeof(MathLogicCategory), nameof(TextNode.IndexSwitchFloatNode),
    nameof(TextNode.IndexSwitchFloatNodeDescription), typeof(TextNode))]
public class IndexSwitchFloatNode : NodeLogic
{
    [InputPort(nameof(TextNode.Index), nameof(TextNode.IndexDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 3, Digits = 0, Default = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Index
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Item0Label), nameof(TextNode.ValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Value0
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Item1Label), nameof(TextNode.ValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Value1
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Item2Label), nameof(TextNode.ValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Value2
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Item3Label), nameof(TextNode.ValueDescription), typeof(TextNode))]
    [NumberPortControl(Min = -100000, Max = 100000)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Value3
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
        Result = Math.Clamp(Index, 0, 3) switch
        {
            0 => Value0,
            1 => Value1,
            2 => Value2,
            _ => Value3
        };
        return Task.CompletedTask;
    }
}

[Node(typeof(MathLogicCategory), nameof(TextNode.IntegerMathNode), nameof(TextNode.IntegerMathNodeDescription),
    typeof(TextNode))]
public class IntegerMathNode : NodeLogic
{
    [InputPort(nameof(TextNode.OperationLabel), nameof(TextNode.OperationDescription), typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(IntegerMathOp))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Operation
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.LeftOperand), nameof(TextNode.LeftOperandDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1000000, Max = 1000000, Digits = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int A
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.RightOperand), nameof(TextNode.RightOperandDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1000000, Max = 1000000, Digits = 0, Default = 1)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int B
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Result
    {
        get => GetOutput<int>();
        set => SetOutput(value);
    }

    private static long GcdLong(long a, long b)
    {
        a = a == long.MinValue ? long.MaxValue : Math.Abs(a);
        b = b == long.MinValue ? long.MaxValue : Math.Abs(b);
        while (b != 0)
        {
            var t = a % b;
            a = b;
            b = t;
        }

        return a;
    }

    private static int SafeAbs(int v)
    {
        return v == int.MinValue ? int.MaxValue : Math.Abs(v);
    }

    private static int SafeLcm(int a, int b)
    {
        if (a == 0 || b == 0) return 0;
        var gcd = GcdLong(a, b);
        if (gcd == 0) return 0;
        var absA = Math.Abs((long)a);
        var absB = Math.Abs((long)b);
        var val = absA / gcd * absB;
        return (int)Math.Clamp(val, 0L, int.MaxValue);
    }

    protected override Task Calculate()
    {
        Result = (IntegerMathOp)Operation switch
        {
            IntegerMathOp.Add => A + B,
            IntegerMathOp.Subtract => A - B,
            IntegerMathOp.Multiply => A * B,
            IntegerMathOp.Divide => B == 0 ? 0 : A == int.MinValue && B == -1 ? int.MaxValue : A / B,
            IntegerMathOp.Modulo => B == 0 ? 0 : A == int.MinValue && B == -1 ? 0 : A % B,
            IntegerMathOp.Min => Math.Min(A, B),
            IntegerMathOp.Max => Math.Max(A, B),
            IntegerMathOp.Abs => SafeAbs(A),
            IntegerMathOp.Gcd => (int)Math.Clamp(GcdLong(A, B), 0L, int.MaxValue),
            IntegerMathOp.Lcm => SafeLcm(A, B),
            _ => A + B
        };
        return Task.CompletedTask;
    }
}