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

/// <summary>ACT-23 · Crear o editar un aviso (página de administración).</summary>
public sealed record AvisoSolicitud
{
    [Required(ErrorMessage = "Escribe un título."), MaxLength(80, ErrorMessage = "El título puede tener hasta 80 caracteres.")]
    public string Titulo { get; init; } = string.Empty;

    [Required(ErrorMessage = "Escribe el mensaje."), MaxLength(1000, ErrorMessage = "El mensaje puede tener hasta 1000 caracteres.")]
    public string Mensaje { get; init; } = string.Empty;

    public List<BotonAvisoDatos> Botones { get; init; } = [];

    public DateTimeOffset? Desde { get; init; }
    public DateTimeOffset? Hasta { get; init; }

    [Range(0, 365, ErrorMessage = "Los días de uso van de 0 a 365.")]
    public int DiasMinimosUso { get; init; }

    /// <summary>true: una sola vez a cada persona. false: cada vez que abre la app, hasta que toque un botón.</summary>
    public bool UnaSolaVez { get; init; }

    public bool Activo { get; init; } = true;
}

/// <summary>ACT-23 · Un aviso en la lista de administración, con cuántas personas respondieron y qué botón tocaron.</summary>
public sealed record AvisoAdministracion(
    int Id, string Titulo, string Mensaje, IReadOnlyList<BotonAvisoDatos> Botones,
    DateTimeOffset? Desde, DateTimeOffset? Hasta, int DiasMinimosUso, bool UnaSolaVez, bool Activo, string Estado,
    DateTimeOffset CreadoEn, int Vistos, int Respuestas, IReadOnlyList<int> RespuestasPorBoton);
