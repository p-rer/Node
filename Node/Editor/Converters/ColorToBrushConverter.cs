using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace Node.Editor.Converters;

public class ColorToBrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string colorName)
            return Brushes.SlateGray;

        return Convert(colorName);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value == null)
            return Binding.DoNothing;
        return value is not SolidColorBrush brush
            ? nameof(Colors.SlateGray)
            : ConvertBack(brush);
    }

    public static SolidColorBrush Convert(string colorName)
    {
        try
        {
            var colorObj = colorName.StartsWith('#')
                ? ColorConverter.ConvertFromString(colorName)
                : typeof(Colors).GetProperty(colorName)?.GetValue(null);

            if (colorObj is Color color)
            {
                var brush = new SolidColorBrush(color);
                brush.Freeze();
                return brush;
            }
        }
        catch
        {
            // 未知の色名や不正なフォーマットは既定色にフォールバックする。
        }

        return Brushes.SlateGray;
    }

    public static string ConvertBack(SolidColorBrush brush)
    {
        return $"#{brush.Color.A:x2}{brush.Color.R:x2}{brush.Color.G:x2}{brush.Color.B:x2}";
    }
}