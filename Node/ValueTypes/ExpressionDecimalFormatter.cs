using System.Globalization;
using System.Numerics;

namespace Node.ValueTypes;

/// <summary>
/// Formats arithmetic expressions as correctly rounded decimal strings without
/// evaluating through IEEE-754 floating-point arithmetic.
/// </summary>
public static class ExpressionDecimalFormatter
{
    public const int MaximumFractionDigits = 10000;
    private const int InitialGuardDigits = 24;
    private const int MaximumGuardDigits = 384;

    public static string Format(Expression expression, int fractionDigits)
    {
        ArgumentNullException.ThrowIfNull(expression);
        if (fractionDigits is < 0 or > MaximumFractionDigits)
            throw new ArgumentOutOfRangeException(nameof(fractionDigits));

        for (var guardDigits = InitialGuardDigits; guardDigits <= MaximumGuardDigits; guardDigits *= 2)
        {
            var scale = BigInteger.Pow(10, fractionDigits + guardDigits);
            var interval = Evaluate(expression, scale);
            var guardScale = BigInteger.Pow(10, guardDigits);
            var lower = RoundToEven(interval.Lower, guardScale);
            var upper = RoundToEven(interval.Upper, guardScale);
            if (lower == upper)
                return FormatScaledInteger(lower, fractionDigits);
        }

        throw new ArithmeticException(
            "The requested decimal rounding could not be certified within the configured guard precision.");
    }

    private static Interval Evaluate(Expression expression, BigInteger scale)
    {
        switch (expression.Kind)
        {
            case ExpressionKind.Constant:
                if (expression.ExactRationalValue is { } rational)
                    return FromRational(rational, scale);
                if (double.IsFinite(expression.ConstantValue))
                    return FromRational(ExactRational.FromDoubleExact(expression.ConstantValue), scale);
                throw new ArithmeticException("Non-finite constants cannot be formatted as decimal values.");

            case ExpressionKind.SymbolicConstant:
                return expression.SymbolName switch
                {
                    "Pi" => ComputePiInterval(scale),
                    "E" => ComputeEInterval(scale),
                    _ => throw new NotSupportedException(
                        $"The symbolic constant '{expression.SymbolName}' is not supported.")
                };

            case ExpressionKind.Variable:
                if (!expression.HasVariableValue)
                    throw new InvalidOperationException(
                        $"The variable '{expression.VariableName}' has no assigned value.");
                return FromRational(ExactRational.FromDoubleExact(expression.VariableValue), scale);

            case ExpressionKind.Add:
                return Add(Evaluate(expression.Left!, scale), Evaluate(expression.Right!, scale));

            case ExpressionKind.Subtract:
                return Subtract(Evaluate(expression.Left!, scale), Evaluate(expression.Right!, scale));

            case ExpressionKind.Multiply:
                return Multiply(Evaluate(expression.Left!, scale), Evaluate(expression.Right!, scale), scale);

            case ExpressionKind.Divide:
                return Divide(Evaluate(expression.Left!, scale), Evaluate(expression.Right!, scale), scale);

            case ExpressionKind.Power:
                return Power(expression.Left!, expression.Right!, scale);

            case ExpressionKind.Negate:
                var negated = Evaluate(expression.Left!, scale);
                return new Interval(-negated.Upper, -negated.Lower);

            default:
                throw new NotSupportedException(
                    $"High-precision decimal formatting does not support expression kind '{expression.Kind}'.");
        }
    }

    private static Interval FromRational(ExactRational value, BigInteger scale)
    {
        var numerator = value.Numerator * scale;
        return new Interval(FloorDivide(numerator, value.Denominator),
            CeilingDivide(numerator, value.Denominator));
    }

    private static Interval Add(Interval left, Interval right) =>
        new(left.Lower + right.Lower, left.Upper + right.Upper);

    private static Interval Subtract(Interval left, Interval right) =>
        new(left.Lower - right.Upper, left.Upper - right.Lower);

