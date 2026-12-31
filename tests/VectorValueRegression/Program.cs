using System.Numerics;
using Newtonsoft.Json;
using Node.Graph.Port;
using Node.ValueTypes;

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

void Near(double expected, double actual, double tolerance = 1e-9)
{
    if (!double.IsFinite(expected) || !double.IsFinite(actual) ||
        !double.IsFinite(tolerance) || tolerance < 0 ||
        Math.Abs(expected - actual) > tolerance)
        throw new Exception($"Expected approximately {expected}; actual {actual}");
}

void SequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual)
{
    if (!expected.SequenceEqual(actual))
        throw new Exception($"Expected [{string.Join(", ", expected)}]; actual [{string.Join(", ", actual)}]");
}

void Throws<TException>(Action action) where TException : Exception
{
    try
    {
        action();
    }
    catch (TException)
    {
        return;
    }

    throw new Exception($"Expected {typeof(TException).Name}.");
}

Check("component arrays are copied on construction and access", () =>
{
    var source = new[] { 1d, 2d };
    var vector = new VectorValue(source);
    source[0] = 99;
    var returned = vector.Components;
    returned[1] = 99;
    SequenceEqual(new[] { 1d, 2d }, vector.Components);
});

Check("component names are stable and unique", () =>
{
    var vector = new VectorValue([1d, 2d, 3d, 4d, 5d]);
    SequenceEqual(new[] { "X", "Y", "Z", "W", "C5" }, vector.ComponentNames);
    var expanded = new VectorValue([1d, 2d, 3d, 4d]).AddComponent(5d).AddComponent(6d);
    SequenceEqual(new[] { "X", "Y", "Z", "W", "C5", "C6" }, expanded.ComponentNames);
    Throws<ArgumentException>(() => new VectorValue([1d, 2d], ["X", "X"]));
});

Check("component edits return new vectors without mutating the original", () =>
{
    var original = new VectorValue([1d, 2d], ["east", "north"]);
    var changed = original.WithComponent(0, 3d).WithComponentName(1, "up");
    var expanded = changed.AddComponent(4d, "depth");
    var reduced = expanded.RemoveComponent(0);
    SequenceEqual(new[] { 1d, 2d }, original.Components);
    SequenceEqual(new[] { 3d, 2d }, changed.Components);
    SequenceEqual(new[] { 2d, 4d }, reduced.Components);
    SequenceEqual(new[] { "up", "depth" }, reduced.ComponentNames);
});

Check("local vector values inherit the destination port context", () =>
{
    var position = VectorContext.Position("local", "px", 2);
    var fromLegacy = (VectorValue)VectorValueConversion.ConvertLocalValue(
        new Vector2(3f, 4f), typeof(VectorValue), position)!;
    Equal(true, fromLegacy.Context.HasSameMeaning(position));
    SequenceEqual(new[] { 3d, 4d }, fromLegacy.Components);

    var restored = (VectorValue)VectorValueConversion.ConvertLocalValue(
        new VectorValue([5d, 6d], context: VectorContext.Position("local", "px", 2).WithComponentCount(null)),
        typeof(VectorValue), position)!;
    SequenceEqual(new[] { 5d, 6d }, restored.Components);
});

Check("dimension-constrained contexts prevent component-count changes", () =>
{
    var vector = new VectorValue([1d, 2d], context: VectorContext.Generic.WithComponentCount(2));
    Throws<InvalidOperationException>(() => vector.AddComponent(3d));
    Throws<InvalidOperationException>(() => vector.RemoveComponent(0));
    Throws<ArgumentException>(() => new VectorValue([1d, 2d, 3d], context: VectorContext.Generic.WithComponentCount(2)));
});

Check("legacy Vector2 widens to a generic VectorValue without changing components", () =>
{
    Equal(PortCompatibility.Compatible,
        PortTypeCompatibility.Evaluate(typeof(Vector2), typeof(VectorValue)));
    var converted = (VectorValue)VectorValueConversion.ConvertConnectedValue(
        new Vector2(1.25f, -2.5f), typeof(Vector2), null, typeof(VectorValue), null)!;
    SequenceEqual(new[] { (double)1.25f, (double)-2.5f }, converted.Components);
    SequenceEqual(new[] { "X", "Y" }, converted.ComponentNames);
    Equal(3, converted.AddComponent(3d).Count);
});

Check("legacy Vector3 widens to a three-component VectorValue", () =>
{
    var converted = (VectorValue)VectorValueConversion.ConvertConnectedValue(
        new Vector3(1f, 2f, 3f), typeof(Vector3), null, typeof(VectorValue), null)!;
    SequenceEqual(new[] { 1d, 2d, 3d }, converted.Components);
});

Check("VectorValue narrows to Vector2 only when the dimension is declared", () =>
{
    var context = VectorContext.Generic.WithComponentCount(2);
    Equal(PortCompatibility.ValueMayChange,
        PortTypeCompatibility.Evaluate(typeof(VectorValue), typeof(Vector2), VectorValuePortAdapter.Encode(context), null));
    var converted = (Vector2)VectorValueConversion.ConvertConnectedValue(
        new VectorValue([1.5d, 2.5d], context: context),
        typeof(VectorValue), context, typeof(Vector2), null)!;
    Equal(new Vector2(1.5f, 2.5f), converted);
    Equal(PortCompatibility.Incompatible,
        PortTypeCompatibility.Evaluate(typeof(VectorValue), typeof(Vector2)));
});

Check("semantic context changes require an explicit operation", () =>
{
    var position = VectorContext.Position("local", "px", 2);
    var offset = VectorContext.Offset("local", "px", 2);
    var vector = new VectorValue([4d, 8d], context: position);
    var converted = vector.WithContext(offset);
    SequenceEqual(vector.Components, converted.Components);
    Equal(false, converted.Context.HasSameMeaning(vector.Context));
    Equal(true, VectorContextCompatibility.ArePortContextsCompatible(
        typeof(VectorValue), typeof(VectorValue), position, position));
    Equal(false, VectorContextCompatibility.ArePortContextsCompatible(
        typeof(VectorValue), typeof(VectorValue), position, offset));
});

Check("VectorValue carries its own context through an unconstrained vector port", () =>
{
    var position = VectorContext.Position("world", "px", 2);
    var value = new VectorValue([10d, 20d], context: position);
    Equal(PortCompatibility.Compatible,
        PortTypeCompatibility.Evaluate(typeof(VectorValue), typeof(VectorValue)));
    Equal(PortCompatibility.Incompatible,
        PortTypeCompatibility.Evaluate(typeof(VectorValue), typeof(VectorValue), null, VectorValuePortAdapter.Encode(position)));
    var passed = (VectorValue)VectorValueConversion.ConvertConnectedValue(
        value, typeof(VectorValue), null, typeof(VectorValue), null)!;
    var local = (VectorValue)VectorValueConversion.ConvertLocalValue(
        value, typeof(VectorValue), null)!;
    Equal(true, ReferenceEquals(value, passed));
    Equal(true, ReferenceEquals(value, local));
    Equal(true, passed.Context.HasSameMeaning(position));
    SequenceEqual(value.Components, passed.Components);
});

