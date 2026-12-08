using System.Globalization;
using System.Text.Json;
using NutriApp.Domain.Entidades;

namespace NutriApp.Domain.Motor;

/// <summary>ACT-12 - 08.1 · Parámetros de la calibración (parametros_motor.json, sección "calibracion_energia").</summary>
public sealed class ParametrosCalibracion
{
    public required double KcalPorKg { get; init; }
    public required int DiasExcluidosInicio { get; init; }
    public required int PrimerAjusteDia { get; init; }
    public required int CadaDias { get; init; }
    public required int VentanaDias { get; init; }
    public required int MinPesosVentana { get; init; }
    public required double AdherenciaMin { get; init; }
    public required double ZonaSinCambioKg { get; init; }
    public required double PasoMax { get; init; }
    public required double FactorMin { get; init; }
    public required double FactorMax { get; init; }
    public required double BajadaMaxKgSemana { get; init; }
    public required IReadOnlyDictionary<string, string> Textos { get; init; }

    public static ParametrosCalibracion Predeterminados { get; } = DesdeJson(ParametrosMotor.LeerJsonIncrustado());

    public static ParametrosCalibracion DesdeJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var c = doc.RootElement.GetProperty("calibracion_energia");
        var p = new ParametrosCalibracion
        {
            KcalPorKg = c.GetProperty("kcal_por_kg").GetDouble(),
            DiasExcluidosInicio = c.GetProperty("dias_excluidos_inicio").GetInt32(),
            PrimerAjusteDia = c.GetProperty("primer_ajuste_dia").GetInt32(),
            CadaDias = c.GetProperty("cada_dias").GetInt32(),
            VentanaDias = c.GetProperty("ventana_dias").GetInt32(),
            MinPesosVentana = c.GetProperty("min_pesos_ventana").GetInt32(),
            AdherenciaMin = c.GetProperty("adherencia_min").GetDouble(),
            ZonaSinCambioKg = c.GetProperty("zona_sin_cambio_kg").GetDouble(),
            PasoMax = c.GetProperty("paso_max").GetDouble(),
            FactorMin = c.GetProperty("factor_min").GetDouble(),
            FactorMax = c.GetProperty("factor_max").GetDouble(),
            BajadaMaxKgSemana = c.GetProperty("bajada_max_kg_semana").GetDouble(),
            Textos = c.GetProperty("textos").EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetString()!),
        };
        if (p.PrimerAjusteDia <= p.DiasExcluidosInicio)
            throw new InvalidOperationException("calibracion_energia: primer_ajuste_dia debe ser mayor que dias_excluidos_inicio.");
        if (p.CadaDias <= 0 || p.VentanaDias <= 0 || p.MinPesosVentana < 2 || p.KcalPorKg <= 0)
            throw new InvalidOperationException("calibracion_energia: cada_dias, ventana_dias y kcal_por_kg deben ser positivos y min_pesos_ventana ≥ 2.");
        if (!(p.FactorMin <= 1 && 1 <= p.FactorMax && p.FactorMin >= 0.5 && p.FactorMax <= 1.5))
            throw new InvalidOperationException("calibracion_energia: el rango del factor debe incluir 1 y estar entre 0,5 y 1,5 (CHECK de la base).");
        foreach (var t in new[] { "ajustado", "sin_cambio", "limite", "en_limite", "poca_adherencia", "pocos_pesos", "bajada_rapida" })
            if (!p.Textos.ContainsKey(t))
                throw new InvalidOperationException($"calibracion_energia.textos: falta '{t}'.");
        return p;
    }
}

/// <summary>Un peso registrado.</summary>
public sealed record PesoDia(DateOnly Fecha, double PesoKg);

/// <summary>Lo registrado en un día: kcal y si tiene las 4 comidas (solo esos días cuentan como "completos").</summary>
public sealed record ComidasDia(DateOnly Fecha, double Kcal, bool Completo);

/// <summary>Un factor de calibración y el día desde el que rige.</summary>
public sealed record FactorVigente(DateOnly Desde, double Factor);

/// <summary>Resultado de una evaluación. Con Motivo "pocos_pesos" no se guarda (se reintenta con el siguiente peso).</summary>
public sealed record ResultadoCalibracion(
    DateOnly Fecha, DateOnly Desde, int PesosUsados, double Adherencia, double? KcalConsumidasPromedio,
    double GastoEstimadoKcal, double? GastoRealKcal, double? CambioRealKg, double? CambioPredichoKg,
    double? CambioPredichoSinCalibrarKg, double FactorAnterior, double Factor, string Motivo, string Explicacion,
    double KcalAntes, double KcalDespues)
{
    public bool SeGuarda => Motivo != MotivoCalibracion.PocosPesos;
}

