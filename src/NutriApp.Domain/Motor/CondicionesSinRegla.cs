using System.Text.Json;

namespace NutriApp.Domain.Motor;

/// <summary>Una condición sin regla que tiene la persona, con la indicación de su médico.</summary>
public sealed record CondicionPerfil(string Clave, string Nombre, string? IndicacionMedica);

/// <summary>Aviso de salud para mostrar en el menú o en el progreso.</summary>
public sealed record AvisoSalud(string Codigo, string Texto);

/// <summary>Textos de una condición (parametros_motor.json, sección "condiciones_sin_regla").</summary>
/// <param name="AvisoAguaSinMeta">ACT-12 - 08.1 · Aviso si la persona no tiene meta de agua del médico</param>
public sealed record TextosCondicion(string? AvisoMenu, string? AvisoComidasFaltantes, string? IncompatibleConHipertension,
    string? AvisoAguaSinMeta = null);

/// <summary>ACT-09.2 · Parámetros de las condiciones sin regla.</summary>
public sealed class ParametrosCondiciones
{
    public required int IndicacionMaxCaracteres { get; init; }
    public required string TextoIndicacion { get; init; }
    public required string TextoGenerico { get; init; }
    public required IReadOnlyDictionary<string, TextosCondicion> Condiciones { get; init; }

    public static ParametrosCondiciones Predeterminados { get; } = DesdeJson(ParametrosMotor.LeerJsonIncrustado());

    public static ParametrosCondiciones DesdeJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var c = doc.RootElement.GetProperty("condiciones_sin_regla");
        static string? Texto(JsonElement e, string nombre) => e.TryGetProperty(nombre, out var v) ? v.GetString() : null;
        return new ParametrosCondiciones
        {
            IndicacionMaxCaracteres = c.GetProperty("indicacion_max_caracteres").GetInt32(),
            TextoIndicacion = c.GetProperty("texto_indicacion").GetString()!,
            TextoGenerico = c.GetProperty("texto_generico").GetString()!,
            Condiciones = c.GetProperty("condiciones").EnumerateObject().ToDictionary(
                x => x.Name,
                x => new TextosCondicion(Texto(x.Value, "aviso_menu"), Texto(x.Value, "aviso_comidas_faltantes"),
                    Texto(x.Value, "incompatible_con_hipertension"), Texto(x.Value, "aviso_agua_sin_meta"))),
        };
    }
}

/// <summary>
/// ACT-09.2 · Condiciones de salud que se registran pero NO cambian el menú (hipoglucemia, hipotensión).
/// No hay reglas de alimentación inventadas: solo avisos con lo que indicó el médico y un recordatorio de no saltarse
/// comidas en la hipoglucemia. FiltroReglas, Ranking y el cálculo del requerimiento no cambian.
/// </summary>
public static class CondicionesSinRegla
{
    public const string Hipoglucemia = "hipoglucemia";
    public const string Hipotension = "hipotension";

    /// <summary>
    /// Mensaje de error si las condiciones se contradicen con el perfil (hipotensión + hipertensión); null si están bien.
    /// </summary>
    public static string? Incompatibilidad(bool tieneHipertension, IEnumerable<string> claves, ParametrosCondiciones? parametros = null)
    {
        if (!tieneHipertension) return null;
        var p = parametros ?? ParametrosCondiciones.Predeterminados;
        foreach (var clave in claves)
            if (p.Condiciones.TryGetValue(clave, out var t) && t.IncompatibleConHipertension is { } msg)
                return msg;
        return null;
    }

    /// <summary>Normaliza la indicación: sin espacios sobrantes; vacía = null.</summary>
    public static string? LimpiarIndicacion(string? indicacion)
    {
        if (string.IsNullOrWhiteSpace(indicacion)) return null;
        return string.Join(' ', indicacion.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Avisos del menú: uno por condición y, si la hay, la indicación del médico.</summary>
    public static IReadOnlyList<AvisoSalud> AvisosMenu(IEnumerable<CondicionPerfil> condiciones, ParametrosCondiciones? parametros = null)
    {
        var p = parametros ?? ParametrosCondiciones.Predeterminados;
        var avisos = new List<AvisoSalud>();
        foreach (var c in condiciones.OrderBy(c => c.Clave, StringComparer.Ordinal))
        {
            var texto = p.Condiciones.TryGetValue(c.Clave, out var t) && t.AvisoMenu is { } a
                ? a
                : p.TextoGenerico.Replace("{nombre}", c.Nombre.ToLowerInvariant());
            avisos.Add(new AvisoSalud(c.Clave, texto));
            if (LimpiarIndicacion(c.IndicacionMedica) is { } ind)
                avisos.Add(new AvisoSalud(c.Clave + "_indicacion", p.TextoIndicacion.Replace("{indicacion}", ind)));
        }
        return avisos;
    }

    /// <summary>
    /// Avisos del progreso del día: en la hipoglucemia, las comidas que aún no tienen registros.
    /// Las otras condiciones no tienen aviso en el progreso (no hay nada que medir).
    /// </summary>
    /// <param name="comidasSinRegistro">Nombres de las comidas del día sin registros, en orden (desayuno … cena)</param>
    public static IReadOnlyList<AvisoSalud> AvisosProgreso(
        IEnumerable<CondicionPerfil> condiciones, IReadOnlyList<string> comidasSinRegistro, ParametrosCondiciones? parametros = null)
    {
        var p = parametros ?? ParametrosCondiciones.Predeterminados;
        if (comidasSinRegistro.Count == 0) return [];
        var avisos = new List<AvisoSalud>();
        foreach (var c in condiciones.OrderBy(c => c.Clave, StringComparer.Ordinal))
            if (p.Condiciones.TryGetValue(c.Clave, out var t) && t.AvisoComidasFaltantes is { } plantilla)
                avisos.Add(new AvisoSalud(c.Clave + "_comidas",
                    plantilla.Replace("{comidas}", Unir(comidasSinRegistro))));
        return avisos;
    }

    /// <summary>
    /// ACT-12 - 08.1 · Avisos del agua: con hipotensión y sin meta del médico, se pide registrar la indicación de
    /// líquidos (la hipotensión entra al cálculo del agua SOLO por la meta del médico).
    /// </summary>
    public static IReadOnlyList<AvisoSalud> AvisosAgua(
        IEnumerable<CondicionPerfil> condiciones, bool tieneMetaMedico, ParametrosCondiciones? parametros = null)
    {
        if (tieneMetaMedico) return [];
        var p = parametros ?? ParametrosCondiciones.Predeterminados;
        var avisos = new List<AvisoSalud>();
        foreach (var c in condiciones.OrderBy(c => c.Clave, StringComparer.Ordinal))
            if (p.Condiciones.TryGetValue(c.Clave, out var t) && t.AvisoAguaSinMeta is { } texto)
                avisos.Add(new AvisoSalud(c.Clave + "_agua", texto));
        return avisos;
    }

    /// <summary>"desayuno", "desayuno y cena", "desayuno, merienda y cena"</summary>
    public static string Unir(IReadOnlyList<string> partes) => partes.Count switch
    {
        0 => "",
        1 => partes[0],
        _ => string.Join(", ", partes.Take(partes.Count - 1)) + " y " + partes[^1],
    };
}