Check("semantic contexts prevent position and offset connections", () =>
{
    var position = VectorContext.Position("local", "px", 2);
    var offset = VectorContext.Offset("local", "px", 2);
    Equal(PortCompatibility.Incompatible,
        PortTypeCompatibility.Evaluate(typeof(VectorValue), typeof(VectorValue), VectorValuePortAdapter.Encode(position), VectorValuePortAdapter.Encode(offset)));
    Throws<InvalidOperationException>(() => VectorValueConversion.ConvertConnectedValue(
        new VectorValue([1d, 2d], context: position),
        typeof(VectorValue), position, typeof(VectorValue), offset));
});

Check("component-count mismatches are rejected before runtime conversion", () =>
{
    var two = VectorContext.Generic.WithComponentCount(2);
    var three = VectorContext.Generic.WithComponentCount(3);
    Equal(PortCompatibility.Incompatible,
        PortTypeCompatibility.Evaluate(typeof(VectorValue), typeof(VectorValue), VectorValuePortAdapter.Encode(two), VectorValuePortAdapter.Encode(three)));
});

Check("vector serialization preserves values, component names, and semantic context", () =>
{
    var context = VectorContext.ColorSpace("sRGB", 4, encoding: "gamma-encoded", whitePoint: "D65");
    var vector = new VectorValue([0.1d, 0.2d, 0.3d, 1d], ["R", "G", "B", "A"], context);
    var json = JsonConvert.SerializeObject(vector);
    var restored = JsonConvert.DeserializeObject<VectorValue>(json)!;
    SequenceEqual(vector.Components, restored.Components);
    SequenceEqual(vector.ComponentNames, restored.ComponentNames);
    Equal(true, vector.Context.HasSameMeaning(restored.Context));
    Equal(vector.Context.ComponentCount, restored.Context.ComponentCount);
});

Check("generalized vector math supports arbitrary dimensions", () =>
{
    var context = VectorContext.Generic.WithComponentCount(4);
    var a = new VectorValue([1d, 2d, 3d, 4d], ["X", "Y", "Z", "W"], context);
    var b = new VectorValue([4d, 3d, 2d, 1d], ["X", "Y", "Z", "W"], context);
    SequenceEqual(new[] { 5d, 5d, 5d, 5d }, VectorValueMath.Add(a, b).Components);
    SequenceEqual(new[] { -3d, -1d, 1d, 3d }, VectorValueMath.Subtract(a, b).Components);
    Equal(20d, VectorValueMath.Dot(a, b));
    Equal(Math.Sqrt(30d), VectorValueMath.Length(a));
    SequenceEqual(new[] { 0.5d, 1d, 1.5d, 2d }, VectorValueMath.Scale(a, 0.5d).Components);
    var normalized = VectorValueMath.Normalize(a);
    Equal(4, normalized.Count);
    Near(1d, VectorValueMath.Length(normalized));
});

Check("vector geometric operations preserve dimensions and component metadata", () =>
{
    var context = VectorContext.Generic.WithComponentCount(3);
    var a = new VectorValue([1d, 0d, 0d], ["X", "Y", "Z"], context);
    var b = new VectorValue([0d, 1d, 0d], ["X", "Y", "Z"], context);
    SequenceEqual(new[] { 0d, 0d, 1d }, VectorValueMath.Cross(a, b).Components);
    SequenceEqual(new[] { 1d, 0d, 0d }, VectorValueMath.Reflect(a, b).Components);
    SequenceEqual(new[] { 0d, 0d, 0d }, VectorValueMath.Project(a, b).Components);
    var rotated = VectorValueMath.Rotate3D(a, b, 90d);
    Near(0d, rotated[0]);
    Near(0d, rotated[1]);
    Near(-1d, rotated[2]);
});

Check("geometric vector operations zero-pad missing required components", () =>
{
    var rotated2D = VectorValueMath.Rotate2D(
        new VectorValue([1d]),
        VectorValueMath.Zero(2),
        90d);
    Near(0d, rotated2D[0]);
    Near(1d, rotated2D[1]);

    var rotated3D = VectorValueMath.Rotate3D(
        new VectorValue([1d, 0d]),
        new VectorValue([0d, 0d, 1d]),
        90d);
    Near(0d, rotated3D[0]);
    Near(1d, rotated3D[1]);
    Near(0d, rotated3D[2]);

    SequenceEqual(new[] { 0d, 0d, 1d }, VectorValueMath.Cross(
        new VectorValue([1d, 0d]),
        new VectorValue([0d, 1d])).Components);

    SequenceEqual(new[] { 2d, 1d }, VectorValueMath.Clamp2D(
        new VectorValue([3d]), 0d, 1d, 2d, 4d).Components);
});

Check("two-dimensional vector operations retain the declared context", () =>
{
    var context = VectorContext.Generic.WithComponentCount(2);
    var value = new VectorValue([1d, 0d], ["X", "Y"], context);
    var center = VectorValueMath.Zero(2);
    var rotated = VectorValueMath.Rotate2D(value, center, 90d);
    Equal(true, rotated.Context.HasSameMeaning(context));
    Equal(2, rotated.Count);
});

Check("binary vector operations zero-pad to the larger component count", () =>
{
    var two = new VectorValue([1d, 2d]);
    var four = new VectorValue([10d, 20d, 30d, 40d]);
    SequenceEqual(new[] { 11d, 22d, 30d, 40d }, VectorValueMath.Add(two, four).Components);
    SequenceEqual(new[] { -9d, -18d, -30d, -40d }, VectorValueMath.Subtract(two, four).Components);
    Equal(50d, VectorValueMath.Dot(two, four));
    Equal(4, VectorValueMath.Lerp(two, four, 0.5d).Count);
    Equal(4, VectorValueMath.Reflect(two, four).Count);
    Equal(4, VectorValueMath.Project(two, four).Count);
});

Check("vector resizing uses the requested fill value and retains existing component names", () =>
{
    var source = new VectorValue([1d, 2d], ["east", "north"]);
    var expanded = VectorValueMath.Resize(source, 4, 7.5d);
    SequenceEqual(new[] { 1d, 2d, 7.5d, 7.5d }, expanded.Components);
    SequenceEqual(new[] { "east", "north", "Z", "W" }, expanded.ComponentNames);
    var reduced = VectorValueMath.Resize(expanded, 1, 0d);
    SequenceEqual(new[] { 1d }, reduced.Components);
    SequenceEqual(new[] { "east" }, reduced.ComponentNames);
});

Check("two-dimensional cross product zero-pads unequal vector dimensions", () =>
{
    Equal(-2d, VectorValueMath.Cross2D(
        new VectorValue([1d]),
        new VectorValue([0d, -2d, 5d])));
});

