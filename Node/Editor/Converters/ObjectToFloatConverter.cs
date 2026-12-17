using System.Globalization;
using System.Windows.Data;
using Node.ValueTypes;

namespace Node.Editor.Converters;

public class ObjectToFloatConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null) return 0f;
        try
        {
            if (value is Expression expression) return (float)expression;
            return System.Convert.ToSingle(value);
        }
        catch
        {
            return 0f;
        }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value ?? 0f;
    }
}