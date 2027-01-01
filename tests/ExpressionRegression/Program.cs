using Node.ValueTypes;

var passed = 0;

void Check(string name, Action action)
{
    action();
    Console.WriteLine($"PASS {name}");
    passed++;
}

void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new Exception($"Expected {expected}; actual {actual}");
}

void Near(double expected, double actual, double tolerance = 1e-9)
{
    if (!double.IsFinite(expected) || !double.IsFinite(actual) ||
        !double.IsFinite(tolerance) || tolerance < 0 ||
        Math.Abs(expected - actual) > tolerance)
        throw new Exception($"Expected approximately {expected}; actual {actual}");
}

Check("integer Rational overloads preserve exact values without overload ambiguity", () =>
{
    Equal(Expression.Rational(1), Expression.Rational((byte)1));
    Equal(Expression.Rational(1), Expression.Rational((sbyte)1));
    Equal(Expression.Rational(1), Expression.Rational((short)1));
    Equal(Expression.Rational(1), Expression.Rational((ushort)1));
    Equal(Expression.Rational(1), Expression.Rational(1));
    Equal(Expression.Rational(1), Expression.Rational(1u));
    Equal(Expression.Rational(1), Expression.Rational(1L));
    Equal(Expression.Rational(1), Expression.Rational(1UL));
    Equal(Expression.Rational(1), Expression.Rational(1m));
});

Check("exact rational addition is delegated without binary floating-point rounding", () =>
{
    var result = (Expression.Rational("1/3") + Expression.Rational("1/6")).Simplify();
    Equal(true, result.IsExactRational);
    Equal("1/2", result.ExactRationalValue!.Value.ToString());
});

Check("Pythagorean matching compares large exact coefficients without double rounding", () =>
{
    var x = Expression.Variable("large-coefficient-x");
    var large = System.Numerics.BigInteger.Pow(10, 100);
    var expression = Expression.Rational(large) +
        Expression.Rational(-large + System.Numerics.BigInteger.One) *
        Expression.Pow(Expression.Apply("Sin", x), Expression.Rational(2));
    var incorrectlyMatched = Expression.Rational(large) *
        Expression.Pow(Expression.Apply("Cos", x), Expression.Rational(2));
    Equal(false, expression.Equals(incorrectlyMatched));

    var mixedExpression = Expression.Rational(1, 10) +
        Expression.Constant(-0.1) * Expression.Pow(Expression.Apply("Sin", x), Expression.Rational(2));
    var mixedIncorrectlyMatched = Expression.Rational(1, 10) *
        Expression.Pow(Expression.Apply("Cos", x), Expression.Rational(2));
    Equal(false, mixedExpression.Equals(mixedIncorrectlyMatched));
});

Check("rational powers are simplified into exact algebraic radicals", () =>
{
    var result = Expression.Pow(Expression.Rational(8), Expression.Rational(1, 2)).Simplify();
    Near(2 * Math.Sqrt(2), result.Evaluate());
    Equal(true, result.ToString().Contains("Sqrt", StringComparison.Ordinal));
});

Check("products of radicals are normalized by the symbolic engine", () =>
{
    var result = (Expression.Apply("Sqrt", Expression.Rational(2)) *
                  Expression.Apply("Sqrt", Expression.Rational(3))).Simplify();
    Near(Math.Sqrt(6), result.Evaluate());
    Equal(true, result.ToString().Contains("Sqrt", StringComparison.Ordinal));
});

Check("a squared sum of radicals is simplified exactly", () =>
{
    var sum = Expression.Apply("Sqrt", Expression.Rational(2)) +
              Expression.Apply("Sqrt", Expression.Rational(3));
    var result = Expression.Pow(sum, Expression.Rational(2)).Simplify();
    Near(5 + 2 * Math.Sqrt(6), result.Evaluate());
});

Check("cancellation and zero identities retain nested real-domain restrictions", () =>
{
    var x = Expression.Variable("x");
    var quotient = (x / Expression.Variable("x")).Simplify();
    Equal(ExpressionKind.Divide, quotient.Kind);

    var logarithm = Expression.Apply("Log", x);
    var cancelledLogarithm = (logarithm - logarithm).Simplify();
    Equal(ExpressionKind.Add, cancelledLogarithm.Kind);

    var zeroTimesLogarithm = (Expression.Rational(0) * logarithm).Simplify();
    Equal(ExpressionKind.Multiply, zeroTimesLogarithm.Kind);

    var zeroPowerOfLogarithm = Expression.Pow(logarithm, Expression.Rational(0)).Simplify();
    Equal(ExpressionKind.Power, zeroPowerOfLogarithm.Kind);
    Equal(ExpressionKind.Power, Expression.Pow(logarithm, Expression.Rational(2)).Kind);
    var squareRoot = Expression.Apply("Sqrt", x);
    Equal(ExpressionKind.Power, Expression.Pow(squareRoot, Expression.Rational(2)).Kind);
});

