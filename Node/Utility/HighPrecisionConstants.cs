using System.Globalization;
using System.Numerics;

namespace Node.Utility;

/// <summary>
/// Computes decimal representations of mathematical constants using integer
/// fixed-point intervals. The returned rounding is accepted only when both
/// endpoints of the proven interval round to the same decimal value.
/// </summary>
public static class HighPrecisionConstants
{
    public const int MaximumDigits = 10000;
    private const int InitialGuardDigits = 24;
    private const int MaximumGuardDigits = 384;
    private static readonly Lazy<double> PiAsDouble = new(() => double.Parse(FormatPi(32), CultureInfo.InvariantCulture));

    public static string FormatPi(int fractionDigits, MidpointRounding rounding = MidpointRounding.ToEven) =>
        Format(Constant.Pi, fractionDigits, rounding);

    public static string FormatE(int fractionDigits, MidpointRounding rounding = MidpointRounding.ToEven) =>
        Format(Constant.E, fractionDigits, rounding);

    public static float DegreesToRadians(float degrees) => (float)((double)degrees * PiAsDouble.Value / 180d);\n\n    public static float RadiansToDegrees(float radians) => (float)((double)radians * 180d / PiAsDouble.Value);\n\n    public static double PiAsDoubleValue => PiAsDouble.Value;\n\n    private static string Format(Constant constant, int fractionDigits, MidpointRounding rounding)
    {
        if (fractionDigits is < 0 or > MaximumDigits)
            throw new ArgumentOutOfRangeException(nameof(fractionDigits));
        if (rounding is not (MidpointRounding.ToEven or MidpointRounding.AwayFromZero or
            MidpointRounding.ToZero or MidpointRounding.ToPositiveInfinity or MidpointRounding.ToNegativeInfinity))
            throw new ArgumentOutOfRangeException(nameof(rounding));

        for (var guardDigits = InitialGuardDigits; guardDigits <= MaximumGuardDigits; guardDigits *= 2)
        {
            var scale = BigInteger.Pow(10, fractionDigits + guardDigits);
            var interval = constant == Constant.Pi ? ComputePiInterval(scale) : ComputeEInterval(scale);
            var guardScale = BigInteger.Pow(10, guardDigits);
            var lower = RoundPositive(interval.Lower, guardScale, rounding);
            var upper = RoundPositive(interval.Upper, guardScale, rounding);
            if (lower == upper)
                return FormatScaledInteger(lower, fractionDigits);
        }

        throw new ArithmeticException("The requested rounding could not be certified within the configured guard precision.");
    }

    private static IntegerInterval ComputePiInterval(BigInteger scale)
    {
        var a = ComputeAtanReciprocalInterval(5, scale);
        var b = ComputeAtanReciprocalInterval(239, scale);
        return new IntegerInterval(16 * a.Lower - 4 * b.Upper, 16 * a.Upper - 4 * b.Lower);
    }

    private static IntegerInterval ComputeAtanReciprocalInterval(int denominatorBase, BigInteger scale)
    {
        var lower = BigInteger.Zero;
        var upper = BigInteger.Zero;
        var power = new BigInteger(denominatorBase);
        var square = new BigInteger(denominatorBase * denominatorBase);
        var index = 0;

        while (true)
        {
            var term = scale / ((2 * index + 1) * power);
            if (term.IsZero)
                break;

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

        // The alternating-series remainder has the sign of the next term
        // and magnitude strictly smaller than one fixed-point unit.
        if ((index & 1) == 0)
            upper += BigInteger.One;
        else
            lower -= BigInteger.One;

        return new IntegerInterval(lower, upper);
    }

    private static IntegerInterval ComputeEInterval(BigInteger scale)
    {
        var sum = BigInteger.Zero;
        var factorial = BigInteger.One;
        var termCount = 0;
        var n = 0;

        while (true)
        {
            var term = scale / factorial;
            if (term.IsZero)
                break;

            sum += term;
            termCount++;
            n++;
            factorial *= n;
        }

        // Once the next scaled term is below one, the remaining positive
        // series is less than twice that term (successive ratios <= 1/2).
        return new IntegerInterval(sum, sum + termCount + 2);
    }

    private static BigInteger RoundPositive(BigInteger value, BigInteger divisor, MidpointRounding rounding)
    {
        var quotient = BigInteger.DivRem(value, divisor, out var remainder);
        if (remainder.IsZero)
            return quotient;

        var twiceRemainder = remainder << 1;
        var increment = rounding switch
        {
            MidpointRounding.ToEven => twiceRemainder > divisor ||
                                      (twiceRemainder == divisor && !quotient.IsEven),
            MidpointRounding.AwayFromZero => twiceRemainder >= divisor,
            MidpointRounding.ToZero or MidpointRounding.ToNegativeInfinity => false,
            MidpointRounding.ToPositiveInfinity => true,
            _ => throw new ArgumentOutOfRangeException(nameof(rounding))
        };
        return increment ? quotient + BigInteger.One : quotient;
    }

    private static string FormatScaledInteger(BigInteger value, int fractionDigits)
    {
        var digits = value.ToString(CultureInfo.InvariantCulture);
        if (fractionDigits == 0)
            return digits;

        digits = digits.PadLeft(fractionDigits + 1, '0');
        return digits.Insert(digits.Length - fractionDigits, ".");
    }

    private enum Constant
    {
        Pi,
        E
    }

    private readonly record struct IntegerInterval(BigInteger Lower, BigInteger Upper);
}
