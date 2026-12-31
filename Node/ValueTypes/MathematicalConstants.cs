namespace Node.ValueTypes;

/// <summary>
///     Exact expression representations of the mathematical constants exposed by the math constants node.
/// </summary>
public static class MathematicalConstants
{
    public static Expression Pi => Expression.Pi();
    public static Expression Tau => Expression.Pi() * Expression.Rational(2);
    public static Expression E => Expression.Euler();

    public static Expression Phi =>
        (Expression.Rational(1) + Expression.Apply("Sqrt", Expression.Rational(5))) / Expression.Rational(2);

    public static Expression Sqrt2 => Expression.Apply("Sqrt", Expression.Rational(2));
}