Check("real rational powers preserve absolute-value branches for even symbolic powers", () =>
{
    var x = Expression.Variable("x");
    var negativeValue = new Dictionary<string, double> { ["x"] = -2 };
    var squareRoot = Expression.Apply("Sqrt", Expression.Pow(x, Expression.Rational(2))).Simplify();
    var threeHalvesPower = Expression.Pow(
        Expression.Pow(x, Expression.Rational(2)), Expression.Rational(3, 2)).Simplify();
    var fourthRootPower = Expression.Pow(
        Expression.Pow(x, Expression.Rational(2)), Expression.Rational(1, 4)).Simplify();

    Near(2, squareRoot.Evaluate(negativeValue));
    Near(8, threeHalvesPower.Evaluate(negativeValue));
    Near(Math.Sqrt(2), fourthRootPower.Evaluate(negativeValue));
});

Check("variable values do not become symbolic simplification assumptions", () =>
{
    var left = Expression.Variable("x", 2);
    var right = Expression.Variable("x", 3);
    var result = (left + right).Simplify();
    Equal(ExpressionKind.Add, result.Kind);
});

Check("approximate addition does not count its aggregated constant twice", () =>
{
    Near(2, (Expression.Constant(1) + Expression.Constant(1)).Evaluate());
    Near(5, (Expression.Constant(2) + Expression.Constant(3)).Evaluate());
    Near(30, (Expression.Constant(10) + Expression.Constant(20)).Evaluate());
});

Check("approximate subtraction preserves the negative right operand", () =>
{
    Near(5, (Expression.Constant(7) - Expression.Constant(2)).Evaluate());
});

Check("approximate addition handles zero operands", () =>
{
    Near(3, (Expression.Constant(0) + Expression.Constant(3)).Evaluate());
    Near(3, (Expression.Constant(3) + Expression.Constant(0)).Evaluate());
    Near(0, (Expression.Constant(0) + Expression.Constant(0)).Evaluate());
});

Check("a constant consumed by a Pythagorean identity is not retained", () =>
{
    var x = Expression.Variable("x");
    var sin = Expression.Apply("Sin", x);
    var result = Expression.Rational(1) - Expression.Pow(sin, Expression.Rational(2));
    Near(Math.Pow(Math.Cos(0.4), 2), result.Evaluate(new Dictionary<string, double> { ["x"] = 0.4 }));
});

Check("JSON preserves exact and approximate provenance and restores legacy object constants", () =>
{
    var approximateFold = Expression.Constant(1) + Expression.Constant(1);
    var approximateJson = Newtonsoft.Json.JsonConvert.SerializeObject(approximateFold);
    var approximateRestored =
        Newtonsoft.Json.JsonConvert.DeserializeObject<Expression>(approximateJson)!;
    Equal(true, approximateFold.IsApproximate);
    Equal(false, approximateFold.IsExactRational);
    Equal(approximateFold, approximateRestored);
    Equal(approximateFold.GetHashCode(), approximateRestored.GetHashCode());
    Equal(false, Expression.Rational(2).Equals(approximateRestored));

    var legacyObject = Newtonsoft.Json.JsonConvert.DeserializeObject<Expression>(
        "{\"Kind\":0,\"ConstantValue\":12.5}")!;
    Equal(true, legacyObject.IsApproximate);
    Equal(false, legacyObject.IsExactRational);
    Near(12.5, legacyObject.Evaluate());
});

Check("integer powers of exact square roots reduce without recursion", () =>
{
    var sqrtTwo = Expression.Apply("Sqrt", Expression.Rational(2));
    var sqrtEight = Expression.Apply("Sqrt", Expression.Rational(8));

    Equal(Expression.Rational(2) * sqrtTwo, Expression.Pow(sqrtTwo, Expression.Rational(3)));
    Equal(Expression.Rational(4) * sqrtTwo, Expression.Pow(sqrtTwo, Expression.Rational(5)));
    Equal(Expression.Rational(16) * sqrtTwo, Expression.Pow(sqrtEight, Expression.Rational(3)));

    Near(Math.Pow(Math.Sqrt(2), 3), Expression.Pow(sqrtTwo, Expression.Rational(3)).Evaluate());
    Near(Math.Pow(Math.Sqrt(8), 3), Expression.Pow(sqrtEight, Expression.Rational(3)).Evaluate());
});

Check("cube-root powers use the integer quotient and remainder identities", () =>
{
    var x = Expression.Variable("cube-root-power-x");
    var cubeRoot = Expression.Apply("Cbrt", x);
    var squareOfCubeRoot = Expression.Apply("Cbrt", Expression.Pow(x, Expression.Rational(2)));
    var fifthPowerOfCubeRoot = x * squareOfCubeRoot;
    var fourthPowerOfCubeRoot = x * cubeRoot;
    var approximateSquareOfCubeRoot =
        Expression.Apply("Cbrt", Expression.Pow(x, Expression.Constant(2)));
    var approximateFifthPowerOfCubeRoot = x * approximateSquareOfCubeRoot;

    Equal(squareOfCubeRoot, Expression.Pow(cubeRoot, Expression.Rational(2)));
    Equal(fourthPowerOfCubeRoot, Expression.Pow(cubeRoot, Expression.Rational(4)));
    Equal(fifthPowerOfCubeRoot, Expression.Pow(cubeRoot, Expression.Rational(5)));

    Equal(approximateSquareOfCubeRoot, Expression.Pow(cubeRoot, Expression.Constant(2)));
    Equal(fourthPowerOfCubeRoot, Expression.Pow(cubeRoot, Expression.Constant(4)));
    Equal(approximateFifthPowerOfCubeRoot, Expression.Pow(cubeRoot, Expression.Constant(5)));

    var negativeEight = new Dictionary<string, double> { ["cube-root-power-x"] = -8 };
    Near(4, Expression.Pow(cubeRoot, Expression.Rational(2)).Evaluate(negativeEight));
    Near(16, Expression.Pow(cubeRoot, Expression.Rational(4)).Evaluate(negativeEight));
    Near(-32, Expression.Pow(cubeRoot, Expression.Rational(5)).Evaluate(negativeEight));
});

