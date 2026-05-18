using System.Globalization;
using System.Windows;
using System.Windows.Data;
using APGeControl.Core.Models;

namespace APGeControl.App.Converters;

/// <summary>
/// Multi-binding converter: returns the "active" style when the bound
/// CurrentMode matches the button's target mode (passed as ConverterParameter),
/// otherwise the normal style.
/// </summary>
public sealed class ModeToActiveStyleConverter : IValueConverter
{
    public Style? ActiveStyle { get; set; }
    public Style? InactiveStyle { get; set; }

    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is ThermalMode current && parameter is string targetName)
        {
            if (Enum.TryParse<ThermalMode>(targetName, out var target) && current == target)
            {
                return ActiveStyle;
            }
        }
        return InactiveStyle;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
