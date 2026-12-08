namespace NutriApp.Domain.Entidades;

/// <summary>
/// ACT-09.2 · Catálogo de condiciones de salud que la app REGISTRA pero que no cambian el menú
/// (hipoglucemia, hipotensión). La diabetes y la hipertensión no están aquí: tienen reglas propias
/// (columnas TieneDiabetes y TieneHipertension del perfil).
/// Tabla: "CondicionesSalud".
/// </summary>
public class CondicionSalud
{
    /// <summary>Identificador (fijo, no autogenerado)</summary>
    public int Id { get; set; }

    /// <summary>Clave estable para el código y los textos: "hipoglucemia", "hipotension"</summary>
    public string Clave { get; set; } = string.Empty;

    /// <summary>Nombre para mostrar</summary>
    public string Nombre { get; set; } = string.Empty;

    /// <summary>Explicación corta para la pantalla del perfil</summary>
    public string Descripcion { get; set; } = string.Empty;
}