    private static Interval Multiply(Interval left, Interval right, BigInteger scale)
    {
        var products = new[]
        {
            left.Lower * right.Lower,
            left.Lower * right.Upper,
            left.Upper * right.Lower,
            left.Upper * right.Upper
        };
        var minimum = products.Min();
        var maximum = products.Max();
        return new Interval(FloorDivide(minimum, scale), CeilingDivide(maximum, scale));
    }

    private static Interval Divide(Interval numerator, Interval denominator, BigInteger scale)
    {
        if (denominator.Lower <= 0 && denominator.Upper >= 0)
            throw new DivideByZeroException("The denominator interval contains zero.");

        var numerators = new[]
        {
            numerator.Lower * scale,
            numerator.Lower * scale,
            numerator.Upper * scale,
            numerator.Upper * scale
        };
        var denominators = new[]
        {
            denominator.Lower,
            denominator.Upper,
            denominator.Lower,
            denominator.Upper
        };
        var lower = numerators.Select((value, index) =>
            FloorDivide(value, denominators[index])).Min();
        var upper = numerators.Select((value, index) =>
            CeilingDivide(value, denominators[index])).Max();
        return new Interval(lower, upper);
    }

    private static Interval Power(Expression valueExpression, Expression exponentExpression, BigInteger scale)
    {
        if (exponentExpression.Kind != ExpressionKind.Constant)
            throw new NotSupportedException("High-precision powers require a constant rational exponent.");

        ExactRational exponent;
        if (exponentExpression.ExactRationalValue is { } exactExponent)
            exponent = exactExponent;
        else if (exponentExpression.Kind == ExpressionKind.Constant &&
                 double.IsFinite(exponentExpression.ConstantValue))
            exponent = ExactRational.FromDoubleExact(exponentExpression.ConstantValue);
        else if (exponentExpression.Kind == ExpressionKind.Variable &&
                 exponentExpression.HasVariableValue && double.IsFinite(exponentExpression.VariableValue))
            exponent = ExactRational.FromDoubleExact(exponentExpression.VariableValue);
        else
            throw new NotSupportedException(
                "High-precision powers require a finite, assigned rational exponent.");

        if (exponent.Numerator < int.MinValue || exponent.Numerator > int.MaxValue ||
            exponent.Denominator > 16)
            throw new NotSupportedException("The rational exponent is outside the supported range.");

        var numerator = (int)exponent.Numerator;
        var degree = (int)exponent.Denominator;
        if (numerator == 0) return new Interval(scale, scale);

        var value = Evaluate(valueExpression, scale);
        if (degree == 1)
            return PowerInteger(value, numerator, scale);

        if ((degree & 1) == 0 && value.Lower < 0)
            throw new ArithmeticException("An even root requires a non-negative base.");

        var rootScale = BigInteger.Pow(scale, degree - 1);
        var lower = RootBound(value.Lower * rootScale, degree, roundUp: false);
        var upper = RootBound(value.Upper * rootScale, degree, roundUp: true);
        var root = new Interval(lower, upper);
        return PowerInteger(root, numerator, scale);
    }

    private static Interval PowerInteger(Interval value, int power, BigInteger scale)
    {
        if (power == 0) return new Interval(scale, scale);
        if (power == int.MinValue || Math.Abs((long)power) > 10000)
            throw new ArgumentOutOfRangeException(nameof(power), "The integer exponent is outside the supported range.");

        var result = new Interval(scale, scale);
        var factor = value;
        var remaining = Math.Abs(power);
        while (remaining > 0)
        {
            if ((remaining & 1) != 0)
                result = Multiply(result, factor, scale);
            remaining >>= 1;
            if (remaining > 0)
                factor = Multiply(factor, factor, scale);
        }

        return power < 0 ? Divide(new Interval(scale, scale), result, scale) : result;
    }

