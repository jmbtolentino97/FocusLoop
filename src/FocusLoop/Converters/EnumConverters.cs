using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace FocusLoop.Converters;

public static class EnumConverters
{
    /// <summary>Binds a radio button to an enum value: checked when equal to the parameter; checking selects it.</summary>
    public static readonly IValueConverter Equal = new EqualConverter();

    private sealed class EqualConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            Equals(value, parameter);

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is true ? parameter : BindingOperations.DoNothing;
    }
}

public static class TextConverters
{
    public static readonly IValueConverter Upper =
        new FuncValueConverter<string?, string?>(text => text?.ToUpperInvariant());
}