/// <summary>Un día de la serie peso real frente a predicción.</summary>
public sealed record PuntoPrediccion(DateOnly Fecha, double? PesoRealKg, double PredichoSinCalibrarKg, double PredichoCalibradoKg,
    double Factor);

/// <summary>
/// ACT-12 - 08.1 · Predicción del peso y calibración del gasto con el peso real.
/// <para>Predicción: peso(d+1) = peso(d) − (gasto × factor − kcal consumidas) / 7700. Las kcal consumidas son las
/// registradas si el día tiene las 4 comidas; si no, la meta de ese día.</para>
/// <para>Calibración (días 14, 21, 28… desde el primer peso; la primera semana no cuenta porque se pierde sobre todo
/// agua y glucógeno): gasto real ≈ kcal consumidas + kg perdidos × 7700 / días; factor = gasto real ÷ gasto
/// calculado, con pasos de ±5 % como máximo y entre 0,85 y 1,15 en total.</para>
/// </summary>
public static class Calibracion
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-EC");

    /// <summary>Días de evaluación: inicio + primer_ajuste_dia + k × cada_dias.</summary>
    public static DateOnly? UltimoPuntoDeAjuste(DateOnly inicio, DateOnly hoy, ParametrosCalibracion? parametros = null)
    {
        var p = parametros ?? ParametrosCalibracion.Predeterminados;
        int dias = hoy.DayNumber - inicio.DayNumber;
        if (dias < p.PrimerAjusteDia) return null;
        int k = (dias - p.PrimerAjusteDia) / p.CadaDias;
        return inicio.AddDays(p.PrimerAjusteDia + k * p.CadaDias);
    }

    /// <summary>Siguiente día de evaluación (después de hoy, o hoy mismo si aún no se evaluó).</summary>
    public static DateOnly SiguienteAjuste(DateOnly inicio, DateOnly hoy, DateOnly? ultimaEvaluacion,
        ParametrosCalibracion? parametros = null)
    {
        var p = parametros ?? ParametrosCalibracion.Predeterminados;
        if (TocaEvaluar(inicio, hoy, ultimaEvaluacion, p)) return hoy;
        var ultimo = UltimoPuntoDeAjuste(inicio, hoy, p);
        return ultimo is null ? inicio.AddDays(p.PrimerAjusteDia) : ultimo.Value.AddDays(p.CadaDias);
    }

    /// <summary>¿Hay un día de evaluación (hoy o antes) que todavía no se evaluó?</summary>
    public static bool TocaEvaluar(DateOnly inicio, DateOnly hoy, DateOnly? ultimaEvaluacion, ParametrosCalibracion? parametros = null)
    {
        var punto = UltimoPuntoDeAjuste(inicio, hoy, parametros);
        return punto is not null && (ultimaEvaluacion is null || ultimaEvaluacion.Value < punto.Value);
    }

    /// <summary>Pendiente de la recta de mínimos cuadrados [kg/día]. null con menos de 2 días distintos.</summary>
    public static double? Tendencia(IReadOnlyList<PesoDia> pesos)
    {
        if (pesos.Select(x => x.Fecha).Distinct().Count() < 2) return null;
        double mx = pesos.Average(x => (double)x.Fecha.DayNumber), my = pesos.Average(x => x.PesoKg);
        double sxy = pesos.Sum(x => (x.Fecha.DayNumber - mx) * (x.PesoKg - my));
        double sxx = pesos.Sum(x => Math.Pow(x.Fecha.DayNumber - mx, 2));
        return sxy / sxx;
    }

    /// <summary>
    /// Evalúa la calibración con los datos hasta <paramref name="hoy"/>. <paramref name="datos"/> es el perfil actual
    /// (con el factor vigente en FactorCalibracion y el peso actual).
    /// </summary>
    /// <param name="inicio">Día del primer peso (día 0)</param>
    public static ResultadoCalibracion Evaluar(DatosRequerimiento datos, DateOnly inicio, DateOnly hoy,
        IReadOnlyList<PesoDia> pesos, IReadOnlyDictionary<DateOnly, ComidasDia> comidas,
        ParametrosMotor? parametrosMotor = null, ParametrosCalibracion? parametros = null)
    {
        var p = parametros ?? ParametrosCalibracion.Predeterminados;
        var pm = parametrosMotor ?? ParametrosMotor.Predeterminados;
        double f = datos.FactorCalibracion;

        var desde = inicio.AddDays(p.DiasExcluidosInicio);
        if (hoy.AddDays(-p.VentanaDias) > desde) desde = hoy.AddDays(-p.VentanaDias);
        int dias = Math.Max(1, hoy.DayNumber - desde.DayNumber);

        var enVentana = pesos.Where(x => x.Fecha >= desde && x.Fecha <= hoy).OrderBy(x => x.Fecha).ToList();
        var diasComida = Enumerable.Range(0, dias).Select(i => desde.AddDays(i)).ToList();
        var completos = diasComida.Where(d => comidas.TryGetValue(d, out var c) && c.Completo).Select(d => comidas[d]).ToList();
        double adherencia = R((double)completos.Count / dias, 3);
        double? kcalProm = completos.Count == 0 ? null : R(completos.Average(c => c.Kcal), 1);

        double pesoMedio = enVentana.Count > 0 ? enVentana.Average(x => x.PesoKg) : datos.PesoKg;
        var conPesoMedio = datos with { PesoKg = pesoMedio };
        double gastoSinCalibrar = CalculadoraRequerimiento.Calcular(conPesoMedio with { FactorCalibracion = 1 }, pm).GastoTotalKcal;
        double kcalAntes = CalculadoraRequerimiento.Calcular(datos, pm).KcalDia;

        ResultadoCalibracion Resultado(string motivo, string texto, double nuevo, double? gastoReal = null,
            double? real = null, double? predicho = null, double? sinCalibrar = null) =>
            new(hoy, desde, enVentana.Count, adherencia, kcalProm, gastoSinCalibrar, gastoReal is null ? null : R(gastoReal.Value, 1),
                real is null ? null : R(real.Value, 2), predicho is null ? null : R(predicho.Value, 2),
                sinCalibrar is null ? null : R(sinCalibrar.Value, 2), f, nuevo, motivo, texto, kcalAntes,
                CalculadoraRequerimiento.Calcular(datos with { FactorCalibracion = nuevo }, pm).KcalDia);

        string Fecha(DateOnly d) => d.ToString("dd/MM", Es);

        // 1. Sin pesos suficientes no se puede medir la tendencia (no se guarda; se reintenta con el siguiente peso)
        if (enVentana.Count < p.MinPesosVentana || Tendencia(enVentana) is not double pendiente)
            return Resultado(MotivoCalibracion.PocosPesos, p.Textos["pocos_pesos"]
                .Replace("{min}", p.MinPesosVentana.ToString(Es)).Replace("{desde}", Fecha(desde))
                .Replace("{n}", enVentana.Count.ToString(Es)), f);

        double real = pendiente * dias;
        // Lo que predecían el factor vigente y la fórmula sin calibrar con lo que la persona comió
        // (días sin las 4 comidas: se supone que comió su meta)
        double metaF = CalculadoraRequerimiento.Calcular(conPesoMedio, pm).KcalDia;
        double consumido = diasComida.Sum(d => comidas.TryGetValue(d, out var c) && c.Completo ? c.Kcal : metaF);
        double predicho = -(gastoSinCalibrar * f * dias - consumido) / p.KcalPorKg;
        double sinCalibrar = -(gastoSinCalibrar * dias - consumido) / p.KcalPorKg;

        // 2. Seguridad: bajada demasiado rápida → se suben las calorías aunque falten registros
        double kgSemana = pendiente * 7;
        if (string.Equals(datos.Objetivo?.Trim(), "bajar", StringComparison.OrdinalIgnoreCase) && -kgSemana > p.BajadaMaxKgSemana)
        {
            double subido = R(Math.Min(f + p.PasoMax, p.FactorMax), 3);
            var r = Resultado(MotivoCalibracion.BajadaRapida, "", subido, null, real, predicho, sinCalibrar);
            return r with
            {
                Explicacion = p.Textos["bajada_rapida"].Replace("{kg_semana}", Plantillas.N(-kgSemana, 1))
                    .Replace("{max}", Plantillas.N(p.BajadaMaxKgSemana, 1))
                    .Replace("{antes}", Plantillas.N(r.KcalAntes, 0)).Replace("{despues}", Plantillas.N(r.KcalDespues, 0)),
            };
        }

        // 3. Sin registros de comida no se sabe si la fórmula falló o si comió más: no se toca la meta
        if (adherencia < p.AdherenciaMin || kcalProm is null)
            return Resultado(MotivoCalibracion.PocaAdherencia, p.Textos["poca_adherencia"]
                .Replace("{pct}", Plantillas.N(adherencia * 100, 0)).Replace("{min}", Plantillas.N(p.AdherenciaMin * 100, 0)),
                f, null, real, predicho, sinCalibrar);

        // 4. Gasto que explica el peso real y nuevo factor (pasos de ±paso_max, dentro de factor_min … factor_max)
        double gastoReal = kcalProm.Value - pendiente * p.KcalPorKg;
        double objetivoFactor = gastoReal / gastoSinCalibrar;
        double nuevo = Math.Clamp(objetivoFactor, f - p.PasoMax, f + p.PasoMax);
        nuevo = R(Math.Clamp(nuevo, p.FactorMin, p.FactorMax), 3);
        bool enLimite = nuevo == R(p.FactorMin, 3) && objetivoFactor < nuevo || nuevo == R(p.FactorMax, 3) && objetivoFactor > nuevo;

        string Textos(string clave, ResultadoCalibracion r) => p.Textos[clave]
            .Replace("{antes}", Plantillas.N(r.KcalAntes, 0)).Replace("{despues}", Plantillas.N(r.KcalDespues, 0))
            .Replace("{desde}", Fecha(desde)).Replace("{hasta}", Fecha(hoy))
            .Replace("{real}", ConSigno(real)).Replace("{esperado}", ConSigno(predicho))
            + (enLimite ? p.Textos["limite"].Replace("{limite}", Plantillas.N((nuevo < 1 ? p.FactorMin : p.FactorMax) * 100, 0) + " %") : "");

        if (Math.Abs(real - predicho) < p.ZonaSinCambioKg)
        {
            enLimite = false;
            var r = Resultado(MotivoCalibracion.SinCambio, "", f, gastoReal, real, predicho, sinCalibrar);
            return r with { Explicacion = Textos("sin_cambio", r) };
        }
        if (nuevo == R(f, 3))
        {
            // Ya está en el límite: no se puede ajustar más
            enLimite = false;
            var r = Resultado(MotivoCalibracion.EnLimite, "", f, gastoReal, real, predicho, sinCalibrar);
            return r with
            {
                Explicacion = Textos("en_limite", r)
                    .Replace("{limite}", Plantillas.N((objetivoFactor < f ? p.FactorMin : p.FactorMax) * 100, 0) + " %"),
            };
        }
        var ajustado = Resultado(MotivoCalibracion.Ajustado, "", nuevo, gastoReal, real, predicho, sinCalibrar);
        return ajustado with { Explicacion = Textos("ajustado", ajustado) };
    }

    /// <summary>
    /// Serie día a día desde el primer peso: peso real (si se registró), predicción sin calibrar (factor 1) y
    /// predicción con el factor que estaba vigente cada día. <paramref name="datos"/>: perfil actual (sexo, edad,
    /// estatura, actividad, objetivo); el peso y el factor se toman de cada día.
    /// </summary>
    /// <param name="factores">Factores con el día desde el que rigen (vacío = siempre 1)</param>
    public static IReadOnlyList<PuntoPrediccion> Serie(DatosRequerimiento datos, DateOnly hasta,
        IReadOnlyList<PesoDia> pesos, IReadOnlyList<FactorVigente> factores,
        IReadOnlyDictionary<DateOnly, ComidasDia> comidas,
        ParametrosMotor? parametrosMotor = null, ParametrosCalibracion? parametros = null)
    {
        var p = parametros ?? ParametrosCalibracion.Predeterminados;
        var pm = parametrosMotor ?? ParametrosMotor.Predeterminados;
        var ordenados = pesos.OrderBy(x => x.Fecha).ToList();
        if (ordenados.Count == 0) return [];
        var reales = ordenados.GroupBy(x => x.Fecha).ToDictionary(g => g.Key, g => g.Last().PesoKg);
        var fs = factores.OrderBy(x => x.Desde).ToList();

        double FactorDe(DateOnly d) => fs.LastOrDefault(x => x.Desde <= d)?.Factor ?? 1;
        double Gasto(double peso, double factor) =>
            CalculadoraRequerimiento.Calcular(datos with { PesoKg = peso, FactorCalibracion = 1 }, pm).GastoTotalKcal * factor;

        var serie = new List<PuntoPrediccion>();
        double sin = ordenados[0].PesoKg, cal = sin, ultimoReal = sin;
        for (var d = ordenados[0].Fecha; d <= hasta; d = d.AddDays(1))
        {
            if (reales.TryGetValue(d, out var pr)) ultimoReal = pr;
            double f = FactorDe(d);
            serie.Add(new PuntoPrediccion(d, reales.TryGetValue(d, out var r) ? r : null, R(sin, 2), R(cal, 2), f));
            // Lo que comió ese día: lo registrado si está completo; si no, la meta que la app le mostraba
            // (con su último peso real y el factor vigente)
            double consumido = comidas.TryGetValue(d, out var c) && c.Completo ? c.Kcal
                : CalculadoraRequerimiento.Calcular(datos with { PesoKg = ultimoReal, FactorCalibracion = f }, pm).KcalDia;
            sin -= (Gasto(sin, 1) - consumido) / p.KcalPorKg;
            cal -= (Gasto(cal, f) - consumido) / p.KcalPorKg;
        }
        return serie;
    }

    /// <summary>"+0,3" o "-0,5"</summary>
    public static string ConSigno(double kg) => R(kg, 1) switch
    {
        0 => "0",
        > 0 => "+" + Plantillas.N(kg, 1),
        _ => Plantillas.N(kg, 1),
    };

    private static double R(double x, int d) => Math.Round(x, d, MidpointRounding.AwayFromZero);
}