Check("object input ports accept specialized values without adapter conversion", () =>
{
    var context = VectorContext.Position("preview", "px", 2);
    var portContext = VectorValuePortAdapter.Encode(context);
    var value = new VectorValue([3d, 4d], context: context);

    Equal(PortCompatibility.Compatible,
        PortTypeCompatibility.Evaluate(typeof(VectorValue), typeof(object), portContext, null));
    var passed = PortValueAdapterRegistry.ConvertConnectedValue(
        value, typeof(VectorValue), portContext, typeof(object), null);
    Equal(true, ReferenceEquals(value, passed));
});

Check("non-vector compatibility and value forwarding remain unchanged", () =>
{
    Equal(PortCompatibility.Compatible,
        PortTypeCompatibility.Evaluate(typeof(string), typeof(string)));
    Equal("unchanged", (string)VectorValueConversion.ConvertConnectedValue(
        "unchanged", typeof(string), null, typeof(string), null)!);
    Equal(PortCompatibility.Incompatible,
        PortTypeCompatibility.Evaluate(typeof(VectorValue), typeof(string)));
});

Check("generic port infrastructure delegates vector behavior through the adapter registry", () =>
{
    var context = VectorContext.Position("world", "px", 2);
    var portContext = VectorValuePortAdapter.Encode(context);
    var restoredContext = JsonConvert.DeserializeObject<Node.Graph.Port.PortContext>(
        JsonConvert.SerializeObject(portContext))!;
    Equal(portContext, restoredContext);

    var converted = (VectorValue)PortValueAdapterRegistry.ConvertConnectedValue(
        new Vector2(7f, 9f), typeof(Vector2), portContext, typeof(VectorValue), portContext)!;
    Equal(true, converted.Context.HasSameMeaning(context));
    SequenceEqual(new[] { 7d, 9d }, converted.Components);
    Throws<InvalidOperationException>(() => VectorValueConversion.ConvertConnectedValue(
        new VectorValue([7d, 9d], context: context), typeof(Vector2), context,
        typeof(VectorValue), context));

    var adapter = new VectorValuePortAdapter();
    adapter.ValidatePort(typeof(Vector2), portContext);
    Throws<ArgumentException>(() => adapter.ValidatePort(typeof(Vector2),
        VectorValuePortAdapter.Encode(VectorContext.Generic.WithComponentCount(3))));
    Throws<ArgumentException>(() => adapter.ValidatePort(typeof(string), portContext));

    var offsetContext = VectorValuePortAdapter.Encode(VectorContext.Offset("world", "px", 2));
    Equal(PortCompatibility.Incompatible, PortTypeCompatibility.Evaluate(
        typeof(Vector2), typeof(Vector2), portContext, offsetContext));
    Throws<InvalidOperationException>(() => PortValueAdapterRegistry.ConvertConnectedValue(
        new Vector2(1f, 2f), typeof(Vector2), portContext, typeof(Vector2), offsetContext));

    Equal("unchanged", (string)PortValueAdapterRegistry.ConvertLocalValue(
        "unchanged", typeof(string), null)!);
    Equal(PortCompatibility.Incompatible,
        PortTypeCompatibility.Evaluate(typeof(Vector2), typeof(Vector3)));
    Throws<InvalidOperationException>(() => PortValueAdapterRegistry.ConvertLocalValue(
        new Vector3(1f, 2f, 3f), typeof(Vector2), null));

    var unknownContext = new PortContext("unregistered-provider", "{}");
    Equal(PortCompatibility.Incompatible, PortTypeCompatibility.Evaluate(
        typeof(double), typeof(double), unknownContext, unknownContext));
    Equal(PortCompatibility.Incompatible, PortTypeCompatibility.Evaluate(
        typeof(VectorValue), typeof(VectorValue), portContext, unknownContext));
    Throws<InvalidOperationException>(() => PortValueAdapterRegistry.ConvertConnectedValue(
        new VectorValue([1d, 2d], context: context), typeof(VectorValue), portContext,
        typeof(VectorValue), unknownContext));
    Throws<InvalidOperationException>(() => PortValueAdapterRegistry.ValidatePort(typeof(double), unknownContext));
    Throws<InvalidOperationException>(() => PortValueAdapterRegistry.ConvertLocalValue(
        1d, typeof(double), unknownContext));
});


Check("symbolic expressions preserve the expression tree and evaluate on demand", () =>
{
    var x = Expression.Variable("x");
    var expression = Expression.Constant(1) + Expression.Pow(Expression.Cos(x), Expression.Constant(2));
    Equal(ExpressionKind.Add, expression.Kind);
    Equal(2d, expression.Evaluate(new Dictionary<string, double> { ["x"] = 0d }));
    Near(1d, expression.Evaluate(new Dictionary<string, double> { ["x"] = Math.PI / 2 }));
    Equal("x", x.ToString());
    var bound = Expression.Variable("bound", 2);
    var symbolicDouble = bound + bound;
    Equal(ExpressionKind.Multiply, symbolicDouble.Kind);
    Near(4, symbolicDouble.Evaluate());
    Near(6, symbolicDouble.Evaluate(new Dictionary<string, double> { ["bound"] = 3 }));
});

Check("symbolic expressions simplify constants and trigonometric identities exactly", () =>
{
    var x = Expression.Variable("x");
    var sinSquared = Expression.Pow(Expression.Sin(x), Expression.Constant(2));
    var cosSquared = Expression.Pow(Expression.Cos(x), Expression.Constant(2));
    var identity = sinSquared + cosSquared;
    Equal(true, identity.IsConstant);
    Equal(1d, identity.Evaluate());
    Equal(x, x + Expression.Constant(0));
    Equal(Expression.Constant(0), x * Expression.Constant(0));
    Equal(Expression.Rational(0), x * Expression.Rational(0));
    var zeroPowerOfUnknown = Expression.Pow(x, Expression.Constant(0));
    Equal(ExpressionKind.Power, zeroPowerOfUnknown.Kind);
    Equal(Expression.Constant(0), zeroPowerOfUnknown.Right);
    Equal(Expression.Rational(1), Expression.Pow(Expression.Rational(2), Expression.Rational(0)));
    Equal(ExpressionKind.Power,
        Expression.Pow(Expression.Rational(0), Expression.Rational(0)).Kind);
    Equal(ExpressionKind.Power, zeroPowerOfUnknown.Simplify().Kind);
    Equal(ExpressionKind.Power,
        Expression.Pow(x, Expression.Rational(0)).Simplify().Kind);
    Near(100_000, (Expression.Rational(1) / Expression.Constant(1e-5)).Evaluate());
    Near(100_000, (Expression.Variable("small-divisor-x", 1) /
        Expression.Variable("small-divisor-y", 1e-5)).Evaluate());
    Equal(0d, (Expression.Rational(1) / Expression.Rational(0)).Evaluate());
    Equal(0d, (Expression.Rational(0) / Expression.Rational(0)).Evaluate());
    Equal(0d, Expression.Apply("Reciprocal", Expression.Rational(0)).Evaluate());
    Equal(0d, Expression.Apply("Modulo", Expression.Rational(1),
        Expression.Rational(0)).Evaluate());
    Equal(0d, Expression.Apply("InverseLerp", Expression.Rational(1),
        Expression.Rational(1), Expression.Rational(2)).Evaluate());
});

