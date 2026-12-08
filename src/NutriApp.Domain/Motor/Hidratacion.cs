using System.Globalization;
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

    // ACT-12 - 08.1 · Cálculo de la meta, tomas antes de comer y aviso de poca agua
    public required double PalReferencia { get; init; }
    public required int RedondeoMl { get; init; }
    public required TimeOnly RecordatorioInicio { get; init; }
    public required TimeOnly RecordatorioFin { get; init; }
    public required IReadOnlyDictionary<string, TimeOnly> HorasComida { get; init; }
    public required string ObjetivoAntesDeComer { get; init; }
    public required int MlPorToma { get; init; }
    public required int MinutosAntes { get; init; }
    public required IReadOnlyList<string> ComidasAntesDeComer { get; init; }
    public required IReadOnlyDictionary<string, string> DeComida { get; init; }
    public required int EdadTexto { get; init; }
    public required string TextoDesdeEdad { get; init; }
    public required string TextoAntesEdad { get; init; }
    public required string TextoMetaGeneral { get; init; }
    public required IReadOnlyDictionary<string, string> TextoSexo { get; init; }
    public required string TextoMetaActividad { get; init; }
    public required string TextoMetaMedico { get; init; }
    public required double FraccionMinimaAviso { get; init; }
    public required int EsperadoMinimoAvisoMl { get; init; }
    public required string TextoAvisoHoy { get; init; }
    public required string TextoAvisoDia { get; init; }

    public static ParametrosHidratacion Predeterminados { get; } = DesdeJson(ParametrosMotor.LeerJsonIncrustado());

    public static ParametrosHidratacion DesdeJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var h = doc.RootElement.GetProperty("hidratacion");
        var meta = h.GetProperty("meta_bebida_ml");
        var pers = h.GetProperty("meta_personalizada_ml");
        var cant = h.GetProperty("cantidad_por_registro_ml");
        var dup = h.GetProperty("duplicados");
        var rec = h.GetProperty("recordatorios");
        var act = h.GetProperty("ajuste_actividad");
        var adc = h.GetProperty("antes_de_comer");
        var tm = h.GetProperty("textos_meta");
        var av = h.GetProperty("aviso_poca_agua");
        static TimeOnly Hora(JsonElement e) => TimeOnly.ParseExact(e.GetString()!, "HH:mm", CultureInfo.InvariantCulture);
        static Dictionary<string, string> Textos(JsonElement e) =>
            e.EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetString()!);
        var p = new ParametrosHidratacion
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
            PalReferencia = act.GetProperty("pal_referencia").GetDouble(),
            RedondeoMl = act.GetProperty("redondeo_ml").GetInt32(),
            RecordatorioInicio = Hora(rec.GetProperty("hora_inicio")),
            RecordatorioFin = Hora(rec.GetProperty("hora_fin")),
            HorasComida = h.GetProperty("horas_comida").EnumerateObject().Where(x => x.Name != "nota")
                .ToDictionary(x => x.Name, x => Hora(x.Value)),
            ObjetivoAntesDeComer = adc.GetProperty("objetivo").GetString()!,
            MlPorToma = adc.GetProperty("ml_por_toma").GetInt32(),
            MinutosAntes = adc.GetProperty("minutos_antes").GetInt32(),
            ComidasAntesDeComer = adc.GetProperty("comidas").EnumerateArray().Select(x => x.GetString()!).ToList(),
            DeComida = Textos(adc.GetProperty("de_comida")),
            EdadTexto = adc.GetProperty("edad_texto").GetInt32(),
            TextoDesdeEdad = adc.GetProperty("texto_desde_edad").GetString()!,
            TextoAntesEdad = adc.GetProperty("texto_antes_edad").GetString()!,
            TextoMetaGeneral = tm.GetProperty("general").GetString()!,
            TextoSexo = Textos(tm.GetProperty("sexo")),
            TextoMetaActividad = tm.GetProperty("actividad").GetString()!,
            TextoMetaMedico = tm.GetProperty("medico").GetString()!,
            FraccionMinimaAviso = av.GetProperty("fraccion_minima").GetDouble(),
            EsperadoMinimoAvisoMl = av.GetProperty("esperado_minimo_ml").GetInt32(),
            TextoAvisoHoy = av.GetProperty("texto_hoy").GetString()!,
            TextoAvisoDia = av.GetProperty("texto_dia").GetString()!,
        };
        if (p.PalReferencia <= 0 || p.RedondeoMl <= 0)
            throw new InvalidOperationException("hidratacion.ajuste_actividad: pal_referencia y redondeo_ml deben ser positivos.");
        foreach (var c in p.ComidasAntesDeComer)
            if (!p.HorasComida.ContainsKey(c) || !p.DeComida.ContainsKey(c))
                throw new InvalidOperationException($"hidratacion: falta la hora o el texto de la comida '{c}'.");
        return p;
    }
}