Check("approximate constants remain approximate across delegated and local arithmetic", () =>
{
    var result = (Expression.Constant(0.1) + Expression.Rational(1)).Simplify();
    Equal(false, result.IsExactRational);
    Near(1.1, result.Evaluate());

    var squared = Expression.Pow(result, Expression.Rational(2));
    Equal(false, squared.IsExactRational);
    Near(1.21, squared.Evaluate());

    var approximateExponent = Expression.Pow(Expression.Rational(2), Expression.Constant(2));
    Equal(false, approximateExponent.IsExactRational);
    Near(4, approximateExponent.Evaluate());

    var quotient = result / Expression.Rational(2);
    Equal(false, quotient.IsExactRational);
    Near(0.55, quotient.Evaluate());

    var negated = -result;
    Equal(false, negated.IsExactRational);
    Near(-1.1, negated.Evaluate());

    var absolute = Expression.Apply("Abs", result);
    Equal(false, absolute.IsExactRational);
    Near(1.1, absolute.Evaluate());
});

Check("constant real-domain restrictions are preserved for exact and approximate inputs", () =>
{
    var exactZero = Expression.Rational(0);
    var approximateZero = Expression.Constant(0);
    var exactNegative = Expression.Rational(-1);
    var approximateNegative = Expression.Constant(-1);
    var exactOutOfRange = Expression.Rational(2);
    var approximateOutOfRange = Expression.Constant(2);

    foreach (var zero in new[] { exactZero, approximateZero })
    {
        var reciprocal = Expression.Apply("Reciprocal", zero);
        Equal(ExpressionKind.Function, reciprocal.Kind);
        Equal(ExpressionKind.Divide, reciprocal.Simplify().Kind);

        var modulo = Expression.Apply("Modulo", Expression.Rational(1), zero);
        Equal(ExpressionKind.Function, modulo.Kind);
        Equal(ExpressionKind.Function, modulo.Simplify().Kind);
    }

    foreach (var negative in new[] { exactNegative, approximateNegative })
    {
        var squareRoot = Expression.Apply("Sqrt", negative);
        Equal(ExpressionKind.Function, squareRoot.Kind);
        Equal(ExpressionKind.Function, squareRoot.Simplify().Kind);
        var logarithm = Expression.Apply("Log", negative);
        Equal(ExpressionKind.Function, logarithm.Kind);
        Equal(ExpressionKind.Function, logarithm.Simplify().Kind);
    }

    foreach (var zero in new[] { exactZero, approximateZero })
    {
        var logarithm = Expression.Apply("Log", zero);
        Equal(ExpressionKind.Function, logarithm.Kind);
        Equal(ExpressionKind.Function, logarithm.Simplify().Kind);
    }

    foreach (var outsideDomain in new[] { exactOutOfRange, approximateOutOfRange })
    {
        var inverseSine = Expression.Apply("Asin", outsideDomain);
        Equal(ExpressionKind.Function, inverseSine.Kind);
        Equal(ExpressionKind.Function, inverseSine.Simplify().Kind);
    }

    var approximateHalf = Expression.Constant(0.5);
    var negativeExactBase = Expression.Rational(-1);
    var negativeApproximateBase = Expression.Constant(-1);
    Equal(ExpressionKind.Power, Expression.Pow(negativeExactBase, approximateHalf).Kind);
    Equal(ExpressionKind.Power, Expression.Pow(negativeApproximateBase, approximateHalf).Kind);
    Equal(ExpressionKind.Power, Expression.Pow(negativeExactBase, approximateHalf).Simplify().Kind);
    Equal(ExpressionKind.Power, Expression.Pow(Expression.Rational(0), Expression.Constant(-1)).Kind);

    Near(-2, Expression.Pow(Expression.Constant(-8), Expression.Rational(1, 3)).Evaluate());
    Near(4, Expression.Pow(Expression.Constant(-8), Expression.Rational(2, 3)).Evaluate());
});

Check("legacy numeric fallbacks remain confined to evaluation of undefined function nodes", () =>
{
    Near(0, Expression.Apply("Reciprocal", Expression.Constant(0)).Evaluate());
    Near(0, Expression.Apply("Modulo", Expression.Constant(1), Expression.Constant(0)).Evaluate());
    Near(0, Expression.Apply("Sqrt", Expression.Constant(-1)).Evaluate());
    Near(0, Expression.Apply("Log", Expression.Constant(0)).Evaluate());
    Near(Math.PI / 2, Expression.Apply("Asin", Expression.Constant(2)).Evaluate());
});

