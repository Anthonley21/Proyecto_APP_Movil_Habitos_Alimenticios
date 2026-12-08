namespace NutriApp.Domain.Entidades;

/// <summary>
/// ACT-07.3 · Orígenes de cada plato (varios a varios). Antes: texto "Italia/Ecuador (adaptación)" en Platos.PaisOrigen.
/// Tabla: "PlatosOrigenes".
/// </summary>
public class PlatoOrigen
{
    /// <summary>Plato</summary>
    public int PlatoId { get; set; }

    /// <summary>Origen</summary>
    public int OrigenId { get; set; }

    /// <summary>Orden en que lo nombra la fuente (1 = el principal)</summary>
    public int Orden { get; set; }

    // Navegación
    public Plato Plato { get; set; } = null!;
    public Origen Origen { get; set; } = null!;
}
