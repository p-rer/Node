using System.Globalization;
using System.Numerics;
using AngouriMath;
using AngouriMath.Core;
using AngouriMath.Core.Exceptions;
using PeterO.Numbers;

namespace Node.ValueTypes;

internal static class AngouriMathAdapter
{
    private static readonly HashSet<string> SupportedFunctions =
    [
        "Abs", "Sqrt", "Sin", "Cos", "Tan", "Asin", "Acos", "Atan", "Exp", "Log",
        "Floor", "Ceiling", "Round", "Min", "Max", "Cbrt"
    ];

    internal static bool TryDifferentiate(Expression expression, string variableIdentifier, out Expression result)
    {
        result = null!;
        if (ContainsUndefinedExactOperation(expression) || ContainsApproximateConstant(expression) ||
            ContainsAmbiguousSquareRoot(expression))
            return false;
        try
        {
            var variables = new Dictionary<string, Expression>(StringComparer.Ordinal);
            var input = ToEntity(expression, variables)
                .Replace(node => node.WithCodomain(Domain.Real));
            var variable = (Entity.Variable)MathS.Var(
                GetOrAddVariableName(Expression.Variable(variableIdentifier), variables)).WithCodomain(Domain.Real);
            var differentiated = input.Differentiate(variable).Simplify();
            return TryFromEntity(differentiated, variables, out result);
        }
        catch (Exception exception) when (exception is AngouriMathBaseException
                                              or ArgumentException
                                              or InvalidOperationException
                                              or FormatException
                                              or NotSupportedException
                                              or OverflowException)
        {
            result = null!;
            return false;
        }
    }

    internal static bool TryIntegrate(Expression expression, string variableIdentifier, out Expression result)
    {
        result = null!;
        if (ContainsUndefinedExactOperation(expression) || ContainsApproximateConstant(expression) ||
            ContainsAmbiguousSquareRoot(expression))
            return false;
        try
        {
            var variables = new Dictionary<string, Expression>(StringComparer.Ordinal);
            var input = ToEntity(expression, variables)
                .Replace(node => node.WithCodomain(Domain.Real));
            var variable = (Entity.Variable)MathS.Var(
                GetOrAddVariableName(Expression.Variable(variableIdentifier), variables)).WithCodomain(Domain.Real);
            // ExpressionCalculus represents one chosen primitive, so discard AngouriMath's arbitrary C.
            var integrated = input.Integrate(variable).Substitute("C", 0).InnerSimplified;
            return TryFromEntity(integrated, variables, out result);
        }
        catch (Exception exception) when (exception is AngouriMathBaseException
                                              or ArgumentException
                                              or InvalidOperationException
                                              or FormatException
                                              or NotSupportedException
                                              or OverflowException)
        {
            result = null!;
            return false;
        }
    }

    private static string GetOrAddVariableName(Expression expression, Dictionary<string, Expression> variables)
    {
        var existing = variables.FirstOrDefault(pair => pair.Value.Equals(expression)).Key;
        if (existing is not null)
            return existing;

        var key = "nodevar_" + variables.Count.ToString(CultureInfo.InvariantCulture);
        while (variables.ContainsKey(key))
            key = "nodevar_" + (variables.Count + 1).ToString(CultureInfo.InvariantCulture);
        variables.Add(key, expression);
        return key;
    }

    // Pattern-based simplification is reserved for the explicit Expression.Simplify() operation.
    internal static bool TrySimplify(Expression expression, out Expression result)
    {
        return TrySimplifyCore(expression, true, out result);
    }

    // The eager operator path only uses the inexpensive pass for pure exact-rational arithmetic trees.
    internal static bool TrySimplifyFast(Expression expression, out Expression result)
    {
        if (!IsExactRationalArithmeticTree(expression))
        {
            result = null!;
            return false;
        }

        return TrySimplifyCore(expression, false, out result);
    }

