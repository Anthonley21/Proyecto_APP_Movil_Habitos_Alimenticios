using System.Numerics;
using System.Text.Json;

namespace NutriApp.Domain.Motor;

/// <summary>
/// ACT-07.2 · Parámetros del registro de agua (parametros_motor.json, sección "hidratacion") y las reglas que no
/// dependen de la base: meta diaria, ventana de la foto y comparación de hashes perceptuales.
/// </summary>
public sealed class ParametrosHidratacion
{
    public required int MetaMujerMl { get; init; }
    public required int MetaHombreMl { get; init; }
    public required int MetaPersonalizadaMinMl { get; init; }
    public required int MetaPersonalizadaMaxMl { get; init; }
    public required int CantidadMinMl { get; init; }
    public required int CantidadMaxMl { get; init; }
    public required int FotoMinutosMax { get; init; }
    public required int DistanciaHammingMax { get; init; }
    public required int DiasAComparar { get; init; }

    public static ParametrosHidratacion Predeterminados { get; } = DesdeJson(ParametrosMotor.LeerJsonIncrustado());

    public static ParametrosHidratacion DesdeJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var h = doc.RootElement.GetProperty("hidratacion");
        var meta = h.GetProperty("meta_bebida_ml");
        var pers = h.GetProperty("meta_personalizada_ml");
        var cant = h.GetProperty("cantidad_por_registro_ml");
        var dup = h.GetProperty("duplicados");
        return new ParametrosHidratacion
        {
            MetaMujerMl = meta.GetProperty("F").GetInt32(),
            MetaHombreMl = meta.GetProperty("M").GetInt32(),
            MetaPersonalizadaMinMl = pers.GetProperty("min").GetInt32(),
            MetaPersonalizadaMaxMl = pers.GetProperty("max").GetInt32(),
            CantidadMinMl = cant.GetProperty("min").GetInt32(),
            CantidadMaxMl = cant.GetProperty("max").GetInt32(),
            FotoMinutosMax = h.GetProperty("foto_minutos_max").GetInt32(),
            DistanciaHammingMax = dup.GetProperty("distancia_hamming_max").GetInt32(),
            DiasAComparar = dup.GetProperty("dias_a_comparar").GetInt32(),
        };
    }
}

public static class Hidratacion
{
    /// <summary>
    /// Meta de agua del día [ml]: la que indicó el médico si existe; si no, la general por sexo (EFSA, solo bebida).
    /// </summary>
    public static int MetaDiariaMl(string sexo, int? metaMedicoMl, ParametrosHidratacion? parametros = null)
    {
        var p = parametros ?? ParametrosHidratacion.Predeterminados;
        if (metaMedicoMl is int m) return m;
        return sexo == "M" ? p.MetaHombreMl : p.MetaMujerMl;
    }

    /// <summary>
    /// ¿La foto es reciente? Debe tomarse con la cámara desde la app: la fecha EXIF no puede ser futura (1 minuto de
    /// margen por relojes desfasados) ni de hace más de foto_minutos_max.
    /// </summary>
    public static bool FotoReciente(DateTime fechaTomaUtc, DateTime recibidaUtc, ParametrosHidratacion? parametros = null)
    {
        var p = parametros ?? ParametrosHidratacion.Predeterminados;
        var diferencia = recibidaUtc - fechaTomaUtc;
        return diferencia >= TimeSpan.FromMinutes(-1) && diferencia <= TimeSpan.FromMinutes(p.FotoMinutosMax);
    }

    /// <summary>Bits distintos entre dos hashes perceptuales de 64 bits (distancia de Hamming).</summary>
    public static int DistanciaHamming(long a, long b) => BitOperations.PopCount((ulong)(a ^ b));

    /// <summary>¿Es la misma imagen (reenviada, recortada o recomprimida)? Distancia ≤ distancia_hamming_max.</summary>
    public static bool MismaImagen(long a, long b, ParametrosHidratacion? parametros = null) =>
        DistanciaHamming(a, b) <= (parametros ?? ParametrosHidratacion.Predeterminados).DistanciaHammingMax;
}