Check("small nonzero scalar parameters are not treated as degenerate zero", () =>
{
    Near(100_000, Expression.Apply("Reciprocal", Expression.Constant(1e-5)).Evaluate());
    Near(5e-6, Expression.Apply("Modulo", Expression.Constant(2.5e-5),
        Expression.Constant(1e-5)).Evaluate());
    Near(0.5, Expression.Apply("InverseLerp", Expression.Constant(0),
        Expression.Constant(1e-5), Expression.Constant(5e-6)).Evaluate());
    Near(5e-6, Expression.Apply("Repeat", Expression.Constant(2.5e-5),
        Expression.Constant(1e-5)).Evaluate());
    Near(5e-6, Expression.Apply("PingPong", Expression.Constant(2.5e-5),
        Expression.Constant(1e-5)).Evaluate());
    Near(5e-6, Expression.Apply("Wrap", Expression.Constant(2.5e-5),
        Expression.Constant(0), Expression.Constant(1e-5)).Evaluate());
    Near(2e-7, Expression.Apply("Snap", Expression.Constant(2.5e-7),
        Expression.Constant(1e-7)).Evaluate());
    Near(0.5, Expression.Apply("MapRange", Expression.Constant(5e-6),
        Expression.Constant(0), Expression.Constant(1e-5), Expression.Constant(0),
        Expression.Constant(1), Expression.Constant(1), Expression.Constant(0),
        Expression.Constant(0)).Evaluate());
    var smoothMinimum = Expression.Apply("SmoothMin", Expression.Constant(0),
        Expression.Constant(0), Expression.Constant(1e-7));
    var smoothMaximum = Expression.Apply("SmoothMax", Expression.Constant(0),
        Expression.Constant(0), Expression.Constant(1e-7));
    Equal(ExpressionKind.Function, smoothMinimum.Kind);
    Equal(ExpressionKind.Function, smoothMaximum.Kind);
    Near(-2.5e-8, smoothMinimum.Evaluate());
    Near(2.5e-8, smoothMaximum.Evaluate());
});

Check("symbolic algebra combines like terms and canonicalizes commutative products", () =>
{
    var x = Expression.Variable("x");
    var y = Expression.Variable("y");
    Equal(Expression.Rational(2) * x, x + x);
    Equal(Expression.Rational(0), x - x);
    Equal(Expression.Pow(x, Expression.Rational(2)), x * x);
    Equal(x * y, y * x);
    var approximateFive = Expression.Constant(5) * x;
    var combinedApproximateFive = Expression.Constant(2) * x + Expression.Constant(3) * x;
    Equal(approximateFive, combinedApproximateFive);
    Equal(approximateFive.GetHashCode(), combinedApproximateFive.GetHashCode());
    Equal(false, Expression.Constant(5).Equals(Expression.Rational(5)));
    Equal(2, new HashSet<Expression> { Expression.Constant(5), Expression.Rational(5) }.Count);
    Equal(x, Expression.Constant(1e16) * x + x - Expression.Constant(1e16) * x);
    Equal(Expression.Rational(0), Expression.Constant(2) * x + -(Expression.Constant(2) * x));
    var xSquared = Expression.Pow(x, Expression.Constant(2));
    var xCubed = Expression.Pow(x, Expression.Constant(3));
    Equal(ExpressionKind.Power, xSquared.Kind);
    Equal(ExpressionKind.Power, xCubed.Kind);
    Equal(ExpressionKind.Variable, xSquared.Left!.Kind);
    Equal(true, xSquared.Left!.Equals(xCubed.Left));
    Equal(xSquared.Left.GetHashCode(), xCubed.Left!.GetHashCode());
    Equal(true, xSquared.Right!.IsConstant);
    Equal(2d, xSquared.Right.ConstantValue);
    Equal(3d, xCubed.Right!.ConstantValue);
    Equal(Expression.Pow(x, Expression.Constant(5)), xSquared * xCubed);
    Equal(Expression.Pow(x, Expression.Rational(5)),
        Expression.Pow(x, Expression.Rational(2)) * Expression.Pow(x, Expression.Rational(3)));
    Equal(Expression.Pow(x, Expression.Constant(6)),
        Expression.Pow(Expression.Pow(x, Expression.Constant(2)), Expression.Constant(3)));
    Equal(Expression.Pow(x, Expression.Constant(2)),
        Expression.Pow(-x, Expression.Constant(2)));
    Equal(-Expression.Pow(x, Expression.Constant(3)),
        Expression.Pow(-x, Expression.Constant(3)));
    Equal(Expression.Pow(x, Expression.Constant(2)),
        Expression.Pow(Expression.Apply("Abs", x), Expression.Constant(2)));
    Equal(Expression.Pow(x, Expression.Constant(2)) * Expression.Pow(y, Expression.Constant(2)),
        Expression.Pow(x * y, Expression.Constant(2)));
    Equal(ExpressionKind.Power, Expression.Pow(x + y, Expression.Constant(9)).Kind);
    Equal(Expression.Rational(2) * x + y, x + y + x);
    Equal(14d, (Expression.Constant(2) * x + Expression.Constant(3) * x + y)
        .Evaluate(new Dictionary<string, double> { ["x"] = 2, ["y"] = 4 }));
    Equal(Expression.Variable("x") / Expression.Variable("y"),
        (Expression.Variable("x") / Expression.Variable("y")).Simplify());
});

Check("symbolic normalization expands polynomials and produces a deterministic normal form", () =>
{
    var x = Expression.Variable("x");
    var y = Expression.Variable("y");
    var z = Expression.Variable("z");

    Equal(x + y + z, z + (y + x));
    Equal(x * y * z, z * (y * x));
    Equal(x * y + x * z, x * (y + z));
    Equal(x * x + Expression.Rational(2) * x * y + y * y,
        Expression.Pow(x + y, Expression.Constant(2)));

    var expanded = Expression.Pow(x + y, Expression.Constant(2));
    Near(25, expanded.Evaluate(new Dictionary<string, double> { ["x"] = 2, ["y"] = 3 }));
    Equal(expanded, expanded.Simplify());
    Equal(Expression.Rational(0), (x + y) - (y + x));
});

