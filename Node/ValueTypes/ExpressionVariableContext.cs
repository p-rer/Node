namespace Node.ValueTypes;

/// <summary>
/// Identifies one symbolic variable independently of its display name.
/// The identifier is stable for the lifetime of the defining node and is used for all symbolic operations.
/// </summary>
public sealed record ExpressionVariableContext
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
    public string Identifier => Id.ToString("N");
}
