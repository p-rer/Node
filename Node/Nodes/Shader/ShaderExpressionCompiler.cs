using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using Node.ValueTypes;
using LinqExpression = System.Linq.Expressions.Expression;
using ValueExpression = Node.ValueTypes.Expression;

namespace Node.Nodes.Shader;

/// <summary>
///     Compiles immutable shader expressions into reusable delegates. Arithmetic and
///     coordinate-variable nodes become direct IL operations; uncommon operations retain
///     the canonical Expression evaluator to preserve its exact numeric semantics.
/// </summary>
internal static class ShaderExpressionCompiler
{
    private static readonly ConditionalWeakTable<ValueExpression, CompiledEvaluator> CompiledCache = new();

    private static readonly MethodInfo EvaluateMethod = typeof(ValueExpression).GetMethod(
        nameof(ValueExpression.Evaluate),
        [typeof(IReadOnlyDictionary<string, double>)])!;

    private static readonly MethodInfo SinMethod = typeof(Math).GetMethod(nameof(Math.Sin), [typeof(double)])!;
    private static readonly MethodInfo CosMethod = typeof(Math).GetMethod(nameof(Math.Cos), [typeof(double)])!;

    internal static Func<double, double, double, double, IReadOnlyDictionary<string, double>, double>
        Compile(ValueExpression expression)
    {
        return CompiledCache.GetValue(expression, static key => new CompiledEvaluator(CompileUncached(key))).Evaluator;
    }

    internal static bool TryMeasureEvaluationComplexity(
        ValueExpression expression,
        int maximumNodes,
        int maximumDepth,
        out int nodeCount,
        out int maximumObservedDepth)
    {
        nodeCount = 0;
        maximumObservedDepth = 0;
        if (maximumNodes < 1 || maximumDepth < 1)
            return false;

        var pending = new Stack<(ValueExpression Expression, int Depth)>();
        pending.Push((expression, 1));
        while (pending.TryPop(out var item))
        {
            if (++nodeCount > maximumNodes)
                return false;
            maximumObservedDepth = Math.Max(maximumObservedDepth, item.Depth);
            if (item.Depth > maximumDepth)
                return false;

            switch (item.Expression.Kind)
            {
                case ExpressionKind.Add:
                case ExpressionKind.Subtract:
                case ExpressionKind.Multiply:
                case ExpressionKind.Divide:
                case ExpressionKind.Power:
                    pending.Push((item.Expression.Right!, item.Depth + 1));
                    pending.Push((item.Expression.Left!, item.Depth + 1));
                    break;
                case ExpressionKind.Negate:
                case ExpressionKind.Sin:
                case ExpressionKind.Cos:
                    pending.Push((item.Expression.Left!, item.Depth + 1));
                    break;
                case ExpressionKind.Function:
                    if (item.Expression.Arguments is null)
                        return false;
                    for (var i = item.Expression.Arguments.Count - 1; i >= 0; i--)
                        pending.Push((item.Expression.Arguments[i], item.Depth + 1));
                    break;
            }
        }

        return true;
    }

    private static Func<double, double, double, double, IReadOnlyDictionary<string, double>, double>
        CompileUncached(ValueExpression expression)
    {
        var x = LinqExpression.Parameter(typeof(double), "x");
        var y = LinqExpression.Parameter(typeof(double), "y");
        var u = LinqExpression.Parameter(typeof(double), "u");
        var v = LinqExpression.Parameter(typeof(double), "v");
        var variables = LinqExpression.Parameter(typeof(IReadOnlyDictionary<string, double>), "variables");

        var body = CompileCore(expression, x, y, u, v, variables);
        return LinqExpression.Lambda<
            Func<double, double, double, double, IReadOnlyDictionary<string, double>, double>>(
            body, x, y, u, v, variables).Compile();
    }

    private static LinqExpression CompileCore(
        ValueExpression expression,
        ParameterExpression x,
        ParameterExpression y,
        ParameterExpression u,
        ParameterExpression v,
        ParameterExpression variables)
    {
        switch (expression.Kind)
        {
            case ExpressionKind.Constant:
                return LinqExpression.Constant(expression.ConstantValue);
            case ExpressionKind.SymbolicConstant:
                return LinqExpression.Constant(expression.Evaluate());
            case ExpressionKind.Variable:
                return expression.VariableName switch
                {
                    "x" => x,
                    "y" => y,
                    "u" => u,
                    "v" => v,
                    _ => EvaluateFallback(expression, variables)
                };
            case ExpressionKind.Add:
                return LinqExpression.Add(
                    CompileCore(expression.Left!, x, y, u, v, variables),
                    CompileCore(expression.Right!, x, y, u, v, variables));
            case ExpressionKind.Subtract:
                return LinqExpression.Subtract(
                    CompileCore(expression.Left!, x, y, u, v, variables),
                    CompileCore(expression.Right!, x, y, u, v, variables));
            case ExpressionKind.Multiply:
                return LinqExpression.Multiply(
                    CompileCore(expression.Left!, x, y, u, v, variables),
                    CompileCore(expression.Right!, x, y, u, v, variables));
            case ExpressionKind.Divide:
            {
                var divisor = LinqExpression.Variable(typeof(double), "divisor");
                var denominator = CompileCore(expression.Right!, x, y, u, v, variables);
                var numerator = CompileCore(expression.Left!, x, y, u, v, variables);
                return LinqExpression.Block(
                    new[] { divisor },
                    LinqExpression.Assign(divisor, denominator),
                    LinqExpression.Condition(
                        LinqExpression.Equal(divisor, LinqExpression.Constant(0d)),
                        LinqExpression.Constant(0d),
                        LinqExpression.Divide(numerator, divisor)));
            }
            case ExpressionKind.Sin:
                return LinqExpression.Call(SinMethod,
                    CompileCore(expression.Left!, x, y, u, v, variables));
            case ExpressionKind.Cos:
                return LinqExpression.Call(CosMethod,
                    CompileCore(expression.Left!, x, y, u, v, variables));
            case ExpressionKind.Negate:
                return LinqExpression.Negate(
                    CompileCore(expression.Left!, x, y, u, v, variables));
            default:
                return EvaluateFallback(expression, variables);
        }
    }

    private static LinqExpression EvaluateFallback(ValueExpression expression, ParameterExpression variables)
    {
        return LinqExpression.Call(LinqExpression.Constant(expression), EvaluateMethod, variables);
    }

    private sealed class CompiledEvaluator(
        Func<double, double, double, double, IReadOnlyDictionary<string, double>, double> evaluator)
    {
        internal Func<double, double, double, double, IReadOnlyDictionary<string, double>, double> Evaluator { get; } =
            evaluator;
    }
}