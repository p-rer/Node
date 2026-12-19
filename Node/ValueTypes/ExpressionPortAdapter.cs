using System.Globalization;
using System.Numerics;
using Node.Graph.Port;

namespace Node.ValueTypes;

public sealed class ExpressionPortAdapter : IPortValueAdapter
{
    private static readonly HashSet<Type> NumericTypes =
    [
        typeof(byte), typeof(sbyte), typeof(short), typeof(ushort), typeof(int), typeof(uint),
        typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal)
    ];

    public void ValidatePort(Type valueType, PortContext context)
    {
        if (valueType != typeof(Expression))
            throw new ArgumentException($"Expression ports cannot use {valueType}.");
    }

    public PortCompatibility Evaluate(Type sourceType, Type targetType,
        PortContext? sourceContext, PortContext? targetContext)
    {
        var sourceSupported = sourceType == typeof(Expression) || NumericTypes.Contains(sourceType);
        var targetSupported = targetType == typeof(Expression) || NumericTypes.Contains(targetType);
        if (!sourceSupported || !targetSupported) return PortCompatibility.Incompatible;
        if (sourceType == targetType) return PortCompatibility.Compatible;
        if (sourceType == typeof(Expression)) return PortCompatibility.ValueMayChange;
        if (targetType == typeof(Expression)) return PortCompatibility.Compatible;
        return PortCompatibility.Compatible;
    }

    public object? ConvertConnectedValue(object? value, Type sourceType, PortContext? sourceContext,
        Type targetType, PortContext? targetContext)
    {
        return ConvertValue(value, targetType);
    }

    public object? ConvertLocalValue(object? value, Type targetType, PortContext? targetContext)
    {
        return ConvertValue(value, targetType);
    }

    private static object? ConvertValue(object? value, Type targetType)
    {
        if (value is null) return null;
        if (targetType == typeof(Expression))
            return value switch
            {
                Expression expression => expression,
                byte byteValue => Expression.Rational((BigInteger)byteValue),
                sbyte signedByteValue => Expression.Rational((BigInteger)signedByteValue),
                short shortValue => Expression.Rational((BigInteger)shortValue),
                ushort unsignedShortValue => Expression.Rational((BigInteger)unsignedShortValue),
                int intValue => Expression.Rational((BigInteger)intValue),
                uint unsignedIntValue => Expression.Rational((BigInteger)unsignedIntValue),
                long longValue => Expression.Rational((BigInteger)longValue),
                ulong unsignedLongValue => Expression.Rational(new BigInteger(unsignedLongValue)),
                decimal decimalValue => Expression.Rational(decimalValue),
                float floatValue => Expression.Constant(floatValue),
                double doubleValue => Expression.Constant(doubleValue),
                _ => Expression.Constant(Convert.ToDouble(value, CultureInfo.InvariantCulture))
            };
        if (value is Expression symbolic)
            return ConvertEvaluated(symbolic.Evaluate(), targetType);
        return Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
    }

    private static object ConvertEvaluated(double value, Type targetType)
    {
        if (targetType == typeof(double)) return value;
        if (targetType == typeof(float)) return (float)value;
        if (targetType == typeof(decimal)) return (decimal)value;
        if (targetType == typeof(int)) return (int)value;
        if (targetType == typeof(uint)) return (uint)value;
        if (targetType == typeof(long)) return (long)value;
        if (targetType == typeof(ulong)) return (ulong)value;
        if (targetType == typeof(short)) return (short)value;
        if (targetType == typeof(ushort)) return (ushort)value;
        if (targetType == typeof(byte)) return (byte)value;
        if (targetType == typeof(sbyte)) return (sbyte)value;
        throw new InvalidCastException($"Cannot convert an expression to {targetType}.");
    }
}