Check("division by exact zero remains structurally undefined", () =>
{
    var result = (Expression.Rational(1) / Expression.Rational(0)).Simplify();
    Equal(ExpressionKind.Divide, result.Kind);
});

Check("zero divided by a symbolic denominator retains its excluded point", () =>
{
    var x = Expression.Variable("x");
    var result = (Expression.Rational(0) / x).Simplify();
    Equal(ExpressionKind.Divide, result.Kind);
});

Check("zero multiplication does not erase a symbolic denominator restriction", () =>
{
    var x = Expression.Variable("x");
    var result = (Expression.Rational(0) * (Expression.Rational(1) / x)).Simplify();
    Equal(ExpressionKind.Multiply, result.Kind);
});

Check("the existing exponential addition identity remains active", () =>
{
    var x = Expression.Variable("x");
    var y = Expression.Variable("y");
    var result = Expression.Apply("Exp", x + y).Simplify();
    Near(Math.Exp(5), result.Evaluate(new Dictionary<string, double> { ["x"] = 2, ["y"] = 3 }));
});

Check("the logarithm of a matching exponential base reduces to its exponent", () =>
{
    var x = Expression.Variable("x");
    var result = Expression.Apply("Log2", Expression.Pow(Expression.Rational(2), x)).Simplify();
    Equal(ExpressionKind.Variable, result.Kind);
    Equal("x", result.VariableName);
});


Check("symbolic arithmetic does not fold non-finite floating inputs through double operations", () =>
{
    var nonFinite = Expression.Constant(double.NaN);
    Equal(ExpressionKind.Add, (nonFinite + Expression.Rational(1)).Kind);
    Equal(ExpressionKind.Multiply, (nonFinite * Expression.Rational(2)).Kind);
    Equal(ExpressionKind.Power, Expression.Pow(nonFinite, Expression.Rational(2)).Kind);
    Equal(ExpressionKind.Negate, (-nonFinite).Kind);
});

Check("decimal text and decimal-typed inputs remain exact and distinct from doubles", () =>
{
    Equal(Expression.Rational(1, 10), Expression.Rational("0.1"));
    Equal(Expression.Rational(1, 800), Expression.Rational("1.25e-3"));

    Expression decimalInput = 0.1m;
    var doubleInput = Expression.Constant(0.1);
    Equal(Expression.Rational(1, 10), decimalInput);
    Equal(false, decimalInput.IsApproximate);
    Equal(true, doubleInput.IsApproximate);
    Equal(false, decimalInput.Equals(doubleInput));
});

Check("JSON numeric literals preserve integer and decimal precision when available", () =>
{
    var largeInteger = Newtonsoft.Json.JsonConvert.DeserializeObject<Expression>("9007199254740993")!;
    Equal(Expression.Rational(System.Numerics.BigInteger.Parse("9007199254740993")), largeInteger);
    Equal(true, largeInteger.IsExactRational);

    var decimalSettings = new Newtonsoft.Json.JsonSerializerSettings
    {
        FloatParseHandling = Newtonsoft.Json.FloatParseHandling.Decimal
    };
    var decimalLiteral = Newtonsoft.Json.JsonConvert.DeserializeObject<Expression>("0.1", decimalSettings)!;
    Equal(Expression.Rational(1, 10), decimalLiteral);
    Equal(false, decimalLiteral.IsApproximate);
});

Check("large exact rationals serialize without a non-finite JSON projection", () =>
{
    var huge = Expression.Rational(System.Numerics.BigInteger.Pow(10, 1000));
    var json = Newtonsoft.Json.JsonConvert.SerializeObject(huge);
    var restored = Newtonsoft.Json.JsonConvert.DeserializeObject<Expression>(json)!;
    Equal(huge, restored);
    Equal(huge.ExactRationalValue, restored.ExactRationalValue);
});

Check("symbolic constants preserve pi and e without storing rounded doubles", () =>
{
    var pi = Expression.Pi();
    var e = Expression.Euler();
    Equal(ExpressionKind.SymbolicConstant, pi.Kind);
    Equal(ExpressionKind.SymbolicConstant, e.Kind);
    Equal("π", pi.ToString());
    Equal("e", e.ToString());
    Near(Math.PI, pi.Evaluate());
    Near(Math.E, e.Evaluate());

    var piRestored = Newtonsoft.Json.JsonConvert.DeserializeObject<Expression>(
        Newtonsoft.Json.JsonConvert.SerializeObject(pi))!;
    var eRestored = Newtonsoft.Json.JsonConvert.DeserializeObject<Expression>(
        Newtonsoft.Json.JsonConvert.SerializeObject(e))!;
    Equal(pi, piRestored);
    Equal(e, eRestored);
    Equal(pi, pi.Simplify());
    Equal(e, e.Simplify());
    Equal(Expression.Rational(1), Expression.Pow(pi, Expression.Rational(0)));
    Equal(Expression.Rational(1), Expression.Pow(e, Expression.Rational(0)));
    Equal(pi.GetHashCode(), piRestored.GetHashCode());
});

