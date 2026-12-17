using System.Globalization;
using Node.Graph.Port;
using Newtonsoft.Json;

namespace Node.ValueTypes;

public enum ExpressionKind
{
    Constant,
    Variable,
    Add,
    Subtract,
    Multiply,
    Divide,
    Power,
    Sin,
    Cos,
    Negate,
    Function
}

[JsonConverter(typeof(ExpressionJsonConverter))]
[PortValueAdapter(typeof(ExpressionPortAdapter))]
public sealed class Expression : IEquatable<Expression>
{
    public ExpressionKind Kind { get; private set; }
    public double ConstantValue { get; private set; }
    public string? VariableName { get; private set; }
    public double VariableValue { get; private set; }
    public bool HasVariableValue { get; private set; }
    public Expression? Left { get; private set; }
    public Expression? Right { get; private set; }
    public string? FunctionName { get; private set; }
    public IReadOnlyList<Expression>? Arguments { get; private set; }

    public Expression()
    {
    }

    private Expression(ExpressionKind kind, double constantValue = 0, string? variableName = null,
        Expression? left = null, Expression? right = null, double variableValue = 0, bool hasVariableValue = false,
        string? functionName = null, Expression[]? arguments = null)
    {
        Kind = kind;
        ConstantValue = constantValue;
        VariableName = variableName;
        VariableValue = variableValue;
        HasVariableValue = hasVariableValue;
        Left = left;
        Right = right;
        FunctionName = functionName;
        Arguments = arguments is null ? null : Array.AsReadOnly(arguments.ToArray());
    }

    public bool IsConstant => Kind == ExpressionKind.Constant;

    public static Expression Constant(double value) => new(ExpressionKind.Constant, value);
    internal static Expression Restore(ExpressionKind kind, double constantValue, string? variableName, Expression? left, Expression? right, double variableValue, bool hasVariableValue, string? functionName, Expression[]? arguments)
        => new(kind, constantValue, variableName, left, right, variableValue, hasVariableValue, functionName, arguments);
    public static Expression Variable(string name, double? value = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new Expression(ExpressionKind.Variable, variableName: name, variableValue: value ?? 0, hasVariableValue: value.HasValue);
    }

