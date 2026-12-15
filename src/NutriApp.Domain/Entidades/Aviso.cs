namespace NutriApp.Domain.Entidades;

/// <summary>
/// ACT-23 · Un aviso o comunicado que el equipo publica desde la página de administración y que la app muestra en una
/// ventana encima de todo (por ejemplo, el enlace a la encuesta de la evaluación al día 14). Tabla: "Avisos".
/// </summary>
public static class TiposAviso
{
    public const string Normal = "normal";
    public const string Mantenimiento = "mantenimiento";
    public const string Fin = "fin";

    public static readonly IReadOnlySet<string> Todos = new HashSet<string> { Normal, Mantenimiento, Fin };

    public static bool Bloquea(string tipo) => tipo is Mantenimiento or Fin;
}

public class Aviso
{
    public int Id { get; set; }

    /// <summary>
    /// ACT-23.1 · "normal": la ventana de siempre (después de iniciar sesión, a quien corresponda). "mantenimiento" o
    /// "fin" (el servicio terminó): bloquean la app desde que se abre, incluso antes de iniciar sesión, y no se pueden
    /// cerrar. Como máximo 2 avisos de bloqueo activos a la vez.
    /// </summary>
    public string Tipo { get; set; } = TiposAviso.Normal;

    /// <summary>Título de la ventana</summary>
    public string Titulo { get; set; } = string.Empty;

    /// <summary>Texto (puede tener saltos de línea)</summary>
    public string Mensaje { get; set; } = string.Empty;

    /// <summary>De 1 a 3 botones en JSON: [{"texto","accion":"cerrar|enlace|pestana","valor","estilo":"principal|secundario"}]</summary>
    public string BotonesJson { get; set; } = "[]";

    /// <summary>Desde cuándo se muestra (null = desde ya)</summary>
    public DateTime? Desde { get; set; }

    /// <summary>Hasta cuándo se muestra (null = sin fin)</summary>
    public DateTime? Hasta { get; set; }

    /// <summary>Solo a quienes registraron algo (comida, agua o peso) en al menos estos días distintos. 0 = a todos.</summary>
    public int DiasMinimosUso { get; set; }

    /// <summary>
    /// ACT-23.1 · Solo a estas cuentas: correos en minúsculas, uno por línea (null = no se filtra por correo). Sirve,
    /// por ejemplo, para mandarse primero el aviso a uno mismo y revisar cómo se ve antes de mandarlo a todos.
    /// </summary>
    public string? Correos { get; set; }

    /// <summary>
    /// true: se muestra una sola vez a cada persona (aunque no toque ningún botón). false: sale cada vez que abre la
    /// app hasta que toque un botón.
    /// </summary>
    public bool UnaSolaVez { get; set; }

    /// <summary>Apagado: no se muestra a nadie (se conserva con sus respuestas)</summary>
    public bool Activo { get; set; } = true;

    public DateTime CreadoEn { get; set; }
    public DateTime ActualizadoEn { get; set; }

    public List<AvisoRespuesta> Respuestas { get; set; } = [];
}

/// <summary>
/// ACT-23 · Qué hizo una persona con un aviso: lo vio (avisos de una sola vez) o tocó un botón. Con una fila aquí, ese
/// aviso ya no se le vuelve a mostrar. Se borra sola si la persona elimina su cuenta. Tabla: "AvisosRespuestas".
/// </summary>
public class AvisoRespuesta
{
    public int Id { get; set; }
    public int AvisoId { get; set; }

    /// <summary>Usuario de Identity (AspNetUsers)</summary>
    public string UsuarioId { get; set; } = string.Empty;

    /// <summary>Posición del botón tocado (0, 1 o 2); null si solo lo vio y no tocó nada</summary>
    public int? Boton { get; set; }

    /// <summary>Acción de ese botón cuando se tocó ("cerrar", "enlace" o "pestana"), o "visto"</summary>
    public string Accion { get; set; } = string.Empty;

    public DateTime RespondidoEn { get; set; }

    public Aviso Aviso { get; set; } = null!;
}