Check("symbolic polynomial normalization distributes signed products and scales identities", () =>
{
    var x = Expression.Variable("x");
    var y = Expression.Variable("y");
    Equal(Expression.Rational(0), x * y + (-x) * y);
    Equal(Expression.Rational(5) * x * y,
        Expression.Rational(2) * x * y + Expression.Rational(3) * y * x);
    Equal(Expression.Pow(x, Expression.Rational(2)) - Expression.Pow(y, Expression.Rational(2)),
        (x + y) * (x - y));

    var sinSquared = Expression.Pow(Expression.Sin(x), Expression.Constant(2));
    var cosSquared = Expression.Pow(Expression.Cos(x), Expression.Constant(2));
    Equal(Expression.Constant(2), Expression.Constant(2) * sinSquared + Expression.Constant(2) * cosSquared);

    var appliedSinSquared = Expression.Pow(Expression.Apply("Sin", x), Expression.Constant(2));
    var appliedCosSquared = Expression.Pow(Expression.Apply("Cos", x), Expression.Constant(2));
    Equal(Expression.Rational(1), appliedSinSquared + appliedCosSquared);
    Equal(appliedSinSquared, Expression.Constant(1) - appliedCosSquared);
    Equal(appliedCosSquared, Expression.Constant(1) - appliedSinSquared);
    Equal(Expression.Constant(3) * appliedSinSquared,
        Expression.Constant(2) + Expression.Constant(1) - Expression.Constant(3) * appliedCosSquared);
    Equal(Expression.Rational(-1), -appliedSinSquared - appliedCosSquared);

    var inversePowerProduct = Expression.Pow(x, Expression.Constant(2)) * Expression.Pow(x, Expression.Constant(-2));
    Equal(ExpressionKind.Multiply, inversePowerProduct.Kind);
    Equal(ExpressionKind.Divide, (x / x).Simplify().Kind);
    var nearZero = Expression.Constant(1e-5);
    Near(100_000, (Expression.Variable("near-zero-dividend", 1) / nearZero).Evaluate());
    Near(100_000, Expression.Apply("Reciprocal",
        Expression.Variable("near-zero-reciprocal", 1e-5)).Evaluate());

    const double mixedApproximation = 1.23456789012345d;
    var exactThird = new ExactRational(1, 3);
    var exactBinaryApproximation = ExactRational.FromDoubleExact(mixedApproximation);
    var expectedProduct = (exactThird * exactBinaryApproximation).ToDouble();
    var expectedQuotient = (exactThird / exactBinaryApproximation).ToDouble();
    Equal(expectedProduct,
        (Expression.Rational(1, 3) * Expression.Constant(mixedApproximation)).Evaluate());
    Equal(expectedQuotient,
        (Expression.Rational(1, 3) / Expression.Constant(mixedApproximation)).Evaluate());

    Equal(ExpressionKind.Divide,
        (Expression.Variable("zero-divisor-x") / Expression.Constant(0)).Kind);
});

Check("symbolic scalar functions normalize into canonical algebraic forms", () =>
{
    var x = Expression.Variable("x");
    var y = Expression.Variable("y");
    var z = Expression.Variable("z");
    Equal(Expression.Apply("Min", x, y), Expression.Apply("Min", y, x));
    Equal(Expression.Apply("Max", x, y), Expression.Apply("Max", y, x));
    var exactTwo = Expression.Rational(2);
    var approximateTwo = Expression.Constant(1) + Expression.Constant(1);
    Equal(false, exactTwo.Equals(approximateTwo));
    Equal(Expression.Apply("Min", x, exactTwo, approximateTwo),
        Expression.Apply("Min", approximateTwo, exactTwo, x));
    Equal(Expression.Apply("Max", x, exactTwo, approximateTwo),
        Expression.Apply("Max", approximateTwo, exactTwo, x));
    Equal(Expression.Apply("Min", x, Expression.Apply("Min", y, z)),
        Expression.Apply("Min", z, Expression.Apply("Min", x, y)));
    Equal(x, Expression.Apply("Min", x, Expression.Apply("Max", x, y)));
    Equal(x, Expression.Apply("Max", x, Expression.Apply("Min", x, y)));
    var threeArgumentMinimum = Expression.Apply("Min", x, z, Expression.Apply("Max", x, y));
    Equal(ExpressionKind.Function, threeArgumentMinimum.Kind);
    Equal(1d, threeArgumentMinimum.Evaluate(new Dictionary<string, double> { ["x"] = 2, ["y"] = 3, ["z"] = 1 }));
    Equal(Expression.Apply("Abs", x), Expression.Apply("Hypot", x, Expression.Constant(0)));
    Equal(Expression.Rational(1) - x, Expression.Apply("OneMinus", x));
    Equal(Expression.Rational(1) / x, Expression.Apply("Reciprocal", x));
    Equal(Expression.Pow(Expression.Rational(2), x), Expression.Apply("Exp2", x));
    Equal(Expression.Apply("Sqrt",
        Expression.Pow(x, Expression.Rational(2)) + Expression.Pow(y, Expression.Rational(2))),
        Expression.Apply("Hypot", x, y));
    Equal(x * Expression.Pi() / Expression.Rational(180), Expression.Apply("DegreesToRadians", x));
    Equal(y, Expression.Apply("Clamp", x, y, y));
    Equal(Expression.Apply("SmoothMin", x, y, Expression.Constant(0.5)),
        Expression.Apply("SmoothMin", y, x, Expression.Constant(0.5)));
    Equal(-Expression.Apply("Floor", x), Expression.Apply("Ceiling", -x));
    Equal(x, Expression.Apply("Cbrt", Expression.Pow(x, Expression.Constant(3))));
    Near(-2, Expression.Apply("Cbrt", Expression.Constant(-8)).Evaluate());
    Equal(x, Expression.Apply("Tan", Expression.Apply("Atan", x)));
    Equal(x, Expression.Apply("Log2", Expression.Pow(Expression.Constant(2), x)));
    Equal(x, Expression.Apply("Log10", Expression.Pow(Expression.Constant(10), x)));
    Equal(Expression.Apply("Exp", x) * Expression.Apply("Exp", y), Expression.Apply("Exp", x + y));
    Equal(Expression.Rational(2) * Expression.Apply("Sin", x) * Expression.Apply("Cos", x),
        Expression.Apply("Sin", Expression.Constant(2) * x));
    Equal(Expression.Pow(Expression.Apply("Cos", x), Expression.Rational(2)) -
        Expression.Pow(Expression.Apply("Sin", x), Expression.Rational(2)),
        Expression.Apply("Cos", Expression.Constant(2) * x));
    Equal(Expression.Apply("Sin", x) * Expression.Apply("Cos", y) +
        Expression.Apply("Cos", x) * Expression.Apply("Sin", y),
        Expression.Apply("Sin", x + y));
    Equal(Expression.Apply("Sin", x) * Expression.Apply("Cos", y) -
        Expression.Apply("Cos", x) * Expression.Apply("Sin", y),
        Expression.Apply("Sin", x - y));
    Equal(Expression.Apply("Cos", x) * Expression.Apply("Cos", y) -
        Expression.Apply("Sin", x) * Expression.Apply("Sin", y),
        Expression.Apply("Cos", x + y));
    Equal(Expression.Apply("Cos", x) * Expression.Apply("Cos", y) +
        Expression.Apply("Sin", x) * Expression.Apply("Sin", y),
        Expression.Apply("Cos", x - y));
    Equal(Expression.Pow(x, Expression.Constant(2)),
        Expression.Apply("Abs", Expression.Pow(x, Expression.Constant(2))));
    Equal(Expression.Apply("Hyperbolic", x, Expression.Constant(1)),
        Expression.Apply("Hyperbolic", -x, Expression.Constant(1)));
    Equal(-Expression.Apply("Hyperbolic", x, Expression.Constant(2)),
        Expression.Apply("Hyperbolic", -x, Expression.Constant(2)));
});

