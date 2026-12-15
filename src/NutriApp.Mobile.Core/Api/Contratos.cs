namespace NutriApp.Mobile.Core.Api;

// ACT-13 · Copias de los contratos de NutriApp.Api (Contratos/Contratos.cs). Se escriben aparte para que la app no
// dependa del proyecto de la API; la prueba ClienteContraApiTests comprueba contra la API real que coinciden.
// JSON en camelCase (los nombres de la API).

public sealed record RegistroSolicitud(string Correo, string Contrasena, bool AceptaTratamientoDatos);

/// <param name="Recordar">ACT-21 · «Mantener mi sesión iniciada»</param>
public sealed record LoginSolicitud(string Correo, string Contrasena, bool Recordar = false);

public sealed record TokenEmitido(string Token, DateTimeOffset ExpiraEn, string Tipo = "Bearer", bool Recordar = false);

/// <summary>ACT-23 · Un botón de un aviso: acción "cerrar", "enlace" (Valor = https://…) o "pestana" (Valor = hoy, registrar…).</summary>
public sealed record BotonAviso(string Texto, string Accion, string? Valor, string Estilo);

/// <summary>ACT-23 · Un aviso que manda el servidor para mostrar en una ventana.</summary>
public sealed record AvisoRespuesta(int Id, string Titulo, string Mensaje, IReadOnlyList<BotonAviso> Botones, bool UnaSolaVez);

/// <summary>ACT-23.1 · Aviso que bloquea la app (GET api/estado, sin sesión). Tipo: "mantenimiento" o "fin".</summary>
/// <remarks>Hasta: cuándo termina (null = sin fin); la app lo guarda y lo sigue mostrando sin internet hasta esa fecha.</remarks>
public sealed record AvisoBloqueoRespuesta(int Id, string Tipo, string Titulo, string Mensaje, IReadOnlyList<BotonAviso> Botones,
    DateTimeOffset? Hasta = null);

public sealed record CondicionSolicitud(int CondicionId, string? IndicacionMedica);

public sealed record PerfilSolicitud(
    string Sexo,
    int Edad,
    decimal EstaturaCm,
    decimal PesoKg,
    string NivelActividad,
    string Objetivo,
    bool TieneDiabetes,
    bool TieneHipertension,
    int[] AlergenoIds,
    CondicionSolicitud[] Condiciones);

public sealed record AlergenoRespuesta(int Id, string Nombre);

public sealed record CondicionPerfilRespuesta(int Id, string Clave, string Nombre, string? IndicacionMedica, DateOnly RegistradaEn);

public sealed record PerfilRespuesta(
    string Sexo,
    int Edad,
    decimal EstaturaCm,
    decimal PesoKg,
    string NivelActividad,
    decimal FactorActividad,
    string Objetivo,
    bool TieneDiabetes,
    bool TieneHipertension,
    IReadOnlyList<AlergenoRespuesta> Alergenos,
    DateTime ActualizadoEn,
    IReadOnlyList<CondicionPerfilRespuesta> Condiciones);

/// <summary>Condición de salud del catálogo (GET /api/condiciones).</summary>
public sealed record CondicionRespuesta(int Id, string Clave, string Nombre, string Descripcion, bool AdaptaMenu);

/// <summary>Lo que usa la app de GET /api/perfil/requerimiento (la respuesta trae más campos).</summary>
public sealed record RequerimientoResumen(double TmbKcal, double GastoTotalKcal, double AjusteObjetivoKcal, double KcalDia,
    bool SeAplicoMinimo);

/// <summary>Error en formato ProblemDetails (RFC 9457) que devuelve la API.</summary>
public sealed record ProblemaApi(string? Title, string? Detail, int? Status,
    Dictionary<string, string[]>? Errors);
