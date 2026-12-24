using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Node.Utility;

var passed = 0;
void Check(string name, Action test)
{
    test();
    Console.WriteLine($"PASS {name}");
    passed++;
}
void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new Exception($"Expected {expected}; actual {actual}");
}

Check("binary32 0.1 is formatted as its exact decimal value", () =>
{
    Equal("0.100000001490116119384765625", ExactFloatMath.FormatFixed(0.1f, 27));
    Equal("-0.100000001490116119384765625", ExactFloatMath.FormatFixed(-0.1f, 27));
});
Check("binary32 maximum integer is formatted beyond 20 digits", () =>
{
    Equal("340282346638528859811704183484516925440", ExactFloatMath.FormatFixed(float.MaxValue, 0));
});
Check("binary32 subnormal retains all exact decimal digits", () =>
{
    Equal("0." + new string('0', 44) + "140129846432481707092372958328991613128026194187651577175706828388979108268586060148663818836212158203125",
        ExactFloatMath.FormatFixed(float.Epsilon, 149));
});
Check("exact formatter applies midpoint rounding modes", () =>
{
    Equal("1.2", ExactFloatMath.FormatFixed(1.25f, 1, MidpointRounding.ToEven));
    Equal("1.3", ExactFloatMath.FormatFixed(1.25f, 1, MidpointRounding.AwayFromZero));
    Equal("-1.3", ExactFloatMath.FormatFixed(-1.25f, 1, MidpointRounding.ToNegativeInfinity));
    Equal("1.2", ExactFloatMath.FormatFixed(1.25f, 1, MidpointRounding.ToNegativeInfinity));
});
Check("exact formatter preserves negative zero and special values", () =>
{
    var negativeZero = BitConverter.Int32BitsToSingle(unchecked((int)0x80000000));
    Equal("-0.00", ExactFloatMath.FormatFixed(negativeZero, 2));
    Equal("NaN", ExactFloatMath.FormatFixed(float.NaN, 2));
    Equal("Infinity", ExactFloatMath.FormatFixed(float.PositiveInfinity, 2));
    Equal("-Infinity", ExactFloatMath.FormatFixed(float.NegativeInfinity, 2));
});
Check("exact comparison avoids rounding in right plus tolerance", () =>
{
    var right = 1f;
    var tolerance = 1e-7f;
    var left = MathF.BitIncrement(right);
    Equal(left, right + tolerance);
    Equal(true, ExactFloatMath.IsGreaterBeyondTolerance(left, right, tolerance));
});
Check("exact comparison handles negative values and tolerance boundaries", () =>
{
    Equal(true, ExactFloatMath.IsGreaterBeyondTolerance(-1f, -1.0000002f, 1e-7f));
    Equal(true, ExactFloatMath.IsEqualWithinTolerance(0.1f, 0.1f, 0f));
    Equal(false, ExactFloatMath.IsNotEqualBeyondTolerance(0.1f, 0.1f, 0f));
    Equal(true, ExactFloatMath.IsLessBeyondTolerance(-1.0000002f, -1f, 1e-7f));
    Equal(true, ExactFloatMath.IsLessOrEqualWithinTolerance(1f, 1f, 0f));
    Equal(true, ExactFloatMath.IsGreaterOrEqualWithinTolerance(1f, 1f, 0f));
    var next = MathF.BitIncrement(1f);
    Equal(true, 1f >= next - 1e-7f);
    Equal(false, ExactFloatMath.IsGreaterOrEqualWithinTolerance(1f, next, 1e-7f));
});
Check("exact comparison preserves NaN and infinity behavior", () =>
{
    Equal(false, ExactFloatMath.IsEqualWithinTolerance(float.NaN, 1f, 0.1f));
    Equal(false, ExactFloatMath.IsNotEqualBeyondTolerance(float.NaN, 1f, 0.1f));
    Equal(false, ExactFloatMath.IsEqualWithinTolerance(float.PositiveInfinity, float.PositiveInfinity, 0.1f));
    Equal(true, ExactFloatMath.IsGreaterBeyondTolerance(float.PositiveInfinity, 1f, 0.1f));
});
Check("exact formatter rejects precision above the explicit resource limit", () =>
{
    var threw = false;
    try { ExactFloatMath.FormatFixed(1f, ExactFloatMath.MaximumFormattingDigits + 1); }
    catch (ArgumentOutOfRangeException) { threw = true; }
    Equal(true, threw);
});

Check("pi is rounded from a certified interval at several precisions", () =>
{
    Equal("3", HighPrecisionConstants.FormatPi(0));
    Equal("3.1415926536", HighPrecisionConstants.FormatPi(10));
    Equal("3.14159265358979323846264338327950288419716939937511", HighPrecisionConstants.FormatPi(50));
});
Check("e is rounded from a certified interval at several precisions", () =>
{
    Equal("3", HighPrecisionConstants.FormatE(0));
    Equal("2.7182818285", HighPrecisionConstants.FormatE(10));
    Equal("2.71828182845904523536028747135266249775724709369996", HighPrecisionConstants.FormatE(50));
});
Check("constant formatting validates precision and rounding", () =>
{
    Equal("3", HighPrecisionConstants.FormatPi(0, MidpointRounding.AwayFromZero));
    Equal("4", HighPrecisionConstants.FormatPi(0, MidpointRounding.ToPositiveInfinity));
    Equal("3", HighPrecisionConstants.FormatPi(0, MidpointRounding.ToNegativeInfinity));
    var threw = false;
    try { HighPrecisionConstants.FormatE(HighPrecisionConstants.MaximumDigits + 1); }
    catch (ArgumentOutOfRangeException) { threw = true; }
    Equal(true, threw);
});

Check("high precision pi is used through the final float angle conversion", () =>
{
    Equal(MathF.PI, HighPrecisionConstants.DegreesToRadians(180f));
    Equal(180f, HighPrecisionConstants.RadiansToDegrees(MathF.PI));
    Equal(0f, HighPrecisionConstants.DegreesToRadians(0f));
});

Check("all production C# files parse with the configured language version", () =>
{
    var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
    foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "Node"), "*.cs", SearchOption.AllDirectories))
    {
        var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(LanguageVersion.Preview), file);
        var errors = tree.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        if (errors.Length != 0)
            throw new Exception(string.Join(Environment.NewLine, errors.Select(error => error.ToString())));
    }
});
Console.WriteLine($"{passed} exact numeric regression checks passed.");
