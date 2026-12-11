namespace Node.ValueTypes;

/// <summary>
/// VectorValue に対する次元固定・次元汎用の基本演算。
/// </summary>
public static class VectorValueMath
{
    public static VectorValue Zero(int componentCount)
    {
        if (componentCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(componentCount));
        return new VectorValue(new double[componentCount],
            context: VectorContext.Generic.WithComponentCount(componentCount));
    }

    public static VectorValue Create(double[] components, VectorValue basis)
    {
        ArgumentNullException.ThrowIfNull(basis);
        return new VectorValue(components, basis.ComponentNames, basis.Context);
    }

    public static VectorValue Add(VectorValue a, VectorValue b) => Zip(a, b, (x, y) => x + y);
    public static VectorValue Subtract(VectorValue a, VectorValue b) => Zip(a, b, (x, y) => x - y);
    public static VectorValue Multiply(VectorValue a, VectorValue b) => Zip(a, b, (x, y) => x * y);
    public static VectorValue Divide(VectorValue a, VectorValue b) => Zip(a, b, SafeDivide);
    public static VectorValue Min(VectorValue a, VectorValue b) => Zip(a, b, Math.Min);
    public static VectorValue Max(VectorValue a, VectorValue b) => Zip(a, b, Math.Max);
    public static VectorValue Modulo(VectorValue a, VectorValue b) => Zip(a, b, SafeModulo);
    public static VectorValue Snap(VectorValue a, VectorValue b) => Zip(a, b, SafeSnap);

    public static VectorValue Scale(VectorValue value, double scale) =>
        Map(value, component => component * scale);

    public static VectorValue Floor(VectorValue value) => Map(value, Math.Floor);
    public static VectorValue Ceiling(VectorValue value) => Map(value, Math.Ceiling);
    public static VectorValue Fraction(VectorValue value) => Map(value, component => component - Math.Floor(component));
    public static VectorValue Abs(VectorValue value) => Map(value, Math.Abs);

    public static double Dot(VectorValue a, VectorValue b)
    {
        EnsureCompatible(a, b);
        var result = 0d;
        for (var i = 0; i < a.Count; i++)
            result += a[i] * b[i];
        return result;
    }

    public static double LengthSquared(VectorValue value) => Dot(value, value);
    public static double Length(VectorValue value) => Math.Sqrt(LengthSquared(value));

    public static double DistanceSquared(VectorValue a, VectorValue b) =>
        LengthSquared(Subtract(a, b));

    public static double Distance(VectorValue a, VectorValue b) =>
        Math.Sqrt(DistanceSquared(a, b));

    public static VectorValue Normalize(VectorValue value)
    {
        var length = Length(value);
        return length > 1e-6 ? Scale(value, 1d / length) : ZeroLike(value);
    }

    public static VectorValue Reflect(VectorValue value, VectorValue normal)
    {
        EnsureCompatible(value, normal);
        var lengthSquared = LengthSquared(normal);
        if (lengthSquared < 1e-8)
            return value;
        var scale = 2d * Dot(value, normal) / lengthSquared;
        return Subtract(value, Scale(normal, scale));
    }

    public static VectorValue Project(VectorValue value, VectorValue onto)
    {
        EnsureCompatible(value, onto);
        var lengthSquared = LengthSquared(onto);
        return lengthSquared < 1e-8
            ? ZeroLike(value)
            : Scale(onto, Dot(value, onto) / lengthSquared);
    }

    public static VectorValue Cross(VectorValue a, VectorValue b)
    {
        EnsureCompatible(a, b);
        if (a.Count != 3)
            throw new ArgumentException("The cross product requires three-component vectors.");
        return Create([
            a[1] * b[2] - a[2] * b[1],
            a[2] * b[0] - a[0] * b[2],
            a[0] * b[1] - a[1] * b[0]
        ], a);
    }

    public static VectorValue Lerp(VectorValue a, VectorValue b, double amount) =>
        Zip(a, b, (x, y) => x + (y - x) * amount);

    public static VectorValue Rotate2D(VectorValue value, VectorValue center, double degrees)
    {
        EnsureDimension(value, 2);
        EnsureCompatible(value, center);
        var radians = degrees * (Math.PI / 180d);
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        var x = value[0] - center[0];
        var y = value[1] - center[1];
        return Create([
            x * cosine - y * sine + center[0],
            x * sine + y * cosine + center[1]
        ], value);
    }

    public static VectorValue Rotate3D(VectorValue value, VectorValue axis, double degrees)
    {
        EnsureDimension(value, 3);
        EnsureCompatible(value, axis);
        var axisLength = Length(axis);
        if (axisLength * axisLength < 1e-8)
            axis = Create([0d, 0d, 1d], value);
        else
            axis = Scale(axis, 1d / axisLength);

        var radians = degrees * (Math.PI / 180d);
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        var dot = Dot(axis, value);
        var crossX = axis[1] * value[2] - axis[2] * value[1];
        var crossY = axis[2] * value[0] - axis[0] * value[2];
        var crossZ = axis[0] * value[1] - axis[1] * value[0];
        var oneMinusCosine = 1d - cosine;

        return Create([
            value[0] * cosine + crossX * sine + axis[0] * dot * oneMinusCosine,
            value[1] * cosine + crossY * sine + axis[1] * dot * oneMinusCosine,
            value[2] * cosine + crossZ * sine + axis[2] * dot * oneMinusCosine
        ], value);
    }

    public static VectorValue Clamp2D(VectorValue value, double minX, double minY, double maxX, double maxY)
    {
        EnsureDimension(value, 2);
        return Create([
            Math.Clamp(value[0], minX, maxX),
            Math.Clamp(value[1], minY, maxY)
        ], value);
    }

    private static VectorValue Zip(VectorValue a, VectorValue b, Func<double, double, double> operation)
    {
        EnsureCompatible(a, b);
        var components = new double[a.Count];
        for (var i = 0; i < components.Length; i++)
            components[i] = operation(a[i], b[i]);
        return Create(components, a);
    }

    private static VectorValue Map(VectorValue value, Func<double, double> operation)
    {
        ArgumentNullException.ThrowIfNull(value);
        var components = new double[value.Count];
        for (var i = 0; i < components.Length; i++)
            components[i] = operation(value[i]);
        return Create(components, value);
    }

    private static VectorValue ZeroLike(VectorValue value) =>
        Create(new double[value.Count], value);

    private static double SafeDivide(double a, double b) => Math.Abs(b) < 1e-6 ? 0d : a / b;
    private static double SafeModulo(double a, double b) => Math.Abs(b) < 1e-6 ? 0d : a % b;
    private static double SafeSnap(double a, double b) => Math.Abs(b) < 1e-6 ? a : Math.Floor(a / b) * b;

    private static void EnsureCompatible(VectorValue a, VectorValue b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (a.Count != b.Count || !VectorContextCompatibility.HaveSameMeaning(a.Context, b.Context))
            throw new ArgumentException("Vector dimensions and semantic contexts must match.");
    }

    private static void EnsureDimension(VectorValue value, int dimension)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Count != dimension)
            throw new ArgumentException($"This operation requires exactly {dimension} components.");
    }
}
