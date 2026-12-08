namespace NutriApp.Domain.Entidades;

/// <summary>
/// ACT-07.2 · Catálogo de recipientes para el agua (vaso, taza, botella, tomatodo) con su volumen típico.
/// Lo usan el registro manual y el análisis de la foto. Tabla: "TiposRecipiente".
/// </summary>
public class TipoRecipiente
{
    /// <summary>Identificador</summary>
    public int Id { get; set; }

    /// <summary>Nombre: "Vaso", "Taza", "Botella pequeña", "Tomatodo"</summary>
    public string Nombre { get; set; } = string.Empty;

    /// <summary>Volumen típico [ml]</summary>
    public int VolumenTipicoMl { get; set; }
}
