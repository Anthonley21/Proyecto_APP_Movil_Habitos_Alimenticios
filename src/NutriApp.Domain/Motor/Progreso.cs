namespace NutriApp.Domain.Motor;

/// <summary>Energía y nutrientes de una cantidad consumida.</summary>
/// <param name="AzucaresG">null si el alimento no tiene el dato</param>
/// <param name="SodioMg">null si el alimento no tiene el dato</param>
public sealed record Nutrientes(double Kcal, double ProteinaG, double CarbohidratosG, double GrasaG, double? AzucaresG, double? SodioMg);

/// <summary>
/// ACT-12 · Cuánto aporta una cantidad de un alimento o plato. Alimentos: valores por 100 g (o 100 ml);
/// platos: valores por porción, proporcionales a los gramos.
/// </summary>
public static class CalculoConsumo
{
    public static Nutrientes DeAlimento(AlimentoMotor a, double gramos)
    {
        double f = gramos / 100;
        return new Nutrientes(R(a.KcalPor100 * f, 1), R(a.ProteinaPor100 * f, 1), R(a.CarbohidratosPor100 * f, 1),
            R(a.GrasaPor100 * f, 1), a.AzucaresPor100 is null ? null : R(a.AzucaresPor100.Value * f, 1),
            a.SodioMgPor100 is null ? null : R(a.SodioMgPor100.Value * f, 0));
    }

    /// <summary>null si el plato no tiene porción o energía (no se puede calcular).</summary>
    public static Nutrientes? DePlato(PlatoMotor pl, double gramos)
    {
        if (pl.PorcionG is null or <= 0 || pl.KcalPorcion is null) return null;
        double f = gramos / pl.PorcionG.Value;
        return new Nutrientes(R(pl.KcalPorcion.Value * f, 1), R((pl.ProteinaGPorcion ?? 0) * f, 1),
            R((pl.CarbohidratosGPorcion ?? 0) * f, 1), R((pl.GrasaGPorcion ?? 0) * f, 1),
            pl.AzucaresGPorcion is null ? null : R(pl.AzucaresGPorcion.Value * f, 1),
            pl.SodioMgPorcion is null ? null : R(pl.SodioMgPorcion.Value * f, 0));
    }

    /// <summary>
    /// Texto de la cantidad: "1½ × 1 taza" si son medias porciones exactas; si no, "85 g". Platos: "1 porción (343 g)".
    /// </summary>
    public static string Cantidad(TipoCandidato tipo, double gramos, string porcion, double porcionGramos, string unidad)
    {
        double veces = porcionGramos > 0 ? gramos / porcionGramos : 0;
        bool medias = veces > 0 && Math.Abs(veces * 2 - Math.Round(veces * 2)) < 0.01;
        if (tipo == TipoCandidato.Plato)
            return medias
                ? $"{FiltroReglas.Fraccion(Math.Round(veces * 2) / 2)} {(veces <= 1 ? "porción" : "porciones")} ({Plantillas.N(gramos, 0)} g)"
                : $"{Plantillas.N(gramos, 0)} g";
        if (!medias) return $"{Plantillas.N(gramos, 0)} {unidad}";
        double m = Math.Round(veces * 2) / 2;
        return m == 1 ? porcion : $"{FiltroReglas.Fraccion(m)} × {porcion}";
    }

    private static double R(double x, int d) => Math.Round(x, d, MidpointRounding.AwayFromZero);
}

/// <summary>Lo que se registró en una comida (para el progreso).</summary>
public sealed record Consumo(int TipoComidaId, Nutrientes Nutrientes);

/// <summary>"sin_registros", "por_debajo", "dentro" o "por_encima" de la meta (con el margen de ±10 %).</summary>
public static class EstadoMeta
{
    public const string SinRegistros = "sin_registros";
    public const string PorDebajo = "por_debajo";
    public const string Dentro = "dentro";
    public const string PorEncima = "por_encima";

    public static string De(double consumido, double meta, double tolerancia, bool hayRegistros) =>
        !hayRegistros ? SinRegistros
        : consumido < meta * (1 - tolerancia) - 1e-9 ? PorDebajo
        : consumido > meta * (1 + tolerancia) + 1e-9 ? PorEncima
        : Dentro;
}

/// <summary>Meta y consumo de una comida.</summary>
public sealed record ProgresoComida(int TipoComidaId, string Comida, double MetaKcal, double KcalConsumidas,
    double Porcentaje, int Registros, string Estado);