Check("floating-point inputs use exact binary rationals for supported arithmetic", () =>
{
    var left = Expression.Constant(0.1);
    var right = Expression.Constant(0.2);
    var sum = left + right;
    var expected = ExactRational.FromDoubleExact(0.1) + ExactRational.FromDoubleExact(0.2);
    Equal(expected, sum.ExactRationalValue!.Value);
    Equal(true, sum.IsApproximate);
    Equal(0.1 + 0.2, sum.Evaluate());

    var product = left * right;
    Equal(ExactRational.FromDoubleExact(0.1) * ExactRational.FromDoubleExact(0.2),
        product.ExactRationalValue!.Value);
    Equal(true, product.IsApproximate);
});

Check("approximate-origin rational values do not collapse after double rounding", () =>
{
    var one = Expression.Constant(1);
    var roundedSum = one + Expression.Constant(double.Epsilon);
    Equal(1d, roundedSum.Evaluate());
    Equal(false, one.Equals(roundedSum));
    Equal(2, new HashSet<Expression> { one, roundedSum }.Count);
    Equal(2, new[] { one, roundedSum }.Distinct().Count());
});

Check("roots of floating-point inputs preserve exact represented values", () =>
{
    var exactRepresentedRoot = Expression.Apply("Sqrt", Expression.Constant(4));
    Equal(true, exactRepresentedRoot.IsApproximate);
    Equal(Expression.Rational(2), Expression.Rational(exactRepresentedRoot.ExactRationalValue!.Value.Numerator,
        exactRepresentedRoot.ExactRationalValue.Value.Denominator));
    Near(2, exactRepresentedRoot.Evaluate());

    var irrationalRoot = Expression.Apply("Sqrt", Expression.Constant(2));
    Equal(ExpressionKind.Function, irrationalRoot.Kind);
    Equal(true, irrationalRoot.Arguments![0].IsApproximate);
    Near(Math.Sqrt(2), irrationalRoot.Evaluate());
});

Check("elementary functions preserve rational special values exactly", () =>
{
    Equal(Expression.Rational(0), Expression.Apply("Sin", Expression.Rational(0)));
    Equal(Expression.Rational(1), Expression.Apply("Cos", Expression.Rational(0)));
    Equal(Expression.Rational(0), Expression.Apply("Tan", Expression.Rational(0)));
    Equal(Expression.Rational(1), Expression.Apply("Exp", Expression.Rational(0)));
    Equal(Expression.Rational(1), Expression.Apply("Exp2", Expression.Rational(0)));
    Equal(Expression.Rational(0), Expression.Apply("Log", Expression.Rational(1)));
    Equal(Expression.Rational(1), Expression.Apply("Log2", Expression.Rational(2)));
    Equal(Expression.Rational(1), Expression.Apply("Log10", Expression.Rational(10)));
});

Check("non-rational constant function results remain symbolic until evaluation", () =>
{
    var sine = Expression.Apply("Sin", Expression.Rational(1));
    var exponential = Expression.Apply("Exp", Expression.Rational(1));
    Equal(ExpressionKind.Function, sine.Kind);
    Equal(ExpressionKind.Function, exponential.Kind);
    Equal(ExpressionKind.Function, sine.Simplify().Kind);
    Near(Math.Sin(1), sine.Evaluate());
    Near(Math.E, exponential.Evaluate());

    var squareRoot = Expression.Apply("Sqrt", Expression.Rational(2));
    Equal(ExpressionKind.Function, squareRoot.Kind);
    Near(Math.Sqrt(2), squareRoot.Evaluate());
});

Check("angle conversions use symbolic pi rather than a rounded pi coefficient", () =>
{
    var x = Expression.Variable("symbolic-angle-x");
    var degrees = Expression.Apply("DegreesToRadians", x);
    var radians = Expression.Apply("RadiansToDegrees", x);
    Equal(x * Expression.Pi() / Expression.Rational(180), degrees);
    Equal(x * Expression.Rational(180) / Expression.Pi(), radians);
    Equal(Expression.Pi(), Expression.Apply("DegreesToRadians", Expression.Rational(180)));
    Near(180, Expression.Apply("RadiansToDegrees", Expression.Pi()).Evaluate());
});


Check("GUID variable contexts distinguish same-name variables and substitute only the selected identity", () =>
{
    var first = new ExpressionVariableContext(Guid.NewGuid(), "x");
    var second = new ExpressionVariableContext(Guid.NewGuid(), "x");
    var x1 = Expression.Variable(first.Identifier);
    var x2 = Expression.Variable(second.Identifier);
    Equal(false, x1.Equals(x2));

    var expression = Expression.Pow(x1, Expression.Rational(2)) + x2;
    var substituted = ExpressionCalculus.Substitute(expression, first, Expression.Rational(3));
    Near(11, substituted.Evaluate(new Dictionary<string, double> { [second.Identifier] = 2 }));
});

Check("GUID variable differentiation applies polynomial and chain rules", () =>
{
    var context = new ExpressionVariableContext(Guid.NewGuid(), "x");
    var x = Expression.Variable(context.Identifier);
    var expression = Expression.Pow(x, Expression.Rational(3)) + Expression.Rational(2) * x;
    var derivative = ExpressionCalculus.Differentiate(expression, context);
    Near(14, derivative.Evaluate(new Dictionary<string, double> { [context.Identifier] = 2 }));
});

