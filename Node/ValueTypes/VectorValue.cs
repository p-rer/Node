using System.Numerics;
using Newtonsoft.Json;
using Node.Graph.Port;

namespace Node.ValueTypes;

/// <summary>
///     任意次元の数値ベクトル。成分値・成分名と意味コンテキストを分離して保持する。
///     インスタンスは不変であり、編集操作は新しいインスタンスを返す。
/// </summary>
[PortValueAdapter(typeof(VectorValuePortAdapter))]
public sealed class VectorValue
{
    private readonly string[] _componentNames;
    private readonly double[] _components;

    [JsonConstructor]
    public VectorValue(double[] components, string[]? componentNames = null, VectorContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(components);
        if (components.Length == 0)
            throw new ArgumentException("A vector must contain at least one component.", nameof(components));

        _components = (double[])components.Clone();
        _componentNames = componentNames is null || componentNames.Length == 0
            ? CreateDefaultNames(components.Length)
            : (string[])componentNames.Clone();

        if (_componentNames.Length != _components.Length)
            throw new ArgumentException("The number of component names must match the component count.",
                nameof(componentNames));
        if (_componentNames.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Component names cannot be empty.", nameof(componentNames));
        if (_componentNames.Distinct(StringComparer.Ordinal).Count() != _componentNames.Length)
            throw new ArgumentException("Component names must be unique.", nameof(componentNames));

        Context = context ?? VectorContext.Generic;
        if (Context.ComponentCount is int expectedCount && expectedCount != _components.Length)
            throw new ArgumentException("The vector component count does not match its context.", nameof(components));
    }

    /// <summary>成分値のコピーを返します。</summary>
    public double[] Components => (double[])_components.Clone();

    /// <summary>成分名のコピーを返します。</summary>
    public string[] ComponentNames => (string[])_componentNames.Clone();

    public int Count => _components.Length;
    public VectorContext Context { get; }

    public double this[int index] => _components[index];

    public string GetComponentName(int index)
    {
        return _componentNames[index];
    }

    /// <summary>
    ///     成分値を変更せず、意味コンテキストを明示的に付け替えたベクトルを返します。
    /// </summary>
    public VectorValue WithContext(VectorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return new VectorValue(_components, _componentNames, context);
    }

    public VectorValue WithComponent(int index, double value)
    {
        var components = (double[])_components.Clone();
        components[index] = value;
        return new VectorValue(components, _componentNames, Context);
    }

    public VectorValue WithComponentName(int index, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A component name is required.", nameof(name));

        var names = (string[])_componentNames.Clone();
        names[index] = name;
        return new VectorValue(_components, names, Context);
    }

    public VectorValue AddComponent(double value, string? name = null)
    {
        if (Context.ComponentCount.HasValue)
            throw new InvalidOperationException("The vector context fixes the component count.");

        var components = new double[_components.Length + 1];
        Array.Copy(_components, components, _components.Length);
        components[^1] = value;

        var names = new string[_componentNames.Length + 1];
        Array.Copy(_componentNames, names, _componentNames.Length);
        names[^1] = name ?? CreateNextName(_componentNames);
        return new VectorValue(components, names, Context);
    }

    public VectorValue RemoveComponent(int index)
    {
        if (index < 0 || index >= _components.Length)
            throw new ArgumentOutOfRangeException(nameof(index));
        if (Context.ComponentCount.HasValue)
            throw new InvalidOperationException("The vector context fixes the component count.");
        if (_components.Length == 1)
            throw new InvalidOperationException("A vector must contain at least one component.");

        var components = new double[_components.Length - 1];
        var names = new string[_componentNames.Length - 1];
        for (int source = 0, target = 0; source < _components.Length; source++)
        {
            if (source == index) continue;
            components[target] = _components[source];
            names[target] = _componentNames[source];
            target++;
        }

        return new VectorValue(components, names, Context);
    }

    public static VectorValue From(Vector2 value, VectorContext? context = null)
    {
        return new VectorValue([value.X, value.Y], ["X", "Y"], context);
    }

    public static VectorValue From(Vector3 value, VectorContext? context = null)
    {
        return new VectorValue([value.X, value.Y, value.Z], ["X", "Y", "Z"], context);
    }

    public Vector2 ToVector2()
    {
        if (!Context.HasSameMeaning(VectorContext.Generic) || Count != 2)
            throw new InvalidOperationException("Only a two-component generic vector can be converted to Vector2.");
        return new Vector2((float)_components[0], (float)_components[1]);
    }

    public Vector3 ToVector3()
    {
        if (!Context.HasSameMeaning(VectorContext.Generic) || Count != 3)
            throw new InvalidOperationException("Only a three-component generic vector can be converted to Vector3.");
        return new Vector3((float)_components[0], (float)_components[1], (float)_components[2]);
    }

    internal double[] CopyComponents()
    {
        return (double[])_components.Clone();
    }

    internal string[] CopyComponentNames()
    {
        return (string[])_componentNames.Clone();
    }

    private static string[] CreateDefaultNames(int count)
    {
        string[] standard = ["X", "Y", "Z", "W"];
        return Enumerable.Range(0, count)
            .Select(index => index < standard.Length ? standard[index] : $"C{index + 1}")
            .ToArray();
    }

    private static string CreateNextName(IEnumerable<string> existingNames)
    {
        var existing = existingNames.ToHashSet(StringComparer.Ordinal);
        string[] standard = ["X", "Y", "Z", "W"];
        var componentIndex = existing.Count;
        var candidate = componentIndex < standard.Length
            ? standard[componentIndex]
            : $"C{componentIndex + 1}";

        if (!existing.Contains(candidate))
            return candidate;

        var suffix = componentIndex + 1;
        while (existing.Contains($"C{suffix}"))
            suffix++;
        return $"C{suffix}";
    }
}