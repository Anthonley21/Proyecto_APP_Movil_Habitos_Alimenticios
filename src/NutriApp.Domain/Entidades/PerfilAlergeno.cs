namespace NutriApp.Domain.Entidades;

/// <summary>
/// Alérgenos que el usuario debe evitar (varios a varios).
/// Tabla: "PerfilesAlergenos" (ACT-03; ACT-07.3: en plural).
/// </summary>
public class PerfilAlergeno
{
    /// <summary>Perfil</summary>
    public int PerfilId { get; set; }

    /// <summary>Alérgeno</summary>
    public int AlergenoId { get; set; }

    // Navegación
    public PerfilUsuario Perfil { get; set; } = null!;
    public Alergeno Alergeno { get; set; } = null!;
}