Check("symbolic quotient normalization handles constants and signs without canceling unknown factors", () =>
{
    var x = Expression.Variable("x");
    var y = Expression.Variable("y");
    Equal(Expression.Constant(0.5) * x, x / Expression.Constant(2));
    Equal(-(x / y), (-x) / y);
    Equal(-(x / y), x / (-y));
    Equal(-(Expression.Constant(0.5) * x), x / Expression.Constant(-2));
    Equal(ExpressionKind.Divide, (x / x).Simplify().Kind);
});

Check("symbolic function normalization applies parity and domain-safe identities", () =>
{
    var x = Expression.Variable("x");
    Equal(-Expression.Apply("Sin", x), Expression.Apply("Sin", -x).Simplify());
    Equal(Expression.Apply("Cos", x), Expression.Apply("Cos", -x).Simplify());
    Equal(Expression.Apply("Abs", x), Expression.Apply("Sqrt", Expression.Pow(x, Expression.Constant(2))).Simplify());
    Equal(Expression.Pow(x, Expression.Constant(2)),
        Expression.Apply("Sqrt", Expression.Pow(x, Expression.Constant(4))));
    Equal(Expression.Pow(x, Expression.Constant(2)),
        Expression.Apply("Cbrt", Expression.Pow(x, Expression.Constant(6))));
    Equal(x, Expression.Apply("Log", Expression.Apply("Exp", x)).Simplify());

    var expLog = Expression.Apply("Exp", Expression.Apply("Log", x)).Simplify();
    Equal(ExpressionKind.Function, expLog.Kind);
    Equal("Exp", expLog.FunctionName);
});

Check("symbolic expressions support numeric casts and port conversion", () =>
{
    Expression constant = 2.5f;
    Equal(2.5f, (float)constant);
    Equal(2.5d, (double)constant);
    var adapter = new ExpressionPortAdapter();
    Equal(PortCompatibility.Compatible, adapter.Evaluate(typeof(float), typeof(Expression), null, null));
    Equal(PortCompatibility.ValueMayChange, adapter.Evaluate(typeof(Expression), typeof(int), null, null));
    Equal(2.5d, ((Expression)adapter.ConvertLocalValue(2.5d, typeof(Expression), null)!).Evaluate());
    Equal(3, adapter.ConvertConnectedValue(Expression.Constant(3.8), typeof(Expression), null, typeof(int), null));
    Equal(PortCompatibility.ValueMayChange, PortTypeCompatibility.Evaluate(typeof(Expression), typeof(int)));
    Equal(1.5f, (float)Expression.Variable("x", 1.5));
    Throws<InvalidOperationException>(() => { _ = (float)Expression.Variable("missing"); });
});

Check("symbolic variable equality, hashing, and ordering use the same identity fields", () =>
{
    var first = Expression.Restore(ExpressionKind.Variable, 0, "x", null, null, 1, false, null, null);
    var second = Expression.Restore(ExpressionKind.Variable, 0, "x", null, null, 99, false, null, null);
    Equal(first, second);
    Equal(first.GetHashCode(), second.GetHashCode());
    Equal(first + Expression.Variable("y"), second + Expression.Variable("y"));
});

Check("legacy trigonometric expression nodes normalize to canonical function nodes", () =>
{
    var x = Expression.Variable("x");
    var legacySin = Expression.Restore(ExpressionKind.Sin, 0, null, x, null, 0, false, null, null);
    var legacyCos = Expression.Restore(ExpressionKind.Cos, 0, null, x, null, 0, false, null, null);
    Equal(Expression.Apply("Sin", x), legacySin.Simplify());
    Equal(Expression.Apply("Cos", x), legacyCos.Simplify());
    Equal(Expression.Apply("Sin", x), Expression.Sin(x));
    Equal(Expression.Apply("Cos", x), Expression.Cos(x));
    Near(Math.Sin(0.5), Expression.Apply("Sin", Expression.Variable("angle", 0.5)).Evaluate());
    Near(Math.Cos(0.5), Expression.Apply("Cos", Expression.Variable("angle", 0.5)).Evaluate());
    Near(Math.Sin(1), Expression.Apply("Sin", Expression.Constant(1)).Evaluate());
    Near(Math.Cos(1), Expression.Apply("Cos", Expression.Constant(1)).Evaluate());
});

Check("symbolic expressions serialize structurally and restore legacy numeric inputs", () =>
{
    var original = Expression.Constant(1) + Expression.Pow(Expression.Sin(Expression.Variable("theta")), Expression.Constant(2));
    var json = JsonConvert.SerializeObject(original);
    var restored = JsonConvert.DeserializeObject<Expression>(json)!;
    Equal(original, restored);
    var bound = Expression.Variable("theta", 0.75);
    var restoredBound = JsonConvert.DeserializeObject<Expression>(JsonConvert.SerializeObject(bound))!;
    Equal(bound, restoredBound);
    Equal(0.75d, restoredBound.Evaluate());
    var legacy = JsonConvert.DeserializeObject<Expression>("12.5")!;
    Equal(12.5d, legacy.Evaluate());
    Equal<Expression?>(null, JsonConvert.DeserializeObject<Expression>("null"));
});

Check("symbolic scalar functions remain in the expression tree", () =>
{
    var x = Expression.Variable("x", 0.5);
    var smooth = Expression.Apply("SmoothStep", Expression.Constant(0), Expression.Constant(1), x);
    Equal(ExpressionKind.Function, smooth.Kind);
    Near(0.5, smooth.Evaluate());
    Near(0.5, Expression.Apply("Sqrt", Expression.Variable("y", 0.25)).Evaluate());
    Equal(3d, Expression.Apply("Wrap", Expression.Variable("v", 1), Expression.Constant(3), Expression.Constant(2)).Evaluate());
    Near(Math.PI / 2, Expression.Apply("DegreesToRadians", Expression.Constant(90)).Evaluate());
    var restored = JsonConvert.DeserializeObject<Expression>(JsonConvert.SerializeObject(smooth))!;
    Equal(smooth, restored);
});

Check("symbolic geometry functions preserve runtime parameters", () =>
{
    var x = Expression.Variable("x", 0.5);
    Near(5, Expression.Apply("MapRange", x, Expression.Constant(0), Expression.Constant(1),
        Expression.Constant(0), Expression.Constant(10), Expression.Constant(4),
        Expression.Constant(0), Expression.Constant(1)).Evaluate());
    Near(0.5, Expression.Apply("FloatCurve", x, Expression.Constant(1), Expression.Constant(0.5),
        Expression.Constant(0.5), Expression.Constant(0)).Evaluate());
    Equal(2d, Expression.Apply("Snap", Expression.Constant(2.7), Expression.Constant(1)).Evaluate());
    Equal(5d, Expression.Apply("Hypot", Expression.Constant(3), Expression.Constant(4)).Evaluate());
    Near(-90, Expression.Apply("RemapAngleSigned", Expression.Constant(270)).Evaluate());
    Near(Math.Tanh(1), Expression.Apply("Hyperbolic", Expression.Constant(1), Expression.Constant(2)).Evaluate());
});


