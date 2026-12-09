using System.Globalization;

namespace NutriApp.Mobile.Convertidores;

/// <summary>
/// Pone cada opción de una lista en su columna de la Grid: el parámetro lleva las claves en orden ("F|M").
/// Así las opciones de sexo y de objetivo ocupan el mismo ancho.
/// </summary>
public sealed class ColumnaPorClave : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var claves = (parameter as string ?? "").Split('|');
        var i = Array.IndexOf(claves, value as string);
        return i < 0 ? 0 : i;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
