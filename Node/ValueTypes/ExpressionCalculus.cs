namespace Node.ValueTypes;

/// <summary>
///     Symbolic differentiation, elementary indefinite integration, and substitution by stable variable identity.
///     All operations preserve the expression tree and avoid numeric evaluation.
/// </summary>
public static class ExpressionCalculus
{
    public static Expression Differentiate(Expression expression, ExpressionVariableContext variable)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(variable);
        if (AngouriMathAdapter.TryDifferentiate(expression, variable.Identifier, out var delegated))
            return delegated.Simplify();
        return DifferentiateCore(expression, variable.Identifier).Simplify();
    }

    public static Expression Integrate(Expression expression, ExpressionVariableContext variable)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(variable);
        if (AngouriMathAdapter.TryIntegrate(expression, variable.Identifier, out var delegated))
            return delegated.Simplify();
        return IntegrateCore(expression, variable.Identifier).Simplify();
    }

    public static Expression Substitute(Expression expression, ExpressionVariableContext variable, Expression value)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(variable);
        ArgumentNullException.ThrowIfNull(value);
        return SubstituteCore(expression, variable.Identifier, value).Simplify();
    }

    private static Expression DifferentiateCore(Expression expression, string identifier)
    {
        var zero = Expression.Rational(0);
        var one = Expression.Rational(1);
        switch (expression.Kind)
        {
            case ExpressionKind.Constant:
            case ExpressionKind.SymbolicConstant:
                return zero;
            case ExpressionKind.Variable:
                return expression.VariableName == identifier ? one : zero;
            case ExpressionKind.Add:
                return DifferentiateCore(expression.Left!, identifier) +
                       DifferentiateCore(expression.Right!, identifier);
            case ExpressionKind.Subtract:
                return DifferentiateCore(expression.Left!, identifier) -
                       DifferentiateCore(expression.Right!, identifier);
            case ExpressionKind.Multiply:
            {
                var left = expression.Left!;
                var right = expression.Right!;
                return DifferentiateCore(left, identifier) * right +
                       left * DifferentiateCore(right, identifier);
            }
            case ExpressionKind.Divide:
            {
                var numerator = expression.Left!;
                var denominator = expression.Right!;
                return (DifferentiateCore(numerator, identifier) * denominator -
                        numerator * DifferentiateCore(denominator, identifier)) /
                       Expression.Pow(denominator, Expression.Rational(2));
            }
            case ExpressionKind.Power:
            {
                var basis = expression.Left!;
                var exponent = expression.Right!;
                var basisDerivative = DifferentiateCore(basis, identifier);
                var exponentDerivative = DifferentiateCore(exponent, identifier);
                if (IsZero(basisDerivative) && IsZero(exponentDerivative)) return zero;
                if (IsZero(exponentDerivative))
                    return exponent * Expression.Pow(basis, exponent - one) * basisDerivative;
                return Expression.Pow(basis, exponent) *
                       (exponentDerivative * Expression.Apply("Log", basis) +
                        exponent * basisDerivative / basis);
            }
            case ExpressionKind.Sin:
            {
                var argument = expression.Left!;
                return Expression.Apply("Cos", argument) * DifferentiateCore(argument, identifier);
            }
            case ExpressionKind.Cos:
            {
                var argument = expression.Left!;
                return -Expression.Apply("Sin", argument) * DifferentiateCore(argument, identifier);
            }
            case ExpressionKind.Negate:
                return -DifferentiateCore(expression.Left!, identifier);
            case ExpressionKind.Function:
                return DifferentiateFunction(expression.FunctionName!, expression.Arguments!, identifier);
            default:
                throw new NotSupportedException($"Differentiation is not implemented for {expression.Kind}.");
        }
    }

    private static Expression DifferentiateFunction(string name, IReadOnlyList<Expression> arguments,
        string identifier)
    {
        if (arguments.Count != 1)
        {
            if (arguments.All(argument => !ContainsVariable(argument, identifier)))
                return Expression.Rational(0);
            throw new NotSupportedException(
                $"Differentiation of the multi-argument function '{name}' is not supported.");
        }

        var u = arguments[0];
        var du = DifferentiateCore(u, identifier);
        if (IsZero(du)) return Expression.Rational(0);
        var one = Expression.Rational(1);
        var two = Expression.Rational(2);
        var three = Expression.Rational(3);

        var outerDerivative = name switch
        {
            "Sin" => Expression.Apply("Cos", u),
            "Cos" => -Expression.Apply("Sin", u),
            "Tan" => one / Expression.Pow(Expression.Apply("Cos", u), two),
            "Exp" => Expression.Apply("Exp", u),
            "Exp2" => Expression.Apply("Exp2", u) * Expression.Apply("Log", two),
            "Log" => one / u,
            "Log2" => one / (u * Expression.Apply("Log", two)),
            "Log10" => one / (u * Expression.Apply("Log", Expression.Rational(10))),
            "Sqrt" => one / (two * Expression.Apply("Sqrt", u)),
            "Cbrt" => one / (three * Expression.Pow(Expression.Apply("Cbrt", u), two)),
            "Asin" => one / Expression.Apply("Sqrt", one - Expression.Pow(u, two)),
            "Acos" => -one / Expression.Apply("Sqrt", one - Expression.Pow(u, two)),
            "Atan" => one / (one + Expression.Pow(u, two)),
            _ => throw new NotSupportedException($"Differentiation of the function '{name}' is not supported.")
        };
        return outerDerivative * du;
    }

    private static Expression IntegrateCore(Expression expression, string identifier)
    {
        var variable = Expression.Variable(identifier);
        if (!ContainsVariable(expression, identifier))
            return expression * variable;

        switch (expression.Kind)
        {
            case ExpressionKind.Variable:
                if (expression.VariableName == identifier)
                    return Expression.Pow(variable, Expression.Rational(2)) / Expression.Rational(2);
                return expression * variable;
            case ExpressionKind.Add:
                return IntegrateCore(expression.Left!, identifier) +
                       IntegrateCore(expression.Right!, identifier);
            case ExpressionKind.Subtract:
                return IntegrateCore(expression.Left!, identifier) -
                       IntegrateCore(expression.Right!, identifier);
            case ExpressionKind.Negate:
                return -IntegrateCore(expression.Left!, identifier);
            case ExpressionKind.Multiply:
            {
                if (TryIntegrateTrigProduct(expression, identifier, out var trigProductIntegral))
                    return trigProductIntegral;

                var left = expression.Left!;
                var right = expression.Right!;
                if (!ContainsVariable(left, identifier))
                    return left * IntegrateCore(right, identifier);
                if (!ContainsVariable(right, identifier))
                    return right * IntegrateCore(left, identifier);
                throw new NotSupportedException(
                    "Integration of products with two variable-dependent factors is not supported.");
            }
            case ExpressionKind.Divide:
            {
                var numerator = expression.Left!;
                var denominator = expression.Right!;
                if (!ContainsVariable(denominator, identifier))
                    return IntegrateCore(numerator, identifier) / denominator;
                if (!ContainsVariable(numerator, identifier) &&
                    TryGetAffine(denominator, identifier, out var slope, out _) && !IsZero(slope))
                    return numerator * Expression.Apply("Log", Expression.Apply("Abs", denominator)) / slope;
                throw new NotSupportedException("This quotient has no supported elementary antiderivative form.");
            }
            case ExpressionKind.Power:
            {
                var basis = expression.Left!;
                var exponent = expression.Right!;
                if (exponent.Equals(Expression.Rational(2)) &&
                    TryGetTrigFunction(basis, out var trigName, out var trigArgument) &&
                    TryGetAffine(trigArgument, identifier, out var trigSlope, out _) && !IsZero(trigSlope))
                {
                    var halfVariable = variable / Expression.Rational(2);
                    var doubleAngle = Expression.Apply("Sin", Expression.Rational(2) * trigArgument) /
                                      (Expression.Rational(4) * trigSlope);
                    return trigName == "Sin" ? halfVariable - doubleAngle : halfVariable + doubleAngle;
                }

                if (ContainsVariable(exponent, identifier) ||
                    !TryGetAffine(basis, identifier, out var slope, out _) || IsZero(slope))
                    throw new NotSupportedException(
                        "Only powers of an affine expression with a variable-independent exponent are supported.");
                var nextExponent = exponent + Expression.Rational(1);
                if (IsZero(nextExponent))
                    return Expression.Apply("Log", Expression.Apply("Abs", basis)) / slope;
                return Expression.Pow(basis, nextExponent) / (slope * nextExponent);
            }
            case ExpressionKind.Sin:
                return IntegrateAffineFunction("Sin", expression.Left!, identifier);
            case ExpressionKind.Cos:
                return IntegrateAffineFunction("Cos", expression.Left!, identifier);
            case ExpressionKind.Function:
                return IntegrateFunction(expression.FunctionName!, expression.Arguments!, identifier);
            default:
                throw new NotSupportedException($"Indefinite integration is not implemented for {expression.Kind}.");
        }
    }

    private static bool TryIntegrateTrigProduct(Expression expression, string identifier, out Expression result)
    {
        var factors = new List<Expression>();

        void Flatten(Expression value)
        {
            if (value.Kind == ExpressionKind.Multiply)
            {
                Flatten(value.Left!);
                Flatten(value.Right!);
            }
            else
            {
                factors.Add(value);
            }
        }

        Flatten(expression);
        var dependent = factors.Where(factor => ContainsVariable(factor, identifier)).ToArray();
        var independent = factors.Where(factor => !ContainsVariable(factor, identifier)).ToArray();
        if (dependent.Length == 2 &&
            TryGetTrigFunction(dependent[0], out var firstName, out var firstArgument) &&
            TryGetTrigFunction(dependent[1], out var secondName, out var secondArgument) &&
            firstName != secondName && firstArgument.Equals(secondArgument) &&
            TryGetAffine(firstArgument, identifier, out var slope, out _) && !IsZero(slope))
        {
            var coefficient = independent.Aggregate(Expression.Rational(1), (current, factor) => current * factor);
            result = coefficient * Expression.Pow(Expression.Apply("Sin", firstArgument), Expression.Rational(2)) /
                     (Expression.Rational(2) * slope);
            return true;
        }

        result = null!;
        return false;
    }

    private static bool TryGetTrigFunction(Expression expression, out string name, out Expression argument)
    {
        if (expression.Kind == ExpressionKind.Sin || expression.Kind == ExpressionKind.Cos)
        {
            name = expression.Kind == ExpressionKind.Sin ? "Sin" : "Cos";
            argument = expression.Left!;
            return true;
        }

        if (expression.Kind == ExpressionKind.Function &&
            expression.Arguments is { Count: 1 } &&
            expression.FunctionName is "Sin" or "Cos")
        {
            name = expression.FunctionName;
            argument = expression.Arguments[0];
            return true;
        }

        name = string.Empty;
        argument = null!;
        return false;
    }

    private static Expression IntegrateFunction(string name, IReadOnlyList<Expression> arguments, string identifier)
    {
        if (arguments.Count != 1)
            throw new NotSupportedException(
                $"Indefinite integration of the multi-argument function '{name}' is not supported.");

        var argument = arguments[0];
        if (!TryGetAffine(argument, identifier, out var slope, out _) || IsZero(slope))
            throw new NotSupportedException(
                $"The argument of '{name}' must be a non-constant affine expression in the selected variable.");

        var two = Expression.Rational(2);
        var three = Expression.Rational(3);
        return name switch
        {
            "Sin" => -Expression.Apply("Cos", argument) / slope,
            "Cos" => Expression.Apply("Sin", argument) / slope,
            "Tan" => -Expression.Apply("Log", Expression.Apply("Abs", Expression.Apply("Cos", argument))) / slope,
            "Exp" => Expression.Apply("Exp", argument) / slope,
            "Log" => (argument * Expression.Apply("Log", argument) - argument) / slope,
            "Sqrt" => two * Expression.Pow(argument, Expression.Rational(3, 2)) / (three * slope),
            "Cbrt" => three * Expression.Pow(argument, Expression.Rational(4, 3)) / (Expression.Rational(4) * slope),
            _ => throw new NotSupportedException($"Indefinite integration of the function '{name}' is not supported.")
        };
    }

    private static Expression IntegrateAffineFunction(string name, Expression argument, string identifier)
    {
        if (!TryGetAffine(argument, identifier, out var slope, out _) || IsZero(slope))
            throw new NotSupportedException(
                $"The argument of '{name}' must be a non-constant affine expression in the selected variable.");
        return name == "Sin"
            ? -Expression.Apply("Cos", argument) / slope
            : Expression.Apply("Sin", argument) / slope;
    }

    private static bool TryGetAffine(Expression expression, string identifier,
        out Expression slope, out Expression intercept)
    {
        var zero = Expression.Rational(0);
        var one = Expression.Rational(1);
        if (!ContainsVariable(expression, identifier))
        {
            slope = zero;
            intercept = expression;
            return true;
        }

        if (expression.Kind == ExpressionKind.Variable && expression.VariableName == identifier)
        {
            slope = one;
            intercept = zero;
            return true;
        }

        if (expression.Kind == ExpressionKind.Add || expression.Kind == ExpressionKind.Subtract)
        {
            if (TryGetAffine(expression.Left!, identifier, out var leftSlope, out var leftIntercept) &&
                TryGetAffine(expression.Right!, identifier, out var rightSlope, out var rightIntercept))
            {
                slope = expression.Kind == ExpressionKind.Add ? leftSlope + rightSlope : leftSlope - rightSlope;
                intercept = expression.Kind == ExpressionKind.Add
                    ? leftIntercept + rightIntercept
                    : leftIntercept - rightIntercept;
                return true;
            }
        }
        else if (expression.Kind == ExpressionKind.Multiply)
        {
            var left = expression.Left!;
            var right = expression.Right!;
            if (!ContainsVariable(left, identifier) &&
                TryGetAffine(right, identifier, out var rightSlope, out var rightIntercept))
            {
                slope = left * rightSlope;
                intercept = left * rightIntercept;
                return true;
            }

            if (!ContainsVariable(right, identifier) &&
                TryGetAffine(left, identifier, out var leftSlope, out var leftIntercept))
            {
                slope = right * leftSlope;
                intercept = right * leftIntercept;
                return true;
            }
        }
        else if (expression.Kind == ExpressionKind.Divide &&
                 !ContainsVariable(expression.Right!, identifier) &&
                 TryGetAffine(expression.Left!, identifier, out var numeratorSlope, out var numeratorIntercept))
        {
            slope = numeratorSlope / expression.Right!;
            intercept = numeratorIntercept / expression.Right!;
            return true;
        }

        slope = zero;
        intercept = zero;
        return false;
    }

    private static Expression SubstituteCore(Expression expression, string identifier, Expression value)
    {
        if (expression.Kind == ExpressionKind.Variable)
            return expression.VariableName == identifier ? value : expression;

        return expression.Kind switch
        {
            ExpressionKind.Constant or ExpressionKind.SymbolicConstant => expression,
            ExpressionKind.Add => SubstituteCore(expression.Left!, identifier, value) +
                                  SubstituteCore(expression.Right!, identifier, value),
            ExpressionKind.Subtract => SubstituteCore(expression.Left!, identifier, value) -
                                       SubstituteCore(expression.Right!, identifier, value),
            ExpressionKind.Multiply => SubstituteCore(expression.Left!, identifier, value) *
                                       SubstituteCore(expression.Right!, identifier, value),
            ExpressionKind.Divide => SubstituteCore(expression.Left!, identifier, value) /
                                     SubstituteCore(expression.Right!, identifier, value),
            ExpressionKind.Power => Expression.Pow(SubstituteCore(expression.Left!, identifier, value),
                SubstituteCore(expression.Right!, identifier, value)),
            ExpressionKind.Sin => Expression.Apply("Sin", SubstituteCore(expression.Left!, identifier, value)),
            ExpressionKind.Cos => Expression.Apply("Cos", SubstituteCore(expression.Left!, identifier, value)),
            ExpressionKind.Negate => -SubstituteCore(expression.Left!, identifier, value),
            ExpressionKind.Function => Expression.Apply(expression.FunctionName!,
                expression.Arguments!.Select(argument => SubstituteCore(argument, identifier, value)).ToArray()),
            _ => throw new ArgumentOutOfRangeException()
        };
    }

    private static bool ContainsVariable(Expression expression, string identifier)
    {
        if (expression.Kind == ExpressionKind.Variable && expression.VariableName == identifier)
            return true;
        if (expression.Left is not null && ContainsVariable(expression.Left, identifier))
            return true;
        if (expression.Right is not null && ContainsVariable(expression.Right, identifier))
            return true;
        return expression.Arguments?.Any(argument => ContainsVariable(argument, identifier)) == true;
    }

    private static bool IsZero(Expression expression)
    {
        return expression.Kind == ExpressionKind.Constant &&
               (expression.ExactRationalValue is { IsZero: true } || expression.ConstantValue == 0);
    }
}