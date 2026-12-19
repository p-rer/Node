using System.Globalization;
using System.Numerics;

namespace Node.ValueTypes;

/// <summary>
///     An immutable, canonical arbitrary-precision rational number.
/// </summary>
public readonly struct ExactRational : IEquatable<ExactRational>, IComparable<ExactRational>
{
    private readonly BigInteger _denominator;
    public BigInteger Numerator { get; }

    public BigInteger Denominator => _denominator.IsZero ? BigInteger.One : _denominator;

    public ExactRational(BigInteger numerator, BigInteger denominator)
    {
        if (denominator.IsZero) throw new DivideByZeroException("A rational denominator cannot be zero.");
        if (denominator.Sign < 0)
        {
            numerator = BigInteger.Negate(numerator);
            denominator = BigInteger.Negate(denominator);
        }

        if (numerator.IsZero)
        {
            Numerator = BigInteger.Zero;
            _denominator = BigInteger.One;
            return;
        }

        var gcd = BigInteger.GreatestCommonDivisor(BigInteger.Abs(numerator), denominator);
        Numerator = numerator / gcd;
        _denominator = denominator / gcd;
    }

    public ExactRational(BigInteger integer) : this(integer, BigInteger.One)
    {
    }

    public static ExactRational Zero => new(BigInteger.Zero, BigInteger.One);
    public static ExactRational One => new(BigInteger.One, BigInteger.One);
    public bool IsZero => Numerator.IsZero;
    public bool IsInteger => Denominator.IsOne;

    public double ToDouble()
    {
        if (Numerator.IsZero) return 0;

        var negative = Numerator.Sign < 0;
        var signBit = negative ? 1UL << 63 : 0UL;
        var numerator = BigInteger.Abs(Numerator);
        var denominator = Denominator;
        var exponent = checked((int)(numerator.GetBitLength() - denominator.GetBitLength()));

        if (exponent >= 0)
        {
            if (numerator < denominator << exponent) exponent--;
        }
        else if (numerator << -exponent < denominator)
        {
            exponent--;
        }

        if (exponent > 1023)
            return BitConverter.Int64BitsToDouble(unchecked((long)(signBit | (0x7FFUL << 52))));
        if (exponent < -1075)
            return BitConverter.Int64BitsToDouble(unchecked((long)signBit));

        if (exponent < -1022)
        {
            var subnormalSignificand = DivideRoundToEven(numerator << 1074, denominator);
            var subnormalBits = subnormalSignificand.IsZero
                ? signBit
                : subnormalSignificand >= BigInteger.One << 52
                    ? signBit | (1UL << 52)
                    : signBit | (ulong)subnormalSignificand;
            return BitConverter.Int64BitsToDouble(unchecked((long)subnormalBits));
        }

        var shift = 52 - exponent;
        var scaledNumerator = shift >= 0 ? numerator << shift : numerator;
        var scaledDenominator = shift >= 0 ? denominator : denominator << -shift;
        var significand = DivideRoundToEven(scaledNumerator, scaledDenominator);
        if (significand == BigInteger.One << 53)
        {
            significand >>= 1;
            exponent++;
        }

        var bits = exponent > 1023
            ? signBit | (0x7FFUL << 52)
            : signBit | ((ulong)(exponent + 1023) << 52) |
              ((ulong)significand - (1UL << 52));
        return BitConverter.Int64BitsToDouble(unchecked((long)bits));
    }

    private static BigInteger DivideRoundToEven(BigInteger numerator, BigInteger denominator)
    {
        var quotient = BigInteger.DivRem(numerator, denominator, out var remainder);
        var comparison = (remainder << 1).CompareTo(denominator);
        if (comparison > 0 || (comparison == 0 && !quotient.IsEven))
            quotient++;
        return quotient;
    }

    public static ExactRational Parse(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        value = value.Trim();
        var separator = value.IndexOf('/');
        if (separator >= 0)
        {
            if (separator != value.LastIndexOf('/')) throw new FormatException("Invalid rational number.");
            return new ExactRational(
                BigInteger.Parse(value[..separator], NumberStyles.Integer, CultureInfo.InvariantCulture),
                BigInteger.Parse(value[(separator + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture));
        }

        var exponentIndex = value.IndexOfAny(['e', 'E']);
        var exponent = 0;
        if (exponentIndex >= 0)
        {
            if (value.IndexOfAny(['e', 'E'], exponentIndex + 1) >= 0 ||
                !int.TryParse(value[(exponentIndex + 1)..], NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out exponent))
                throw new FormatException("Invalid decimal exponent.");
            value = value[..exponentIndex];
        }

        var negative = value.StartsWith("-", StringComparison.Ordinal);
        if (negative || value.StartsWith("+", StringComparison.Ordinal)) value = value[1..];
        var decimalPoint = value.IndexOf('.');
        if (decimalPoint >= 0 && decimalPoint != value.LastIndexOf('.'))
            throw new FormatException("Invalid decimal number.");
        var fractionalDigits = decimalPoint < 0 ? 0 : value.Length - decimalPoint - 1;
        var digits = decimalPoint < 0 ? value : value.Remove(decimalPoint, 1);
        if (digits.Length == 0 || digits.Any(character => character is < '0' or > '9'))
            throw new FormatException("Invalid decimal number.");

        var scale = (long)fractionalDigits - exponent;
        if (Math.Abs(scale) > 100000) throw new FormatException("The decimal exponent is too large.");
        var numerator = BigInteger.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);
        if (negative) numerator = BigInteger.Negate(numerator);
        if (numerator.IsZero) return Zero;
        return scale >= 0
            ? new ExactRational(numerator, BigInteger.Pow(10, (int)scale))
            : new ExactRational(numerator * BigInteger.Pow(10, (int)-scale), BigInteger.One);
    }

    /// <summary>Converts the exact binary value of a finite double into a rational number.</summary>
    public static ExactRational FromDoubleExact(double value)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        var bits = BitConverter.DoubleToInt64Bits(value);
        var exponentBits = (int)((bits >> 52) & 0x7FF);
        var fraction = (ulong)(bits & 0x000F_FFFF_FFFF_FFFFL);
        var significand = exponentBits == 0 ? new BigInteger(fraction) : new BigInteger((1UL << 52) | fraction);
        var exponent = exponentBits == 0 ? -1074 : exponentBits - 1023 - 52;
        if (bits < 0) significand = BigInteger.Negate(significand);
        return exponent >= 0
            ? new ExactRational(significand << exponent, BigInteger.One)
            : new ExactRational(significand, BigInteger.One << -exponent);
    }

    public static ExactRational FromDecimal(decimal value)
    {
        var bits = decimal.GetBits(value);
        var scale = (bits[3] >> 16) & 0x7F;
        var negative = (bits[3] & int.MinValue) != 0;
        var numerator = (uint)bits[0]
                        | ((BigInteger)(uint)bits[1] << 32)
                        | ((BigInteger)(uint)bits[2] << 64);
        if (negative) numerator = BigInteger.Negate(numerator);
        return new ExactRational(numerator, BigInteger.Pow(10, scale));
    }

    public ExactRational Pow(int exponent)
    {
        if (exponent == 0) return One;
        if (exponent < 0)
        {
            if (exponent == int.MinValue) throw new ArgumentOutOfRangeException(nameof(exponent));
            if (IsZero) throw new DivideByZeroException();
            return new ExactRational(BigInteger.Pow(Denominator, -exponent),
                BigInteger.Pow(Numerator, -exponent));
        }

        return new ExactRational(BigInteger.Pow(Numerator, exponent),
            BigInteger.Pow(Denominator, exponent));
    }

    public bool TryGetExactSquareRoot(out ExactRational root)
    {
        return TryGetExactRoot(2, out root);
    }

    public bool TryGetExactCubeRoot(out ExactRational root)
    {
        return TryGetExactRoot(3, out root);
    }

    public bool TryGetExactRoot(int degree, out ExactRational root)
    {
        if (degree < 2 || degree > 1024 || (Numerator.Sign < 0 && degree % 2 == 0))
        {
            root = default;
            return false;
        }

        var negative = Numerator.Sign < 0;
        var numeratorRoot = IntegerNthRoot(BigInteger.Abs(Numerator), degree);
        var denominatorRoot = IntegerNthRoot(Denominator, degree);
        if (BigInteger.Pow(numeratorRoot, degree) != BigInteger.Abs(Numerator) ||
            BigInteger.Pow(denominatorRoot, degree) != Denominator)
        {
            root = default;
            return false;
        }

        root = new ExactRational(negative ? BigInteger.Negate(numeratorRoot) : numeratorRoot, denominatorRoot);
        return true;
    }

    public bool TryExtractSquareFactor(out ExactRational coefficient, out BigInteger remainingRadicand)
    {
        return TryExtractPowerFactor(2, out coefficient, out remainingRadicand);
    }

    public bool TryExtractPowerFactor(int degree, out ExactRational coefficient, out BigInteger remainingRadicand)
    {
        if (degree < 2 || degree > 1024 || (Numerator.Sign < 0 && degree % 2 == 0))
        {
            coefficient = default;
            remainingRadicand = BigInteger.Zero;
            return false;
        }

        if (Numerator.IsZero)
        {
            coefficient = Zero;
            remainingRadicand = BigInteger.One;
            return true;
        }

        var negative = Numerator.Sign < 0;
        var remaining = BigInteger.Abs(Numerator) * BigInteger.Pow(Denominator, degree - 1);
        var outside = BigInteger.One;
        var radical = BigInteger.One;
        for (var prime = 2; prime <= 10000 && (BigInteger)prime * prime <= remaining; prime += prime == 2 ? 1 : 2)
        {
            var count = 0;
            while (remaining % prime == 0)
            {
                remaining /= prime;
                count++;
            }

            if (count >= degree) outside *= BigInteger.Pow(prime, count / degree);
            var remainder = count % degree;
            if (remainder != 0) radical *= BigInteger.Pow(prime, remainder);
        }

        var residualRoot = IntegerNthRoot(remaining, degree);
        if (BigInteger.Pow(residualRoot, degree) == remaining)
        {
            outside *= residualRoot;
            remaining = BigInteger.One;
        }
        else
        {
            radical *= remaining;
        }

        coefficient = new ExactRational(negative ? BigInteger.Negate(outside) : outside, Denominator);
        remainingRadicand = radical;
        return true;
    }

    private static BigInteger IntegerNthRoot(BigInteger value, int degree)
    {
        if (value < 2) return value;
        var bitLength = (int)value.GetBitLength();
        var low = BigInteger.Zero;
        var high = BigInteger.One << ((bitLength + degree - 1) / degree + 1);
        while (low + 1 < high)
        {
            var middle = (low + high) >> 1;
            var power = BigInteger.Pow(middle, degree);
            if (power <= value) low = middle;
            else high = middle;
        }

        return low;
    }

    public static ExactRational operator +(ExactRational left, ExactRational right)
    {
        return new ExactRational(left.Numerator * right.Denominator + right.Numerator * left.Denominator,
            left.Denominator * right.Denominator);
    }

    public static ExactRational operator -(ExactRational left, ExactRational right)
    {
        return new ExactRational(left.Numerator * right.Denominator - right.Numerator * left.Denominator,
            left.Denominator * right.Denominator);
    }

    public static ExactRational operator *(ExactRational left, ExactRational right)
    {
        var a = BigInteger.GreatestCommonDivisor(BigInteger.Abs(left.Numerator), right.Denominator);
        var b = BigInteger.GreatestCommonDivisor(BigInteger.Abs(right.Numerator), left.Denominator);
        return new ExactRational(left.Numerator / a * (right.Numerator / b),
            left.Denominator / b * (right.Denominator / a));
    }

    public static ExactRational operator /(ExactRational left, ExactRational right)
    {
        if (right.IsZero) throw new DivideByZeroException();
        return left * new ExactRational(right.Denominator, right.Numerator);
    }

    public static ExactRational operator -(ExactRational value)
    {
        return new ExactRational(BigInteger.Negate(value.Numerator), value.Denominator);
    }

    public static bool operator ==(ExactRational left, ExactRational right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(ExactRational left, ExactRational right)
    {
        return !left.Equals(right);
    }

    public static bool operator <(ExactRational left, ExactRational right)
    {
        return left.CompareTo(right) < 0;
    }

    public static bool operator >(ExactRational left, ExactRational right)
    {
        return left.CompareTo(right) > 0;
    }

    public static bool operator <=(ExactRational left, ExactRational right)
    {
        return left.CompareTo(right) <= 0;
    }

    public static bool operator >=(ExactRational left, ExactRational right)
    {
        return left.CompareTo(right) >= 0;
    }

    public int CompareTo(ExactRational other)
    {
        return (Numerator * other.Denominator).CompareTo(other.Numerator * Denominator);
    }

    public bool Equals(ExactRational other)
    {
        return Numerator.Equals(other.Numerator) && Denominator.Equals(other.Denominator);
    }

    public override bool Equals(object? obj)
    {
        return obj is ExactRational other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Numerator, Denominator);
    }

    public override string ToString()
    {
        return Denominator.IsOne
            ? Numerator.ToString(CultureInfo.InvariantCulture)
            : $"{Numerator.ToString(CultureInfo.InvariantCulture)}/{Denominator.ToString(CultureInfo.InvariantCulture)}";
    }
}