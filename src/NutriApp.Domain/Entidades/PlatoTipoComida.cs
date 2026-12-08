namespace NutriApp.Domain.Entidades;

/// <summary>
/// En qué comidas del día es apto cada plato (varios a varios).
/// Tabla: "PlatosTiposComida" (ACT-03; ACT-07.3: en plural).
/// </summary>
public class PlatoTipoComida
{
    /// <summary>Plato</summary>
    public int PlatoId { get; set; }

    /// <summary>Tipo de comida</summary>
    public int TipoComidaId { get; set; }

    // Navegación
    public Plato Plato { get; set; } = null!;
    public TipoComida TipoComida { get; set; } = null!;
}
