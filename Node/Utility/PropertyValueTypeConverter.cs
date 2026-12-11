using System.Globalization;
using System.Windows.Media;
using Newtonsoft.Json.Linq;

namespace Node.Utility;

public static class PropertyValueTypeConverter
{
    public static object? ConvertPropertyValue(Type targetType, object? value)
    {
        if (value == null)
            return null;

        var effectiveType = Nullable.GetUnderlyingType(targetType) ?? targetType;

        if (effectiveType.IsInstanceOfType(value))
            return value;

        if (effectiveType.IsEnum)
        {
            if (value is string enumName)
                return Enum.Parse(effectiveType, enumName, ignoreCase: true);

            return Enum.ToObject(effectiveType, Convert.ToInt64(value, CultureInfo.InvariantCulture));
        }

        if (effectiveType == typeof(Color) &&
            value is string colorString)
            return ColorConverter.ConvertFromString(colorString);

        return Convert.ChangeType(value, effectiveType, CultureInfo.InvariantCulture);
    }

    public static object? ConvertRestoredValue(Type targetType, object? rawValue)
    {
        if (rawValue is null) return null;

        if (rawValue is JToken token)
            return token.ToObject(targetType);

        if (targetType.IsInstanceOfType(rawValue))
            return rawValue;

        return ConvertPropertyValue(targetType, rawValue);
    }
}