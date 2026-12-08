namespace NutriApp.Domain.Entidades;

/// <summary>
/// Alérgenos que contiene cada alimento (varios a varios).
/// Tabla: "AlimentosAlergenos" (ACT-03; ACT-07.3: en plural).
/// </summary>
public class AlimentoAlergeno
{
    /// <summary>Alimento</summary>
    public int AlimentoId { get; set; }

    /// <summary>Alérgeno</summary>
    public int AlergenoId { get; set; }

    // Navegación
    public Alimento Alimento { get; set; } = null!;
    public Alergeno Alergeno { get; set; } = null!;
}
