using System.ComponentModel.DataAnnotations;

namespace NutriApp.Api.Contratos;

/// <summary>ACT-23 · Un botón de un aviso.</summary>
/// <param name="Texto">Lo que dice el botón (hasta 30 caracteres)</param>
/// <param name="Accion">"cerrar", "enlace" (abre <paramref name="Valor"/>, una dirección https) o "pestana" (va a la
/// pestaña <paramref name="Valor"/>: hoy, registrar, agua, progreso o miperfil)</param>
/// <param name="Estilo">"principal" (verde) o "secundario" (con borde)</param>
public sealed record BotonAvisoDatos(string Texto, string Accion, string? Valor, string Estilo);

/// <summary>ACT-23 · Lo que la app recibe para mostrar la ventana.</summary>
/// <param name="UnaSolaVez">true: la app avisa que lo mostró (POST …/visto) y ya no vuelve a salir</param>
public sealed record AvisoParaUsuario(int Id, string Titulo, string Mensaje, IReadOnlyList<BotonAvisoDatos> Botones, bool UnaSolaVez);

/// <summary>ACT-23 · El botón que tocó la persona (posición: 0, 1 o 2).</summary>
public sealed record RespuestaAvisoSolicitud
{
    [Range(0, 2)] public int Boton { get; init; }
}

/// <summary>
/// ACT-23.1 · Un aviso que bloquea la app (mantenimiento o fin del servicio). Lo pide la app al abrirse, sin sesión.
/// Solo puede tener botones que abren un enlace: no hay forma de cerrarlo.
/// </summary>
/// <param name="Tipo">"mantenimiento" o "fin"</param>
/// <param name="Hasta">Hasta cuándo dura (null = sin fin). La app guarda el aviso para mostrarlo aunque no tenga
/// internet, y lo deja de mostrar sola al pasar esta fecha.</param>
public sealed record AvisoBloqueo(int Id, string Tipo, string Titulo, string Mensaje, IReadOnlyList<BotonAvisoDatos> Botones,
    DateTimeOffset? Hasta);

/// <summary>ACT-23 · Crear o editar un aviso (página de administración).</summary>
public sealed record AvisoSolicitud
{
    /// <summary>ACT-23.1 · "normal" (por defecto), "mantenimiento" o "fin"</summary>
    public string? Tipo { get; init; }

    [Required(ErrorMessage = "Escribe un título."), MaxLength(80, ErrorMessage = "El título puede tener hasta 80 caracteres.")]
    public string Titulo { get; init; } = string.Empty;

    [Required(ErrorMessage = "Escribe el mensaje."), MaxLength(1000, ErrorMessage = "El mensaje puede tener hasta 1000 caracteres.")]
    public string Mensaje { get; init; } = string.Empty;

    public List<BotonAvisoDatos> Botones { get; init; } = [];

    public DateTimeOffset? Desde { get; init; }
    public DateTimeOffset? Hasta { get; init; }

    [Range(0, 365, ErrorMessage = "Los días de uso van de 0 a 365.")]
    public int DiasMinimosUso { get; init; }

    /// <summary>
    /// ACT-23.1 · Solo a estas cuentas (hasta 20 correos). Vacío o null = a todos (o a los que cumplan los días de uso).
    /// </summary>
    public List<string>? Correos { get; init; }

    /// <summary>true: una sola vez a cada persona. false: cada vez que abre la app, hasta que toque un botón.</summary>
    public bool UnaSolaVez { get; init; }

    public bool Activo { get; init; } = true;
}

/// <summary>ACT-23 · Un aviso en la lista de administración, con cuántas personas respondieron y qué botón tocaron.</summary>
/// <param name="Correos">ACT-23.1 · Las cuentas a las que va (vacía = no se filtra por correo)</param>
/// <param name="CorreosSinCuenta">ACT-23.1 · De esos correos, los que no tienen cuenta en NutriApp (no les llegará)</param>
public sealed record AvisoAdministracion(
    int Id, string Tipo, string Titulo, string Mensaje, IReadOnlyList<BotonAvisoDatos> Botones,
    DateTimeOffset? Desde, DateTimeOffset? Hasta, int DiasMinimosUso, bool UnaSolaVez, bool Activo, string Estado,
    DateTimeOffset CreadoEn, int Vistos, int Respuestas, IReadOnlyList<int> RespuestasPorBoton,
    IReadOnlyList<string> Correos, IReadOnlyList<string> CorreosSinCuenta);