Check("exact rational expressions combine coefficients without floating-point loss", () =>
{
    var oneThird = Expression.Rational(1, 3);
    var oneSixth = Expression.Rational(1, 6);
    Equal(Expression.Rational(1, 2), oneThird + oneSixth);
    Equal(Expression.Rational(5, 6), oneThird + Expression.Rational(1, 2));
    var x = Expression.Variable("rational-x");
    Equal(Expression.Rational(5, 6) * x, x / Expression.Rational(2) + x / Expression.Rational(3));
    Equal(Expression.Rational(1, 6) * x, oneThird * x / Expression.Rational(2));
    Equal(Expression.Rational(2), Expression.Apply("Sqrt", Expression.Rational(4)));
    var irrational = Expression.Apply("Sqrt", Expression.Rational(2));
    Equal(ExpressionKind.Function, irrational.Kind);
    Near(Math.Sqrt(2), irrational.Evaluate());
    var restored = JsonConvert.DeserializeObject<Expression>(JsonConvert.SerializeObject(oneThird))!;
    Equal(oneThird, restored);
    Equal("1/3", restored.ToString());
    Equal(Expression.Rational(1, 2),
        Expression.Rational(1, 3) / Expression.Rational(2, 3));
    var radicalExpression = Expression.Rational(1, 3) * irrational + Expression.Rational(2, 5);
    var radicalRoundTrip = JsonConvert.DeserializeObject<Expression>(JsonConvert.SerializeObject(radicalExpression))!;
    Equal(radicalExpression, radicalRoundTrip);
    Equal(radicalExpression.GetHashCode(), radicalRoundTrip.GetHashCode());
});


Check("exact rational powers and real algebraic radicals remain exact", () =>
{
    var x = Expression.Variable("tiny-exponent-x");
    var y = Expression.Variable("tiny-exponent-y");
    Equal(Expression.Rational(1, 9), Expression.Pow(Expression.Rational(1, 3), Expression.Rational(2)));
    Equal(Expression.Rational(2),
        Expression.Pow(Expression.Rational(32), Expression.Rational(1, 5)));
    Equal(Expression.Rational(-2),
        Expression.Pow(Expression.Rational(-32), Expression.Rational(1, 5)));
    Equal(Expression.Rational(9, 4),
        Expression.Pow(Expression.Rational(2, 3), Expression.Rational(-2)));
    var hugeDenominator = System.Numerics.BigInteger.Pow(10, 400);
    var tinyExponent = Expression.Rational(System.Numerics.BigInteger.One, hugeDenominator);
    var justAboveOneExponent = Expression.Rational(hugeDenominator + System.Numerics.BigInteger.One, hugeDenominator);
    var tinyPower = Expression.Pow(x, tinyExponent);
    var nearOnePower = Expression.Pow(x, justAboveOneExponent);
    Equal(ExpressionKind.Power, tinyPower.Kind);
    Equal(tinyExponent, tinyPower.Right);
    Equal(ExpressionKind.Power, nearOnePower.Kind);
    Equal(justAboveOneExponent, nearOnePower.Right);
    Equal(ExpressionKind.Power, Expression.Pow(x * y, tinyExponent).Kind);
    Equal(Expression.Rational(3, 2), Expression.Pow(Expression.Rational(9, 4), Expression.Rational(1, 2)));
    Equal(Expression.Rational(-2), Expression.Apply("Cbrt", Expression.Rational(-8)));
    Equal(Expression.Rational(2), Expression.Apply("Cbrt", Expression.Rational(8)));
    var sqrtTwo = Expression.Apply("Sqrt", Expression.Rational(2));
    Equal(Expression.Rational(2), sqrtTwo * sqrtTwo);
    Equal(Expression.Rational(2), Expression.Pow(sqrtTwo, Expression.Rational(2)));
    var cubeRootTwo = Expression.Apply("Cbrt", Expression.Rational(2));
    Equal(Expression.Rational(2), cubeRootTwo * cubeRootTwo * cubeRootTwo);
    Equal(Expression.Apply("Cbrt", Expression.Rational(4)), Expression.Pow(cubeRootTwo, Expression.Rational(2)));
    Equal(Expression.Rational(2) * cubeRootTwo, Expression.Pow(cubeRootTwo, Expression.Rational(4)));
    Near(Math.Pow(Math.Cbrt(2), 5), Expression.Pow(cubeRootTwo, Expression.Rational(5)).Evaluate());
    var cubeRootOfEight = Expression.Pow(Expression.Rational(8), Expression.Rational(1, 3));
    Equal(Expression.Rational(2), cubeRootOfEight);
    Equal(Expression.Rational(1, 8), Expression.Rational(0.125m));
    Equal(Expression.Rational(1, 3), Expression.Rational("1/3"));
    Near(Math.Sqrt(2), sqrtTwo.Evaluate());
});


Check("rational square roots extract exact square factors and multiply canonically", () =>
{
    Equal(Expression.Rational(2) * Expression.Apply("Sqrt", Expression.Rational(2)),
        Expression.Apply("Sqrt", Expression.Rational(8)));
    Equal(Expression.Rational(1, 3) * Expression.Apply("Sqrt", Expression.Rational(2)),
        Expression.Apply("Sqrt", Expression.Rational(2, 9)));
    Equal(Expression.Apply("Sqrt", Expression.Rational(6)),
        Expression.Apply("Sqrt", Expression.Rational(2)) * Expression.Apply("Sqrt", Expression.Rational(3)));
    Equal(Expression.Rational(2) * Expression.Apply("Sqrt", Expression.Rational(3)),
        Expression.Apply("Sqrt", Expression.Rational(12)));
});


Check("exact rational conversion rounds large ratios and IEEE-754 boundaries correctly", () =>
{
    var large = System.Numerics.BigInteger.Pow(10, 1000);
    var largeNumerator = 3 * large + 1;
    var largeDenominator = 9 * large + 4;
    Equal(1d / 3, new ExactRational(largeNumerator, largeDenominator).ToDouble());
    Equal(0.1d + 0.2d,
        (Expression.Constant(0.1) + Expression.Constant(0.2)).Evaluate());

    var subnormalDenominator = System.Numerics.BigInteger.One << 1074;
    Equal(double.Epsilon, new ExactRational(1, subnormalDenominator).ToDouble());
    Equal(0d, new ExactRational(1, subnormalDenominator << 1).ToDouble());
    Equal(Math.BitIncrement(double.Epsilon),
        new ExactRational(3, subnormalDenominator << 1).ToDouble());
    Equal(-double.Epsilon, new ExactRational(-1, subnormalDenominator).ToDouble());

    var largestFinite = (System.Numerics.BigInteger.One << 1024) -
                        (System.Numerics.BigInteger.One << 971);
    var overflowMidpoint = (System.Numerics.BigInteger.One << 1024) -
                           (System.Numerics.BigInteger.One << 970);
    Equal(double.MaxValue, new ExactRational(largestFinite, 1).ToDouble());
    Equal(double.PositiveInfinity, new ExactRational(overflowMidpoint, 1).ToDouble());

    Expression integer = 42;
    Equal(Expression.Rational(42), integer);
    Expression decimalValue = 0.125m;
    Equal(Expression.Rational(1, 8), decimalValue);
});


