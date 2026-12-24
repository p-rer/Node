using System.Globalization;
using System.Numerics;

namespace Node.Utility;

/// <summary>
/// Exact operations over the values already represented by IEEE 754 binary32.
/// This does not recover decimal information lost before a float was created.
/// </summary>
public static class ExactFloatMath
{
    public const int MaximumFormattingDigits = 10000;

    public static string FormatFixed(
        float value,
        int fractionDigits,
        MidpointRounding rounding = MidpointRounding.ToEven)
    {
        if (fractionDigits is < 0 or > MaximumFormattingDigits)
            throw new ArgumentOutOfRangeException(nameof(fractionDigits));

        if (float.IsNaN(value) || float.IsInfinity(value))
            return value.ToString(CultureInfo.InvariantCulture);

        var bits = BitConverter.SingleToInt32Bits(value);
        var isNegative = (bits & int.MinValue) != 0;
        var rational = FromFiniteSingle(MathF.Abs(value));
        var scale = BigInteger.Pow(10, fractionDigits);
        var scaledNumerator = rational.Numerator * scale;
        var quotient = BigInteger.DivRem(scaledNumerator, rational.Denominator, out var remainder);

        if (ShouldRoundUp(quotient, remainder, rational.Denominator, isNegative, rounding))
            quotient += BigInteger.One;

        var digits = quotient.ToString(CultureInfo.InvariantCulture);
        if (fractionDigits > 0)
        {
            digits = digits.PadLeft(fractionDigits + 1, '0');
            digits = digits.Insert(digits.Length - fractionDigits, ".");
        }

        return isNegative ? "-" + digits : digits;
    }

    public static bool IsEqualWithinTolerance(float left, float right, float tolerance)
    {
        if (!AreFinite(left, right, tolerance))
            return MathF.Abs(left - right) <= tolerance;

        var difference = FromFiniteSingle(left) - FromFiniteSingle(right);
        return difference.Abs().CompareTo(FromFiniteSingle(tolerance)) <= 0;
    }

    public static bool IsNotEqualBeyondTolerance(float left, float right, float tolerance)
    {
        if (!AreFinite(left, right, tolerance))
            return MathF.Abs(left - right) > tolerance;

        var difference = FromFiniteSingle(left) - FromFiniteSingle(right);
        return difference.Abs().CompareTo(FromFiniteSingle(tolerance)) > 0;
    }

    public static bool IsGreaterBeyondTolerance(float left, float right, float tolerance)
    {
        if (!AreFinite(left, right, tolerance))
            return left > right + tolerance;

        var difference = FromFiniteSingle(left) - FromFiniteSingle(right);
        return difference.CompareTo(FromFiniteSingle(tolerance)) > 0;
    }

    public static bool IsGreaterOrEqualWithinTolerance(float left, float right, float tolerance)
    {
        if (!AreFinite(left, right, tolerance))
            return left >= right - tolerance;

        var difference = FromFiniteSingle(left) - FromFiniteSingle(right);
        return difference.CompareTo(-FromFiniteSingle(tolerance)) >= 0;
    }

    public static bool IsLessBeyondTolerance(float left, float right, float tolerance)
    {
        if (!AreFinite(left, right, tolerance))
            return left < right - tolerance;

        var difference = FromFiniteSingle(left) - FromFiniteSingle(right);
        return difference.CompareTo(-FromFiniteSingle(tolerance)) < 0;
    }

    public static bool IsLessOrEqualWithinTolerance(float left, float right, float tolerance)
    {
        if (!AreFinite(left, right, tolerance))
            return left <= right + tolerance;

        var difference = FromFiniteSingle(left) - FromFiniteSingle(right);
        return difference.CompareTo(FromFiniteSingle(tolerance)) <= 0;
    }

    private static bool AreFinite(float left, float right, float tolerance) =>
        float.IsFinite(left) && float.IsFinite(right) && float.IsFinite(tolerance);

    private static bool ShouldRoundUp(
        BigInteger quotient,
        BigInteger remainder,
        BigInteger denominator,
        bool isNegative,
        MidpointRounding rounding)
    {
        if (remainder.IsZero)
            return false;

        return rounding switch
        {
            MidpointRounding.ToEven =>
                (remainder << 1) > denominator ||
                ((remainder << 1) == denominator && !quotient.IsEven),
            MidpointRounding.AwayFromZero =>
                (remainder << 1) >= denominator,
            MidpointRounding.ToZero => false,
            MidpointRounding.ToPositiveInfinity => !isNegative,
            MidpointRounding.ToNegativeInfinity => isNegative,
            _ => throw new ArgumentOutOfRangeException(nameof(rounding))
        };
    }

    private static ExactRational FromFiniteSingle(float value)
    {
        var bits = BitConverter.SingleToInt32Bits(value);
        var exponentBits = (bits >> 23) & 0xFF;
        var fractionBits = bits & 0x7FFFFF;

        if (exponentBits == 0xFF)
            throw new ArgumentOutOfRangeException(nameof(value), "A finite float is required.");

        if (exponentBits == 0 && fractionBits == 0)
            return ExactRational.Zero;

        var significand = exponentBits == 0
            ? new BigInteger(fractionBits)
            : new BigInteger((1 << 23) | fractionBits);
        if ((bits & int.MinValue) != 0)
            significand = -significand;

        var exponent = exponentBits == 0 ? -149 : exponentBits - 127 - 23;

        if (exponent >= 0)
            return new ExactRational(significand << exponent, BigInteger.One);

        return new ExactRational(significand, BigInteger.One << -exponent);
    }

    private readonly struct ExactRational : IComparable<ExactRational>
    {
        public static ExactRational Zero { get; } = new(BigInteger.Zero, BigInteger.One);

        public ExactRational(BigInteger numerator, BigInteger denominator)
        {
            if (denominator.IsZero)
                throw new DivideByZeroException();

            if (denominator.Sign < 0)
            {
                numerator = -numerator;
                denominator = -denominator;
            }

            var gcd = BigInteger.GreatestCommonDivisor(BigInteger.Abs(numerator), denominator);
            Numerator = numerator / gcd;
            Denominator = denominator / gcd;
        }

        public BigInteger Numerator { get; }
        public BigInteger Denominator { get; }

        public ExactRational Abs() => new(BigInteger.Abs(Numerator), Denominator);

        public int CompareTo(ExactRational other) =>
            (Numerator * other.Denominator).CompareTo(other.Numerator * Denominator);

        public static ExactRational operator -(ExactRational left, ExactRational right) =>
            new(
                left.Numerator * right.Denominator - right.Numerator * left.Denominator,
                left.Denominator * right.Denominator);

        public static ExactRational operator -(ExactRational value) =>
            new(-value.Numerator, value.Denominator);
    }
}