    private static bool TrySimplifyCore(Expression expression, bool aggressive, out Expression result)
    {
        result = null!;
        try
        {
            if (ContainsUndefinedExactOperation(expression) ||
                (aggressive && (ContainsApproximateConstant(expression) ||
                                ContainsAmbiguousSquareRoot(expression) ||
                                Expression.ContainsPotentialDomainRestriction(expression))))
                return false;

            var variables = new Dictionary<string, Expression>(StringComparer.Ordinal);
            // Constrain every node: WithCodomain on the root alone leaves child codomains unchanged.
            var input = ToEntity(expression, variables)
                .Replace(node => node.WithCodomain(Domain.Real));
            var simplified = aggressive ? input.Simplify() : input.InnerSimplified;
            if (simplified.Nodes.Any(node => node is Entity.Providedf))
                return false;
            if (!TryFromEntity(simplified, variables, out result))
                return false;
            if (result.Equals(expression))
            {
                result = null!;
                return false;
            }

            return true;
        }
        catch (Exception exception) when (exception is AngouriMathBaseException
                                              or ArgumentException
                                              or InvalidOperationException
                                              or FormatException
                                              or NotSupportedException
                                              or OverflowException)
        {
            return false;
        }
    }

    private static bool IsExactRationalArithmeticTree(Expression expression)
    {
        switch (expression.Kind)
        {
            case ExpressionKind.Constant:
                return expression.IsExactRational;
            case ExpressionKind.Add:
            case ExpressionKind.Subtract:
            case ExpressionKind.Multiply:
            case ExpressionKind.Divide:
                return IsExactRationalArithmeticTree(expression.Left!) &&
                       IsExactRationalArithmeticTree(expression.Right!);
            case ExpressionKind.Power:
                return IsExactRationalArithmeticTree(expression.Left!) &&
                       expression.Right!.IsExactRational &&
                       expression.Right!.ExactRationalValue is { } exponent &&
                       exponent.Denominator == BigInteger.One;
            case ExpressionKind.Negate:
                return IsExactRationalArithmeticTree(expression.Left!);
            default:
                return false;
        }
    }

    // AngouriMath's documented sqrt(x^2) rewrite returns x; for unrestricted real x the result must be |x|.
    // Let the plugin's sign-aware root normalizer handle these forms instead.
    private static bool ContainsAmbiguousSquareRoot(Expression expression)
    {
        if (expression.Kind == ExpressionKind.Function &&
            expression.FunctionName == "Sqrt" &&
            expression.Arguments is { Count: 1 } &&
            IsEvenIntegerPower(expression.Arguments[0]))
            return true;

        if (expression.Kind == ExpressionKind.Power &&
            expression.Right!.ExactRationalValue is { } exponent &&
            exponent.Denominator.IsEven &&
            IsEvenIntegerPower(expression.Left!))
            return true;

        if (expression.Left is not null && ContainsAmbiguousSquareRoot(expression.Left))
            return true;
        if (expression.Right is not null && ContainsAmbiguousSquareRoot(expression.Right))
            return true;
        return expression.Arguments?.Any(ContainsAmbiguousSquareRoot) == true;
    }

    private static bool IsEvenIntegerPower(Expression expression)
    {
        return expression.Kind == ExpressionKind.Power &&
               !expression.Left!.IsConstant &&
               expression.Right!.ExactRationalValue is { } exponent &&
               exponent.IsInteger &&
               exponent.Numerator % 2 == BigInteger.Zero;
    }

    private static bool ContainsApproximateConstant(Expression expression)
    {
        if (expression.Kind == ExpressionKind.Constant && !expression.IsExactRational)
            return true;
        if (expression.Left is not null && ContainsApproximateConstant(expression.Left))
            return true;
        if (expression.Right is not null && ContainsApproximateConstant(expression.Right))
            return true;
        return expression.Arguments?.Any(ContainsApproximateConstant) == true;
    }

    private static bool ContainsUndefinedExactOperation(Expression expression)
    {
        if (expression.Kind == ExpressionKind.Divide &&
            expression.Right!.ExactRationalValue is { IsZero: true })
            return true;
        if (expression.Kind == ExpressionKind.Power &&
            expression.Left!.ExactRationalValue is { IsZero: true } &&
            expression.Right!.ExactRationalValue is { } exponent &&
            exponent.Numerator.Sign < 0)
            return true;
        if (expression.Kind == ExpressionKind.Function)
        {
            if (expression.FunctionName == "Reciprocal" &&
                expression.Arguments is { Count: 1 } &&
                expression.Arguments[0].ExactRationalValue is { IsZero: true })
                return true;
            if (expression.FunctionName == "Modulo" &&
                expression.Arguments is { Count: 2 } &&
                expression.Arguments[1].ExactRationalValue is { IsZero: true })
                return true;
        }

        if (expression.Left is not null && ContainsUndefinedExactOperation(expression.Left))
            return true;
        if (expression.Right is not null && ContainsUndefinedExactOperation(expression.Right))
            return true;
        return expression.Arguments?.Any(ContainsUndefinedExactOperation) == true;
    }

