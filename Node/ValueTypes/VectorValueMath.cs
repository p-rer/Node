namespace Node.ValueTypes;

/// <summary>
///     VectorValue に対する次元固定・次元汎用の基本演算。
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
        ArgumentNullException.ThrowIfNull(components);
        ArgumentNullException.ThrowIfNull(basis);
        var names = basis.ComponentNames.Take(components.Length).ToList();
        while (names.Count < components.Length)
        {
            var index = names.Count;
            var name = index switch
            {
                0 => "X",
                1 => "Y",
                2 => "Z",
                3 => "W",
                _ => $"C{index + 1}"
            };
            var suffix = 1;
            while (names.Contains(name, StringComparer.Ordinal))
                name = $"C{index + 1}_{suffix++}";
            names.Add(name);
        }

        var context = basis.Context.ComponentCount == components.Length
            ? basis.Context
            : basis.Context.WithComponentCount(null);
        return new VectorValue(components, names.ToArray(), context);
    }

    public static VectorValue Resize(VectorValue value, int componentCount, double fillValue)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (componentCount < 1)
            throw new ArgumentOutOfRangeException(nameof(componentCount));

        var components = Enumerable.Repeat(fillValue, componentCount).ToArray();
        var names = new string[componentCount];
        var sourceComponents = value.Components;
        var sourceNames = value.ComponentNames;
        var copyCount = Math.Min(value.Count, componentCount);
        Array.Copy(sourceComponents, components, copyCount);
        Array.Copy(sourceNames, names, copyCount);

        for (var i = copyCount; i < componentCount; i++)
        {
            var name = i switch
            {
                0 => "X",
                1 => "Y",
                2 => "Z",
                3 => "W",
                _ => $"C{i + 1}"
            };
            var suffix = 1;
            var candidate = name;
            while (names.Take(i).Contains(candidate, StringComparer.Ordinal))
                candidate = $"{name}_{suffix++}";
            names[i] = candidate;
        }

        return new VectorValue(components, names, value.Context.WithComponentCount(null));
    }

    public static VectorValue Add(VectorValue a, VectorValue b)
    {
        return Zip(a, b, (x, y) => x + y);
    }

    public static VectorValue Subtract(VectorValue a, VectorValue b)
    {
        return Zip(a, b, (x, y) => x - y);
    }

    public static VectorValue Multiply(VectorValue a, VectorValue b)
    {
        return Zip(a, b, (x, y) => x * y);
    }

    public static VectorValue Divide(VectorValue a, VectorValue b)
    {
        return Zip(a, b, SafeDivide);
    }

    public static VectorValue Min(VectorValue a, VectorValue b)
    {
        return Zip(a, b, Math.Min);
    }

    public static VectorValue Max(VectorValue a, VectorValue b)
    {
        return Zip(a, b, Math.Max);
    }

    public static VectorValue Modulo(VectorValue a, VectorValue b)
    {
        return Zip(a, b, SafeModulo);
    }

    public static VectorValue Snap(VectorValue a, VectorValue b)
    {
        return Zip(a, b, SafeSnap);
    }

    public static VectorValue Scale(VectorValue value, double scale)
    {
        return Map(value, component => component * scale);
    }

    public static VectorValue Floor(VectorValue value)
    {
        return Map(value, Math.Floor);
    }

    public static VectorValue Ceiling(VectorValue value)
    {
        return Map(value, Math.Ceiling);
    }

    public static VectorValue Fraction(VectorValue value)
    {
        return Map(value, component => component - Math.Floor(component));
    }

    public static VectorValue Abs(VectorValue value)
    {
        return Map(value, Math.Abs);
    }

    public static double Dot(VectorValue a, VectorValue b)
    {
        EnsureCompatible(a, b);
        var result = 0d;
        for (var i = 0; i < Math.Max(a.Count, b.Count); i++)
            result += GetComponent(a, i) * GetComponent(b, i);
        return result;
    }

    public static double LengthSquared(VectorValue value)
    {
        return Dot(value, value);
    }

    public static double Length(VectorValue value)
    {
        return Math.Sqrt(LengthSquared(value));
    }

    public static double DistanceSquared(VectorValue a, VectorValue b)
    {
        return LengthSquared(Subtract(a, b));
    }

    public static double Distance(VectorValue a, VectorValue b)
    {
        return Math.Sqrt(DistanceSquared(a, b));
    }

    public static VectorValue Normalize(VectorValue value)
    {
        var length = Length(value);
        return length > 1e-6 ? Scale(value, 1d / length) : ZeroLike(value);
    }

    public static VectorValue Reflect(VectorValue value, VectorValue normal)
    {
        var (alignedValue, alignedNormal) = Align(value, normal);
        var lengthSquared = LengthSquared(alignedNormal);
        if (lengthSquared < 1e-8)
            return alignedValue;
        var scale = 2d * Dot(alignedValue, alignedNormal) / lengthSquared;
        return Subtract(alignedValue, Scale(alignedNormal, scale));
    }

    public static VectorValue Project(VectorValue value, VectorValue onto)
    {
        var (alignedValue, alignedOnto) = Align(value, onto);
        var lengthSquared = LengthSquared(alignedOnto);
        return lengthSquared < 1e-8
            ? ZeroLike(alignedValue)
            : Scale(alignedOnto, Dot(alignedValue, alignedOnto) / lengthSquared);
    }

    public static VectorValue Cross(VectorValue a, VectorValue b)
    {
        var (left, right) = Align(a, b, 3);
        if (left.Count != 3)
            throw new ArgumentException("The cross product requires three-component vectors.");
        return Create([
            left[1] * right[2] - left[2] * right[1],
            left[2] * right[0] - left[0] * right[2],
            left[0] * right[1] - left[1] * right[0]
        ], left);
    }

    public static double Cross2D(VectorValue a, VectorValue b)
    {
        var (left, right) = Align(a, b, 2);
        return left[0] * right[1] - left[1] * right[0];
    }

    public static VectorValue Lerp(VectorValue a, VectorValue b, double amount)
    {
        return Zip(a, b, (x, y) => x + (y - x) * amount);
    }

    public static VectorValue Rotate2D(VectorValue value, VectorValue center, double degrees)
    {
        var (alignedValue, alignedCenter) = Align(value, center, 2);
        var components = alignedValue.Components;
        var radians = degrees * (Math.PI / 180d);
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        var x = components[0] - alignedCenter[0];
        var y = components[1] - alignedCenter[1];
        components[0] = x * cosine - y * sine + alignedCenter[0];
        components[1] = x * sine + y * cosine + alignedCenter[1];
        return Create(components, alignedValue);
    }

    public static VectorValue Rotate3D(VectorValue value, VectorValue axis, double degrees)
    {
        var (alignedValue, alignedAxis) = Align(value, axis, 3);
        var axisLength = Math.Sqrt(
            alignedAxis[0] * alignedAxis[0] +
            alignedAxis[1] * alignedAxis[1] +
            alignedAxis[2] * alignedAxis[2]);
        var axisComponents = alignedAxis.Components;
        if (axisLength * axisLength < 1e-8)
        {
            axisComponents[0] = 0d;
            axisComponents[1] = 0d;
            axisComponents[2] = 1d;
        }
        else
        {
            axisComponents[0] /= axisLength;
            axisComponents[1] /= axisLength;
            axisComponents[2] /= axisLength;
        }

        alignedAxis = Create(axisComponents, alignedAxis);

        var radians = degrees * (Math.PI / 180d);
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        var dot = alignedAxis[0] * alignedValue[0] +
                  alignedAxis[1] * alignedValue[1] +
                  alignedAxis[2] * alignedValue[2];
        var crossX = alignedAxis[1] * alignedValue[2] - alignedAxis[2] * alignedValue[1];
        var crossY = alignedAxis[2] * alignedValue[0] - alignedAxis[0] * alignedValue[2];
        var crossZ = alignedAxis[0] * alignedValue[1] - alignedAxis[1] * alignedValue[0];
        var oneMinusCosine = 1d - cosine;
        var components = alignedValue.Components;
        components[0] = alignedValue[0] * cosine + crossX * sine + alignedAxis[0] * dot * oneMinusCosine;
        components[1] = alignedValue[1] * cosine + crossY * sine + alignedAxis[1] * dot * oneMinusCosine;
        components[2] = alignedValue[2] * cosine + crossZ * sine + alignedAxis[2] * dot * oneMinusCosine;
        return Create(components, alignedValue);
    }

    public static VectorValue Clamp2D(VectorValue value, double minX, double minY, double maxX, double maxY)
    {
        value = Resize(value, Math.Max(2, value.Count), 0d);
        var components = value.Components;
        components[0] = Math.Clamp(components[0], minX, maxX);
        components[1] = Math.Clamp(components[1], minY, maxY);
        return Create(components, value);
    }

    private static VectorValue Zip(VectorValue a, VectorValue b, Func<double, double, double> operation)
    {
        var (left, right) = Align(a, b);
        var components = new double[left.Count];
        for (var i = 0; i < components.Length; i++)
            components[i] = operation(left[i], right[i]);
        return Create(components, left);
    }

    private static (VectorValue left, VectorValue right) Align(VectorValue a, VectorValue b, int minimumCount = 0)
    {
        EnsureCompatible(a, b);
        var count = Math.Max(Math.Max(a.Count, b.Count), minimumCount);
        var basis = a.Count >= b.Count ? a : b;
        var names = Resize(basis, count, 0d).ComponentNames;
        var context = basis.Context.WithComponentCount(null);
        return (new VectorValue(Resize(a, count, 0d).Components, names, context),
            new VectorValue(Resize(b, count, 0d).Components, names, context));
    }

    private static double GetComponent(VectorValue value, int index)
    {
        return index < value.Count ? value[index] : 0d;
    }

    private static VectorValue Map(VectorValue value, Func<double, double> operation)
    {
        ArgumentNullException.ThrowIfNull(value);
        var components = new double[value.Count];
        for (var i = 0; i < components.Length; i++)
            components[i] = operation(value[i]);
        return Create(components, value);
    }

    private static VectorValue ZeroLike(VectorValue value)
    {
        return Create(new double[value.Count], value);
    }

    private static double SafeDivide(double a, double b)
    {
        return Math.Abs(b) < 1e-6 ? 0d : a / b;
    }

    private static double SafeModulo(double a, double b)
    {
        return Math.Abs(b) < 1e-6 ? 0d : a % b;
    }

    private static double SafeSnap(double a, double b)
    {
        return Math.Abs(b) < 1e-6 ? a : Math.Floor(a / b) * b;
    }

    private static void EnsureCompatible(VectorValue a, VectorValue b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (!VectorContextCompatibility.HaveSameMeaning(a.Context, b.Context))
            throw new ArgumentException("Vector semantic contexts must match.");
    }
}