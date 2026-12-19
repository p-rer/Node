namespace Node.ValueTypes;

/// <summary>
///     Identifies one symbolic variable independently of its display name.
///     The identifier is stable for the lifetime of the defining node and is used for all symbolic operations.
/// </summary>
public sealed class ExpressionVariableContext : IEquatable<ExpressionVariableContext>
{
    public ExpressionVariableContext(Guid id, string name)
    {
        if (id == Guid.Empty) throw new ArgumentException("A variable identifier cannot be empty.", nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Id = id;
        Name = name;
    }

    public Guid Id { get; }
    public string Name { get; }
    public string Identifier => "nodevar:" + Id.ToString("N");

    public bool Equals(ExpressionVariableContext? other)
    {
        return other is not null && Id == other.Id;
    }

    public override bool Equals(object? obj)
    {
        return obj is ExpressionVariableContext other && Equals(other);
    }

    public override int GetHashCode()
    {
        return Id.GetHashCode();
    }
}