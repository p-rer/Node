using System.Globalization;
using System.Numerics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Node.Graph.Port;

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
    Function,
    SymbolicConstant
}

[JsonConverter(typeof(ExpressionJsonConverter))]
[PortValueAdapter(typeof(ExpressionPortAdapter))]
public sealed class Expression : IEquatable<Expression>
{
    // Eager normalization is intended for small, local expressions. Large expression
    // graphs are retained as ASTs for the shader compiler instead of repeatedly
    // distributing and re-canonicalizing their entire subtrees.
    private const int MaxEagerSimplificationNodeCount = 128;
    private const int MaxEagerSimplificationDepth = 32;
    private const int MaxEagerExpansionTermCount = 64;

    [ThreadStatic] private static int _eagerSimplificationCallDepth;

    private readonly double _constantValue;
    private readonly byte _structuralNodeCount;
    private readonly byte _structuralDepth;

    public Expression()
    {
        _structuralNodeCount = 1;
        _structuralDepth = 1;
    }

    private Expression(ExpressionKind kind, double constantValue = 0, string? variableName = null,
        Expression? left = null, Expression? right = null, double variableValue = 0, bool hasVariableValue = false,
        string? functionName = null, Expression[]? arguments = null, ExactRational? exactRationalValue = null,
        bool isApproximate = false, string? symbolName = null)
    {
        Kind = kind;
        _constantValue = constantValue;
        ExactRationalValue = exactRationalValue;
        IsApproximate = isApproximate;
        SymbolName = symbolName;
        VariableName = variableName;
        VariableValue = variableValue;
        HasVariableValue = hasVariableValue;
        Left = left;
        Right = right;
        FunctionName = functionName;
        Arguments = arguments is null ? null : Array.AsReadOnly(arguments.ToArray());

        // Cache saturated structural metrics at construction time. Checking these values
        // is O(1), so the guard itself never has to traverse an already-large expression.
        var nodeCount = 1;
        var depth = 1;
        IncludeStructuralChild(left, ref nodeCount, ref depth);
        IncludeStructuralChild(right, ref nodeCount, ref depth);
        if (Arguments is not null)
            foreach (var argument in Arguments)
                IncludeStructuralChild(argument, ref nodeCount, ref depth);

        _structuralNodeCount = (byte)nodeCount;
        _structuralDepth = (byte)depth;
    }

    private static void IncludeStructuralChild(Expression? child, ref int nodeCount, ref int depth)
    {
        if (child is null) return;

        nodeCount = Math.Min(
            MaxEagerSimplificationNodeCount + 1,
            nodeCount + child._structuralNodeCount);
        depth = Math.Max(
            depth,
            Math.Min(MaxEagerSimplificationDepth + 1, child._structuralDepth + 1));
    }

    private bool IsWithinEagerSimplificationBudget =>
        _structuralNodeCount <= MaxEagerSimplificationNodeCount &&
        _structuralDepth <= MaxEagerSimplificationDepth;

    private static bool TryEnterEagerSimplification()
    {
        if (_eagerSimplificationCallDepth >= MaxEagerSimplificationDepth)
            return false;

        _eagerSimplificationCallDepth++;
        return true;
    }

    private static void ExitEagerSimplification()
    {
        _eagerSimplificationCallDepth--;
    }

    public ExpressionKind Kind { get; }
    public double ConstantValue => ExactRationalValue is { } exact ? exact.ToDouble() : _constantValue;
    public ExactRational? ExactRationalValue { get; }
    public bool IsApproximate { get; }
    public bool IsExactRational => Kind == ExpressionKind.Constant && ExactRationalValue.HasValue && !IsApproximate;
    public string? SymbolName { get; }
    public string? VariableName { get; }
    public double VariableValue { get; }
    public bool HasVariableValue { get; }
    public Expression? Left { get; }
    public Expression? Right { get; }
    public string? FunctionName { get; }
    public IReadOnlyList<Expression>? Arguments { get; }

    public bool IsConstant => Kind == ExpressionKind.Constant;

