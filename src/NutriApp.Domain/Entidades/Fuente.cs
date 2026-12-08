namespace NutriApp.Domain.Entidades;

/// <summary>
/// ACT-07.3 · Fuente de los datos nutricionales de un alimento (USDA, INCAP, etiqueta…).
/// Tabla: "FuentesDatos" (catálogo; se carga desde datos/bd/FuentesDatos.csv).
/// </summary>
public class Fuente
{
    /// <summary>Identificador</summary>
    public int Id { get; set; }

    /// <summary>Nombre (único)</summary>
    public string Nombre { get; set; } = string.Empty;
}
