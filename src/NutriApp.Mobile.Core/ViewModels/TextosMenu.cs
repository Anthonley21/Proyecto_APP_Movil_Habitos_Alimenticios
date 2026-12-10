using System.Globalization;
using NutriApp.Mobile.Core.Api;

namespace NutriApp.Mobile.Core.ViewModels;

/// <summary>ACT-15 · Textos comunes de las pantallas del menú (números con el formato de Ecuador).</summary>
public static class TextosMenu
{
    public static readonly CultureInfo Ec = CultureInfo.GetCultureInfo("es-EC");

    /// <summary>ACT-18 (issue #19): un solo redondeo para toda la app, el mismo que usan las explicaciones del motor
    /// ("0" en .NET redondea 352,5 a 353; Math.Round a secas lo deja en 352 y las cifras no cuadraban).</summary>
    public static double Entero(double x) => Math.Round(x, MidpointRounding.AwayFromZero);

    public static string Kcal(double kcal) => TextosMenu.Entero(kcal).ToString("#,0", Ec) + " kcal";

    public static string Gramos(double g) => (g >= 10 ? TextosMenu.Entero(g) : Math.Round(g, 1)).ToString("#,0.#", Ec) + " g";

    /// <summary>"almuerzo" → "Almuerzo"</summary>
    public static string Titulo(string comida) =>
        comida.Length == 0 ? "" : char.ToUpper(comida[0], Ec) + comida[1..];

    /// <summary>"Miércoles 9 de diciembre"</summary>
    public static string Fecha(DateOnly d) => Titulo(d.ToString("dddd d 'de' MMMM", Ec));

    /// <summary>"1 taza (240 g)"; si la cantidad ya dice los gramos, no se repiten.</summary>
    public static string Porcion(string cantidad, double gramos)
    {
        var g = Gramos(gramos);
        cantidad = Cantidad(cantidad);
        return string.IsNullOrWhiteSpace(cantidad) ? g
             : cantidad.Contains(" g", StringComparison.Ordinal) || cantidad.Contains("ml", StringComparison.Ordinal) ? cantidad
             : $"{cantidad} ({g})";
    }

    /// <summary>
    /// La cantidad como la entrega el motor, más fácil de leer: "1½ × 1 unidad" → "1½ unidad",
    /// "2 × 1 vaso" → "2 vasos"; lo demás queda igual.
    /// </summary>
    public static string Cantidad(string cantidad)
    {
        var m = System.Text.RegularExpressions.Regex.Match(cantidad.Trim(), @"^(\S+) × 1 (\S+)(.*)$");
        if (!m.Success) return cantidad;
        var (n, unidad, resto) = (m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value);
        bool varios = double.TryParse(n.Replace("½", ".5").Replace("¼", ".25").Replace("¾", ".75"),
            NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && x >= 2;
        if (varios && !unidad.EndsWith('s'))
            unidad += "aeiouáéíóú".Contains(unidad[^1]) ? "s" : "es";
        return $"{n} {unidad}{resto}";
    }

    /// <summary>Segunda línea de una tarjeta: la porción, o en combinaciones solo el total (las partes van aparte).</summary>
    public static string Detalle(OpcionMenuRespuesta o) =>
        o.Componentes is { Count: > 0 } c ? $"Combinación de {c.Count} · {Gramos(o.Gramos)}" : Porcion(o.Cantidad, o.Gramos);

    /// <summary>"Cubre el 98 % de tu almuerzo": qué parte de la energía de esa comida aporta la opción.</summary>
    public static string Ajuste(double porcentaje, string comida) =>
        $"Cubre el {TextosMenu.Entero(porcentaje).ToString("0", Ec)} % de tu {comida}";

    public static string Macros(double p, double c, double g) =>
        $"Proteína {Gramos(p)} · Carbohidratos {Gramos(c)} · Grasa {Gramos(g)}";

    /// <summary>"Sin lácteos · diabetes · hipertensión" ("" si no hay restricciones).</summary>
    public static string Restricciones(RestriccionesRespuesta r)
    {
        var partes = new List<string>();
        if (r.Alergenos.Count > 0) partes.Add("Sin " + Lista(r.Alergenos));
        if (r.Diabetes) partes.Add("cuida tu diabetes");
        if (r.Hipertension) partes.Add("cuida tu presión");
        return partes.Count == 0 ? "" : "Tu menú: " + string.Join(" · ", partes);
    }

    public static string HaceDias(int dias) => dias == 1 ? "La elegiste ayer" : $"La elegiste hace {dias} días";

    /// <summary>Nombre del archivo del ícono del grupo en Resources/Images (MAUI lo convierte de .svg a .png).</summary>
    public static string Icono(ImagenRespuesta? i) => "grupo_" + (string.IsNullOrWhiteSpace(i?.Icono) ? "otros" : i!.Icono) + ".png";

    private static string Lista(IReadOnlyList<string> x) => x.Count switch
    {
        1 => x[0],
        _ => string.Join(", ", x.Take(x.Count - 1)) + " ni " + x[^1],
    };
}
