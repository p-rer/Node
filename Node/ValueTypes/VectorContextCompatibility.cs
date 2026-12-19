namespace Node.ValueTypes;

/// <summary>
///     Owns semantic compatibility rules independently from numeric representation conversion.
/// </summary>
public static class VectorContextCompatibility
{
    /// <summary>
    ///     Checks whether port declarations permit two vector values to be connected.
    ///     An unannotated VectorValue port accepts the context carried by the value itself;
    ///     a typed legacy vector has generic meaning unless its port declares another context.
    /// </summary>
    public static bool ArePortContextsCompatible(
        Type sourceType, Type targetType, VectorContext? sourceContext, VectorContext? targetContext)
    {
        var sourceMeaning = sourceContext ??
                            (sourceType == typeof(VectorValue) ? null : VectorContext.Generic);
        var targetMeaning = targetContext ??
                            (targetType == typeof(VectorValue) ? null : VectorContext.Generic);

        if (sourceMeaning is not null && targetMeaning is not null &&
            !sourceMeaning.HasSameMeaning(targetMeaning))
            return false;

        // A VectorValue output with no declared port meaning cannot promise that it
        // satisfies a target port that explicitly requires a particular meaning.
        if (sourceType == typeof(VectorValue) && sourceContext is null && targetContext is not null)
            return false;

        return true;
    }

    public static bool HaveSameMeaning(VectorContext? left, VectorContext? right)
    {
        return left is not null && left.HasSameMeaning(right);
    }
}