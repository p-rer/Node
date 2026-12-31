namespace Node.Coordinator;

/// <summary>
///     Runtime scope for one opened project session. This is not an effect-instance
///     identifier and is not serialized into an individual effect.
/// </summary>
public readonly record struct ProjectSessionId
{
    public ProjectSessionId(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("A project session identifier cannot be empty.", nameof(value));
        Value = value;
    }

    public Guid Value { get; }

    public static ProjectSessionId Create()
    {
        return new ProjectSessionId(Guid.NewGuid());
    }
}