namespace NutriApp.Domain.Entidades;

/// <summary>
/// ACT-07.2 · Agua que tomó la persona. Solo cuenta el agua (no otras bebidas) y solo suman al día los registros
/// confirmados. Si vino de una foto, la foto queda en <see cref="FotoAgua"/> (1 a 1). Tabla: "RegistrosAgua".
/// </summary>
public class RegistroAgua
{
    /// <summary>Identificador</summary>
    public int Id { get; set; }

    /// <summary>Perfil</summary>
    public int PerfilId { get; set; }

    /// <summary>Cuándo tomó el agua (con foto: la fecha de toma del EXIF)</summary>
    public DateTime FechaHoraConsumo { get; set; }

    /// <summary>Día local al que suma (Ecuador, UTC−5)</summary>
    public DateOnly Fecha { get; set; }

    /// <summary>Cantidad confirmada por la persona [ml]. Vacía mientras no se confirme ni haya estimación.</summary>
    public int? CantidadMl { get; set; }

    /// <summary>"foto" o "manual"</summary>
    public string Origen { get; set; } = OrigenAgua.Foto;

    /// <summary>"por_confirmar", "confirmado" o "rechazado"</summary>
    public string Estado { get; set; } = EstadoRegistroAgua.PorConfirmar;

    /// <summary>Momento del registro</summary>
    public DateTime CreadoEn { get; set; }

    // Navegación
    public PerfilUsuario Perfil { get; set; } = null!;
    public FotoAgua? Foto { get; set; }
}

/// <summary>Valores de RegistrosAgua.Origen (CHECK en la base).</summary>
public static class OrigenAgua
{
    public const string Foto = "foto";
    public const string Manual = "manual";
}

/// <summary>Valores de RegistrosAgua.Estado (CHECK en la base). Solo "confirmado" suma al día.</summary>
public static class EstadoRegistroAgua
{
    public const string PorConfirmar = "por_confirmar";
    public const string Confirmado = "confirmado";
    public const string Rechazado = "rechazado";
}
