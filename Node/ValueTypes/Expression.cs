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

    /// <summary>
    /// Returns an algebraically normalized expression without evaluating variables.
    /// </summary>
    public Expression Simplify() => SimplifyCore(this);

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
        return SimplifyFunction(functionName, arguments);
    }

    public static Expression Sin(Expression value) => Apply("Sin", value);
    public static Expression Cos(Expression value) => Apply("Cos", value);

    public static Expression Pow(Expression value, Expression exponent)
    {
        if (exponent.IsConstant)
        {
            if (exponent.ConstantValue == 0) return Constant(1);
            if (exponent.ConstantValue == 1) return value;
        }
        if (value.IsConstant && exponent.IsConstant)
            return Constant(Math.Pow(value.ConstantValue, exponent.ConstantValue));
        if (exponent.IsConstant && exponent.ConstantValue >= 0 &&
            exponent.ConstantValue == Math.Truncate(exponent.ConstantValue))
        {
            if (value.Kind == ExpressionKind.Negate)
            {
                var positivePower = Pow(value.Left!, exponent);
                return exponent.ConstantValue % 2 == 0 ? positivePower : -positivePower;
            }
            if (value.Kind == ExpressionKind.Function && value.FunctionName == "Abs" &&
                exponent.ConstantValue % 2 == 0)
                return Pow(value.Arguments![0], exponent);
        }
        if (value.Kind == ExpressionKind.Multiply && exponent.IsConstant &&
            exponent.ConstantValue >= 0 && exponent.ConstantValue == Math.Truncate(exponent.ConstantValue))
            return SimplifyMultiply(Pow(value.Left!, exponent), Pow(value.Right!, exponent));
        if (value.Kind == ExpressionKind.Power && value.Right!.IsConstant &&
            exponent.IsConstant && value.Right.ConstantValue >= 0 && exponent.ConstantValue >= 0 &&
            value.Right.ConstantValue == Math.Truncate(value.Right.ConstantValue) &&
            exponent.ConstantValue == Math.Truncate(exponent.ConstantValue))
            return Pow(value.Left!, Constant(value.Right.ConstantValue * exponent.ConstantValue));
        if (exponent.IsConstant && exponent.ConstantValue > 1 &&
            exponent.ConstantValue <= 16 && exponent.ConstantValue == Math.Truncate(exponent.ConstantValue) &&
            GetExpansionTermCount(value, 256) > 1 &&
            CanExpandPower(value, (int)exponent.ConstantValue))
        {
            var result = value;
            for (var i = 1; i < (int)exponent.ConstantValue; i++)
                result = SimplifyMultiply(result, value);
            return result;
        }
        return new Expression(ExpressionKind.Power, left: value, right: exponent);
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

    public static Expression operator +(Expression left, Expression right) => SimplifyAdd(left, right);

    public static Expression operator -(Expression left, Expression right) => SimplifyAdd(left, -right);

    public static Expression operator *(Expression left, Expression right) => SimplifyMultiply(left, right);

    public static Expression operator /(Expression left, Expression right) => SimplifyDivide(left, right);

    public static Expression operator -(Expression value)
    {
        if (value.IsConstant) return Constant(-value.ConstantValue);
        if (value.Kind == ExpressionKind.Negate) return value.Left!;
        if (value.Kind == ExpressionKind.Multiply)
            return SimplifyMultiply(Constant(-1), value);
        if (value.Kind == ExpressionKind.Add)
            return SimplifyAdd(-value.Left!, -value.Right!);
        if (value.Kind == ExpressionKind.Subtract)
            return SimplifyAdd(-value.Left!, value.Right!);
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
        if (Kind == ExpressionKind.Constant)
            return HashCode.Combine(Kind, ConstantValue);
        if (Kind == ExpressionKind.Variable)
            return HashCode.Combine(Kind, VariableName, HasVariableValue, HasVariableValue ? VariableValue : 0d);
        if (Kind == ExpressionKind.Function)
        {
            var hash = new HashCode();
            hash.Add(Kind);
            hash.Add(FunctionName);
            foreach (var argument in Arguments!) hash.Add(argument);
            return hash.ToHashCode();
        }
        return HashCode.Combine(Kind, Left, Right);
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
            "Min" => a.Min(),
            "Max" => a.Max(),
            "Clamp" => Math.Clamp(a[0], Math.Min(a[1], a[2]), Math.Max(a[1], a[2])),
            "Sqrt" => Math.Sqrt(Math.Max(0, a[0])),
            "Floor" => Math.Floor(a[0]),
            "Ceiling" => Math.Ceiling(a[0]),
            "Round" => Math.Round(a[0]),
            "Fraction" => a[0] - Math.Floor(a[0]),
            "Sin" => Math.Sin(a[0]),
            "Cos" => Math.Cos(a[0]),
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

    private static Expression SimplifyCore(Expression expression)
    {
        switch (expression.Kind)
        {
            case ExpressionKind.Constant:
            case ExpressionKind.Variable:
                return expression;
            case ExpressionKind.Sin:
                return Apply("Sin", SimplifyCore(expression.Left!));
            case ExpressionKind.Cos:
                return Apply("Cos", SimplifyCore(expression.Left!));
            case ExpressionKind.Negate:
                return -SimplifyCore(expression.Left!);
            case ExpressionKind.Power:
                return Pow(SimplifyCore(expression.Left!), SimplifyCore(expression.Right!));
            case ExpressionKind.Subtract:
                return SimplifyAdd(SimplifyCore(expression.Left!), -SimplifyCore(expression.Right!));
            case ExpressionKind.Add:
                return SimplifyAdd(SimplifyCore(expression.Left!), SimplifyCore(expression.Right!));
            case ExpressionKind.Multiply:
                return SimplifyMultiply(SimplifyCore(expression.Left!), SimplifyCore(expression.Right!));
            case ExpressionKind.Divide:
                return SimplifyDivide(SimplifyCore(expression.Left!), SimplifyCore(expression.Right!));
            case ExpressionKind.Function:
                return SimplifyFunction(expression.FunctionName!, expression.Arguments!.Select(SimplifyCore).ToArray());
            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    private static Expression SimplifyDivide(Expression numerator, Expression denominator)
    {
        if (denominator.IsConstant)
        {
            if (Math.Abs(denominator.ConstantValue) < 0.0001) return Constant(0);
            if (numerator.IsConstant) return Constant(numerator.ConstantValue / denominator.ConstantValue);
            if (denominator.ConstantValue == 1) return numerator;
            return SimplifyMultiply(numerator, Constant(1 / denominator.ConstantValue));
        }
        if (numerator.IsConstant && numerator.ConstantValue == 0) return Constant(0);
        if (numerator.Kind == ExpressionKind.Negate)
            return -SimplifyDivide(numerator.Left!, denominator);
        if (denominator.Kind == ExpressionKind.Negate)
            return -SimplifyDivide(numerator, denominator.Left!);
        return new Expression(ExpressionKind.Divide, left: numerator, right: denominator);
    }

    private static bool CanExpandPower(Expression value, int exponent)
    {
        var terms = GetExpansionTermCount(value, 256);
        long estimate = 1;
        for (var i = 0; i < exponent; i++)
        {
            estimate *= terms;
            if (estimate > 256) return false;
        }
        return true;
    }

    private static Expression SimplifyAdd(Expression left, Expression right)
    {
        var terms = new List<Expression>();
        CollectAddends(left, terms);
        CollectAddends(right, terms);
        terms.Sort(CompareExpressions);

        var constant = 0d;
        for (var i = terms.Count - 1; i >= 0; i--)
        {
            if (!terms[i].IsConstant) continue;
            constant += terms[i].ConstantValue;
            terms.RemoveAt(i);
        }
        if (constant != 0) terms.Add(Constant(constant));

        for (var i = 0; i < terms.Count; i++)
        {
            for (var j = i + 1; j < terms.Count; j++)
            {
                if (TryMatchPythagoreanComplement(terms[i], terms[j], out var replacement))
                {
                    terms[i] = replacement;
                    terms.RemoveAt(j--);
                }
                else if (TryMatchPythagoreanComplement(terms[j], terms[i], out replacement))
                {
                    terms[i] = replacement;
                    terms.RemoveAt(j--);
                }
                else if (TryMatchScaledPythagoreanIdentity(terms[i], terms[j], out var coefficient))
                {
                    terms[i] = coefficient;
                    terms.RemoveAt(j--);
                }
            }
        }

        terms.Sort(CompareExpressions);
        var coefficients = new Dictionary<Expression, double>();
        foreach (var term in terms)
        {
            if (term.IsConstant)
            {
                constant += term.ConstantValue;
                continue;
            }

            var coefficient = 1d;
            var core = term;
            if (term.Kind == ExpressionKind.Negate)
            {
                coefficient = -1d;
                core = term.Left!;
                if (core.Kind == ExpressionKind.Multiply && core.Left!.IsConstant)
                {
                    coefficient *= core.Left.ConstantValue;
                    core = core.Right!;
                }
            }
            else if (term.Kind == ExpressionKind.Multiply && term.Left!.IsConstant)
            {
                coefficient = term.Left.ConstantValue;
                core = term.Right!;
            }

            coefficients[core] = coefficients.GetValueOrDefault(core) + coefficient;
        }

        var result = new List<Expression>();
        foreach (var pair in coefficients.Where(pair => pair.Value != 0))
        {
            var term = pair.Value == 1 ? pair.Key : pair.Value == -1 ? -pair.Key : SimplifyMultiply(Constant(pair.Value), pair.Key);
            result.Add(term);
        }
        if (constant != 0 || result.Count == 0) result.Add(Constant(constant));
        result.Sort(CompareExpressions);

        var combined = result[0];
        for (var i = 1; i < result.Count; i++)
            combined = new Expression(ExpressionKind.Add, left: combined, right: result[i]);
        return combined;
    }

    private static void CollectAddends(Expression expression, List<Expression> terms)
    {
        if (expression.Kind == ExpressionKind.Add)
        {
            CollectAddends(expression.Left!, terms);
            CollectAddends(expression.Right!, terms);
        }
        else
        {
            terms.Add(expression);
        }
    }

    private static Expression SimplifyMultiply(Expression left, Expression right)
    {
        if ((left.Kind == ExpressionKind.Add || right.Kind == ExpressionKind.Add) &&
            (long)GetExpansionTermCount(left, 256) * GetExpansionTermCount(right, 256) <= 256)
        {
            if (left.Kind == ExpressionKind.Add)
                return SimplifyAdd(SimplifyMultiply(left.Left!, right), SimplifyMultiply(left.Right!, right));
            return SimplifyAdd(SimplifyMultiply(left, right.Left!), SimplifyMultiply(left, right.Right!));
        }

        var factors = new List<Expression>();
        CollectFactors(left, factors);
        CollectFactors(right, factors);
        factors.Sort(CompareExpressions);

        var coefficient = 1d;
        var powers = new Dictionary<Expression, double>();
        foreach (var factor in factors)
        {
            if (factor.IsConstant)
            {
                coefficient *= factor.ConstantValue;
                continue;
            }

            var basis = factor;
            var exponent = 1d;
            if (factor.Kind == ExpressionKind.Power && factor.Right!.IsConstant &&
                factor.Right.ConstantValue >= 0 && factor.Right.ConstantValue == Math.Truncate(factor.Right.ConstantValue))
            {
                basis = factor.Left!;
                exponent = factor.Right.ConstantValue;
            }
            powers[basis] = powers.GetValueOrDefault(basis) + exponent;
        }

        if (coefficient == 0) return Constant(0);
        var result = new List<Expression>();
        foreach (var pair in powers.Where(pair => pair.Value != 0))
            result.Add(pair.Value == 1 ? pair.Key : Pow(pair.Key, Constant(pair.Value)));
        result.Sort(CompareExpressions);

        if (coefficient != 1 || result.Count == 0)
            result.Insert(0, Constant(coefficient));

        var combined = result[0];
        for (var i = 1; i < result.Count; i++)
            combined = new Expression(ExpressionKind.Multiply, left: combined, right: result[i]);
        return combined;
    }

    private static int GetExpansionTermCount(Expression expression, int limit)
    {
        if (expression.Kind == ExpressionKind.Add)
            return Math.Min(limit + 1,
                GetExpansionTermCount(expression.Left!, limit) + GetExpansionTermCount(expression.Right!, limit));
        if (expression.Kind == ExpressionKind.Multiply)
            return (int)Math.Min(limit + 1L,
                (long)GetExpansionTermCount(expression.Left!, limit) * GetExpansionTermCount(expression.Right!, limit));
        return 1;
    }

    private static void CollectFactors(Expression expression, List<Expression> factors)
    {
        if (expression.Kind == ExpressionKind.Multiply)
        {
            CollectFactors(expression.Left!, factors);
            CollectFactors(expression.Right!, factors);
        }
        else if (expression.Kind == ExpressionKind.Negate)
        {
            factors.Add(Constant(-1));
            CollectFactors(expression.Left!, factors);
        }
        else
        {
            factors.Add(expression);
        }
    }

    private static Expression SimplifyFunction(string name, Expression[] arguments)
    {
        if (name == "OneMinus" && arguments.Length == 1)
            return Constant(1) - arguments[0];
        if (name == "Reciprocal" && arguments.Length == 1)
            return Constant(1) / arguments[0];
        if (name == "Exp2" && arguments.Length == 1)
            return Pow(Constant(2), arguments[0]);
        if (name == "Exp" && arguments.Length == 1 &&
            TryGetSumArguments(arguments[0], out var expLeft, out var expRight, out _))
            return Apply("Exp", expLeft) * Apply("Exp", expRight);
        if (name == "DegreesToRadians" && arguments.Length == 1)
            return arguments[0] * Constant(Math.PI / 180);
        if (name == "RadiansToDegrees" && arguments.Length == 1)
            return arguments[0] * Constant(180 / Math.PI);
        if (name == "Hypot" && arguments.Length == 2)
            return Apply("Sqrt", Pow(arguments[0], Constant(2)) + Pow(arguments[1], Constant(2)));

        if (arguments.Length == 1)
        {
            var value = arguments[0];
            if (value.Kind == ExpressionKind.Negate)
            {
                var positive = value.Left!;
                if (name is "Sin" or "Tan" or "Asin" or "Atan" or "Cbrt" or "Sign" or "Round" or "Truncate")
                    return -Apply(name, positive);
                if (name is "Cos" or "Abs")
                    return Apply(name, positive);
                if (name == "Floor") return -Apply("Ceiling", positive);
                if (name == "Ceiling") return -Apply("Floor", positive);
                if (name == "Acos") return Constant(Math.PI) - Apply("Acos", positive);
            }
            if (name == "Abs")
            {
                if (value.Kind == ExpressionKind.Function && value.FunctionName == "Abs") return value;
            }
            if (name == "Sqrt" && value.Kind == ExpressionKind.Power &&
                value.Right!.IsConstant && value.Right.ConstantValue >= 0 &&
                value.Right.ConstantValue == Math.Truncate(value.Right.ConstantValue) &&
                value.Right.ConstantValue % 2 == 0)
            {
                var halfExponent = value.Right.ConstantValue / 2;
                var halfPower = Pow(value.Left!, Constant(halfExponent));
                return halfExponent % 2 == 0 ? halfPower : Apply("Abs", halfPower);
            }
            if (name == "Abs" && value.Kind == ExpressionKind.Power &&
                value.Right!.IsConstant && value.Right.ConstantValue >= 0 &&
                value.Right.ConstantValue == Math.Truncate(value.Right.ConstantValue) &&
                value.Right.ConstantValue % 2 == 0)
                return value;
            if (name == "Cbrt" && value.Kind == ExpressionKind.Power &&
                value.Right!.IsConstant && value.Right.ConstantValue >= 0 &&
                value.Right.ConstantValue == Math.Truncate(value.Right.ConstantValue) &&
                value.Right.ConstantValue % 3 == 0)
                return Pow(value.Left!, Constant(value.Right.ConstantValue / 3));
            if (name is "Sin" or "Cos" && TryGetSumArguments(value, out var sumLeft, out var sumRight, out var sumSign))
            {
                var sinLeft = Apply("Sin", sumLeft);
                var cosLeft = Apply("Cos", sumLeft);
                var sinRight = Apply("Sin", sumRight);
                var cosRight = Apply("Cos", sumRight);
                return name == "Sin"
                    ? sinLeft * cosRight + sumSign * (cosLeft * sinRight)
                    : cosLeft * cosRight - sumSign * (sinLeft * sinRight);
            }
            if (name is "Sin" or "Cos" && TryGetDoubleArgument(value, out var doubleArgument))
            {
                var sin = Apply("Sin", doubleArgument);
                var cos = Apply("Cos", doubleArgument);
                return name == "Sin"
                    ? Constant(2) * sin * cos
                    : Pow(cos, Constant(2)) - Pow(sin, Constant(2));
            }
            if (name == "Tan" && value.Kind == ExpressionKind.Function && value.FunctionName == "Atan")
                return value.Arguments![0];
            if (name == "Log" && value.Kind == ExpressionKind.Function && value.FunctionName == "Exp")
                return value.Arguments![0];
            if (name == "Log10" && value.Kind == ExpressionKind.Power &&
                value.Left!.IsConstant && value.Left.ConstantValue == 10)
                return value.Right!;
            if (name == "Log2" && value.Kind == ExpressionKind.Power &&
                value.Left!.IsConstant && value.Left.ConstantValue == 2)
                return value.Right!;
        }
        if (name is "Min" or "Max")
        {
            var flattened = new List<Expression>();
            foreach (var argument in arguments)
            {
                if (argument.Kind == ExpressionKind.Function && argument.FunctionName == name)
                    flattened.AddRange(argument.Arguments!);
                else
                    flattened.Add(argument);
            }

            var distinct = flattened.Distinct().ToArray();
            if (distinct.Length == 1) return distinct[0];

            if (distinct.Length == 2)
            {
                var opposite = name == "Min" ? "Max" : "Min";
                foreach (var candidate in distinct)
                {
                    if (candidate.Kind != ExpressionKind.Function || candidate.FunctionName != opposite)
                        continue;
                    var common = candidate.Arguments!.FirstOrDefault(argument =>
                        distinct.Any(other => !ReferenceEquals(other, candidate) && other.Equals(argument)));
                    if (common is not null) return common;
                }
            }

            Array.Sort(distinct, CompareExpressions);
            arguments = distinct;
        }
        if (arguments.Length == 3 && (name is "SmoothMin" or "SmoothMax") &&
            CompareExpressions(arguments[0], arguments[1]) > 0)
            arguments = [arguments[1], arguments[0], arguments[2]];
        if (arguments.Length == 3 && name == "Clamp")
        {
            if (arguments[1].Equals(arguments[2])) return arguments[1];
            if (CompareExpressions(arguments[1], arguments[2]) > 0)
                arguments = [arguments[0], arguments[2], arguments[1]];
        }
        if (arguments.Length == 2 && name == "Hyperbolic" &&
            arguments[0].Kind == ExpressionKind.Negate && arguments[1].IsConstant)
        {
            var positive = Apply(name, arguments[0].Left!, arguments[1]);
            return (int)arguments[1].ConstantValue == 1 ? positive : -positive;
        }
        return new Expression(ExpressionKind.Function, functionName: name, arguments: arguments);
    }

    private static bool TryGetSumArguments(Expression value, out Expression left, out Expression right, out int rightSign)
    {
        left = null!;
        right = null!;
        rightSign = 1;
        if (value.Kind != ExpressionKind.Add) return false;
        left = value.Left!;
        if (value.Right!.Kind == ExpressionKind.Negate)
        {
            right = value.Right.Left!;
            rightSign = -1;
        }
        else
        {
            right = value.Right;
        }
        return true;
    }

    private static bool TryGetDoubleArgument(Expression value, out Expression argument)
    {
        argument = null!;
        if (value.Kind != ExpressionKind.Multiply) return false;
        if (value.Left!.IsConstant && value.Left.ConstantValue == 2)
        {
            argument = value.Right!;
            return true;
        }
        if (value.Right!.IsConstant && value.Right.ConstantValue == 2)
        {
            argument = value.Left!;
            return true;
        }
        return false;
    }

    private static int CompareExpressions(Expression left, Expression right)
    {
        var kind = left.Kind.CompareTo(right.Kind);
        if (kind != 0) return kind;
        switch (left.Kind)
        {
            case ExpressionKind.Constant:
                return left.ConstantValue.CompareTo(right.ConstantValue);
            case ExpressionKind.Variable:
                var name = StringComparer.Ordinal.Compare(left.VariableName, right.VariableName);
                if (name != 0) return name;
                var bound = left.HasVariableValue.CompareTo(right.HasVariableValue);
                return bound != 0 ? bound :
                    left.HasVariableValue ? left.VariableValue.CompareTo(right.VariableValue) : 0;
            case ExpressionKind.Function:
                var function = StringComparer.Ordinal.Compare(left.FunctionName, right.FunctionName);
                if (function != 0) return function;
                var count = left.Arguments!.Count.CompareTo(right.Arguments!.Count);
                if (count != 0) return count;
                for (var i = 0; i < left.Arguments.Count; i++)
                {
                    var comparison = CompareExpressions(left.Arguments[i], right.Arguments[i]);
                    if (comparison != 0) return comparison;
                }
                return 0;
            default:
                var lc = left.Left is null ? (right.Left is null ? 0 : -1) :
                    (right.Left is null ? 1 : CompareExpressions(left.Left, right.Left));
                if (lc != 0) return lc;
                return left.Right is null ? (right.Right is null ? 0 : -1) :
                    (right.Right is null ? 1 : CompareExpressions(left.Right, right.Right));
        }
    }

    private static bool TryMatchPythagoreanComplement(Expression constantTerm, Expression other, out Expression replacement)
    {
        replacement = null!;
        if (!constantTerm.IsConstant) return false;
        GetScalarMultiple(other, out var coefficient, out var core);
        if (!coefficient.IsConstant || coefficient.ConstantValue != -constantTerm.ConstantValue)
            return false;

        if (IsTrigSquare(core, "Sin", out var sinArgument))
            replacement = SimplifyMultiply(constantTerm,
                Pow(Apply("Cos", sinArgument), Constant(2)));
        else if (IsTrigSquare(core, "Cos", out var cosArgument))
            replacement = SimplifyMultiply(constantTerm,
                Pow(Apply("Sin", cosArgument), Constant(2)));
        else
            return false;

        return true;
    }

    private static bool TryMatchScaledPythagoreanIdentity(Expression left, Expression right, out Expression coefficient)
    {
        GetScalarMultiple(left, out var leftCoefficient, out var leftCore);
        GetScalarMultiple(right, out var rightCoefficient, out var rightCore);
        coefficient = leftCoefficient;
        return leftCoefficient.Equals(rightCoefficient) &&
               (IsTrigSquare(leftCore, "Sin", out var leftArgument) &&
                IsTrigSquare(rightCore, "Cos", out var rightArgument) &&
                leftArgument.Equals(rightArgument)
                || IsTrigSquare(leftCore, "Cos", out leftArgument) &&
                IsTrigSquare(rightCore, "Sin", out rightArgument) &&
                leftArgument.Equals(rightArgument));
    }

    private static void GetScalarMultiple(Expression expression, out Expression coefficient, out Expression core)
    {
        if (expression.Kind == ExpressionKind.Multiply && expression.Left!.IsConstant)
        {
            coefficient = expression.Left;
            core = expression.Right!;
            return;
        }
        if (expression.Kind == ExpressionKind.Negate)
        {
            coefficient = Constant(-1);
            core = expression.Left!;
            return;
        }
        coefficient = Constant(1);
        core = expression;
    }

    private static bool IsTrigSquare(Expression expression, string function, out Expression argument)
    {
        argument = null!;
        if (expression.Kind != ExpressionKind.Power ||
            !expression.Right!.IsConstant || expression.Right.ConstantValue != 2)
            return false;

        var value = expression.Left!;
        if (function == "Sin" && value.Kind == ExpressionKind.Sin ||
            function == "Cos" && value.Kind == ExpressionKind.Cos)
        {
            argument = value.Left!;
            return true;
        }
        if (value.Kind == ExpressionKind.Function && value.FunctionName == function &&
            value.Arguments!.Count == 1)
        {
            argument = value.Arguments[0];
            return true;
        }
        return false;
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
