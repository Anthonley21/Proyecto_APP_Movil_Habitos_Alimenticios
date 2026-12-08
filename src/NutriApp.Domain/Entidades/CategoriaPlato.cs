namespace NutriApp.Domain.Entidades;

/// <summary>
/// ACT-07.3 · Tipo de plato de la fuente (Sopa, Plato Principal, Postre…).
/// Tabla: "CategoriasPlato" (catálogo; se carga desde datos/bd/CategoriasPlato.csv).
/// </summary>
public class CategoriaPlato
{
    /// <summary>Identificador</summary>
    public int Id { get; set; }

    /// <summary>Nombre (único)</summary>
    public string Nombre { get; set; } = string.Empty;
}