public static class Hidratacion
{
    /// <summary>
    /// Meta de agua del día [ml]: la que indicó el médico si existe; si no, la general por sexo (EFSA, solo bebida).
    /// Es la BASE, sin el ajuste por actividad (ACT-12 - 08.1: usar <see cref="Meta"/>).
    /// </summary>
    public static int MetaDiariaMl(string sexo, int? metaMedicoMl, ParametrosHidratacion? parametros = null)
    {
        var p = parametros ?? ParametrosHidratacion.Predeterminados;
        if (metaMedicoMl is int m) return m;
        return sexo == "M" ? p.MetaHombreMl : p.MetaMujerMl;
    }

    /// <summary>
    /// ACT-12 - 08.1 · Meta del día con su origen y explicación.
    /// 1) Si el médico indicó una meta, se usa tal cual (así entra la hipotensión o una restricción de líquidos).
    /// 2) Si no: base por sexo (EFSA) × max(1, factorActividad / pal_referencia), redondeada a redondeo_ml.
    /// La meta nunca baja de la base: la EFSA ya asume actividad moderada.
    /// </summary>
    /// <param name="nivelActividad">Clave del nivel ("activo"), solo para el texto</param>
    public static MetaAgua Meta(string sexo, double factorActividad, int? metaMedicoMl, string? nivelActividad = null,
        ParametrosHidratacion? parametros = null)
    {
        var p = parametros ?? ParametrosHidratacion.Predeterminados;
        if (metaMedicoMl is int m)
            return new MetaAgua(m, OrigenMetaAgua.Medico, m, 1, p.TextoMetaMedico.Replace("{meta}", N(m)));

        int baseMl = MetaDiariaMl(sexo, null, p);
        // En decimal: 1,9 / 1,6 = 1,1875 exacto (en double quedaría 1,18749… y el redondeo a 50 ml cambiaría)
        decimal factor = Math.Max(1m, (decimal)factorActividad / (decimal)p.PalReferencia);
        int meta = (int)(Math.Round(baseMl * factor / p.RedondeoMl, MidpointRounding.AwayFromZero) * p.RedondeoMl);
        meta = Math.Max(meta, baseMl);
        var texto = p.TextoMetaGeneral.Replace("{base}", N(baseMl))
            .Replace("{sexo}", p.TextoSexo.GetValueOrDefault(sexo == "M" ? "M" : "F", ""));
        if (meta > baseMl)
            texto += " " + p.TextoMetaActividad.Replace("{nivel}", nivelActividad ?? "").Replace("{meta}", N(meta));
        return new MetaAgua(meta, meta > baseMl ? OrigenMetaAgua.Actividad : OrigenMetaAgua.General, baseMl,
            (double)Math.Round(factor, 4, MidpointRounding.AwayFromZero), texto);
    }