Check("indefinite integration handles polynomial powers and affine trigonometric functions", () =>
{
    var context = new ExpressionVariableContext(Guid.NewGuid(), "x");
    var x = Expression.Variable(context.Identifier);
    var polynomialIntegral = ExpressionCalculus.Integrate(Expression.Pow(x, Expression.Rational(2)), context);
    Near(8d / 3d, polynomialIntegral.Evaluate(new Dictionary<string, double> { [context.Identifier] = 2 }));

    var sineIntegral = ExpressionCalculus.Integrate(
        Expression.Apply("Sin", Expression.Rational(2) * x + Expression.Rational(1)), context);
    var derivative = ExpressionCalculus.Differentiate(sineIntegral, context);
    Near(Math.Sin(5), derivative.Evaluate(new Dictionary<string, double> { [context.Identifier] = 2 }));
});

Check("unassigned GUID variables fail numeric evaluation until substituted", () =>
{
    var context = new ExpressionVariableContext(Guid.NewGuid(), "x");
    var expression = Expression.Variable(context.Identifier) + Expression.Rational(1);
    var threw = false;
    try
    {
        _ = expression.Evaluate();
    }
    catch (InvalidOperationException)
    {
        threw = true;
    }
    Equal(true, threw);
    Near(5, ExpressionCalculus.Substitute(expression, context, Expression.Rational(4)).Evaluate());
});


Check("variable context equality depends on GUID rather than the editable display name", () =>
{
    var id = Guid.NewGuid();
    var original = new ExpressionVariableContext(id, "x");
    var renamed = new ExpressionVariableContext(id, "position");
    Equal(original, renamed);
    Equal(original.Identifier, renamed.Identifier);
});


Check("trigonometric product expansion remains integrable after expression normalization", () =>
{
    var context = new ExpressionVariableContext(Guid.NewGuid(), "x");
    var x = Expression.Variable(context.Identifier);
    var sineCosine = Expression.Apply("Sin", x) * Expression.Apply("Cos", x);
    var cosineSquare = Expression.Pow(Expression.Apply("Cos", x), Expression.Rational(2));

    var productIntegral = ExpressionCalculus.Integrate(sineCosine, context);
    var squareIntegral = ExpressionCalculus.Integrate(cosineSquare, context);
    var values = new Dictionary<string, double> { [context.Identifier] = 0.7 };
    Near(Math.Sin(0.7) * Math.Cos(0.7), ExpressionCalculus.Differentiate(productIntegral, context).Evaluate(values));
    Near(Math.Cos(0.7) * Math.Cos(0.7), ExpressionCalculus.Differentiate(squareIntegral, context).Evaluate(values));
});


Check("AngouriMath integration by parts handles a variable times an exponential", () =>
{
    var context = new ExpressionVariableContext(Guid.NewGuid(), "x");
    var x = Expression.Variable(context.Identifier);
    var integrand = x * Expression.Apply("Exp", x);
    var primitive = ExpressionCalculus.Integrate(integrand, context);
    var derivative = ExpressionCalculus.Differentiate(primitive, context);
    var values = new Dictionary<string, double> { [context.Identifier] = 0.4 };
    Near(integrand.Evaluate(values), derivative.Evaluate(values));
});

Check("AngouriMath substitution handles a nonlinear inner argument", () =>
{
    var context = new ExpressionVariableContext(Guid.NewGuid(), "x");
    var x = Expression.Variable(context.Identifier);
    var integrand = Expression.Rational(2) * x *
                    Expression.Apply("Cos", Expression.Pow(x, Expression.Rational(2)));
    var primitive = ExpressionCalculus.Integrate(integrand, context);
    var derivative = ExpressionCalculus.Differentiate(primitive, context);
    var values = new Dictionary<string, double> { [context.Identifier] = 0.7 };
    Near(integrand.Evaluate(values), derivative.Evaluate(values));
});

Check("AngouriMath integrates a basic irreducible quadratic rational function", () =>
{
    var context = new ExpressionVariableContext(Guid.NewGuid(), "x");
    var x = Expression.Variable(context.Identifier);
    var integrand = Expression.Rational(1) /
                    (Expression.Pow(x, Expression.Rational(2)) + Expression.Rational(1));
    var primitive = ExpressionCalculus.Integrate(integrand, context);
    var derivative = ExpressionCalculus.Differentiate(primitive, context);
    var values = new Dictionary<string, double> { [context.Identifier] = 0.6 };
    Near(integrand.Evaluate(values), derivative.Evaluate(values));
});


Check("non-elementary integrals remain explicitly unsupported", () =>
{
    var context = new ExpressionVariableContext(Guid.NewGuid(), "x");
    var x = Expression.Variable(context.Identifier);
    var integrand = Expression.Apply("Exp", Expression.Pow(x, Expression.Rational(2)));
    var threw = false;
    try
    {
        _ = ExpressionCalculus.Integrate(integrand, context);
    }
    catch (NotSupportedException)
    {
        threw = true;
    }
    Equal(true, threw);
});

