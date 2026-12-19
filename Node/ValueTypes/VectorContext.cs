using System.ComponentModel.DataAnnotations;
using Newtonsoft.Json;
using Node.Localize;

namespace Node.ValueTypes;

/// <summary>
///     ベクトル成分の意味を表すコンテキストの分類。
/// </summary>
public enum VectorContextKind
{
    [Display(Name = nameof(TextNode.VectorContextGeneric), ResourceType = typeof(TextNode))]
    Generic,

    [Display(Name = nameof(TextNode.VectorContextAngle), ResourceType = typeof(TextNode))]
    Angle,

    [Display(Name = nameof(TextNode.VectorContextColor), ResourceType = typeof(TextNode))]
    Color,

    [Display(Name = nameof(TextNode.VectorContextPosition), ResourceType = typeof(TextNode))]
    Position,

    [Display(Name = nameof(TextNode.VectorContextOffset), ResourceType = typeof(TextNode))]
    Offset,

    [Display(Name = nameof(TextNode.VectorContextCustom), ResourceType = typeof(TextNode))]
    Custom
}

/// <summary>
///     ベクトルの成分値とは独立して、その意味・単位・座標系・符号化方式などを表す。
///     ComponentCount はポートで許容する次元数を制約するための任意情報であり、
///     未指定の場合は次元数を固定しない。
/// </summary>
public sealed record VectorContext
{
    [JsonConstructor]
    public VectorContext(
        VectorContextKind kind,
        string identifier,
        int? componentCount = null,
        string? unit = null,
        string? coordinateSystem = null,
        string? encoding = null,
        string? whitePoint = null)
    {
        if (!Enum.IsDefined(typeof(VectorContextKind), kind))
            throw new ArgumentOutOfRangeException(nameof(kind));
        if (string.IsNullOrWhiteSpace(identifier))
            throw new ArgumentException("A context identifier is required.", nameof(identifier));
        if (componentCount is <= 0)
            throw new ArgumentOutOfRangeException(nameof(componentCount));
        if (kind == VectorContextKind.Angle && string.IsNullOrWhiteSpace(unit))
            throw new ArgumentException("An angle unit is required.", nameof(unit));
        if (kind is VectorContextKind.Position or VectorContextKind.Offset &&
            (string.IsNullOrWhiteSpace(unit) || string.IsNullOrWhiteSpace(coordinateSystem)))
            throw new ArgumentException("A coordinate system and unit are required for positional vectors.");

        Kind = kind;
        Identifier = identifier;
        ComponentCount = componentCount;
        Unit = unit;
        CoordinateSystem = coordinateSystem;
        Encoding = encoding;
        WhitePoint = whitePoint;
    }

    public VectorContextKind Kind { get; }
    public string Identifier { get; }
    public int? ComponentCount { get; }
    public string? Unit { get; }
    public string? CoordinateSystem { get; }
    public string? Encoding { get; }
    public string? WhitePoint { get; }

    public static VectorContext Generic { get; } = new(VectorContextKind.Generic, "generic");

    public static VectorContext PlaneAngle(string unit, int componentCount = 1)
    {
        return new VectorContext(VectorContextKind.Angle, "plane-angle", componentCount, unit);
    }

    public static VectorContext SolidAngle(int componentCount = 1)
    {
        return new VectorContext(VectorContextKind.Angle, "solid-angle", componentCount, "sr");
    }

    public static VectorContext ColorSpace(
        string colorSpace,
        int? componentCount = null,
        string? encoding = null,
        string? whitePoint = null)
    {
        return new VectorContext(VectorContextKind.Color, colorSpace, componentCount,
            encoding: encoding, whitePoint: whitePoint);
    }

    public static VectorContext Position(
        string coordinateSystem,
        string unit,
        int componentCount)
    {
        return new VectorContext(VectorContextKind.Position, "position", componentCount,
            unit, coordinateSystem);
    }

    public static VectorContext Offset(
        string coordinateSystem,
        string unit,
        int componentCount)
    {
        return new VectorContext(VectorContextKind.Offset, "offset", componentCount,
            unit, coordinateSystem);
    }

    public static VectorContext Custom(string identifier, int? componentCount = null)
    {
        return new VectorContext(VectorContextKind.Custom, identifier, componentCount);
    }

    /// <summary>
    ///     次元制約だけを変更した同一コンテキストを返す。
    /// </summary>
    public VectorContext WithComponentCount(int? componentCount)
    {
        return new VectorContext(Kind, Identifier, componentCount, Unit,
            CoordinateSystem, Encoding, WhitePoint);
    }

    /// <summary>
    ///     次元制約を除く意味情報が一致するかを判定する。
    ///     次元数は接続判定側で別途比較する。
    /// </summary>
    public bool HasSameMeaning(VectorContext? other)
    {
        return other is not null &&
               Kind == other.Kind &&
               string.Equals(Identifier, other.Identifier, StringComparison.Ordinal) &&
               string.Equals(Unit, other.Unit, StringComparison.Ordinal) &&
               string.Equals(CoordinateSystem, other.CoordinateSystem, StringComparison.Ordinal) &&
               string.Equals(Encoding, other.Encoding, StringComparison.Ordinal) &&
               string.Equals(WhitePoint, other.WhitePoint, StringComparison.Ordinal);
    }
}