    /// <summary>
    /// ACT-12 - 08.1 · Tomas antes de comer: solo con el objetivo "bajar" (todas las edades; el texto cambia desde
    /// edad_texto). Son parte de la meta del día: si la meta es pequeña (p. ej. la del médico), cada toma se reduce
    /// para que las tres no pasen de la meta.
    /// </summary>
    public static IReadOnlyList<TomaAgua> TomasAntesDeComer(string objetivo, int edad, int metaMl,
        IReadOnlyDictionary<string, TimeOnly>? horasComida = null, ParametrosHidratacion? parametros = null)
    {
        var p = parametros ?? ParametrosHidratacion.Predeterminados;
        if (!string.Equals(objetivo?.Trim(), p.ObjetivoAntesDeComer, StringComparison.OrdinalIgnoreCase)) return [];
        int n = p.ComidasAntesDeComer.Count;
        int ml = Math.Min(p.MlPorToma, metaMl / n / p.RedondeoMl * p.RedondeoMl);
        if (ml <= 0) return [];
        var plantilla = edad >= p.EdadTexto ? p.TextoDesdeEdad : p.TextoAntesEdad;
        return p.ComidasAntesDeComer.Select(c =>
        {
            var hora = (horasComida ?? p.HorasComida).GetValueOrDefault(c, p.HorasComida[c]).AddMinutes(-p.MinutosAntes);
            return new TomaAgua(c, hora, ml, plantilla.Replace("{ml}", N(ml))
                .Replace("{minutos}", N(p.MinutosAntes)).Replace("{de_comida}", p.DeComida[c]));
        }).ToList();
    }

    /// <summary>
    /// ACT-12 - 08.1 · Aviso de poca agua (todas las edades y objetivos). Hoy: se compara con lo que debería llevar
    /// a esta hora (la meta repartida entre el inicio y el fin de los recordatorios). Días pasados: con la meta.
    /// null si va bien o si aún es temprano (lo esperado es menor que esperado_minimo_ml).
    /// </summary>
    public static AvisoSalud? AvisoPocaAgua(int consumidoMl, int metaMl, bool esHoy, TimeOnly horaActual,
        TimeOnly? inicio = null, TimeOnly? fin = null, ParametrosHidratacion? parametros = null)
    {
        var p = parametros ?? ParametrosHidratacion.Predeterminados;
        int esperado = metaMl;
        if (esHoy)
        {
            double desde = (inicio ?? p.RecordatorioInicio).ToTimeSpan().TotalMinutes;
            double hasta = (fin ?? p.RecordatorioFin).ToTimeSpan().TotalMinutes;
            double ahora = horaActual.ToTimeSpan().TotalMinutes;
            double fraccion = hasta <= desde ? 1 : Math.Clamp((ahora - desde) / (hasta - desde), 0, 1);
            esperado = (int)Math.Round(metaMl * fraccion / p.RedondeoMl, MidpointRounding.AwayFromZero) * p.RedondeoMl;
        }
        if (esperado < p.EsperadoMinimoAvisoMl || consumidoMl >= esperado * p.FraccionMinimaAviso) return null;
        var texto = (esHoy ? p.TextoAvisoHoy : p.TextoAvisoDia).Replace("{consumido}", N(consumidoMl))
            .Replace("{esperado}", N(esperado)).Replace("{meta}", N(metaMl));
        return new AvisoSalud("agua_baja", texto);
    }

    private static string N(int x) => x.ToString(CultureInfo.InvariantCulture);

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

/// <summary>Origen de la meta de agua.</summary>
public static class OrigenMetaAgua
{
    public const string Medico = "medico";
    public const string General = "general";
    public const string Actividad = "general_actividad";
}

/// <summary>ACT-12 - 08.1 · Meta de agua del día.</summary>
/// <param name="Ml">Meta [ml/día]</param>
/// <param name="Origen">"medico", "general" o "general_actividad"</param>
/// <param name="BaseMl">Meta por sexo sin ajuste (o la del médico)</param>
/// <param name="FactorActividad">max(1, factor / pal_referencia); 1 con meta del médico</param>
public sealed record MetaAgua(int Ml, string Origen, int BaseMl, double FactorActividad, string Explicacion);

/// <summary>ACT-12 - 08.1 · Una toma de agua antes de una comida.</summary>
public sealed record TomaAgua(string Comida, TimeOnly Hora, int Ml, string Texto);