    private static BigInteger RootBound(BigInteger value, int degree, bool roundUp)
    {
        if (value.Sign < 0)
        {
            if ((degree & 1) == 0)
                throw new ArithmeticException("An even root requires a non-negative value.");
            var positive = RootBound(BigInteger.Abs(value), degree, !roundUp);
            return -positive;
        }

        if (value.IsZero || value.IsOne || degree == 1) return value;
        var bitLength = value.GetBitLength();
        var estimateBits = (int)((bitLength + degree - 1) / degree);
        var current = BigInteger.One << estimateBits;
        var degreeMinusOne = degree - 1;
        while (true)
        {
            var divisor = BigInteger.Pow(current, degreeMinusOne);
            var next = (degreeMinusOne * current + value / divisor) / degree;
            if (next >= current) break;
            current = next;
        }

        while (BigInteger.Pow(current, degree) > value) current--;
        while (BigInteger.Pow(current + BigInteger.One, degree) <= value) current++;
        if (roundUp && BigInteger.Pow(current, degree) != value) current++;
        return current;
    }

    private static Interval ComputePiInterval(BigInteger scale)
    {
        var a = ComputeAtanReciprocalInterval(5, scale);
        var b = ComputeAtanReciprocalInterval(239, scale);
        return new Interval(16 * a.Lower - 4 * b.Upper, 16 * a.Upper - 4 * b.Lower);
    }

    private static Interval ComputeAtanReciprocalInterval(int denominatorBase, BigInteger scale)
    {
        var lower = BigInteger.Zero;
        var upper = BigInteger.Zero;
        var power = new BigInteger(denominatorBase);
        var square = new BigInteger(denominatorBase * denominatorBase);
        var index = 0;

        while (true)
        {
            var term = scale / ((2 * index + 1) * power);
            if (term.IsZero) break;

            if ((index & 1) == 0)
            {
                lower += term;
                upper += term + BigInteger.One;
            }
            else
            {
                lower -= term + BigInteger.One;
                upper -= term;
            }

            power *= square;
            index++;
        }

        if ((index & 1) == 0) upper += BigInteger.One;
        else lower -= BigInteger.One;
        return new Interval(lower, upper);
    }

    private static Interval ComputeEInterval(BigInteger scale)
    {
        var sum = BigInteger.Zero;
        var factorial = BigInteger.One;
        var termCount = 0;
        var n = 0;

        while (true)
        {
            var term = scale / factorial;
            if (term.IsZero) break;
            sum += term;
            termCount++;
            n++;
            factorial *= n;
        }

        return new Interval(sum, sum + termCount + 2);
    }

    private static BigInteger FloorDivide(BigInteger numerator, BigInteger denominator)
    {
        if (denominator.Sign < 0)
        {
            numerator = -numerator;
            denominator = -denominator;
        }

        var quotient = BigInteger.DivRem(numerator, denominator, out var remainder);
        return remainder.Sign < 0 ? quotient - BigInteger.One : quotient;
    }

    private static BigInteger CeilingDivide(BigInteger numerator, BigInteger denominator) =>
        -FloorDivide(-numerator, denominator);

    private static BigInteger RoundToEven(BigInteger value, BigInteger divisor)
    {
        var sign = value.Sign;
        var magnitude = BigInteger.Abs(value);
        var quotient = BigInteger.DivRem(magnitude, divisor, out var remainder);
        var comparison = (remainder << 1).CompareTo(divisor);
        if (comparison > 0 || (comparison == 0 && !quotient.IsEven))
            quotient++;
        return sign < 0 ? -quotient : quotient;
    }

    private static string FormatScaledInteger(BigInteger value, int fractionDigits)
    {
        var negative = value.Sign < 0;
        var digits = BigInteger.Abs(value).ToString(CultureInfo.InvariantCulture);
        if (fractionDigits == 0)
            return negative ? "-" + digits : digits;

        digits = digits.PadLeft(fractionDigits + 1, '0');
        var result = digits.Insert(digits.Length - fractionDigits, ".");
        return negative ? "-" + result : result;
    }

    private readonly record struct Interval(BigInteger Lower, BigInteger Upper);
}
