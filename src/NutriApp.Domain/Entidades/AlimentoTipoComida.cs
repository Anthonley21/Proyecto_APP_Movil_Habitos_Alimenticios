namespace NutriApp.Domain.Entidades;

/// <summary>
/// En qué comidas del día es apto cada alimento (varios a varios).
/// Tabla: "AlimentosTiposComida" (ACT-03; ACT-07.3: en plural).
/// </summary>
public class AlimentoTipoComida
{
    /// <summary>Alimento</summary>
    public int AlimentoId { get; set; }

    /// <summary>Tipo de comida</summary>
    public int TipoComidaId { get; set; }

    // Navegación
    public Alimento Alimento { get; set; } = null!;
    public TipoComida TipoComida { get; set; } = null!;
}