    internal static EDecimal EvaluateDecimal(Expression expression, int precision)
    {
        ArgumentNullException.ThrowIfNull(expression);
        if (precision < 16) throw new ArgumentOutOfRangeException(nameof(precision));

        var context = new EContext(precision, ERounding.HalfEven, -200000, 200000, false);
        using var precisionScope = MathS.Settings.DecimalPrecisionContext.Set(context);
        using var downcastingScope = MathS.Settings.DowncastingEnabled.Set(false);
        var variables = new Dictionary<string, Expression>(StringComparer.Ordinal);
        var input = ToEntity(expression, variables, resolveAssignedVariables: true)
            .Replace(node => node.WithCodomain(Domain.Real));
        var evaluated = input.EvalNumerical();
        if (evaluated is not Entity.Number.Complex complex ||
            !complex.ImaginaryPart.EDecimal.IsZero)
            throw new ArithmeticException("The expression does not evaluate to a finite real number.");

        return complex.RealPart.EDecimal;
    }

    private static Entity ToEntity(Expression expression, Dictionary<string, Expression> variables,
        bool resolveAssignedVariables = false)
    {
        switch (expression.Kind)
        {
            case ExpressionKind.Constant:
                if (expression.ExactRationalValue is { } exact)
                    return MathS.Numbers.CreateRational(
                        EInteger.FromString(exact.Numerator.ToString(CultureInfo.InvariantCulture)),
                        EInteger.FromString(exact.Denominator.ToString(CultureInfo.InvariantCulture)));
                return resolveAssignedVariables
                    ? MathS.Numbers.Create(
                        EDecimal.FromDoubleBits(BitConverter.DoubleToInt64Bits(expression.ConstantValue)))
                    : MathS.Numbers.Create(expression.ConstantValue);
            case ExpressionKind.SymbolicConstant:
                return expression.SymbolName switch
                {
                    "Pi" => MathS.pi,
                    "E" => MathS.e,
                    _ => throw new NotSupportedException($"Unsupported symbolic constant: {expression.SymbolName}.")
                };
            case ExpressionKind.Variable:
                if (resolveAssignedVariables && expression.HasVariableValue)
                {
                    if (!double.IsFinite(expression.VariableValue))
                        throw new ArithmeticException($"The variable '{expression.VariableName}' is not finite.");
                    return MathS.Numbers.Create(
                        EDecimal.FromDoubleBits(BitConverter.DoubleToInt64Bits(expression.VariableValue)));
                }
                return MathS.Var(GetOrAddVariableName(expression, variables));
            case ExpressionKind.Add:
                return ToEntity(expression.Left!, variables, resolveAssignedVariables) +
                       ToEntity(expression.Right!, variables, resolveAssignedVariables);
            case ExpressionKind.Subtract:
                return ToEntity(expression.Left!, variables, resolveAssignedVariables) -
                       ToEntity(expression.Right!, variables, resolveAssignedVariables);
            case ExpressionKind.Multiply:
                return ToEntity(expression.Left!, variables, resolveAssignedVariables) *
                       ToEntity(expression.Right!, variables, resolveAssignedVariables);
            case ExpressionKind.Divide:
                return ToEntity(expression.Left!, variables, resolveAssignedVariables) /
                       ToEntity(expression.Right!, variables, resolveAssignedVariables);
            case ExpressionKind.Power:
                return MathS.Pow(ToEntity(expression.Left!, variables, resolveAssignedVariables),
                    ToEntity(expression.Right!, variables, resolveAssignedVariables));
            case ExpressionKind.Sin:
                return MathS.Sin(ToEntity(expression.Left!, variables, resolveAssignedVariables));
            case ExpressionKind.Cos:
                return MathS.Cos(ToEntity(expression.Left!, variables, resolveAssignedVariables));
            case ExpressionKind.Negate:
                return -ToEntity(expression.Left!, variables, resolveAssignedVariables);
            case ExpressionKind.Function:
                return ToFunction(expression.FunctionName!, expression.Arguments!, variables, resolveAssignedVariables);
            default:
                throw new NotSupportedException($"Unsupported expression kind: {expression.Kind}.");
        }
    }

