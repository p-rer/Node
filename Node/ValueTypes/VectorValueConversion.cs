using System.Numerics;
using Node.Graph.Port;

namespace Node.ValueTypes;

/// <summary>
///     VectorValue と既存の System.Numerics ベクトル型の接続可否・値変換を一元管理する。
///     接続時の判定と実行時変換は、同じ互換性規則を使用する。
/// </summary>
public static class VectorValueConversion
{
    public static bool IsVectorType(Type type)
    {
        return type == typeof(VectorValue) || type == typeof(Vector2) || type == typeof(Vector3);
    }

    public static PortCompatibility Evaluate(
        Type sourceType,
        Type targetType,
        VectorContext? sourceContext = null,
        VectorContext? targetContext = null)
    {
        if (!IsVectorType(sourceType) || !IsVectorType(targetType))
            return PortCompatibility.Incompatible;

        if (!VectorContextCompatibility.ArePortContextsCompatible(
                sourceType, targetType, sourceContext, targetContext))
            return PortCompatibility.Incompatible;

        return EvaluateRepresentation(sourceType, targetType, sourceContext, targetContext);
    }

    /// <summary>
    ///     Checks only whether the two value representations can be converted without
    ///     violating their declared component dimensions or fixed-type requirements.
    ///     Semantic meaning is checked independently by VectorContextCompatibility.
    /// </summary>
    private static PortCompatibility EvaluateRepresentation(
        Type sourceType, Type targetType, VectorContext? sourceContext, VectorContext? targetContext)
    {
        var source = GetEffectiveContext(sourceContext);
        var target = GetEffectiveContext(targetContext);
        var sourceCount = GetComponentCount(sourceType, source);
        var targetCount = GetComponentCount(targetType, target);

        if (sourceCount is -1 || targetCount is -1)
            return PortCompatibility.Incompatible;
        if (sourceCount.HasValue && targetCount.HasValue && sourceCount != targetCount)
            return PortCompatibility.Incompatible;

        // A dynamic-dimensional source cannot connect to a fixed-dimensional target
        // unless the source port declares its dimension.
        if (sourceType == typeof(VectorValue) && targetType != typeof(VectorValue) &&
            !sourceCount.HasValue)
            return PortCompatibility.Incompatible;

        // VectorValue uses double components; legacy vector types use float.
        if (sourceType == typeof(VectorValue) && targetType != typeof(VectorValue))
            return PortCompatibility.ValueMayChange;

        return PortCompatibility.Compatible;
    }