Check("real algebraic radicals retain exact fractional powers and cube-root factors", () =>
{
    var sqrtTwo = Expression.Apply("Sqrt", Expression.Rational(2));
    var cubeRootTwo = Expression.Apply("Cbrt", Expression.Rational(2));
    Equal(Expression.Rational(16) * sqrtTwo,
        Expression.Pow(Expression.Rational(8), Expression.Rational(3, 2)));
    Equal(Expression.Rational(2) * sqrtTwo,
        Expression.Pow(Expression.Rational(2), Expression.Rational(3, 2)));
    Equal(Expression.Rational(2) * cubeRootTwo,
        Expression.Apply("Cbrt", Expression.Rational(16)));
    Equal(Expression.Rational(-2) * cubeRootTwo,
        Expression.Apply("Cbrt", Expression.Rational(-16)));
    Equal(Expression.Rational(8),
        Expression.Pow(Expression.Rational(4), Expression.Rational(3, 2)));
});


Check("expression port conversion preserves exact integral and decimal inputs", () =>
{
    var adapter = new ExpressionPortAdapter();
    var largeInteger = (Expression)adapter.ConvertLocalValue(9007199254740993L, typeof(Expression), null)!;
    Equal(Expression.Rational(System.Numerics.BigInteger.Parse("9007199254740993")), largeInteger);
    var exactDecimal = (Expression)adapter.ConvertLocalValue(0.1m, typeof(Expression), null)!;
    Equal(Expression.Rational(1, 10), exactDecimal);
    Equal(PortCompatibility.ValueMayChange,
        adapter.Evaluate(typeof(Expression), typeof(double), null, null));
    Equal(PortCompatibility.Compatible,
        adapter.Evaluate(typeof(decimal), typeof(Expression), null, null));
});

Check("exact rational scalar functions remain in the rational domain", () =>
{
    Equal(Expression.Rational(2, 3), Expression.Apply("OneMinus", Expression.Rational(1, 3)));
    Equal(Expression.Rational(1, 3), Expression.Apply("Reciprocal", Expression.Rational(3)));
    Equal(Expression.Rational(1, 3), Expression.Apply("Min", Expression.Rational(1, 3), Expression.Rational(1, 2)));
    Equal(Expression.Rational(3, 4), Expression.Apply("Clamp", Expression.Rational(2), Expression.Rational(1, 4), Expression.Rational(3, 4)));
    Equal(Expression.Rational(-2), Expression.Apply("Floor", Expression.Rational(-3, 2)));
    Equal(Expression.Rational(-1), Expression.Apply("Ceiling", Expression.Rational(-3, 2)));
    Equal(Expression.Rational(1, 2), Expression.Apply("Fraction", Expression.Rational(-3, 2)));
    Equal(Expression.Rational(0), Expression.Apply("Round", Expression.Rational(1, 2)));
    Equal(Expression.Rational(-2), Expression.Apply("Round", Expression.Rational(-3, 2)));
    Equal(Expression.Rational(1, 6), Expression.Apply("Modulo", Expression.Rational(7, 6), Expression.Rational(1)));
    Equal(Expression.Rational(5), Expression.Apply("Hypot", Expression.Rational(3), Expression.Rational(4)));
});

Check("real algebraic radicals combine cube roots and exact rational radicands", () =>
{
    var cbrtTwo = Expression.Apply("Cbrt", Expression.Rational(2));
    var cbrtThree = Expression.Apply("Cbrt", Expression.Rational(3));
    Equal(Expression.Apply("Cbrt", Expression.Rational(6)), cbrtTwo * cbrtThree);
    Equal(Expression.Rational(2), cbrtTwo * Expression.Apply("Cbrt", Expression.Rational(4)));
    Equal(Expression.Rational(1, 3) * Expression.Apply("Cbrt", Expression.Rational(6)),
        Expression.Apply("Cbrt", Expression.Rational(2, 9)));
    Equal(Expression.Rational(2, 3) * Expression.Apply("Cbrt", Expression.Rational(6)),
        Expression.Apply("Cbrt", Expression.Rational(16, 9)));
});

Check("exact zero denominators remain structurally undefined instead of collapsing to zero", () =>
{
    var x = Expression.Variable("zero-denominator-x");
    Equal(ExpressionKind.Divide, (x / Expression.Rational(0)).Kind);
    Equal(ExpressionKind.Divide,
        (Expression.Rational(0) / Expression.Variable("zero-denominator-y")).Kind);
    Equal(ExpressionKind.Power,
        Expression.Pow(Expression.Rational(-2), Expression.Rational(1, 2)).Kind);
    Equal(ExpressionKind.Power,
        Expression.Pow(Expression.Rational(0), Expression.Rational(-1, 2)).Kind);
    Near(-Math.Pow(2, 0.2), Expression.Pow(Expression.Rational(-2), Expression.Rational(1, 5)).Evaluate());
    Near(Math.Pow(2, 0.4), Expression.Pow(Expression.Rational(-2), Expression.Rational(2, 5)).Evaluate());
    Equal(ExpressionKind.Divide,
        (Expression.Rational(0) / Expression.Rational(0)).Kind);
    Equal(ExpressionKind.Function,
        Expression.Apply("Reciprocal", Expression.Rational(0)).Kind);
    Equal(ExpressionKind.Function,
        Expression.Apply("Modulo", Expression.Rational(1), Expression.Rational(0)).Kind);
});

Check("quadratic surds expand and rationalize without decimal approximation", () =>
{
    var sqrtTwo = Expression.Apply("Sqrt", Expression.Rational(2));
    var sqrtThree = Expression.Apply("Sqrt", Expression.Rational(3));
    Equal(Expression.Rational(5) + Expression.Rational(2) * Expression.Apply("Sqrt", Expression.Rational(6)),
        Expression.Pow(sqrtTwo + sqrtThree, Expression.Rational(2)));
    Equal(Expression.Rational(1, 2) * sqrtTwo,
        Expression.Rational(1) / sqrtTwo);
    Equal(Expression.Rational(1, 4) * sqrtTwo,
        Expression.Rational(1) / (Expression.Rational(2) * sqrtTwo));
    Equal(Expression.Rational(3, 2) * sqrtTwo,
        Expression.Rational(1) / Expression.Apply("Sqrt", Expression.Rational(2, 9)));
});

Console.WriteLine($"{passed} vector regression checks passed.");