    private static Entity ToFunction(string name, IReadOnlyList<Expression> arguments,
        Dictionary<string, Expression> variables, bool resolveAssignedVariables = false)
    {
        var values = arguments.Select(argument =>
            ToEntity(argument, variables, resolveAssignedVariables)).ToArray();
        if (name == "OneMinus" && values.Length == 1)
            return 1 - values[0];
        if (name == "Reciprocal" && values.Length == 1)
            return 1 / values[0];
        if (name == "Sqrt" && values.Length == 1)
            return MathS.Sqrt(values[0]);
        if (name == "Exp" && values.Length == 1)
            return MathS.Pow(MathS.e, values[0]);
        if (name == "Exp2" && values.Length == 1)
            return MathS.Pow(2, values[0]);
        if (name == "Log2" && values.Length == 1)
            return MathS.Log(2, values[0]);
        if (name == "Log10" && values.Length == 1)
            return MathS.Log(10, values[0]);
        if (name == "Hypot" && values.Length == 2)
            return MathS.Sqrt(MathS.Pow(values[0], 2) + MathS.Pow(values[1], 2));
        if (name == "Cbrt" && values.Length == 1)
            return MathS.Pow(values[0], MathS.Numbers.CreateRational(EInteger.One, EInteger.FromInt32(3)));
        if (name == "DegreesToRadians" && values.Length == 1)
            return MathS.pi * values[0] / 180;
        if (name == "RadiansToDegrees" && values.Length == 1)
            return 180 * values[0] / MathS.pi;
        if (!SupportedFunctions.Contains(name))
            throw new NotSupportedException($"AngouriMath mapping is not defined for {name}.");
        var parserName = name switch
        {
            "Asin" => "arcsin",
            "Acos" => "arccos",
            "Atan" => "arctan",
            "Ceiling" => "ceil",
            "Log" => "ln",
            _ => name.ToLowerInvariant()
        };
        return ParseFunction(parserName, values);
    }

    private static Entity ParseFunction(string name, Entity[] arguments)
    {
        var placeholders = arguments.Select((_, index) => MathS.Var(
            "nodearg_" + index.ToString(CultureInfo.InvariantCulture))).ToArray();
        var parsed = MathS.FromString(name + "(" +
                                      string.Join(", ", placeholders.Select(variable => variable.Name)) + ")");
        for (var i = 0; i < arguments.Length; i++)
            parsed = parsed.Substitute(placeholders[i], arguments[i]);
        return parsed;
    }

