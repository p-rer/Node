using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using System.Windows.Media;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;

namespace Node.Nodes.Value;

public enum StringCaseMode
{
    [Display(Name = nameof(TextNode.StringCaseUpper), ResourceType = typeof(TextNode))]
    Upper,

    [Display(Name = nameof(TextNode.StringCaseLower), ResourceType = typeof(TextNode))]
    Lower,

    [Display(Name = nameof(TextNode.StringCaseTitle), ResourceType = typeof(TextNode))]
    Title,

    [Display(Name = nameof(TextNode.StringCaseTrim), ResourceType = typeof(TextNode))]
    Trim
}

public enum StringMatchMode
{
    [Display(Name = nameof(TextNode.StringMatchContains), ResourceType = typeof(TextNode))]
    Contains,

    [Display(Name = nameof(TextNode.StringMatchStartsWith), ResourceType = typeof(TextNode))]
    StartsWith,

    [Display(Name = nameof(TextNode.StringMatchEndsWith), ResourceType = typeof(TextNode))]
    EndsWith,

    [Display(Name = nameof(TextNode.StringMatchEquals), ResourceType = typeof(TextNode))]
    Equals
}

[Node(typeof(StringCategory), nameof(TextNode.StringLengthNode), nameof(TextNode.StringLengthNodeDescription),
    typeof(TextNode))]
public class StringLengthNode : NodeLogic
{
    [InputPort(nameof(TextNode.Text), nameof(TextNode.TextDescription), typeof(TextNode))]
    [TextPortControl(Default = "")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Text
    {
        get => GetInput<string>() ?? "";
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.Length), nameof(TextNode.StringLengthOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Length
    {
        get => GetOutput<int>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Length = new StringInfo(Text).LengthInTextElements;
        return Task.CompletedTask;
    }
}

[Node(typeof(StringCategory), nameof(TextNode.SliceStringNode), nameof(TextNode.SliceStringNodeDescription),
    typeof(TextNode))]
public class SliceStringNode : NodeLogic
{
    [InputPort(nameof(TextNode.Text), nameof(TextNode.TextDescription), typeof(TextNode))]
    [TextPortControl(Default = "")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Text
    {
        get => GetInput<string>() ?? "";
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.StartIndexLabel), nameof(TextNode.StartIndexDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1000000, Digits = 0, Default = 0)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Position
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Length), nameof(TextNode.LengthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1000000, Digits = 0, Default = 10)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Length
    {
        get => GetInput<int>();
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
        var info = new StringInfo(Text);
        var total = info.LengthInTextElements;
        var start = Math.Clamp(Position, 0, total);
        var len = Math.Clamp(Length, 0, total - start);
        Result = len <= 0 ? "" : info.SubstringByTextElements(start, len);
        return Task.CompletedTask;
    }
}

[Node(typeof(StringCategory), nameof(TextNode.ReplaceStringNode), nameof(TextNode.ReplaceStringNodeDescription),
    typeof(TextNode))]
public class ReplaceStringNode : NodeLogic
{
    [InputPort(nameof(TextNode.Text), nameof(TextNode.TextDescription), typeof(TextNode))]
    [TextPortControl(Default = "")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Text
    {
        get => GetInput<string>() ?? "";
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FindLabel), nameof(TextNode.FindDescription), typeof(TextNode))]
    [TextPortControl(Default = "")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Find
    {
        get => GetInput<string>() ?? "";
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ReplaceLabel), nameof(TextNode.ReplaceDescription), typeof(TextNode))]
    [TextPortControl(Default = "")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Replace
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
        Result = string.IsNullOrEmpty(Find) ? Text : Text.Replace(Find, Replace, StringComparison.Ordinal);
        return Task.CompletedTask;
    }
}

[Node(typeof(StringCategory), nameof(TextNode.StringCaseNode), nameof(TextNode.StringCaseNodeDescription),
    typeof(TextNode))]
