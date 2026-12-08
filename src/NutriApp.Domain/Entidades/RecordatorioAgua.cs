namespace NutriApp.Domain.Entidades;

/// <summary>
/// ACT-07.2 · Configuración de los recordatorios para tomar agua (1 a 1 con el perfil). La app programa las
/// notificaciones con estos datos. Tabla: "RecordatoriosAgua".
/// </summary>
public class RecordatorioAgua
{
    /// <summary>Perfil (también es la clave: un perfil, una configuración)</summary>
    public int PerfilId { get; set; }

    /// <summary>Si los recordatorios están encendidos</summary>
    public bool Activo { get; set; } = true;

    /// <summary>Primer recordatorio del día (hora local)</summary>
    public TimeOnly HoraInicio { get; set; } = new(8, 0);

    /// <summary>Último recordatorio del día (hora local)</summary>
    public TimeOnly HoraFin { get; set; } = new(20, 0);

    /// <summary>Cada cuántos minutos (30 a 240)</summary>
    public int IntervaloMin { get; set; } = 120;

    /// <summary>Última modificación</summary>
    public DateTime ActualizadoEn { get; set; }

    // Navegación
    public PerfilUsuario Perfil { get; set; } = null!;
}