Check("AngouriMath formatter evaluates rational powers at arbitrary precision", () =>
{
    var squareRoot = Expression.Pow(Expression.Rational(2), Expression.Rational(1, 2));
    Equal("1.4142135624", ExpressionDecimalFormatter.Format(squareRoot, 10));

    var cubeRoot = Expression.Pow(Expression.Rational(2), Expression.Rational(1, 3));
    Equal("1.2599210499", ExpressionDecimalFormatter.Format(cubeRoot, 10));

    var negativeCubeRoot = Expression.Pow(Expression.Rational(-8), Expression.Rational(1, 3));
    Equal("-2.0000000000", ExpressionDecimalFormatter.Format(negativeCubeRoot, 10));
});

Check("AngouriMath formatter evaluates function powers and assigned variables", () =>
{
    var cosine = Expression.Apply("Cos", Expression.Variable("x", 0.5));
    var powered = Expression.Pow(cosine, Expression.Rational(2));
    Equal("0.7701511529", ExpressionDecimalFormatter.Format(powered, 10));

    var assignedExponent = Expression.Pow(Expression.Rational(3), Expression.Variable("exponent", 2));
    Equal("9.0000000000", ExpressionDecimalFormatter.Format(assignedExponent, 10));
});

Check("AngouriMath formatter preserves exact binary32 input values", () =>
{
    var input = (Expression)new ExpressionPortAdapter()
        .ConvertLocalValue(0.1f, typeof(Expression), null)!;
    Equal("0.100000001490116119384765625", ExpressionDecimalFormatter.Format(input, 27));
});

Check("symbolic pi remains distinct from the binary32 approximation of pi", () =>
{
    var floatPi = (Expression)new ExpressionPortAdapter()
        .ConvertLocalValue(MathF.PI, typeof(Expression), null)!;
    Equal("3.1415927410125732421875", ExpressionDecimalFormatter.Format(floatPi, 22));
    Equal("3.1415926535897932384626", ExpressionDecimalFormatter.Format(Expression.Pi(), 22));
});

Check("AngouriMath formatter preserves exact binary64 input values", () =>
{
    Equal("0.1000000000000000055511151",
        ExpressionDecimalFormatter.Format(Expression.Constant(0.1), 25));
});

Check("arbitrary-precision pi and e match independent 200-digit references across precision changes", () =>
{
    const string expectedPi =
        "3.14159265358979323846264338327950288419716939937510582097494459230781640628620899862803482534211706798214808651328230664709384460955058223172535940812848111745028410270193852110555964462294895493038196";
    const string expectedE =
        "2.71828182845904523536028747135266249775724709369995957496696762772407663035354759457138217852516642742746639193200305992181741359662904357290033429526059563073813232862794349076323382988075319525101901";

    Equal(expectedPi, ExpressionDecimalFormatter.Format(Expression.Pi(), 200));
    Equal(expectedE, ExpressionDecimalFormatter.Format(Expression.Euler(), 200));
    Equal("3.1415926535897932384626433832795028841971693993751058209749445923078164062862089986280348253421170680",
        ExpressionDecimalFormatter.Format(Expression.Pi(), 100));
    Equal("2.7182818284590452353602874713526624977572470936999595749669676277240766303535475945713821785251664274",
        ExpressionDecimalFormatter.Format(Expression.Euler(), 100));
    Equal(expectedPi, ExpressionDecimalFormatter.Format(Expression.Pi(), 200));
    Equal(expectedE, ExpressionDecimalFormatter.Format(Expression.Euler(), 200));
});

Check("arbitrary-precision square root matches an independent 100-digit reference", () =>
{
    Equal("1.4142135623730950488016887242096980785696718753769480731766797379907324784621070388503875343276415727",
        ExpressionDecimalFormatter.Format(
            Expression.Apply("Sqrt", Expression.Rational(2)), 100));
});

Check("number-to-string formatting exceeds the former 10000-digit limit", () =>
{
    const int digits = 12000;
    var result = ExpressionDecimalFormatter.Format(Expression.Rational(1, 7), digits);
    Equal(digits + 2, result.Length);
    Equal("0." + string.Concat(Enumerable.Repeat("142857", digits / 6)), result);
});

Check("number-to-string formatting preserves values at very small decimal scales", () =>
{
    var denominator = System.Numerics.BigInteger.Pow(10, 200);
    var result = ExpressionDecimalFormatter.Format(Expression.Rational(1, denominator), 210);
    Equal("0." + new string('0', 199) + "1" + new string('0', 10), result);
});

Check("number-to-string formatting supports integer parts beyond 100 digits", () =>
{
    var integer = System.Numerics.BigInteger.Pow(10, 150) + 123;
    Equal(integer.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ExpressionDecimalFormatter.Format(Expression.Rational(integer), 0));

    var expected = (System.Numerics.BigInteger.Pow(10, 150) + 126)
        .ToString(System.Globalization.CultureInfo.InvariantCulture) + ".14159265358979323846";
    Equal(expected, ExpressionDecimalFormatter.Format(
        Expression.Rational(integer) + Expression.Pi(), 20));
});

Check("decimal formatting refines precision when subtraction cancels leading digits", () =>
{
    var large = Expression.Rational(System.Numerics.BigInteger.Pow(10, 200));
    var expression = Expression.Apply("Sqrt", large + Expression.Rational(1)) -
                     Expression.Apply("Sqrt", large);
    var expected = "0." + new string('0', 100) + "5" + new string('0', 9);
    Equal(expected, ExpressionDecimalFormatter.Format(expression, 110));
});

