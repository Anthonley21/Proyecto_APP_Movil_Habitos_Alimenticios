namespace NutriApp.Domain.Entidades;

/// <summary>
/// 471 recetas con nutrientes por porción calculados desde sus ingredientes.
/// Tabla: "Platos" (ACT-03).
/// ACT-07.3 · Los ingredientes sin equivalente ya no se repiten aquí: están en PlatoIngredientes (sin AlimentoId).
/// </summary>
public class Plato
{
    /// <summary>Id de la receta (SomosNLP)</summary>
    public int Id { get; set; }

    /// <summary>Nombre del plato</summary>
    public string Nombre { get; set; } = string.Empty;

    /// <summary>
    /// ACT-07.3 · Lo que sigue al tipo en la categoría de la fuente ("Plato Principal - Carne" → "Carne").
    /// Los tipos están en PlatosCategorias (un plato puede tener varios).
    /// </summary>
    public string? Subtipo { get; set; }

    /// <summary>
    /// ACT-07.3 · Aclaración del origen ("adaptación", "Esmeraldas"). Los países o regiones están en PlatosOrigenes;
    /// el plato es ecuatoriano si uno de ellos es Ecuador (ya no se guarda EsEcuatoriana).
    /// </summary>
    public string? NotaOrigen { get; set; }

    /// <summary>preparable en Ecuador · preparable con sustituto · excluida</summary>
    public string Clasificacion { get; set; } = string.Empty;

    /// <summary>Raciones de la receta</summary>
    public int? Raciones { get; set; }

    /// <summary>Peso comestible por porción [g]</summary>
    public int? PorcionG { get; set; }

    /// <summary>Energía por porción [kcal]</summary>
    public decimal? KcalPorcion { get; set; }

    /// <summary>Proteína por porción [g]</summary>
    public decimal? ProteinaGPorcion { get; set; }

    /// <summary>Carbohidratos por porción [g]</summary>
    public decimal? CarbohidratosGPorcion { get; set; }

    /// <summary>Grasa por porción [g]</summary>
    public decimal? GrasaGPorcion { get; set; }

    /// <summary>Fibra por porción [g]</summary>
    public decimal? FibraGPorcion { get; set; }

    /// <summary>Azúcares por porción [g]</summary>
    public decimal? AzucaresGPorcion { get; set; }

    /// <summary>Sodio por porción (sin sal de mesa) [mg]</summary>
    public decimal? SodioMgPorcion { get; set; }

    /// <summary>IG ponderado del plato</summary>
    public int? IndiceGlucemico { get; set; }

    /// <summary>Carga glucémica por porción (≤10 baja, ≥20 alta)</summary>
    public decimal? CargaGlucemicaPorcion { get; set; }

    /// <summary>confiable · aceptable · baja</summary>
    public string CalidadNutricional { get; set; } = string.Empty;

    /// <summary>Proporción de ingredientes resueltos</summary>
    public decimal CoberturaIngredientes { get; set; }

    /// <summary>Energía muy distinta a la estimación de la fuente</summary>
    public bool Revisar { get; set; }

    /// <summary>Tiempo de preparación [min]. ACT-07.3: antes texto "02:30"</summary>
    public int? TiempoMin { get; set; }

    /// <summary>Fácil · Media · Difícil</summary>
    public string? Dificultad { get; set; }

    /// <summary>Receta original</summary>
    public string? Url { get; set; }

    /// <summary>Foto del plato</summary>
    public string? ImagenUrl { get; set; }
}