    public static Expression Apply(string functionName, params Expression[] arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(functionName);
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Length == 0) throw new ArgumentException("At least one argument is required.", nameof(arguments));
        if (arguments.All(argument => argument.IsConstant))
            return Constant(EvaluateFunction(functionName, arguments.Select(argument => argument.ConstantValue).ToArray()));
        return new Expression(ExpressionKind.Function, functionName: functionName, arguments: arguments);
    }

    public static Expression Sin(Expression value) => Unary(ExpressionKind.Sin, value);
    public static Expression Cos(Expression value) => Unary(ExpressionKind.Cos, value);

    public static Expression Pow(Expression value, Expression exponent)
    {
        if (exponent.IsConstant)
        {
            if (exponent.ConstantValue == 0) return Constant(1);
            if (exponent.ConstantValue == 1) return value;
        }

        if (value.IsConstant && exponent.IsConstant)
            return Constant(Math.Pow(value.ConstantValue, exponent.ConstantValue));

        return new Expression(ExpressionKind.Power, left: value, right: exponent);
    }

    private static Expression Unary(ExpressionKind kind, Expression value)
    {
        if (value.IsConstant)
            return Constant(kind switch
            {
                ExpressionKind.Sin => Math.Sin(value.ConstantValue),
                ExpressionKind.Cos => Math.Cos(value.ConstantValue),
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            });

        return new Expression(kind, left: value);
    }

    public double Evaluate(IReadOnlyDictionary<string, double>? variables = null)
    {
        return Kind switch
        {
            ExpressionKind.Constant => ConstantValue,
            ExpressionKind.Variable => variables is not null && variables.TryGetValue(VariableName!, out var value)
                ? value
                : HasVariableValue
                    ? VariableValue
                    : throw new InvalidOperationException($"No value was supplied for variable '{VariableName}'."),
            ExpressionKind.Add => Left!.Evaluate(variables) + Right!.Evaluate(variables),
            ExpressionKind.Subtract => Left!.Evaluate(variables) - Right!.Evaluate(variables),
            ExpressionKind.Multiply => Left!.Evaluate(variables) * Right!.Evaluate(variables),
            ExpressionKind.Divide => Math.Abs(Right!.Evaluate(variables)) < 0.0001
                ? 0
                : Left!.Evaluate(variables) / Right.Evaluate(variables),
            ExpressionKind.Power => Math.Pow(Left!.Evaluate(variables), Right!.Evaluate(variables)),
            ExpressionKind.Sin => Math.Sin(Left!.Evaluate(variables)),
            ExpressionKind.Cos => Math.Cos(Left!.Evaluate(variables)),
            ExpressionKind.Negate => -Left!.Evaluate(variables),
            ExpressionKind.Function => EvaluateFunction(FunctionName!, Arguments!.Select(argument => argument.Evaluate(variables)).ToArray()),
            _ => throw new ArgumentOutOfRangeException()
        };
    }

    public static Expression operator +(Expression left, Expression right)
    {
        if (left.IsConstant && left.ConstantValue == 0) return right;
        if (right.IsConstant && right.ConstantValue == 0) return left;
        if (TryMatchPythagoreanIdentity(left, right)) return Constant(1);
        if (left.IsConstant && right.IsConstant) return Constant(left.ConstantValue + right.ConstantValue);
        return new Expression(ExpressionKind.Add, left: left, right: right);
    }

    public static Expression operator -(Expression left, Expression right)
    {
        if (right.IsConstant && right.ConstantValue == 0) return left;
        if (left.Equals(right)) return Constant(0);
        if (left.IsConstant && right.IsConstant) return Constant(left.ConstantValue - right.ConstantValue);
        return new Expression(ExpressionKind.Subtract, left: left, right: right);
    }

    public static Expression operator *(Expression left, Expression right)
    {
        if ((left.IsConstant && left.ConstantValue == 0) || (right.IsConstant && right.ConstantValue == 0))
            return Constant(0);
        if (left.IsConstant && left.ConstantValue == 1) return right;
        if (right.IsConstant && right.ConstantValue == 1) return left;
        if (left.IsConstant && right.IsConstant) return Constant(left.ConstantValue * right.ConstantValue);
        return new Expression(ExpressionKind.Multiply, left: left, right: right);
    }

    public static Expression operator /(Expression left, Expression right)
    {
        if (right.IsConstant && Math.Abs(right.ConstantValue) < 0.0001) return Constant(0);
        if (left.IsConstant && left.ConstantValue == 0) return Constant(0);
        if (right.IsConstant && right.ConstantValue == 1) return left;
        if (left.IsConstant && right.IsConstant) return Constant(left.ConstantValue / right.ConstantValue);
        return new Expression(ExpressionKind.Divide, left: left, right: right);
    }

    public static Expression operator -(Expression value)
    {
        if (value.IsConstant) return Constant(-value.ConstantValue);
        if (value.Kind == ExpressionKind.Negate) return value.Left!;
        return new Expression(ExpressionKind.Negate, left: value);
    }

    public static implicit operator Expression(byte value) => Constant(value);
    public static implicit operator Expression(sbyte value) => Constant(value);
    public static implicit operator Expression(short value) => Constant(value);
    public static implicit operator Expression(ushort value) => Constant(value);
    public static implicit operator Expression(int value) => Constant(value);
    public static implicit operator Expression(uint value) => Constant(value);
    public static implicit operator Expression(long value) => Constant(value);
    public static implicit operator Expression(ulong value) => Constant(value);
    public static implicit operator Expression(float value) => Constant(value);
    public static implicit operator Expression(double value) => Constant(value);
    public static implicit operator Expression(decimal value) => Constant((double)value);

    public static explicit operator float(Expression value) => (float)value.Evaluate();
    public static explicit operator double(Expression value) => value.Evaluate();
    public static explicit operator decimal(Expression value) => (decimal)value.Evaluate();
    public static explicit operator int(Expression value) => (int)value.Evaluate();
    public static explicit operator long(Expression value) => (long)value.Evaluate();
    public static explicit operator uint(Expression value) => (uint)value.Evaluate();
    public static explicit operator ulong(Expression value) => (ulong)value.Evaluate();
    public static explicit operator short(Expression value) => (short)value.Evaluate();
    public static explicit operator ushort(Expression value) => (ushort)value.Evaluate();
    public static explicit operator byte(Expression value) => (byte)value.Evaluate();
    public static explicit operator sbyte(Expression value) => (sbyte)value.Evaluate();

    public bool Equals(Expression? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is null || Kind != other.Kind) return false;
        return Kind switch
        {
            ExpressionKind.Constant => ConstantValue.Equals(other.ConstantValue),
            ExpressionKind.Variable => string.Equals(VariableName, other.VariableName, StringComparison.Ordinal) &&
                HasVariableValue == other.HasVariableValue && (!HasVariableValue || VariableValue.Equals(other.VariableValue)),
            ExpressionKind.Function => string.Equals(FunctionName, other.FunctionName, StringComparison.Ordinal) &&
                Arguments!.SequenceEqual(other.Arguments!),
            _ => Equals(Left, other.Left) && Equals(Right, other.Right)
        };
    }

    public override bool Equals(object? obj) => obj is Expression other && Equals(other);
    public override int GetHashCode()
    {
        if (Kind == ExpressionKind.Variable)
            return HashCode.Combine(Kind, VariableName, HasVariableValue, VariableValue);
        if (Kind == ExpressionKind.Function)
        {
            var hash = new HashCode();
            hash.Add(Kind);
            hash.Add(FunctionName);
            foreach (var argument in Arguments!) hash.Add(argument);
            return hash.ToHashCode();
        }
        return HashCode.Combine(Kind, ConstantValue, VariableName, Left, Right);
    }

    public override string ToString()
    {
        return Kind switch
        {
            ExpressionKind.Constant => ConstantValue.ToString("G", CultureInfo.InvariantCulture),
            ExpressionKind.Variable => VariableName!,
            ExpressionKind.Add => $"({Left}+{Right})",
            ExpressionKind.Subtract => $"({Left}-{Right})",
            ExpressionKind.Multiply => $"({Left}*{Right})",
            ExpressionKind.Divide => $"({Left}/{Right})",
            ExpressionKind.Power => $"Power({Left},{Right})",
            ExpressionKind.Sin => $"Sin({Left})",
            ExpressionKind.Cos => $"Cos({Left})",
            ExpressionKind.Negate => $"(-{Left})",
            ExpressionKind.Function => FunctionName + "(" + string.Join(",", Arguments!) + ")",
            _ => throw new ArgumentOutOfRangeException()
        };
    }

    private static double EvaluateFunction(string name, double[] a)
    {
        return name switch
        {
            "Abs" => Math.Abs(a[0]),
            "Sign" => double.IsNaN(a[0]) ? 0 : Math.Sign(a[0]),
            "Min" => Math.Min(a[0], a[1]),
            "Max" => Math.Max(a[0], a[1]),
            "Clamp" => Math.Clamp(a[0], Math.Min(a[1], a[2]), Math.Max(a[1], a[2])),
            "Sqrt" => Math.Sqrt(Math.Max(0, a[0])),
            "Floor" => Math.Floor(a[0]),
            "Ceiling" => Math.Ceiling(a[0]),
            "Round" => Math.Round(a[0]),
            "Fraction" => a[0] - Math.Floor(a[0]),
            "Tan" => Math.Tan(a[0]),
            "Atan2" => Math.Atan2(a[0], a[1]),
            "DegreesToRadians" => a[0] * (Math.PI / 180),
            "RadiansToDegrees" => a[0] * (180 / Math.PI),
            "Modulo" => Math.Abs(a[1]) < 0.0001 ? 0 : a[0] % a[1],
            "Reciprocal" => Math.Abs(a[0]) < 0.0001 ? 0 : 1 / a[0],
            "OneMinus" => 1 - a[0],
            "Saturate" => Math.Clamp(a[0], 0, 1),
            "InverseLerp" => Math.Abs(a[1] - a[0]) < 0.0001 ? 0 : (a[2] - a[0]) / (a[1] - a[0]),
            "SmoothStep" => SmoothStep(a[0], a[1], a[2]),
            "Step" => a[1] < a[0] ? 0 : 1,
            "Repeat" => a[1] <= 0.0001 ? 0 : a[0] - Math.Floor(a[0] / a[1]) * a[1],
            "PingPong" => a[1] <= 0.0001 ? 0 : PingPong(a[0], a[1]),
            "Wrap" => a[2] - a[1] <= 0.0001 ? a[1] : a[0] - Math.Floor((a[0] - a[1]) / (a[2] - a[1])) * (a[2] - a[1]),
            "Exp" => Math.Exp(a[0]),
            "Exp2" => Math.Pow(2, a[0]),
            "Log" => a[0] <= 0 ? 0 : Math.Log(a[0]),
            "Log2" => a[0] <= 0 ? 0 : Math.Log2(a[0]),
            "Log10" => a[0] <= 0 ? 0 : Math.Log10(a[0]),
            "Asin" => Math.Asin(Math.Clamp(a[0], -1, 1)),
            "Acos" => Math.Acos(Math.Clamp(a[0], -1, 1)),
            "Atan" => Math.Atan(a[0]),
            "MapRange" => MapRange(a),
            "FloatCurve" => FloatCurve(a),
            "Snap" => Math.Abs(a[1]) < 1e-6 ? a[0] : Math.Floor(a[0] / a[1]) * a[1],
            "Truncate" => Math.Truncate(a[0]),
            "Hypot" => Math.Sqrt(a[0] * a[0] + a[1] * a[1]),
            "Cbrt" => Math.Cbrt(a[0]),
            "Hyperbolic" => Hyperbolic(a[0], (int)a[1]),
            "SmoothMin" => SmoothMinMax(a[0], a[1], a[2], false),
            "SmoothMax" => SmoothMinMax(a[0], a[1], a[2], true),
            "RemapAngleSigned" => RemapAngle(a[0], true),
            "RemapAngleUnsigned" => RemapAngle(a[0], false),
            _ => throw new ArgumentException("Unknown expression function '" + name + "'.", nameof(name))
        };
    }

    private static double MapRange(double[] a)
    {
        var denominator = a[2] - a[1];
        var factor = Math.Abs(denominator) < 1e-6 ? 0 : (a[0] - a[1]) / denominator;
        var clamp = a[7] != 0;
        if (clamp) factor = Math.Clamp(factor, 0, 1);
        switch ((int)a[6])
        {
            case 1:
                var steps = Math.Max(1, Math.Floor(a[5]));
                factor = Math.Floor(factor * (steps + 1)) / steps;
                if (clamp) factor = Math.Clamp(factor, 0, 1);
                break;
            case 2:
                var smooth = Math.Clamp(factor, 0, 1);
                factor = smooth * smooth * (3 - 2 * smooth);
                break;
            case 3:
                var t = Math.Clamp(factor, 0, 1);
                factor = t * t * t * (t * (t * 6 - 15) + 10);
                break;
        }
        return a[3] + factor * (a[4] - a[3]);
    }

    private static double FloatCurve(double[] a)
    {
        var value = Math.Pow(Math.Clamp(a[0], 0, 1), Math.Max(0.001, a[1]));
        value = ApplyBias(value, a[2]);
        value = ApplyGain(value, a[3]);
        return a[4] != 0 ? 1 - value : value;
    }

    private static double ApplyBias(double value, double bias)
    {
        bias = Math.Clamp(bias, 0.001, 0.999);
        return value / ((1 / bias - 2) * (1 - value) + 1);
    }

    private static double ApplyGain(double value, double gain)
    {
        return value < 0.5
            ? ApplyBias(value * 2, gain) * 0.5
            : ApplyBias(value * 2 - 1, 1 - gain) * 0.5 + 0.5;
    }

    private static double Hyperbolic(double value, int mode)
    {
        value = Math.Clamp(value, -20, 20);
        return mode switch
        {
            1 => Math.Cosh(value),
            2 => Math.Tanh(value),
            _ => Math.Sinh(value)
        };
    }

    private static double SmoothMinMax(double a, double b, double smoothness, bool isMax)
    {
        var k = Math.Max(0, smoothness);
        if (k < 1e-6) return isMax ? Math.Max(a, b) : Math.Min(a, b);
        var h = Math.Max(k - Math.Abs(a - b), 0) / k;
        return isMax ? Math.Max(a, b) + h * h * k * 0.25 : Math.Min(a, b) - h * h * k * 0.25;
    }

    private static double RemapAngle(double angle, bool signedRange)
    {
        var wrapped = ((angle % 360) + 360) % 360;
        if (signedRange && wrapped > 180) wrapped -= 360;
        return wrapped;
    }

    private static double SmoothStep(double a, double b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        t = t * t * (3 - 2 * t);
        return a + (b - a) * t;
    }

    private static double PingPong(double value, double length)
    {
        var t = value - Math.Floor(value / (length * 2)) * (length * 2);
        return length - Math.Abs(t - length);
    }

    private static bool TryMatchPythagoreanIdentity(Expression left, Expression right)
    {
        return IsTrigSquare(left, ExpressionKind.Sin, out var leftArgument) &&
               IsTrigSquare(right, ExpressionKind.Cos, out var rightArgument) &&
               leftArgument.Equals(rightArgument)
               || IsTrigSquare(left, ExpressionKind.Cos, out leftArgument) &&
               IsTrigSquare(right, ExpressionKind.Sin, out rightArgument) &&
               leftArgument.Equals(rightArgument);
    }

    private static bool IsTrigSquare(Expression expression, ExpressionKind function, out Expression argument)
    {
        argument = null!;
        if (expression.Kind != ExpressionKind.Power ||
            !expression.Right!.IsConstant || expression.Right.ConstantValue != 2 ||
            expression.Left!.Kind != function)
            return false;
        argument = expression.Left.Left!;
        return true;
    }
}