public class StringCaseNode : NodeLogic
{
    [InputPort(nameof(TextNode.Text), nameof(TextNode.TextDescription), typeof(TextNode))]
    [TextPortControl(Default = "")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Text
    {
        get => GetInput<string>() ?? "";
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OperationLabel), nameof(TextNode.OperationDescription), typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(StringCaseMode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Mode
    {
        get => GetInput<int>();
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
        Result = (StringCaseMode)Mode switch
        {
            StringCaseMode.Upper => Text.ToUpperInvariant(),
            StringCaseMode.Lower => Text.ToLowerInvariant(),
            StringCaseMode.Title => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(Text.ToLowerInvariant()),
            StringCaseMode.Trim => Text.Trim(),
            _ => Text
        };
        return Task.CompletedTask;
    }
}

[Node(typeof(StringCategory), nameof(TextNode.StringContainsNode), nameof(TextNode.StringContainsNodeDescription),
    typeof(TextNode))]
public class StringContainsNode : NodeLogic
{
    [InputPort(nameof(TextNode.Text), nameof(TextNode.TextDescription), typeof(TextNode))]
    [TextPortControl(Default = "")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Text
    {
        get => GetInput<string>() ?? "";
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FindLabel), nameof(TextNode.FindDescription), typeof(TextNode))]
    [TextPortControl(Default = "")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Pattern
    {
        get => GetInput<string>() ?? "";
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.OperationLabel), nameof(TextNode.OperationDescription), typeof(TextNode))]
    [EnumPortControl(Default = 0, IsEditable = false, Items = typeof(StringMatchMode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Mode
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.BoolValueLabel), nameof(TextNode.BoolValueDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Matched
    {
        get => GetOutput<bool>();
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.Index), nameof(TextNode.IndexDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Index
    {
        get => GetOutput<int>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        Index = string.IsNullOrEmpty(Pattern) ? 0 : Text.IndexOf(Pattern, StringComparison.Ordinal);
        Matched = (StringMatchMode)Mode switch
        {
            StringMatchMode.Contains => Text.Contains(Pattern, StringComparison.Ordinal),
            StringMatchMode.StartsWith => Text.StartsWith(Pattern, StringComparison.Ordinal),
            StringMatchMode.EndsWith => Text.EndsWith(Pattern, StringComparison.Ordinal),
            StringMatchMode.Equals => string.Equals(Text, Pattern, StringComparison.Ordinal),
            _ => false
        };
        return Task.CompletedTask;
    }
}

[Node(typeof(StringCategory), nameof(TextNode.StringRepeatNode), nameof(TextNode.StringRepeatNodeDescription),
    typeof(TextNode))]
public class StringRepeatNode : NodeLogic
{
    [InputPort(nameof(TextNode.Text), nameof(TextNode.TextDescription), typeof(TextNode))]
    [TextPortControl(Default = "")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Text
    {
        get => GetInput<string>() ?? "";
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.CountLabel), nameof(TextNode.CountDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1000, Digits = 0, Default = 3)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Count
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.StringConcatSeparator), nameof(TextNode.StringConcatSeparatorDescription),
        typeof(TextNode))]
    [TextPortControl(Default = "")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Separator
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
        var count = Math.Clamp(Count, 0, 1000);
        if (count == 0)
        {
            Result = "";
            return Task.CompletedTask;
        }

        var sb = new StringBuilder();
        for (var i = 0; i < count; i++)
        {
            if (i > 0) sb.Append(Separator);
            sb.Append(Text);
        }

        Result = sb.ToString();
        return Task.CompletedTask;
    }
}

[Node(typeof(StringCategory), nameof(TextNode.StringPadNode), nameof(TextNode.StringPadNodeDescription),
    typeof(TextNode))]
public class StringPadNode : NodeLogic
{
    [InputPort(nameof(TextNode.Text), nameof(TextNode.TextDescription), typeof(TextNode))]
    [TextPortControl(Default = "")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Text
    {
        get => GetInput<string>() ?? "";
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeWidthLabel), nameof(TextNode.AlignmentWidthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 0, Max = 1000, Digits = 0, Default = 8)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Width
    {
        get => GetInput<int>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.Character), nameof(TextNode.CharacterDescription), typeof(TextNode))]
    [TextPortControl(Default = "0")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string PadChar
    {
        get => GetInput<string>() ?? " ";
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.PadLeftLabel), nameof(TextNode.PadLeftDescription), typeof(TextNode))]
    [BoolPortControl(Default = true)]
    [PortColorSetting(nameof(Colors.Green))]
    public bool PadLeft
    {
        get => GetInput<bool>();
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
        var width = Math.Clamp(Width, 0, 1000);
        var ch = string.IsNullOrEmpty(PadChar) ? ' ' : PadChar[0];
        Result = PadLeft ? Text.PadLeft(width, ch) : Text.PadRight(width, ch);
        return Task.CompletedTask;
    }
}