    public bool Equals(Expression? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is null || Kind != other.Kind) return false;
        return Kind switch
        {
            ExpressionKind.Constant => IsApproximate || other.IsApproximate
                ? IsApproximate && other.IsApproximate &&
                  (TryGetFiniteRationalValue(this, out var approximateLeft) &&
                   TryGetFiniteRationalValue(other, out var approximateRight)
                      ? approximateLeft.Equals(approximateRight)
                      : ConstantValue.Equals(other.ConstantValue))
                : ExactRationalValue.HasValue || other.ExactRationalValue.HasValue
                    ? ExactRationalValue.HasValue && other.ExactRationalValue.HasValue &&
                      ExactRationalValue.Value.Equals(other.ExactRationalValue.Value)
                    : ConstantValue.Equals(other.ConstantValue),
            ExpressionKind.SymbolicConstant => string.Equals(SymbolName, other.SymbolName, StringComparison.Ordinal),
            ExpressionKind.Variable => string.Equals(VariableName, other.VariableName, StringComparison.Ordinal) &&
                                       HasVariableValue == other.HasVariableValue && (!HasVariableValue ||
                                           VariableValue.Equals(other.VariableValue)),
            ExpressionKind.Function => string.Equals(FunctionName, other.FunctionName, StringComparison.Ordinal) &&
                                       Arguments!.SequenceEqual(other.Arguments!),
            _ => Equals(Left, other.Left) && Equals(Right, other.Right)
        };
    }

    /// <summary>Creates an exact rational constant from an arbitrary-precision numerator and denominator.</summary>
    public static Expression Rational(BigInteger numerator, BigInteger denominator)
    {
        var value = new ExactRational(numerator, denominator);
        return new Expression(ExpressionKind.Constant, exactRationalValue: value);
    }

    public static Expression Rational(BigInteger integer)
    {
        return Rational(integer, BigInteger.One);
    }

    public static Expression Rational(byte integer)
    {
        return Rational(new BigInteger(integer));
    }

    public static Expression Rational(sbyte integer)
    {
        return Rational(new BigInteger(integer));
    }

    public static Expression Rational(short integer)
    {
        return Rational(new BigInteger(integer));
    }

    public static Expression Rational(ushort integer)
    {
        return Rational(new BigInteger(integer));
    }

    public static Expression Rational(int integer)
    {
        return Rational(new BigInteger(integer));
    }

    public static Expression Rational(uint integer)
    {
        return Rational(new BigInteger(integer));
    }

    public static Expression Rational(long integer)
    {
        return Rational(new BigInteger(integer));
    }

    public static Expression Rational(ulong integer)
    {
        return Rational(new BigInteger(integer));
    }

    public static Expression Rational(decimal value)
    {
        var rational = ExactRational.FromDecimal(value);
        return Rational(rational.Numerator, rational.Denominator);
    }

    public static Expression Rational(string value)
    {
        var rational = ExactRational.Parse(value);
        return Rational(rational.Numerator, rational.Denominator);
    }

    /// <summary>
    ///     Returns an algebraically normalized expression without evaluating variables.
    /// </summary>
    public Expression Simplify()
    {
        // Explicit simplification is also bounded for oversized trees. Returning the
        // original immutable AST is preferable to an unbounded recursive rewrite.
        return IsWithinEagerSimplificationBudget ? SimplifyCore(this) : this;
    }

    /// <summary>Creates an approximate IEEE-754 constant. Use Rational for exact numeric values.</summary>
    public static Expression Constant(double value)
    {
        return new Expression(ExpressionKind.Constant, value, isApproximate: true);
    }

    public static Expression Pi()
    {
        return new Expression(ExpressionKind.SymbolicConstant, symbolName: "Pi");
    }

    public static Expression Euler()
    {
        return new Expression(ExpressionKind.SymbolicConstant, symbolName: "E");
    }

    internal static Expression Restore(ExpressionKind kind, double constantValue, string? variableName,
        Expression? left, Expression? right, double variableValue, bool hasVariableValue, string? functionName,
        Expression[]? arguments, ExactRational? exactRationalValue = null, bool isApproximate = false,
        string? symbolName = null)
    {
        return new Expression(kind, constantValue, variableName, left, right, variableValue, hasVariableValue,
            functionName,
            arguments, exactRationalValue, isApproximate, symbolName);
    }

    private static Expression ApproximateRational(ExactRational value)
    {
        return new Expression(ExpressionKind.Constant, exactRationalValue: value, isApproximate: true);
    }

    public static Expression Variable(string name, double? value = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new Expression(ExpressionKind.Variable, variableName: name, variableValue: value ?? 0,
            hasVariableValue: value.HasValue);
    }

    public static Expression Apply(string functionName, params Expression[] arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(functionName);
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Length == 0) throw new ArgumentException("At least one argument is required.", nameof(arguments));
        if (arguments.All(argument => argument.IsConstant))
        {
            // Keep undefined real-domain operations symbolic regardless of whether their
            // constant arguments originated as exact rationals or approximate doubles.
            if (HasUndefinedRealConstantInput(functionName, arguments))
                return new Expression(ExpressionKind.Function, functionName: functionName, arguments: arguments);
            if (functionName is "Sqrt" or "Cbrt" && arguments.Length == 1 &&
                TryGetFiniteRationalValue(arguments[0], out var radicand))
            {
                var degree = functionName == "Sqrt" ? 2 : 3;
                if (radicand.TryGetExactRoot(degree, out var root))
                    return arguments[0].IsApproximate
                        ? ApproximateRational(root)
                        : Rational(root.Numerator, root.Denominator);
                if (radicand.TryExtractPowerFactor(degree, out var coefficient, out var radicalPart))
                {
                    if (radicalPart.IsOne)
                        return arguments[0].IsApproximate
                            ? ApproximateRational(coefficient)
                            : Rational(coefficient.Numerator, coefficient.Denominator);
                    var radical = new Expression(ExpressionKind.Function, functionName: functionName,
                        arguments:
                        [
                            arguments[0].IsApproximate
                                ? ApproximateRational(new ExactRational(radicalPart))
                                : Rational(radicalPart)
                        ]);
                    var coefficientExpression = arguments[0].IsApproximate
                        ? ApproximateRational(coefficient)
                        : Rational(coefficient.Numerator, coefficient.Denominator);
                    return IsNumericOne(coefficientExpression)
                        ? radical
                        : SimplifyMultiply(coefficientExpression, radical);
                }

                return new Expression(ExpressionKind.Function, functionName: functionName, arguments: arguments);
            }

            if (arguments.All(argument => argument.IsExactRational) &&
                TryEvaluateExactRationalFunction(functionName,
                    arguments.Select(argument => argument.ExactRationalValue!.Value).ToArray(), out var exactResult))
                return exactResult;
            return SimplifyFunction(functionName, arguments);
        }

        return SimplifyFunction(functionName, arguments);
    }

    private static bool HasUndefinedRealConstantInput(string functionName, IReadOnlyList<Expression> arguments)
    {
        if (functionName == "Reciprocal" && arguments.Count == 1)
            return IsNumericZero(arguments[0]);
        if (functionName == "Modulo" && arguments.Count == 2)
            return IsNumericZero(arguments[1]);

        if (arguments.Count != 1) return false;
        var argument = arguments[0];
        var rational = argument.ExactRationalValue;
        return functionName switch
        {
            "Sqrt" => rational is { } sqrtValue
                ? sqrtValue.Numerator.Sign < 0
                : argument.ConstantValue < 0,
            "Log" or "Log2" or "Log10" => rational is { } logValue
                ? logValue.Numerator.Sign <= 0
                : argument.ConstantValue <= 0,
            "Asin" or "Acos" => rational is { } inverseValue
                ? inverseValue.Numerator < -inverseValue.Denominator ||
                  inverseValue.Numerator > inverseValue.Denominator
                : argument.ConstantValue < -1 || argument.ConstantValue > 1,
            _ => false
        };
    }

    public static Expression Sin(Expression value)
    {
        return Apply("Sin", value);
    }

    public static Expression Cos(Expression value)
    {
        return Apply("Cos", value);
    }

    public static Expression Pow(Expression value, Expression exponent)
    {
        if (exponent.IsConstant && TryGetFiniteRationalValue(exponent, out var representedExponent))
        {
            if (representedExponent.IsZero)
                return value.IsWithinEagerSimplificationBudget && IsProvablyNonZero(value)
                    ? exponent.IsApproximate ? ApproximateRational(ExactRational.One) : Rational((BigInteger)1)
                    : new Expression(ExpressionKind.Power, left: value, right: exponent);
            if (representedExponent == ExactRational.One) return value;

            if (TryGetFiniteRationalValue(value, out var representedBase) &&
                ((representedBase.IsZero && representedExponent.Numerator.Sign < 0) ||
                 (representedBase.Numerator.Sign < 0 && representedExponent.Denominator.IsEven)))
                return new Expression(ExpressionKind.Power, left: value, right: exponent);
        }

        var candidate = Restore(ExpressionKind.Power, 0, null, value, exponent, 0, false, null, null);
        if (!candidate.IsWithinEagerSimplificationBudget)
            return candidate;
        if (ContainsPotentialDomainRestriction(value) ||
            ContainsPotentialDomainRestriction(exponent))
            return candidate;
        if (AngouriMathAdapter.TrySimplifyFast(candidate, out var delegated))
            return delegated;
        if (value.IsConstant && exponent.IsConstant)
        {
            if (TryGetFiniteRationalValue(value, out var rationalBase) &&
                TryGetFiniteRationalValue(exponent, out var rationalExponent))
            {
                var approximateInput = value.IsApproximate || exponent.IsApproximate;
                // A negative base with an even reduced denominator has no real value; retain the
                // rational Power node instead of rewriting it to Sqrt(negative).
                if ((rationalBase.IsZero && rationalExponent.Numerator.Sign < 0) ||
                    (rationalBase.Numerator.Sign < 0 && rationalExponent.Denominator.IsEven))
                    return candidate;
                if (rationalExponent.IsInteger &&
                    rationalExponent.Numerator > int.MinValue && rationalExponent.Numerator <= int.MaxValue)
                {
                    var exactIntegerExponent = (int)rationalExponent.Numerator;
                    var exactPower = rationalBase.Pow(exactIntegerExponent);
                    return approximateInput
                        ? ApproximateRational(exactPower)
                        : Rational(exactPower.Numerator, exactPower.Denominator);
                }

                if (rationalExponent.Denominator <= 1024 &&
                    rationalExponent.Numerator >= int.MinValue && rationalExponent.Numerator <= int.MaxValue)
                {
                    var degree = (int)rationalExponent.Denominator;
                    if (rationalBase.TryGetExactRoot(degree, out var exactRoot))
                    {
                        var exactPower = exactRoot.Pow((int)rationalExponent.Numerator);
                        return approximateInput
                            ? ApproximateRational(exactPower)
                            : Rational(exactPower.Numerator, exactPower.Denominator);
                    }

                    if (degree == 2)
                        return Pow(Apply("Sqrt", value), Rational(rationalExponent.Numerator));
                    if (degree == 3)
                        return Pow(Apply("Cbrt", value), Rational(rationalExponent.Numerator));
                }

                return candidate;
            }

            return candidate;
        }

        if (TryGetNonnegativeIntegerConstant(exponent, out var integerExponent))
        {
            if (value.Kind == ExpressionKind.Function && value.FunctionName == "Sqrt")
            {
                var quotientExponent = integerExponent / 2;
                var quotient = exponent.IsApproximate
                    ? ApproximateRational(new ExactRational(quotientExponent))
                    : Rational(quotientExponent);
                var rationalPower = Pow(value.Arguments![0], quotient);
                var residualPower = integerExponent.IsEven
                    ? exponent.IsApproximate ? Constant(1) : Rational((BigInteger)1)
                    : value;
                return SimplifyMultiply(rationalPower, residualPower);
            }

            if (value.Kind == ExpressionKind.Function && value.FunctionName == "Cbrt")
            {
                var quotientExponent = integerExponent / 3;
                var quotient = exponent.IsApproximate
                    ? ApproximateRational(new ExactRational(quotientExponent))
                    : Rational(quotientExponent);
                var rationalPower = Pow(value.Arguments![0], quotient);
                var squareExponent = exponent.IsApproximate
                    ? ApproximateRational(new ExactRational(2))
                    : Rational((BigInteger)2);
                var residualPower = (int)(integerExponent % 3) switch
                {
                    0 => exponent.IsApproximate ? Constant(1) : Rational((BigInteger)1),
                    1 => value,
                    _ => Apply("Cbrt", Pow(value.Arguments![0], squareExponent))
                };
                return SimplifyMultiply(rationalPower, residualPower);
            }

            if (value.Kind == ExpressionKind.Negate)
            {
                var positivePower = Pow(value.Left!, exponent);
                return integerExponent.IsEven ? positivePower : -positivePower;
            }

            if (value.Kind == ExpressionKind.Function && value.FunctionName == "Abs" &&
                integerExponent.IsEven)
                return Pow(value.Arguments![0], exponent);
        }

        if (value.Kind == ExpressionKind.Multiply &&
            TryGetNonnegativeIntegerConstant(exponent, out _))
            return SimplifyMultiply(Pow(value.Left!, exponent), Pow(value.Right!, exponent));
        if (value.Kind == ExpressionKind.Power &&
            TryGetNonnegativeIntegerConstant(value.Right!, out _) &&
            TryGetNonnegativeIntegerConstant(exponent, out _))
            return Pow(value.Left!, MultiplyNumericConstants(value.Right!, exponent));
        if (TryGetNonnegativeIntegerConstant(exponent, out integerExponent) &&
            integerExponent > 1 && integerExponent <= 16 &&
            GetExpansionTermCount(value, MaxEagerExpansionTermCount) > 1 &&
            CanExpandPower(value, (int)integerExponent))
        {
            var count = (int)integerExponent;
            var result = value;
            for (var i = 1; i < count; i++)
                result = SimplifyMultiply(result, value);
            return result;
        }

        return new Expression(ExpressionKind.Power, left: value, right: exponent);
    }

    public double Evaluate(IReadOnlyDictionary<string, double>? variables = null)
    {
        return Kind switch
        {
            ExpressionKind.Constant => ExactRationalValue is { } exact ? exact.ToDouble() : ConstantValue,
            ExpressionKind.SymbolicConstant => SymbolName switch
            {
                "Pi" => Math.PI,
                "E" => Math.E,
                _ => throw new InvalidOperationException($"Unknown symbolic constant '{SymbolName}'.")
            },
            ExpressionKind.Variable => variables is not null && variables.TryGetValue(VariableName!, out var value)
                ? value
                : HasVariableValue
                    ? VariableValue
                    : throw new InvalidOperationException($"No value was supplied for variable '{VariableName}'."),
            ExpressionKind.Add => Left!.Evaluate(variables) + Right!.Evaluate(variables),
            ExpressionKind.Subtract => Left!.Evaluate(variables) - Right!.Evaluate(variables),
            ExpressionKind.Multiply => Left!.Evaluate(variables) * Right!.Evaluate(variables),
            ExpressionKind.Divide => EvaluateDivision(Left!, Right!, variables),
            ExpressionKind.Power => EvaluatePower(Left!, Right!, variables),
            ExpressionKind.Sin => Math.Sin(Left!.Evaluate(variables)),
            ExpressionKind.Cos => Math.Cos(Left!.Evaluate(variables)),
            ExpressionKind.Negate => -Left!.Evaluate(variables),
            ExpressionKind.Function => EvaluateFunction(FunctionName!,
                Arguments!.Select(argument => argument.Evaluate(variables)).ToArray()),
            _ => throw new ArgumentOutOfRangeException()
        };
    }

    private static double EvaluateDivision(Expression numerator, Expression denominator,
        IReadOnlyDictionary<string, double>? variables)
    {
        var divisor = denominator.Evaluate(variables);
        return divisor == 0 ? 0 : numerator.Evaluate(variables) / divisor;
    }

    private static double EvaluatePower(Expression value, Expression exponent,
        IReadOnlyDictionary<string, double>? variables)
    {
        var baseValue = value.Evaluate(variables);
        var exponentValue = exponent.Evaluate(variables);
        if (baseValue < 0 && exponent.IsExactRational && exponent.ExactRationalValue is { } exactExponent &&
            !exactExponent.Denominator.IsEven)
        {
            var magnitude = Math.Pow(-baseValue, exponentValue);
            return exactExponent.Numerator.IsEven ? magnitude : -magnitude;
        }

        return Math.Pow(baseValue, exponentValue);
    }

    public static Expression operator +(Expression left, Expression right)
    {
        return SimplifyAdd(left, right);
    }

    public static Expression operator -(Expression left, Expression right)
    {
        return SimplifyAdd(left, -right);
    }

    public static Expression operator *(Expression left, Expression right)
    {
        return SimplifyMultiply(left, right);
    }

    public static Expression operator /(Expression left, Expression right)
    {
        return SimplifyDivide(left, right);
    }

    public static Expression operator -(Expression value)
    {
        if (value.IsConstant)
            return value.ExactRationalValue is { } rational
                ? value.IsApproximate
                    ? ApproximateRational(-rational)
                    : Rational(-rational.Numerator, rational.Denominator)
                : new Expression(ExpressionKind.Negate, left: value);
        if (value.Kind == ExpressionKind.Negate) return value.Left!;
        if (value.Kind == ExpressionKind.Multiply)
            return SimplifyMultiply(Rational((BigInteger)(-1)), value);
        if (value.Kind == ExpressionKind.Add)
            return SimplifyAdd(-value.Left!, -value.Right!);
        if (value.Kind == ExpressionKind.Subtract)
            return SimplifyAdd(-value.Left!, value.Right!);
        return new Expression(ExpressionKind.Negate, left: value);
    }

    public static implicit operator Expression(byte value)
    {
        return Rational((BigInteger)value);
    }

    public static implicit operator Expression(sbyte value)
    {
        return Rational((BigInteger)value);
    }

    public static implicit operator Expression(short value)
    {
        return Rational((BigInteger)value);
    }

    public static implicit operator Expression(ushort value)
    {
        return Rational((BigInteger)value);
    }

    public static implicit operator Expression(int value)
    {
        return Rational((BigInteger)value);
    }

    public static implicit operator Expression(uint value)
    {
        return Rational((BigInteger)value);
    }

    public static implicit operator Expression(long value)
    {
        return Rational((BigInteger)value);
    }

    public static implicit operator Expression(ulong value)
    {
        return Rational((BigInteger)value);
    }

    public static implicit operator Expression(float value)
    {
        return Constant(value);
    }

    public static implicit operator Expression(double value)
    {
        return Constant(value);
    }

    public static implicit operator Expression(decimal value)
    {
        return Rational(value);
    }

    public static implicit operator Expression(BigInteger value)
    {
        return Rational(value);
    }

    public static explicit operator float(Expression value)
    {
        return (float)value.Evaluate();
    }

    public static explicit operator double(Expression value)
    {
        return value.Evaluate();
    }

    public static explicit operator decimal(Expression value)
    {
        return (decimal)value.Evaluate();
    }

    public static explicit operator int(Expression value)
    {
        return (int)value.Evaluate();
    }

    public static explicit operator long(Expression value)
    {
        return (long)value.Evaluate();
    }

    public static explicit operator uint(Expression value)
    {
        return (uint)value.Evaluate();
    }

    public static explicit operator ulong(Expression value)
    {
        return (ulong)value.Evaluate();
    }

    public static explicit operator short(Expression value)
    {
        return (short)value.Evaluate();
    }

    public static explicit operator ushort(Expression value)
    {
        return (ushort)value.Evaluate();
    }

    public static explicit operator byte(Expression value)
    {
        return (byte)value.Evaluate();
    }

    public static explicit operator sbyte(Expression value)
    {
        return (sbyte)value.Evaluate();
    }

    public override bool Equals(object? obj)
    {
        return obj is Expression other && Equals(other);
    }

    public override int GetHashCode()
    {
        if (Kind == ExpressionKind.Constant)
        {
            if (IsApproximate)
                return TryGetFiniteRationalValue(this, out var represented)
                    ? HashCode.Combine(Kind, represented, true)
                    : HashCode.Combine(Kind, ConstantValue, true);
            return ExactRationalValue.HasValue
                ? HashCode.Combine(Kind, ExactRationalValue.Value, false)
                : HashCode.Combine(Kind, ConstantValue);
        }

        if (Kind == ExpressionKind.SymbolicConstant) return HashCode.Combine(Kind, SymbolName);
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
            ExpressionKind.Constant => IsApproximate
                ? ConstantValue.ToString("G", CultureInfo.InvariantCulture)
                : ExactRationalValue?.ToString() ?? ConstantValue.ToString("G", CultureInfo.InvariantCulture),
            ExpressionKind.SymbolicConstant => SymbolName switch
            {
                "Pi" => "π",
                "E" => "e",
                _ => SymbolName ?? "<unknown-symbol>"
            },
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
            "Modulo" => a[1] == 0 ? 0 : a[0] % a[1],
            "Reciprocal" => a[0] == 0 ? 0 : 1 / a[0],
            "OneMinus" => 1 - a[0],
            "Saturate" => Math.Clamp(a[0], 0, 1),
            "InverseLerp" => a[1] == a[0] ? 0 : (a[2] - a[0]) / (a[1] - a[0]),
            "SmoothStep" => SmoothStep(a[0], a[1], a[2]),
            "Step" => a[1] < a[0] ? 0 : 1,
            "Repeat" => a[1] <= 0 ? 0 : a[0] - Math.Floor(a[0] / a[1]) * a[1],
            "PingPong" => a[1] <= 0 ? 0 : PingPong(a[0], a[1]),
            "Wrap" => a[2] <= a[1] ? a[1] : a[0] - Math.Floor((a[0] - a[1]) / (a[2] - a[1])) * (a[2] - a[1]),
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
            "Snap" => a[1] == 0 ? a[0] : Math.Floor(a[0] / a[1]) * a[1],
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
        var factor = denominator == 0 ? 0 : (a[0] - a[1]) / denominator;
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
        if (k == 0) return isMax ? Math.Max(a, b) : Math.Min(a, b);
        var h = Math.Max(k - Math.Abs(a - b), 0) / k;
        return isMax ? Math.Max(a, b) + h * h * k * 0.25 : Math.Min(a, b) - h * h * k * 0.25;
    }

    private static double RemapAngle(double angle, bool signedRange)
    {
        var wrapped = (angle % 360 + 360) % 360;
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
        return SimplifyCore(expression, true);
    }

    private static Expression SimplifyCore(Expression expression, bool allowDelegation)
    {
        if (!expression.IsWithinEagerSimplificationBudget)
            return expression;

        // Delegate pattern discovery, then pass the result through the local normalizer so the
        // returned tree also obeys the plugin's deterministic structural ordering.
        if (allowDelegation && AngouriMathAdapter.TrySimplify(expression, out var delegated))
            return SimplifyCore(delegated, false);

        switch (expression.Kind)
        {
            case ExpressionKind.Constant:
            case ExpressionKind.SymbolicConstant:
            case ExpressionKind.Variable:
                return expression;
            case ExpressionKind.Sin:
                return Apply("Sin", SimplifyCore(expression.Left!, allowDelegation));
            case ExpressionKind.Cos:
                return Apply("Cos", SimplifyCore(expression.Left!, allowDelegation));
            case ExpressionKind.Negate:
                return -SimplifyCore(expression.Left!, allowDelegation);
            case ExpressionKind.Power:
                return Pow(SimplifyCore(expression.Left!, allowDelegation),
                    SimplifyCore(expression.Right!, allowDelegation));
            case ExpressionKind.Subtract:
                return SimplifyAdd(SimplifyCore(expression.Left!, allowDelegation),
                    -SimplifyCore(expression.Right!, allowDelegation));
            case ExpressionKind.Add:
                return SimplifyAdd(SimplifyCore(expression.Left!, allowDelegation),
                    SimplifyCore(expression.Right!, allowDelegation));
            case ExpressionKind.Multiply:
                return SimplifyMultiply(SimplifyCore(expression.Left!, allowDelegation),
                    SimplifyCore(expression.Right!, allowDelegation));
            case ExpressionKind.Divide:
                return SimplifyDivide(SimplifyCore(expression.Left!, allowDelegation),
                    SimplifyCore(expression.Right!, allowDelegation));
            case ExpressionKind.Function:
                return SimplifyFunction(expression.FunctionName!,
                    expression.Arguments!.Select(argument => SimplifyCore(argument, allowDelegation)).ToArray());
            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    private static Expression SimplifyDivide(Expression numerator, Expression denominator)
    {
        var candidate = Restore(ExpressionKind.Divide, 0, null, numerator, denominator, 0, false, null, null);
        if (!candidate.IsWithinEagerSimplificationBudget)
            return candidate;
        if (AngouriMathAdapter.TrySimplifyFast(candidate, out var delegated))
            return delegated;
        if (TryGetExactRationalRadical(denominator, out var radical, out var rootName) &&
            rootName == "Sqrt" && radical.Numerator.Sign > 0)
        {
            var reciprocalRadical = SimplifyMultiply(
                Rational(radical.Denominator, radical.Numerator), denominator);
            return SimplifyMultiply(numerator, reciprocalRadical);
        }

        if (denominator.Kind == ExpressionKind.Multiply && denominator.Left!.ExactRationalValue is { } scale &&
            !scale.IsZero && TryGetExactRationalRadical(denominator.Right!, out radical, out rootName) &&
            rootName == "Sqrt" && radical.Numerator.Sign > 0)
        {
            var reciprocalScale = Rational(scale.Denominator, scale.Numerator);
            var reciprocalRadical = SimplifyMultiply(
                Rational(radical.Denominator, radical.Numerator), denominator.Right!);
            return SimplifyMultiply(numerator, SimplifyMultiply(reciprocalScale, reciprocalRadical));
        }

        if (denominator.IsConstant)
        {
            if (TryGetFiniteRationalValue(denominator, out var rationalDenominator))
            {
                if (rationalDenominator.IsZero)
                    return new Expression(ExpressionKind.Divide, left: numerator, right: denominator);

                if (numerator.IsConstant && TryGetFiniteRationalValue(numerator, out var rationalNumerator))
                {
                    var quotient = rationalNumerator / rationalDenominator;
                    return numerator.IsApproximate || denominator.IsApproximate
                        ? ApproximateRational(quotient)
                        : Rational(quotient.Numerator, quotient.Denominator);
                }

                if (rationalDenominator == ExactRational.One) return numerator;
                var reciprocal = ExactRational.One / rationalDenominator;
                var reciprocalExpression = denominator.IsApproximate
                    ? ApproximateRational(reciprocal)
                    : Rational(reciprocal.Numerator, reciprocal.Denominator);
                return SimplifyMultiply(numerator, reciprocalExpression);
            }

            return candidate;
        }

        if (numerator.IsConstant && numerator.ConstantValue == 0)
            return new Expression(ExpressionKind.Divide, left: numerator, right: denominator);
        if (numerator.Kind == ExpressionKind.Negate)
            return -SimplifyDivide(numerator.Left!, denominator);
        if (denominator.Kind == ExpressionKind.Negate)
            return -SimplifyDivide(numerator, denominator.Left!);
        return new Expression(ExpressionKind.Divide, left: numerator, right: denominator);
    }

    private static bool CanExpandPower(Expression value, int exponent)
    {
        var terms = GetExpansionTermCount(value, MaxEagerExpansionTermCount);
        long estimate = 1;
        for (var i = 0; i < exponent; i++)
        {
            estimate *= terms;
            if (estimate > MaxEagerExpansionTermCount) return false;
        }

        return true;
    }

    private static Expression SimplifyAdd(Expression left, Expression right)
    {
        var candidate = Restore(ExpressionKind.Add, 0, null, left, right, 0, false, null, null);
        if (!candidate.IsWithinEagerSimplificationBudget || !TryEnterEagerSimplification())
            return candidate;

        try
        {
            if (ContainsNonFiniteNumericConstant(left) || ContainsNonFiniteNumericConstant(right))
                return candidate;
            if (AngouriMathAdapter.TrySimplifyFast(candidate, out var delegated))
                return delegated;
            if (ContainsPotentialDomainRestriction(left) || ContainsPotentialDomainRestriction(right))
                return candidate;
            var terms = new List<Expression>();
            CollectAddends(left, terms);
            CollectAddends(right, terms);
            terms.Sort(CompareExpressions);

            var constantTerms = new List<Expression>();
            for (var i = terms.Count - 1; i >= 0; i--)
            {
                if (!terms[i].IsConstant) continue;
                constantTerms.Add(terms[i]);
                terms.RemoveAt(i);
            }

            var constant = SumNumericConstants(constantTerms);
            Expression? aggregatedConstantTerm = null;
            if (!IsNumericZero(constant))
            {
                aggregatedConstantTerm = constant;
                terms.Add(constant);
            }

            for (var i = 0; i < terms.Count; i++)
            for (var j = i + 1; j < terms.Count; j++)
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

            if (aggregatedConstantTerm is not null &&
                !terms.Any(term => ReferenceEquals(term, aggregatedConstantTerm)))
                constant = Rational((BigInteger)0);

            terms.Sort(CompareExpressions);
            var additionalConstantTerms = new List<Expression>();
            var coefficients = new Dictionary<Expression, List<Expression>>();
            foreach (var term in terms)
            {
                if (term.IsConstant)
                {
                    if (!ReferenceEquals(term, aggregatedConstantTerm))
                        additionalConstantTerms.Add(term);
                    continue;
                }

                ExtractCoefficientAndCore(term, out var coefficient, out var core);

                if (!coefficients.TryGetValue(core, out var values))
                    coefficients.Add(core, values = []);
                values.Add(coefficient);
            }

            if (additionalConstantTerms.Count > 0)
                constant = SumNumericConstants(new[] { constant }.Concat(additionalConstantTerms));

            var result = new List<Expression>();
            foreach (var pair in coefficients)
            {
                var coefficient = SumNumericConstants(pair.Value);
                if (IsNumericZero(coefficient)) continue;
                var term = IsNumericOne(coefficient)
                    ? pair.Key
                    : IsNumericMinusOne(coefficient)
                        ? -pair.Key
                        : SimplifyMultiply(coefficient, pair.Key);
                result.Add(term);
            }

            if (!IsNumericZero(constant) || result.Count == 0) result.Add(constant);
            result.Sort(CompareExpressions);

            var combined = result[0];
            for (var i = 1; i < result.Count; i++)
                combined = new Expression(ExpressionKind.Add, left: combined, right: result[i]);
            return combined;
        }
        finally
        {
            ExitEagerSimplification();
        }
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
        var candidate = Restore(ExpressionKind.Multiply, 0, null, left, right, 0, false, null, null);
        if (!candidate.IsWithinEagerSimplificationBudget || !TryEnterEagerSimplification())
            return candidate;

        try
        {
            if (ContainsNonFiniteNumericConstant(left) || ContainsNonFiniteNumericConstant(right))
                return candidate;
            if (AngouriMathAdapter.TrySimplifyFast(candidate, out var delegated))
                return delegated;
            if ((IsNumericZero(left) && ContainsPotentialDomainRestriction(right)) ||
                (IsNumericZero(right) && ContainsPotentialDomainRestriction(left)))
                return candidate;
            if (TryGetExactRationalRadical(left, out var leftRadicand, out var leftRoot) &&
                TryGetExactRationalRadical(right, out var rightRadicand, out var rightRoot) &&
                leftRoot == rightRoot &&
                (leftRoot == "Cbrt" || (leftRadicand.Numerator.Sign >= 0 && rightRadicand.Numerator.Sign >= 0)))
            {
                var product = leftRadicand * rightRadicand;
                return Apply(leftRoot, Rational(product.Numerator, product.Denominator));
            }

            if ((left.Kind == ExpressionKind.Add || right.Kind == ExpressionKind.Add) &&
                (long)GetExpansionTermCount(left, MaxEagerExpansionTermCount) *
                GetExpansionTermCount(right, MaxEagerExpansionTermCount) <= MaxEagerExpansionTermCount)
            {
                if (left.Kind == ExpressionKind.Add)
                    return SimplifyAdd(SimplifyMultiply(left.Left!, right), SimplifyMultiply(left.Right!, right));
                return SimplifyAdd(SimplifyMultiply(left, right.Left!), SimplifyMultiply(left, right.Right!));
            }

            var factors = new List<Expression>();
            CollectFactors(left, factors);
            CollectFactors(right, factors);
            factors.Sort(CompareExpressions);

            var coefficient = Rational((BigInteger)1);
            var powers = new Dictionary<Expression, List<Expression>>();
            foreach (var factor in factors)
            {
                if (factor.IsConstant)
                {
                    coefficient = MultiplyNumericConstants(coefficient, factor);
                    continue;
                }

                var basis = factor;
                var exponent = Rational((BigInteger)1);
                if (factor.Kind == ExpressionKind.Power && TryGetNonnegativeIntegerConstant(factor.Right!, out _))
                {
                    basis = factor.Left!;
                    exponent = factor.Right!;
                }

                if (!powers.TryGetValue(basis, out var exponents))
                    powers.Add(basis, exponents = []);
                exponents.Add(exponent);
            }

            if (IsNumericZero(coefficient))
                return coefficient.IsApproximate
                    ? ApproximateRational(ExactRational.Zero)
                    : Rational((BigInteger)0);
            var result = new List<Expression>();
            foreach (var pair in powers)
            {
                var exponent = SumNumericConstants(pair.Value);
                if (IsNumericZero(exponent)) continue;
                result.Add(IsNumericOne(exponent) ? pair.Key : Pow(pair.Key, exponent));
            }

            result.Sort(CompareExpressions);

            if (coefficient.IsExactRational && IsNumericMinusOne(coefficient) && result.Count > 0)
            {
                var positiveProduct = result[0];
                for (var i = 1; i < result.Count; i++)
                    positiveProduct = new Expression(ExpressionKind.Multiply,
                        left: positiveProduct, right: result[i]);
                return new Expression(ExpressionKind.Negate, left: positiveProduct);
            }

            if (!IsNumericOne(coefficient) || result.Count == 0)
                result.Insert(0, coefficient);

            var combined = result[0];
            for (var i = 1; i < result.Count; i++)
                combined = new Expression(ExpressionKind.Multiply, left: combined, right: result[i]);
            return combined;
        }
        finally
        {
            ExitEagerSimplification();
        }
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

    private static bool TryGetExactRationalRadical(Expression expression, out ExactRational radicand,
        out string rootName)
    {
        if (expression.Kind == ExpressionKind.Function &&
            expression.FunctionName is "Sqrt" or "Cbrt" &&
            expression.Arguments is { Count: 1 } &&
            expression.Arguments[0].IsExactRational && expression.Arguments[0].ExactRationalValue is { } exact)
        {
            radicand = exact;
            rootName = expression.FunctionName!;
            return true;
        }

        radicand = default;
        rootName = string.Empty;
        return false;
    }

    private static bool TryEvaluateExactRationalFunction(string name, ExactRational[] values, out Expression result)
    {
        ExactRational value;
        switch (name)
        {
            case "Sin" or "Tan" or "Asin" or "Atan" or "DegreesToRadians" or "RadiansToDegrees"
                when values.Length == 1 && values[0].IsZero:
            case "Log" or "Log2" or "Log10" when values.Length == 1 && values[0] == ExactRational.One:
                value = ExactRational.Zero;
                break;
            case "Cos" or "Exp" or "Exp2" when values.Length == 1 && values[0].IsZero:
            case "Log2" when values.Length == 1 && values[0] == new ExactRational(2):
            case "Log10" when values.Length == 1 && values[0] == new ExactRational(10):
                value = ExactRational.One;
                break;
            case "Abs" when values.Length == 1:
                value = new ExactRational(BigInteger.Abs(values[0].Numerator), values[0].Denominator);
                break;
            case "Sign" when values.Length == 1:
                value = new ExactRational(values[0].Numerator.Sign);
                break;
            case "Min" when values.Length > 0:
                value = values.Min();
                break;
            case "Max" when values.Length > 0:
                value = values.Max();
                break;
            case "Clamp" when values.Length == 3:
            {
                var lower = values[1] <= values[2] ? values[1] : values[2];
                var upper = values[1] <= values[2] ? values[2] : values[1];
                value = values[0] < lower ? lower : values[0] > upper ? upper : values[0];
                break;
            }
            case "OneMinus" when values.Length == 1:
                value = ExactRational.One - values[0];
                break;
            case "Reciprocal" when values.Length == 1 && !values[0].IsZero:
                value = ExactRational.One / values[0];
                break;
            case "Floor" when values.Length == 1:
                value = new ExactRational(FloorRational(values[0]));
                break;
            case "Ceiling" when values.Length == 1:
                value = new ExactRational(CeilingRational(values[0]));
                break;
            case "Truncate" when values.Length == 1:
                value = new ExactRational(values[0].Numerator / values[0].Denominator);
                break;
            case "Fraction" when values.Length == 1:
                value = values[0] - new ExactRational(FloorRational(values[0]));
                break;
            case "Round" when values.Length == 1:
                value = new ExactRational(RoundRational(values[0]));
                break;
            case "Modulo" when values.Length == 2 && !values[1].IsZero:
            {
                var quotient = values[0] / values[1];
                var truncated = quotient.Numerator / quotient.Denominator;
                value = values[0] - values[1] * new ExactRational(truncated);
                break;
            }
            case "Saturate" when values.Length == 1:
                value = values[0] < ExactRational.Zero ? ExactRational.Zero :
                    values[0] > ExactRational.One ? ExactRational.One : values[0];
                break;
            case "Step" when values.Length == 2:
                value = values[1] < values[0] ? ExactRational.Zero : ExactRational.One;
                break;
            case "Hypot" when values.Length == 2:
            {
                var squared = values[0].Pow(2) + values[1].Pow(2);
                result = Apply("Sqrt", Rational(squared.Numerator, squared.Denominator));
                return true;
            }
            default:
                result = null!;
                return false;
        }

        result = Rational(value.Numerator, value.Denominator);
        return true;
    }

    private static BigInteger FloorRational(ExactRational value)
    {
        var quotient = BigInteger.DivRem(value.Numerator, value.Denominator, out var remainder);
        return value.Numerator.Sign < 0 && !remainder.IsZero ? quotient - BigInteger.One : quotient;
    }

    private static BigInteger CeilingRational(ExactRational value)
    {
        var quotient = BigInteger.DivRem(value.Numerator, value.Denominator, out var remainder);
        return value.Numerator.Sign > 0 && !remainder.IsZero ? quotient + BigInteger.One : quotient;
    }

    private static BigInteger RoundRational(ExactRational value)
    {
        var absolute = BigInteger.Abs(value.Numerator);
        var quotient = BigInteger.DivRem(absolute, value.Denominator, out var remainder);
        var comparison = (remainder * 2).CompareTo(value.Denominator);
        if (comparison > 0 || (comparison == 0 && !quotient.IsEven)) quotient++;
        return value.Numerator.Sign < 0 ? BigInteger.Negate(quotient) : quotient;
    }

    private static Expression SumNumericConstants(IEnumerable<Expression> values)
    {
        var items = values.ToArray();
        if (items.Any(value => !value.ExactRationalValue.HasValue && !double.IsFinite(value.ConstantValue)))
        {
            if (items.Length == 0) return Rational((BigInteger)0);
            var unevaluated = items[0];
            for (var i = 1; i < items.Length; i++)
                unevaluated = new Expression(ExpressionKind.Add, left: unevaluated, right: items[i]);
            return unevaluated;
        }

        var exactSum = ExactRational.Zero;
        var hasApproximateInput = false;
        foreach (var value in items)
        {
            if (value.ExactRationalValue is { } rational)
            {
                exactSum += rational;
                hasApproximateInput |= value.IsApproximate;
                continue;
            }

            hasApproximateInput = true;
            exactSum += ExactRational.FromDoubleExact(value.ConstantValue);
        }

        return hasApproximateInput
            ? ApproximateRational(exactSum)
            : Rational(exactSum.Numerator, exactSum.Denominator);
    }

    private static Expression MultiplyNumericConstants(Expression left, Expression right)
    {
        if (TryGetFiniteRationalValue(left, out var a) &&
            TryGetFiniteRationalValue(right, out var b))
        {
            var product = a * b;
            return left.IsApproximate || right.IsApproximate
                ? ApproximateRational(product)
                : Rational(product.Numerator, product.Denominator);
        }

        return new Expression(ExpressionKind.Multiply, left: left, right: right);
    }

    private static bool ContainsNonFiniteNumericConstant(Expression expression)
    {
        if (expression.Kind == ExpressionKind.Constant && !expression.ExactRationalValue.HasValue &&
            !double.IsFinite(expression.ConstantValue))
            return true;
        if (expression.Left is not null && ContainsNonFiniteNumericConstant(expression.Left)) return true;
        if (expression.Right is not null && ContainsNonFiniteNumericConstant(expression.Right)) return true;
        return expression.Arguments?.Any(ContainsNonFiniteNumericConstant) == true;
    }

    private static bool TryGetFiniteRationalValue(Expression value, out ExactRational rational)
    {
        if (value.ExactRationalValue is { } exact)
        {
            rational = exact;
            return true;
        }

        if (value.IsConstant && double.IsFinite(value.ConstantValue))
        {
            rational = ExactRational.FromDoubleExact(value.ConstantValue);
            return true;
        }

        rational = ExactRational.Zero;
        return false;
    }

    internal static bool ContainsPotentialDomainRestriction(Expression expression)
    {
        switch (expression.Kind)
        {
            case ExpressionKind.Divide:
                if (expression.Right!.ExactRationalValue is not { } denominator || denominator.IsZero)
                    return true;
                break;
            case ExpressionKind.Power:
            {
                if (expression.Right!.ExactRationalValue is not { } exponent)
                {
                    if (!TryGetNonnegativeIntegerConstant(expression.Right, out var approximateInteger) ||
                        (approximateInteger.IsZero && !IsProvablyNonZero(expression.Left!)))
                        return true;
                    break;
                }

                var basis = expression.Left!.ExactRationalValue;
                if (exponent.IsZero && !IsProvablyNonZero(expression.Left!))
                    return true;
                if (exponent.Numerator.Sign < 0 && (basis is null || basis.Value.IsZero))
                    return true;
                if (exponent.Denominator % 2 == BigInteger.Zero &&
                    (basis is null || basis.Value.Numerator.Sign < 0))
                    return true;
                break;
            }
            case ExpressionKind.Function:
            {
                var arguments = expression.Arguments!;
                var name = expression.FunctionName;
                if (name == "Sqrt" && (arguments.Count != 1 ||
                                       arguments[0].ExactRationalValue is not { } radicand ||
                                       radicand.Numerator.Sign < 0))
                    return true;
                if (name is "Log" or "Log2" or "Log10" && (arguments.Count != 1 ||
                                                           arguments[0].ExactRationalValue is not
                                                               { } logarithmArgument ||
                                                           logarithmArgument.Numerator.Sign <= 0))
                    return true;
                if (name is "Asin" or "Acos" && (arguments.Count != 1 ||
                                                 arguments[0].ExactRationalValue is not { } inverseArgument ||
                                                 inverseArgument.Numerator < -inverseArgument.Denominator ||
                                                 inverseArgument.Numerator > inverseArgument.Denominator))
                    return true;
                if (name == "Tan" && (arguments.Count != 1 ||
                                      !arguments[0].ExactRationalValue.HasValue))
                    return true;
                if (name == "Reciprocal" && (arguments.Count != 1 ||
                                             arguments[0].ExactRationalValue is not { IsZero: false }))
                    return true;
                if (name == "Modulo" && (arguments.Count != 2 ||
                                         arguments[1].ExactRationalValue is not { IsZero: false }))
                    return true;
                if (name is not ("Abs" or "Sin" or "Cos" or "Tan" or "Asin" or "Acos" or "Atan" or
                    "Exp" or "Exp2" or "Log" or "Log2" or "Log10" or "Floor" or "Ceiling" or "Round" or
                    "Min" or "Max" or "Hypot" or "OneMinus" or "Reciprocal" or "Modulo" or "Sqrt" or
                    "Cbrt" or "Clamp" or "DegreesToRadians" or "RadiansToDegrees" or "Hyperbolic"))
                    return true;
                break;
            }
        }

        if (expression.Left is not null && ContainsPotentialDomainRestriction(expression.Left))
            return true;
        if (expression.Right is not null && ContainsPotentialDomainRestriction(expression.Right))
            return true;
        return expression.Arguments?.Any(ContainsPotentialDomainRestriction) == true;
    }

    private static bool NumericEquals(Expression left, Expression right)
    {
        if (left.ExactRationalValue is { } leftRational)
        {
            if (right.ExactRationalValue is { } rightRational)
                return leftRational.Equals(rightRational);
            return double.IsFinite(right.ConstantValue) &&
                   leftRational.Equals(ExactRational.FromDoubleExact(right.ConstantValue));
        }

        if (right.ExactRationalValue is { } exactRight)
            return double.IsFinite(left.ConstantValue) &&
                   exactRight.Equals(ExactRational.FromDoubleExact(left.ConstantValue));
        return left.ConstantValue.Equals(right.ConstantValue);
    }

    private static bool IsProvablyNonZero(Expression value)
    {
        if (value.Kind == ExpressionKind.SymbolicConstant)
            return value.SymbolName is "Pi" or "E";
        if (!value.IsConstant) return false;
        if (value.ExactRationalValue is { } rational) return !rational.IsZero;
        return double.IsFinite(value.ConstantValue) && value.ConstantValue != 0;
    }

    private static bool TryGetNonnegativeIntegerConstant(Expression value, out BigInteger integer)
    {
        integer = BigInteger.Zero;
        if (!value.IsConstant || !TryGetFiniteRationalValue(value, out var rational) ||
            rational.Numerator.Sign < 0 || !rational.IsInteger)
            return false;
        integer = rational.Numerator;
        return true;
    }

    private static bool IsEvenIntegerConstant(Expression value)
    {
        return value.IsConstant && TryGetFiniteRationalValue(value, out var rational) &&
               rational.IsInteger && rational.Numerator.IsEven;
    }

    private static Expression DivideNumericConstant(Expression value, int divisor)
    {
        if (TryGetFiniteRationalValue(value, out var rational))
        {
            var quotient = rational / new ExactRational(divisor);
            return value.IsApproximate
                ? ApproximateRational(quotient)
                : Rational(quotient.Numerator, quotient.Denominator);
        }

        return new Expression(ExpressionKind.Divide, left: value, right: Rational(divisor));
    }

    private static bool IsNumericZero(Expression value)
    {
        return value.IsConstant &&
               (TryGetFiniteRationalValue(value, out var rational) ? rational.IsZero : value.ConstantValue == 0);
    }

    private static bool IsNumericOne(Expression value)
    {
        return value.IsConstant &&
               (TryGetFiniteRationalValue(value, out var rational)
                   ? rational == ExactRational.One
                   : value.ConstantValue == 1);
    }

    private static bool IsNumericMinusOne(Expression value)
    {
        return value.IsConstant &&
               (TryGetFiniteRationalValue(value, out var rational)
                   ? rational == new ExactRational(-1)
                   : value.ConstantValue == -1);
    }

    private static void ExtractCoefficientAndCore(Expression term,
        out Expression coefficient, out Expression core)
    {
        var factors = new List<Expression>();
        CollectFactors(term, factors);
        factors.Sort(CompareExpressions);

        coefficient = Rational((BigInteger)1);
        var coreFactors = new List<Expression>();
        foreach (var factor in factors)
            if (factor.IsConstant)
                coefficient = MultiplyNumericConstants(coefficient, factor);
            else
                coreFactors.Add(factor);

        coreFactors.Sort(CompareExpressions);
        if (coreFactors.Count == 0)
        {
            core = Rational((BigInteger)1);
            return;
        }

        core = coreFactors[0];
        for (var i = 1; i < coreFactors.Count; i++)
            core = new Expression(ExpressionKind.Multiply, left: core, right: coreFactors[i]);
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
            factors.Add(Rational((BigInteger)(-1)));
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
            return Rational((BigInteger)1) - arguments[0];
        if (name == "Reciprocal" && arguments.Length == 1)
            return Rational((BigInteger)1) / arguments[0];
        if (name == "Exp2" && arguments.Length == 1)
            return Pow(Rational((BigInteger)2), arguments[0]);
        if (name == "Exp" && arguments.Length == 1 &&
            TryGetSumArguments(arguments[0], out var expLeft, out var expRight, out _))
            return Apply("Exp", expLeft) * Apply("Exp", expRight);
        if (name == "DegreesToRadians" && arguments.Length == 1)
            return arguments[0] * Pi() / Rational(180);
        if (name == "RadiansToDegrees" && arguments.Length == 1)
            return arguments[0] * Rational(180) / Pi();
        if (name == "Hypot" && arguments.Length == 2)
            return Apply("Sqrt", Pow(arguments[0], Rational((BigInteger)2)) +
                                 Pow(arguments[1], Rational((BigInteger)2)));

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
                if (name == "Acos") return Pi() - Apply("Acos", positive);
            }

            if (name == "Abs")
                if (value.Kind == ExpressionKind.Function && value.FunctionName == "Abs")
                    return value;
            if (name == "Sqrt" && value.Kind == ExpressionKind.Power &&
                TryGetNonnegativeIntegerConstant(value.Right!, out var squareExponent) &&
                squareExponent.IsEven)
            {
                var halfExponent = DivideNumericConstant(value.Right!, 2);
                var halfPower = Pow(value.Left!, halfExponent);
                return IsEvenIntegerConstant(halfExponent) ? halfPower : Apply("Abs", halfPower);
            }

            if (name == "Abs" && value.Kind == ExpressionKind.Power &&
                TryGetNonnegativeIntegerConstant(value.Right!, out var absoluteExponent) &&
                absoluteExponent.IsEven)
                return value;
            if (name == "Cbrt" && value.Kind == ExpressionKind.Power &&
                TryGetNonnegativeIntegerConstant(value.Right!, out var cubeExponent) &&
                cubeExponent % 3 == 0)
                return Pow(value.Left!, DivideNumericConstant(value.Right!, 3));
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
                    ? Rational((BigInteger)2) * sin * cos
                    : Pow(cos, Rational((BigInteger)2)) - Pow(sin, Rational((BigInteger)2));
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
                if (argument.Kind == ExpressionKind.Function && argument.FunctionName == name)
                    flattened.AddRange(argument.Arguments!);
                else
                    flattened.Add(argument);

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

        if (arguments.Length == 3 && name is "SmoothMin" or "SmoothMax" &&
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

    private static bool TryGetSumArguments(Expression value, out Expression left, out Expression right,
        out int rightSign)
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
            case ExpressionKind.SymbolicConstant:
                return StringComparer.Ordinal.Compare(left.SymbolName, right.SymbolName);
            case ExpressionKind.Constant:
                if (left.Equals(right)) return 0;

                int numericComparison;
                if (left.ExactRationalValue is { } leftRational && right.ExactRationalValue is { } rightRational)
                    numericComparison = leftRational.CompareTo(rightRational);
                else if (left.ExactRationalValue is { } exactLeft && double.IsFinite(right.ConstantValue))
                    numericComparison = exactLeft.CompareTo(ExactRational.FromDoubleExact(right.ConstantValue));
                else if (right.ExactRationalValue is { } exactRight && double.IsFinite(left.ConstantValue))
                    numericComparison = ExactRational.FromDoubleExact(left.ConstantValue).CompareTo(exactRight);
                else
                    numericComparison = left.ConstantValue.CompareTo(right.ConstantValue);

                if (numericComparison != 0) return numericComparison;
                var approximateComparison = left.IsApproximate.CompareTo(right.IsApproximate);
                if (approximateComparison != 0) return approximateComparison;
                return left.IsApproximate
                    ? 0
                    : left.ExactRationalValue.HasValue.CompareTo(right.ExactRationalValue.HasValue);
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
                var lc = left.Left is null ? right.Left is null ? 0 : -1 :
                    right.Left is null ? 1 : CompareExpressions(left.Left, right.Left);
                if (lc != 0) return lc;
                return left.Right is null ? right.Right is null ? 0 : -1 :
                    right.Right is null ? 1 : CompareExpressions(left.Right, right.Right);
        }
    }

    private static bool TryMatchPythagoreanComplement(Expression constantTerm, Expression other,
        out Expression replacement)
    {
        replacement = null!;
        if (!constantTerm.IsConstant) return false;
        GetScalarMultiple(other, out var coefficient, out var core);
        if (!coefficient.IsConstant || !NumericEquals(coefficient, -constantTerm))
            return false;

        if (IsTrigSquare(core, "Sin", out var sinArgument, out var sinExponent))
            replacement = SimplifyMultiply(constantTerm,
                Pow(Apply("Cos", sinArgument), sinExponent));
        else if (IsTrigSquare(core, "Cos", out var cosArgument, out var cosExponent))
            replacement = SimplifyMultiply(constantTerm,
                Pow(Apply("Sin", cosArgument), cosExponent));
        else
            return false;

        return true;
    }

    private static bool TryMatchScaledPythagoreanIdentity(Expression left, Expression right, out Expression coefficient)
    {
        GetScalarMultiple(left, out var leftCoefficient, out var leftCore);
        GetScalarMultiple(right, out var rightCoefficient, out var rightCore);
        coefficient = leftCoefficient;
        if (!leftCoefficient.Equals(rightCoefficient)) return false;

        if (IsTrigSquare(leftCore, "Sin", out var leftArgument, out var leftExponent) &&
            IsTrigSquare(rightCore, "Cos", out var rightArgument, out var rightExponent))
            return leftArgument.Equals(rightArgument) && leftExponent.Equals(rightExponent);
        if (IsTrigSquare(leftCore, "Cos", out leftArgument, out leftExponent) &&
            IsTrigSquare(rightCore, "Sin", out rightArgument, out rightExponent))
            return leftArgument.Equals(rightArgument) && leftExponent.Equals(rightExponent);
        return false;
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
            coefficient = Rational((BigInteger)(-1));
            core = expression.Left!;
            return;
        }

        coefficient = Rational((BigInteger)1);
        core = expression;
    }

    private static bool IsTrigSquare(Expression expression, string function,
        out Expression argument, out Expression exponent)
    {
        argument = null!;
        exponent = null!;
        if (expression.Kind != ExpressionKind.Power ||
            !expression.Right!.IsConstant || expression.Right.ConstantValue != 2)
            return false;

        exponent = expression.Right;
        var value = expression.Left!;
        if ((function == "Sin" && value.Kind == ExpressionKind.Sin) ||
            (function == "Cos" && value.Kind == ExpressionKind.Cos))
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

        if (reader.TokenType == JsonToken.Integer)
            return Expression.Rational(BigInteger.Parse(
                Convert.ToString(reader.Value, CultureInfo.InvariantCulture)!, CultureInfo.InvariantCulture));
        if (reader.TokenType == JsonToken.Float)
            return reader.Value is decimal decimalValue
                ? Expression.Rational(decimalValue)
                : Expression.Constant(Convert.ToDouble(reader.Value, CultureInfo.InvariantCulture));

        if (reader.TokenType != JsonToken.StartObject)
            throw new JsonSerializationException($"Unexpected token {reader.TokenType} when reading an expression.");

        var json = JObject.Load(reader);
        var kind = json["Kind"]?.ToObject<ExpressionKind>(serializer)
                   ?? throw new JsonSerializationException("Expression kind is missing.");
        var constant = json["ConstantValue"]?.ToObject<double>() ?? 0d;
        var isApproximate = json["IsApproximate"]?.ToObject<bool>() ?? false;
        var hasApproximationMetadata = json.Property("IsApproximate") is not null;
        ExactRational? exactRational = null;
        var exactNumerator = json["ExactNumerator"]?.ToObject<string>();
        var exactDenominator = json["ExactDenominator"]?.ToObject<string>();
        if (exactNumerator is not null || exactDenominator is not null)
        {
            if (kind != ExpressionKind.Constant)
                throw new JsonSerializationException(
                    "Exact rational values can only be attached to constant expressions.");
            if (exactNumerator is null || exactDenominator is null)
                throw new JsonSerializationException("Both exact rational numerator and denominator are required.");
            try
            {
                exactRational = new ExactRational(BigInteger.Parse(exactNumerator, CultureInfo.InvariantCulture),
                    BigInteger.Parse(exactDenominator, CultureInfo.InvariantCulture));
            }
            catch (Exception exception) when (exception is FormatException or DivideByZeroException)
            {
                throw new JsonSerializationException("The exact rational value is invalid.", exception);
            }

            constant = 0;
        }

        if (!hasApproximationMetadata)
            isApproximate = kind == ExpressionKind.Constant && !exactRational.HasValue;
        var symbol = json["SymbolName"]?.ToObject<string>();
        var variable = json["VariableName"]?.ToObject<string>();
        var variableValue = json["VariableValue"]?.ToObject<double>() ?? 0d;
        var hasVariableValue = json["HasVariableValue"]?.ToObject<bool>() ?? false;
        var functionName = json["FunctionName"]?.ToObject<string>();
        var arguments = json["Arguments"]?.ToObject<Expression[]>(serializer);
        var left = json["Left"]?.ToObject<Expression>(serializer);
        var right = json["Right"]?.ToObject<Expression>(serializer);
        if (kind == ExpressionKind.SymbolicConstant && symbol is not ("Pi" or "E"))
            throw new JsonSerializationException("Unknown symbolic constant.");
        return Expression.Restore(kind, constant, variable, left, right, variableValue, hasVariableValue, functionName,
            arguments, exactRational, isApproximate, symbol);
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
        var numericProjection = value.ConstantValue;
        writer.WriteValue(value.ExactRationalValue.HasValue && !double.IsFinite(numericProjection)
            ? 0d
            : numericProjection);
        writer.WritePropertyName("ExactNumerator");
        serializer.Serialize(writer, value.ExactRationalValue?.Numerator.ToString(CultureInfo.InvariantCulture));
        writer.WritePropertyName("ExactDenominator");
        serializer.Serialize(writer, value.ExactRationalValue?.Denominator.ToString(CultureInfo.InvariantCulture));
        writer.WritePropertyName("IsApproximate");
        writer.WriteValue(value.IsApproximate);
        writer.WritePropertyName("SymbolName");
        serializer.Serialize(writer, value.SymbolName);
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