    public static object? ConvertConnectedValue(
        object? value,
        Type sourceType,
        VectorContext? sourceContext,
        Type targetType,
        VectorContext? targetContext)
    {
        if (value is null) return null;
        if (!IsVectorType(sourceType) && !IsVectorType(targetType))
            return value;
        if (IsVectorType(sourceType) && value.GetType() != sourceType)
            throw new InvalidOperationException(
                $"The output value is not an instance of its declared vector type ({sourceType}).");

        var compatibility = Evaluate(sourceType, targetType, sourceContext, targetContext);
        if (compatibility == PortCompatibility.Incompatible)
            throw new InvalidOperationException(
                $"Vector contexts or dimensions are incompatible: {sourceType} -> {targetType}.");

        var source = value is VectorValue vectorValue
            ? vectorValue.Context
            : GetEffectiveContext(sourceContext);
        var target = targetContext ?? source;

        // 既存の Vector2 / Vector3 同士は変換不要。従来ノードの評価ごとの割り当てを避ける。
        if (sourceType == targetType && value.GetType() == sourceType && sourceType != typeof(VectorValue))
            return value;

        if (value is VectorValue actualVector)
        {
            if (sourceContext is not null && !actualVector.Context.HasSameMeaning(sourceContext))
                throw new InvalidOperationException("The vector value does not match its output port context.");
            if (sourceContext?.ComponentCount is int sourceCount && actualVector.Count != sourceCount)
                throw new InvalidOperationException("The vector value does not match its output port dimension.");
            if (!actualVector.Context.HasSameMeaning(target))
                throw new InvalidOperationException("The vector value does not match its input port context.");
        }
        else if (!source.HasSameMeaning(target))
        {
            throw new InvalidOperationException("Vector contexts are incompatible.");
        }

        double[] components;
        string[] names;

        if (value is VectorValue vector)
        {
            if (!vector.Context.HasSameMeaning(source))
                throw new InvalidOperationException("The vector value does not match its output port context.");
            if (source.ComponentCount is int expectedCount && vector.Count != expectedCount)
                throw new InvalidOperationException("The vector value does not match its output port dimension.");

            var vectorTargetCount = GetComponentCount(targetType, target);
            if (vectorTargetCount is -1 ||
                (vectorTargetCount is int requiredVectorCount && vector.Count != requiredVectorCount))
                throw new InvalidOperationException("The vector value does not match its input port dimension.");

            if (targetType == typeof(VectorValue))
                return vector;

            components = vector.CopyComponents();
            names = vector.CopyComponentNames();
        }
        else if (sourceType == typeof(Vector2) && value is Vector2 vector2)
        {
            components = [vector2.X, vector2.Y];
            names = ["X", "Y"];
        }
        else if (sourceType == typeof(Vector3) && value is Vector3 vector3)
        {
            components = [vector3.X, vector3.Y, vector3.Z];
            names = ["X", "Y", "Z"];
        }
        else
        {
            throw new InvalidOperationException(
                $"The output value is not an instance of its declared vector type ({sourceType}).");
        }

        var expectedTargetCount = GetComponentCount(targetType, target);
        if (expectedTargetCount is -1 ||
            (expectedTargetCount is int targetCount && components.Length != targetCount))
            throw new InvalidOperationException("The vector value does not match its input port dimension.");

        if (targetType == typeof(VectorValue))
        {
            if (value is VectorValue existing)
                return existing;

            return new VectorValue(components, names, targetContext ?? source);
        }

        if (targetType == typeof(Vector2))
        {
            if (components.Length != 2)
                throw new InvalidOperationException("Vector2 requires exactly two components.");
            return new Vector2((float)components[0], (float)components[1]);
        }

        if (targetType == typeof(Vector3))
        {
            if (components.Length != 3)
                throw new InvalidOperationException("Vector3 requires exactly three components.");
            return new Vector3((float)components[0], (float)components[1], (float)components[2]);
        }

        throw new InvalidOperationException($"Unsupported vector target type: {targetType}.");
    }

    public static object? ConvertLocalValue(
        object? value,
        Type targetType,
        VectorContext? targetContext)
    {
        if (value is null) return null;
        var sourceType = value.GetType();
        if (!IsVectorType(sourceType) && !IsVectorType(targetType))
            return value;
        if (!IsVectorType(sourceType) || !IsVectorType(targetType))
            throw new InvalidOperationException($"Cannot assign {sourceType} to vector port {targetType}.");

        var sourceContext = value is VectorValue vector
            ? !vector.Context.ComponentCount.HasValue &&
              (targetType != typeof(VectorValue) || targetContext?.ComponentCount.HasValue == true)
                ? vector.Context.WithComponentCount(vector.Count)
                : vector.Context
            : targetContext;
        return ConvertConnectedValue(value, sourceType, sourceContext, targetType, targetContext);
    }

    private static VectorContext GetEffectiveContext(VectorContext? declaredContext)
    {
        return declaredContext ?? VectorContext.Generic;
    }

    private static int? GetComponentCount(Type vectorType, VectorContext context)
    {
        var fixedCount = vectorType == typeof(Vector2) ? 2 :
            vectorType == typeof(Vector3) ? 3 : (int?)null;

        if (fixedCount.HasValue && context.ComponentCount.HasValue &&
            context.ComponentCount != fixedCount)
            return -1;

        return fixedCount ?? context.ComponentCount;
    }
}