/// <summary>Progreso de un día.</summary>
/// <param name="SodioCompleto">false si algún registro no tiene dato de sodio (entonces el total es "al menos")</param>
/// <param name="AzucaresLibresMaxG">Referencia de la OMS (10 % de la energía). Los registros suman azúcares TOTALES
/// (los de la fruta y la leche también), así que solo es una referencia, no un límite que se compare</param>
public sealed record ProgresoDia(
    DateOnly Fecha, double KcalObjetivo, double KcalConsumidas, double Porcentaje, double KcalRestantes, string Estado,
    Macronutrientes MacrosObjetivo, Macronutrientes MacrosConsumidos,
    double SodioMg, bool SodioCompleto, double SodioMaxMg,
    double AzucaresG, double AzucaresLibresMaxG,
    IReadOnlyList<ProgresoComida> Comidas);

/// <summary>Un día de la serie del periodo.</summary>
public sealed record DiaPeriodo(DateOnly Fecha, double KcalObjetivo, double KcalConsumidas, double Porcentaje, string Estado);

/// <summary>Resumen del periodo.</summary>
/// <param name="PorcentajeCumplimiento">Días dentro de la meta ÷ días con registros × 100 (null si no hay registros)</param>
public sealed record ProgresoPeriodo(
    DateOnly Desde, DateOnly Hasta, int DiasConRegistros, int DiasDentroMeta, double? PorcentajeCumplimiento,
    double? PromedioKcal, IReadOnlyList<DiaPeriodo> Dias);

/// <summary>
/// ACT-12 · Progreso: energía consumida frente a la meta del día y de cada comida (ACT-08), con el mismo margen
/// de ±10 % que usa el motor. Un día "cumple" si queda dentro de ese margen.
/// </summary>
public static class CalculadoraProgreso
{
    public static ProgresoDia Dia(DateOnly fecha, Requerimiento req, IReadOnlyCollection<Consumo> consumos,
        ParametrosFiltro? parametros = null, Plantillas? plantillas = null)
    {
        var p = parametros ?? ParametrosFiltro.Predeterminados;
        var t = plantillas ?? Plantillas.Predeterminadas;
        double tol = p.ToleranciaPrincipal;
        double kcal = R(consumos.Sum(c => c.Nutrientes.Kcal), 1);

        var comidas = req.Comidas.Select(c =>
        {
            var suyos = consumos.Where(x => x.TipoComidaId == c.TipoComidaId).ToList();
            double k = R(suyos.Sum(x => x.Nutrientes.Kcal), 1);
            return new ProgresoComida(c.TipoComidaId, c.Nombre, c.Kcal, k, Pct(k, c.Kcal), suyos.Count,
                EstadoMeta.De(k, c.Kcal, tol, suyos.Count > 0));
        }).ToList();

        return new ProgresoDia(fecha, req.KcalDia, kcal, Pct(kcal, req.KcalDia), R(Math.Max(0, req.KcalDia - kcal), 1),
            EstadoMeta.De(kcal, req.KcalDia, tol, consumos.Count > 0),
            req.MacrosDia,
            new Macronutrientes(R(consumos.Sum(c => c.Nutrientes.ProteinaG), 1),
                R(consumos.Sum(c => c.Nutrientes.CarbohidratosG), 1), R(consumos.Sum(c => c.Nutrientes.GrasaG), 1)),
            R(consumos.Sum(c => c.Nutrientes.SodioMg ?? 0), 0), consumos.All(c => c.Nutrientes.SodioMg is not null),
            t.SodioMaxDiaMg,
            R(consumos.Sum(c => c.Nutrientes.AzucaresG ?? 0), 1), req.AzucaresLibresMaxG,
            comidas);
    }

    /// <summary>Serie de días (con o sin registros) y su resumen. kcalPorDia: solo los días con registros.</summary>
    public static ProgresoPeriodo Periodo(DateOnly desde, DateOnly hasta, double kcalObjetivo,
        IReadOnlyDictionary<DateOnly, double> kcalPorDia, ParametrosFiltro? parametros = null)
    {
        var p = parametros ?? ParametrosFiltro.Predeterminados;
        var dias = new List<DiaPeriodo>();
        for (var d = desde; d <= hasta; d = d.AddDays(1))
        {
            bool hay = kcalPorDia.TryGetValue(d, out var k);
            k = R(k, 1);
            dias.Add(new DiaPeriodo(d, kcalObjetivo, k, Pct(k, kcalObjetivo),
                EstadoMeta.De(k, kcalObjetivo, p.ToleranciaPrincipal, hay)));
        }
        var con = dias.Where(x => x.Estado != EstadoMeta.SinRegistros).ToList();
        int dentro = con.Count(x => x.Estado == EstadoMeta.Dentro);
        return new ProgresoPeriodo(desde, hasta, con.Count, dentro,
            con.Count == 0 ? null : R(100.0 * dentro / con.Count, 1),
            con.Count == 0 ? null : R(con.Average(x => x.KcalConsumidas), 1),
            dias);
    }

    private static double Pct(double x, double meta) => meta <= 0 ? 0 : R(x / meta * 100, 1);
    private static double R(double x, int d) => Math.Round(x, d, MidpointRounding.AwayFromZero);
}
