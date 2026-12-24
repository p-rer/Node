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

        // Decimal precision counts significant digits, not digits after the decimal point.
        // Re-evaluate at increasing precision until the requested rounded result stabilizes.
        var precision = Math.Max(100, checked(fractionDigits + 64));
        string? previousResult = null;
        var stableEvaluations = 0;

        while (true)
        {
            var value = AngouriMathAdapter.EvaluateDecimal(expression, precision);
            if (!value.IsFinite)
                return value.ToPlainString();

            var integerDigits = CountIntegerDigits(value);
            var requiredPrecision = checked(integerDigits + fractionDigits + 64);
            if (requiredPrecision > precision)
            {
                precision = requiredPrecision;
                previousResult = null;
                stableEvaluations = 0;
                continue;
            }

            var rounded = value.Quantize(-fractionDigits, ERounding.HalfEven);
            if (!rounded.IsFinite)
                throw new ArithmeticException("The formatted value is outside the supported decimal range.");

            var result = rounded.ToPlainString();
            if (string.Equals(result, previousResult, StringComparison.Ordinal))
                stableEvaluations++;
            else
                stableEvaluations = 0;

            // Two consecutive matching refinements (three evaluations total) reduce the risk
            // of accepting a value corrupted by cancellation at the initial guard precision.
            if (stableEvaluations >= 2)
                return result;

            previousResult = result;
            precision = checked(precision * 2);
        }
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
