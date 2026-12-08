namespace NutriApp.Domain.Motor;

/// <summary>
/// ACT-07.3 · Datos glucémicos que antes se guardaban en Alimentos (CarbDisponibleG, CategoriaIG, CargaGlucemica100g).
/// Dependen solo de carbohidratos, fibra e IG (dependencia transitiva, 3FN), así que ahora se calculan y no pueden
/// quedar inconsistentes. Las reglas son las mismas de ACT-06; reproducen los 997 valores que tenía el CSV.
/// </summary>
public static class Glucemia
{
    /// <summary>Por debajo de esto el IG no aplica: casi no hay carbohidratos que eleven la glucosa [g/100 g].</summary>
    public const decimal CarbDisponibleMinimoG = 5m;

    /// <summary>IG ≤ 55 bajo; 56 a 69 medio; ≥ 70 alto (escala con glucosa = 100).</summary>
    public const int IgBajoHasta = 55;
    public const int IgAltoDesde = 70;

    public const string NoAplica = "no aplica (bajo en carbohidratos)";
    public const string SinDato = "sin dato";

    /// <summary>Carbohidratos disponibles = carbohidratos totales − fibra (nunca negativo) [g].</summary>
    public static decimal CarbDisponible(decimal carbohidratosG, decimal? fibraG) =>
        Math.Max(carbohidratosG - (fibraG ?? 0m), 0m);

    /// <summary>"bajo" · "medio" · "alto" · "no aplica (bajo en carbohidratos)" · "sin dato".</summary>
    public static string CategoriaIG(decimal carbDisponibleG, int? indiceGlucemico) =>
        carbDisponibleG < CarbDisponibleMinimoG ? NoAplica
        : indiceGlucemico is not int ig ? SinDato
        : ig <= IgBajoHasta ? "bajo"
        : ig < IgAltoDesde ? "medio"
        : "alto";

    /// <summary>Carga glucémica por 100 g = IG × carbohidratos disponibles / 100 (null si no hay IG).</summary>
    public static decimal? CargaGlucemica(decimal carbDisponibleG, int? indiceGlucemico) =>
        indiceGlucemico is int ig ? Math.Round(ig * carbDisponibleG / 100m, 1, MidpointRounding.AwayFromZero) : null;
}