Check("power(sin(mul(div(7,24), pi())), 2) matches its exact algebraic value", () =>
{
    var angle = Expression.Rational(7, 24) * Expression.Pi();
    var expression = Expression.Pow(Expression.Sin(angle), Expression.Rational(2));
    var exactEquivalent =
        (Expression.Rational(4) -
         Expression.Apply("Sqrt", Expression.Rational(2)) +
         Expression.Apply("Sqrt", Expression.Rational(6))) / Expression.Rational(8);

    Equal("0.6294095225512603811744494188120241641745344506599652569070016036575284873744009984611839873471248328",
        ExpressionDecimalFormatter.Format(expression, 100));
    Equal("0.62940952255126038117444941881202416417453445065996525690700160365752848737440099846118398734712483276044759437446273651249175367549837751612270780676716784017696126020002137231147876934621987352036373",
        ExpressionDecimalFormatter.Format(expression, 200));
    Equal(
        ExpressionDecimalFormatter.Format(exactEquivalent, 200),
        ExpressionDecimalFormatter.Format(expression, 200));
});

Check("math constants node values retain symbolic and algebraic precision through an Expression port", () =>
{
    var adapter = new ExpressionPortAdapter();
    Expression Connect(Expression value) =>
        (Expression)adapter.ConvertConnectedValue(value, typeof(Expression), null, typeof(Expression), null)!;

    Equal("3.1415926535897932384626433832795028841971693993751058209749445923078164062862089986280348253421170680",
        ExpressionDecimalFormatter.Format(Connect(MathematicalConstants.Pi), 100));
    Equal("6.2831853071795864769252867665590057683943387987502116419498891846156328125724179972560696506842341360",
        ExpressionDecimalFormatter.Format(Connect(MathematicalConstants.Tau), 100));
    Equal("2.7182818284590452353602874713526624977572470936999595749669676277240766303535475945713821785251664274",
        ExpressionDecimalFormatter.Format(Connect(MathematicalConstants.E), 100));
    Equal("1.6180339887498948482045868343656381177203091798057628621354486227052604628189024497072072041893911375",
        ExpressionDecimalFormatter.Format(Connect(MathematicalConstants.Phi), 100));
    Equal("1.4142135623730950488016887242096980785696718753769480731766797379907324784621070388503875343276415727",
        ExpressionDecimalFormatter.Format(Connect(MathematicalConstants.Sqrt2), 100));
    Equal(ExpressionKind.SymbolicConstant, MathematicalConstants.Pi.Kind);
    Equal(ExpressionKind.SymbolicConstant, MathematicalConstants.E.Kind);
});


Check("large multiplication chains avoid recursive eager normalization and preserve evaluation", () =>
{
    const int factorCount = 256;
    const double factorValue = 1.0005;
    var values = new Dictionary<string, double>();
    Expression product = Expression.Variable("bounded-factor-0");
    values["bounded-factor-0"] = factorValue;

    for (var i = 1; i < factorCount; i++)
    {
        var name = $"bounded-factor-{i}";
        values[name] = factorValue;
        product *= Expression.Variable(name);
    }

    Near(Math.Pow(factorValue, factorCount), product.Evaluate(values), 1e-9);
    Equal(true, ReferenceEquals(product, product.Simplify()));
});


Check("small polynomial powers retain the existing distributive simplification", () =>
{
    var x = Expression.Variable("small-polynomial-x");
    var y = Expression.Variable("small-polynomial-y");
    var square = Expression.Pow(x + y, Expression.Rational(2));
    var values = new Dictionary<string, double>
    {
        ["small-polynomial-x"] = 0.25,
        ["small-polynomial-y"] = 0.75
    };

    Equal(ExpressionKind.Add, square.Kind);
    Near(1.0, square.Evaluate(values));
});

Check("large polynomial powers remain compact instead of expanding into hundreds of terms", () =>
{
    var x = Expression.Variable("bounded-polynomial-x");
    var y = Expression.Variable("bounded-polynomial-y");
    var sum = x + y;
    var power = Expression.Pow(sum, Expression.Rational(8));
    var values = new Dictionary<string, double>
    {
        ["bounded-polynomial-x"] = 0.375,
        ["bounded-polynomial-y"] = 0.4
    };

    Equal(ExpressionKind.Power, power.Kind);
    Near(Math.Pow(0.775, 8), power.Evaluate(values));
    Equal(true, ReferenceEquals(power, power.Simplify()));
});

Check("large additive chains avoid repeated full-tree collection and preserve evaluation", () =>
{
    const int termCount = 256;
    const double termValue = 0.125;
    var values = new Dictionary<string, double>();
    Expression sum = Expression.Rational(0);

    for (var i = 0; i < termCount; i++)
    {
        var name = $"bounded-sum-term-{i}";
        values[name] = termValue;
        sum += Expression.Variable(name);
    }

    Near(termCount * termValue, sum.Evaluate(values), 1e-9);
    Equal(true, ReferenceEquals(sum, sum.Simplify()));
});

Console.WriteLine($"Completed {passed} expression regression checks.");
