using System.Globalization;
using System.Text.RegularExpressions;

namespace NutriApp.Mobile.Core.Validacion;

/// <summary>
/// ACT-13 · Las mismas reglas que valida la API (ACT-09 Identity y PerfilSolicitud), para avisar antes de enviar.
/// La API sigue siendo la que decide: si cambia una regla allá, su mensaje se muestra igual junto al campo.
/// </summary>
public static partial class Validaciones
{
    // Identity (ConfiguracionSeguridad.cs): 10 caracteres, mayúscula, minúscula, número y 4 caracteres distintos.
    public const int LongitudMinimaContrasena = 10;
    public const int LongitudMaximaContrasena = 128;
    public const int CaracteresDistintosMinimos = 4;

    public const int EdadMin = 18, EdadMax = 80;
    public const decimal EstaturaMin = 100, EstaturaMax = 250;
    public const decimal PesoMin = 25, PesoMax = 300;
    public const int IndicacionMaxima = 300;

    public static bool TieneLongitud(string? c) => (c?.Length ?? 0) >= LongitudMinimaContrasena;
    public static bool TieneMayuscula(string? c) => c?.Any(char.IsUpper) ?? false;
    public static bool TieneMinuscula(string? c) => c?.Any(char.IsLower) ?? false;
    public static bool TieneNumero(string? c) => c?.Any(char.IsDigit) ?? false;
    public static bool TieneDistintos(string? c) => (c?.Distinct().Count() ?? 0) >= CaracteresDistintosMinimos;

    public static bool ContrasenaValida(string? c) =>
        TieneLongitud(c) && TieneMayuscula(c) && TieneMinuscula(c) && TieneNumero(c) && TieneDistintos(c)
        && c!.Length <= LongitudMaximaContrasena;

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex PatronCorreo();

    public static bool CorreoValido(string? correo) =>
        !string.IsNullOrWhiteSpace(correo) && correo.Trim().Length <= 254 && PatronCorreo().IsMatch(correo.Trim());

    /// <summary>Lee un número escrito con coma o con punto ("70,5" o "70.5"). Sin miles.</summary>
    public static bool LeerDecimal(string? texto, out decimal valor)
    {
        valor = 0;
        if (string.IsNullOrWhiteSpace(texto))
            return false;
        var t = texto.Trim().Replace(',', '.');
        return decimal.TryParse(t, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out valor);
    }

    public static bool LeerEntero(string? texto, out int valor)
    {
        valor = 0;
        return !string.IsNullOrWhiteSpace(texto)
            && int.TryParse(texto.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out valor);
    }

    /// <summary>Error de la edad o "" si está bien.</summary>
    public static string ErrorEdad(string? texto) =>
        !LeerEntero(texto, out var e) ? "Escribe tu edad en años."
        : e < EdadMin || e > EdadMax ? $"NutriApp es para personas de {EdadMin} a {EdadMax} años."
        : "";

    public static string ErrorEstatura(string? texto) =>
        !LeerDecimal(texto, out var v) ? "Escribe tu estatura en centímetros."
        : v < EstaturaMin || v > EstaturaMax ? $"La estatura debe estar entre {EstaturaMin} y {EstaturaMax} cm."
        : "";

    public static string ErrorPeso(string? texto) =>
        !LeerDecimal(texto, out var v) ? "Escribe tu peso en kilogramos."
        : v < PesoMin || v > PesoMax ? $"El peso debe estar entre {PesoMin} y {PesoMax} kg."
        : "";

    /// <summary>Número para mostrar en un campo (70.5 → "70,5"; 70.0 → "70").</summary>
    public static string Mostrar(decimal v) =>
        v.ToString(v == decimal.Truncate(v) ? "0" : "0.#", CultureInfo.InvariantCulture).Replace('.', ',');
}
