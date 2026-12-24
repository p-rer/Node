using AngouriMath;
using PeterO.Numbers;

namespace Node.ValueTypes;

/// <summary>
/// Formats expressions through AngouriMath's arbitrary-precision numerical evaluator.
/// </summary>
public static class ExpressionDecimalFormatter
{
    public const int MaximumFractionDigits = 10000;

    public static string Format(Expression expression, int fractionDigits)
    {
        ArgumentNullException.ThrowIfNull(expression);
        if (fractionDigits is < 0 or > MaximumFractionDigits)
            throw new ArgumentOutOfRangeException(nameof(fractionDigits));

        var precision = Math.Max(100, checked(fractionDigits + 64));
        var value = AngouriMathAdapter.EvaluateDecimal(expression, precision);
        if (!value.IsFinite)
            return value.ToPlainString();

        var rounded = value.Quantize(-fractionDigits, ERounding.HalfEven);
        if (!rounded.IsFinite)
            throw new ArithmeticException("The formatted value is outside the supported decimal range.");

        return rounded.ToPlainString();
    }
}
