namespace NutriApp.Domain.Entidades;

/// <summary>
/// ACT-07.3 · Tipos de cada plato (varios a varios). Antes: texto "Desayuno/Plato Principal - Huevos" en Platos.Categoria.
/// Tabla: "PlatosCategorias".
/// </summary>
public class PlatoCategoria
{
    /// <summary>Plato</summary>
    public int PlatoId { get; set; }

    /// <summary>CategoriaPlato</summary>
    public int CategoriaId { get; set; }

    /// <summary>Orden en que lo nombra la fuente (1 = el principal)</summary>
    public int Orden { get; set; }

    // Navegación
    public Plato Plato { get; set; } = null!;
    public CategoriaPlato Categoria { get; set; } = null!;
}