    private static bool TryFromEntity(Entity entity, Dictionary<string, Expression> variables,
        out Expression result)
    {
        switch (entity)
        {
            case Entity.Number.Integer integer:
                result = FromRational(integer.ERational);
                return true;
            case Entity.Number.Rational rational:
                result = FromRational(rational.ERational);
                return true;
            case Entity.Number.Real:
                // A decimal approximation produced by the backend must never re-enter the symbolic tree.
                result = null!;
                return false;
            case Entity.Constant constant:
                if (constant.Name == "pi")
                {
                    result = Expression.Pi();
                    return true;
                }

                if (constant.Name == "e")
                {
                    result = Expression.Euler();
                    return true;
                }

                result = null!;
                return false;
            case Entity.Variable variable:
                if (variables.TryGetValue(variable.Name, out var original))
                {
                    result = original;
                    return true;
                }

                result = null!;
                return false;
            case Entity.Sumf sum:
                return TryRestoreBinary(ExpressionKind.Add, sum.Augend, sum.Addend, variables, out result);
            case Entity.Minusf difference:
                return TryRestoreBinary(ExpressionKind.Subtract, difference.Minuend, difference.Subtrahend, variables,
                    out result);
            case Entity.Mulf product:
                return TryRestoreBinary(ExpressionKind.Multiply, product.Multiplier, product.Multiplicand, variables,
                    out result);
            case Entity.Divf quotient:
                return TryRestoreBinary(ExpressionKind.Divide, quotient.Dividend, quotient.Divisor, variables,
                    out result);
            case Entity.Powf power:
                if (power.Base is Entity.Constant { Name: "e" } &&
                    TryFromEntity(power.Exponent, variables, out var exponentialArgument))
                {
                    result = Expression.Restore(ExpressionKind.Function, 0, null, null, null, 0, false,
                        "Exp", [exponentialArgument]);
                    return true;
                }

                if (power.Exponent is Entity.Number.Rational exponent &&
                    exponent.ERational.Numerator.Equals(EInteger.One) &&
                    exponent.ERational.Denominator.Equals(EInteger.FromInt32(2)) &&
                    TryFromEntity(power.Base, variables, out var squareRootArgument))
                {
                    result = Expression.Restore(ExpressionKind.Function, 0, null, null, null, 0, false, "Sqrt",
                        [squareRootArgument]);
                    return true;
                }

                if (power.Exponent is Entity.Number.Rational cubeRootExponent &&
                    cubeRootExponent.ERational.Numerator.Equals(EInteger.One) &&
                    cubeRootExponent.ERational.Denominator.Equals(EInteger.FromInt32(3)) &&
                    TryFromEntity(power.Base, variables, out var cubeRootArgument))
                {
                    result = Expression.Restore(ExpressionKind.Function, 0, null, null, null, 0, false, "Cbrt",
                        [cubeRootArgument]);
                    return true;
                }

                return TryRestoreBinary(ExpressionKind.Power, power.Base, power.Exponent, variables, out result);
            case Entity.Logf logarithm:
                if (TryFromEntity(logarithm.Antilogarithm, variables, out var logArgument))
                {
                    var name = logarithm.Base is Entity.Constant { Name: "e" } ? "Log" :
                        IsRationalValue(logarithm.Base, 2) ? "Log2" :
                        IsRationalValue(logarithm.Base, 10) ? "Log10" : null;
                    if (name is not null)
                    {
                        result = Expression.Restore(ExpressionKind.Function, 0, null, null, null, 0, false,
                            name, [logArgument]);
                        return true;
                    }
                }

                result = null!;
                return false;
            case Entity.Function function:
                return TryRestoreFunction(function, variables, out result);
            default:
                result = null!;
                return false;
        }
    }

    private static bool IsRationalValue(Entity entity, int value)
    {
        return entity is Entity.Number.Rational rational &&
               rational.ERational.Numerator.Equals(EInteger.FromInt32(value)) &&
               rational.ERational.Denominator.Equals(EInteger.One);
    }

    private static Expression FromRational(ERational value)
    {
        var numerator = BigInteger.Parse(value.Numerator.ToString(), CultureInfo.InvariantCulture);
        var denominator = BigInteger.Parse(value.Denominator.ToString(), CultureInfo.InvariantCulture);
        return Expression.Rational(numerator, denominator);
    }

    private static bool TryRestoreBinary(ExpressionKind kind, Entity left, Entity right,
        Dictionary<string, Expression> variables, out Expression result)
    {
        if (TryFromEntity(left, variables, out var convertedLeft) &&
            TryFromEntity(right, variables, out var convertedRight))
        {
            result = Expression.Restore(kind, 0, null, convertedLeft, convertedRight, 0, false, null, null);
            return true;
        }

        result = null!;
        return false;
    }

    private static bool TryRestoreFunction(Entity.Function function, Dictionary<string, Expression> variables,
        out Expression result)
    {
        var typeName = function.GetType().Name;
        if (!typeName.EndsWith("f", StringComparison.Ordinal))
        {
            result = null!;
            return false;
        }

        var name = typeName[..^1] switch
        {
            "Arcsin" => "Asin",
            "Arccos" => "Acos",
            "Arctan" => "Atan",
            "Ceil" => "Ceiling",
            "Signum" => "Sign",
            var functionName => functionName
        };
        if (!SupportedFunctions.Contains(name))
        {
            result = null!;
            return false;
        }

        var children = function.DirectChildren;
        var converted = new Expression[children.Count];
        for (var i = 0; i < children.Count; i++)
            if (!TryFromEntity(children[i], variables, out converted[i]!))
            {
                result = null!;
                return false;
            }

        result = Expression.Restore(ExpressionKind.Function, 0, null, null, null, 0, false, name, converted);
        return true;
    }
}