[Node(typeof(StringCategory), nameof(TextNode.StringReverseNode), nameof(TextNode.StringReverseNodeDescription),
    typeof(TextNode))]
public class StringReverseNode : NodeLogic
{
    [InputPort(nameof(TextNode.Text), nameof(TextNode.TextDescription), typeof(TextNode))]
    [TextPortControl(Default = "")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Text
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
        var elements = new List<string>();
        var e = StringInfo.GetTextElementEnumerator(Text);
        while (e.MoveNext()) elements.Add((string)e.Current);
        elements.Reverse();
        Result = string.Concat(elements);
        return Task.CompletedTask;
    }
}

[Node(typeof(StringCategory), nameof(TextNode.StringSplitGetNode), nameof(TextNode.StringSplitGetNodeDescription),
    typeof(TextNode))]
public class StringSplitGetNode : NodeLogic
{
    [InputPort(nameof(TextNode.Text), nameof(TextNode.TextDescription), typeof(TextNode))]
    [TextPortControl(Default = "A,B,C")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Text
    {
        get => GetInput<string>() ?? "";
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.StringConcatSeparator), nameof(TextNode.StringConcatSeparatorDescription),
        typeof(TextNode))]
    [TextPortControl(Default = ",")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Separator
    {
        get => GetInput<string>() ?? ",";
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

    [OutputPort(nameof(TextNode.Result), nameof(TextNode.ResultDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Part
    {
        get => GetOutput<string>() ?? "";
        set => SetOutput(value);
    }

    [OutputPort(nameof(TextNode.CountLabel), nameof(TextNode.CountDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public int Count
    {
        get => GetOutput<int>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        var parts = string.IsNullOrEmpty(Separator) ? [Text] : Text.Split(Separator);
        Count = parts.Length;
        Part = Index >= 0 && Index < parts.Length ? parts[Index] : "";
        return Task.CompletedTask;
    }
}

[Node(typeof(StringCategory), nameof(TextNode.StringToNumberNode), nameof(TextNode.StringToNumberNodeDescription),
    typeof(TextNode))]
public class StringToNumberNode : NodeLogic
{
    [InputPort(nameof(TextNode.Text), nameof(TextNode.TextDescription), typeof(TextNode))]
    [TextPortControl(Default = "0")]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public string Text
    {
        get => GetInput<string>() ?? "";
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.FallbackLabel), nameof(TextNode.FallbackDescription), typeof(TextNode))]
    [NumberPortControl(Min = -1000000, Max = 1000000, Default = 0f)]
    [PortColorSetting(nameof(Colors.DarkOrange))]
    public float Fallback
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

    [OutputPort(nameof(TextNode.SuccessLabel), nameof(TextNode.SuccessDescription), typeof(TextNode))]
    [PortColorSetting(nameof(Colors.Green))]
    public bool Success
    {
        get => GetOutput<bool>();
        set => SetOutput(value);
    }

    protected override Task Calculate()
    {
        if (float.TryParse(Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
        {
            Value = parsed;
            Success = true;
        }
        else
        {
            Value = Fallback;
            Success = false;
        }

        return Task.CompletedTask;
    }
}