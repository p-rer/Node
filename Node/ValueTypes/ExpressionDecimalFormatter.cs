using AngouriMath;
using PeterO.Numbers;

namespace Node.ValueTypes;

/// <summary>
/// Formats expressions through AngouriMath's arbitrary-precision numerical evaluator.
/// </summary>
public static class ExpressionDecimalFormatter
{
    public static string Format(Expression expression, int fractionDigits)
    {
        ArgumentNullException.ThrowIfNull(expression);
        if (fractionDigits < 0)
            throw new ArgumentOutOfRangeException(nameof(fractionDigits));

        // The requested scale is bounded only by the integer representation and available resources.
        // Guard digits keep the final quantization from rounding an intermediate approximation.
        var precision = Math.Max(100, checked(fractionDigits + 64));
        var value = AngouriMathAdapter.EvaluateDecimal(expression, precision);
        if (!value.IsFinite)
            return value.ToPlainString();

        // Decimal precision counts significant digits, not digits after the decimal point.
        // Re-evaluate when the integer part needs more significant digits than the initial guard.
        var integerDigits = CountIntegerDigits(value);
        var requiredPrecision = checked(integerDigits + fractionDigits + 64);
        if (requiredPrecision > precision)
        {
            precision = requiredPrecision;
            value = AngouriMathAdapter.EvaluateDecimal(expression, precision);
            if (!value.IsFinite)
                return value.ToPlainString();
        }

        var rounded = value.Quantize(-fractionDigits, ERounding.HalfEven);
        if (!rounded.IsFinite)
            throw new ArithmeticException("The formatted value is outside the supported decimal range.");

        return rounded.ToPlainString();
    }

    private static int CountIntegerDigits(EDecimal value)
    {
        var plain = value.Abs().ToPlainString();
        var decimalPoint = plain.IndexOf('.');
        var integerEnd = decimalPoint < 0 ? plain.Length : decimalPoint;
        var firstSignificant = 0;
        while (firstSignificant < integerEnd - 1 && plain[firstSignificant] == '0')
            firstSignificant++;

        return integerEnd - firstSignificant;
    }
}
