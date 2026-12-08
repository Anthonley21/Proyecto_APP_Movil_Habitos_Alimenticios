namespace NutriApp.Domain.Entidades;

/// <summary>
/// ACT-07.3 · País o región de origen de un plato (Ecuador, Italia, Europa del Este…).
/// Tabla: "Origenes" (catálogo; se carga desde datos/bd/Origenes.csv).
/// </summary>
public class Origen
{
    /// <summary>Identificador</summary>
    public int Id { get; set; }

    /// <summary>Nombre (único)</summary>
    public string Nombre { get; set; } = string.Empty;
}