public sealed class ExpressionJsonConverter : JsonConverter<Expression>
{
    public override Expression? ReadJson(JsonReader reader, Type objectType, Expression? existingValue,
        bool hasExistingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null)
            return null;

        if (reader.TokenType is JsonToken.Integer or JsonToken.Float)
            return Expression.Constant(Convert.ToDouble(reader.Value, CultureInfo.InvariantCulture));

        if (reader.TokenType != JsonToken.StartObject)
            throw new JsonSerializationException($"Unexpected token {reader.TokenType} when reading an expression.");

        var json = Newtonsoft.Json.Linq.JObject.Load(reader);
        var kind = json["Kind"]?.ToObject<ExpressionKind>(serializer)
                   ?? throw new JsonSerializationException("Expression kind is missing.");
        var constant = json["ConstantValue"]?.ToObject<double>() ?? 0d;
        var variable = json["VariableName"]?.ToObject<string>();
        var variableValue = json["VariableValue"]?.ToObject<double>() ?? 0d;
        var hasVariableValue = json["HasVariableValue"]?.ToObject<bool>() ?? false;
        var functionName = json["FunctionName"]?.ToObject<string>();
        var arguments = json["Arguments"]?.ToObject<Expression[]>(serializer);
        var left = json["Left"]?.ToObject<Expression>(serializer);
        var right = json["Right"]?.ToObject<Expression>(serializer);
        return Expression.Restore(kind, constant, variable, left, right, variableValue, hasVariableValue, functionName, arguments);
    }

    public override void WriteJson(JsonWriter writer, Expression? value, JsonSerializer serializer)
    {
        if (value is null)
        {
            writer.WriteNull();
            return;
        }

        writer.WriteStartObject();
        writer.WritePropertyName("Kind");
        serializer.Serialize(writer, value.Kind);
        writer.WritePropertyName("ConstantValue");
        writer.WriteValue(value.ConstantValue);
        writer.WritePropertyName("VariableName");
        serializer.Serialize(writer, value.VariableName);
        writer.WritePropertyName("VariableValue");
        writer.WriteValue(value.VariableValue);
        writer.WritePropertyName("HasVariableValue");
        writer.WriteValue(value.HasVariableValue);
        writer.WritePropertyName("Left");
        serializer.Serialize(writer, value.Left);
        writer.WritePropertyName("Right");
        serializer.Serialize(writer, value.Right);
        writer.WritePropertyName("FunctionName");
        serializer.Serialize(writer, value.FunctionName);
        writer.WritePropertyName("Arguments");
        serializer.Serialize(writer, value.Arguments);
        writer.WriteEndObject();
    }
}
