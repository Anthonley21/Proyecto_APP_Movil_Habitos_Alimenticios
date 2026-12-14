using System.ComponentModel.DataAnnotations;

namespace NutriApp.Api.Contratos;

// Lo que entra y sale de la API. Las entidades de la base NUNCA se devuelven directamente:
// así no se filtran columnas internas (UsuarioId, hashes, etc.).

// ---------- Autenticación ----------

public sealed record RegistroSolicitud
{
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no es válido.")]
    [MaxLength(254)]
    public string Correo { get; init; } = string.Empty;

    /// <summary>Mínimo 10 caracteres, con mayúscula, minúscula y número.</summary>
    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [MaxLength(128, ErrorMessage = "La contraseña no puede pasar de 128 caracteres.")]
    public string Contrasena { get; init; } = string.Empty;

    /// <summary>Consentimiento para tratar datos de salud (LOPDP, datos sensibles). Debe ser true.</summary>
    public bool AceptaTratamientoDatos { get; init; }
}

public sealed record LoginSolicitud
{
    [Required, EmailAddress, MaxLength(254)]
    public string Correo { get; init; } = string.Empty;

    [Required, MaxLength(128)]
    public string Contrasena { get; init; } = string.Empty;

    /// <summary>
    /// ACT-21 · «Mantener mi sesión iniciada»: el token dura <see cref="Seguridad.OpcionesJwt.DiasRecordar"/> días y la app
    /// lo renueva sola (POST /api/cuenta/renovar). Sin marcar: los minutos de siempre.
    /// </summary>
    public bool Recordar { get; init; }
}

public sealed record ConfirmarContrasenaSolicitud
{
    [Required(ErrorMessage = "Confirma con tu contraseña.")]
    [MaxLength(128)]
    public string Contrasena { get; init; } = string.Empty;
}

// ---------- Perfil ----------

public sealed record PerfilSolicitud
{
    /// <summary>'F' o 'M'</summary>
    [Required(ErrorMessage = "El sexo es obligatorio.")]
    [RegularExpression("^[FMfm]$", ErrorMessage = "El sexo debe ser F o M.")]
    public string Sexo { get; init; } = string.Empty;

    /// <summary>Años cumplidos (18 a 80). ACT-09.1: reemplaza a la fecha de nacimiento.</summary>
    [Required(ErrorMessage = "La edad es obligatoria.")]
    [Range(18, 80, ErrorMessage = "NutriApp es para personas de 18 a 80 años.")]
    public int? Edad { get; init; }

    [Required(ErrorMessage = "La estatura es obligatoria.")]
    [Range(100, 250, ErrorMessage = "La estatura debe estar entre 100 y 250 cm.")]
    public decimal? EstaturaCm { get; init; }

    [Required(ErrorMessage = "El peso es obligatorio.")]
    [Range(25, 300, ErrorMessage = "El peso debe estar entre 25 y 300 kg.")]
    public decimal? PesoKg { get; init; }

    /// <summary>sedentario · ligero · moderado · activo · muy_activo</summary>
    [Required(ErrorMessage = "El nivel de actividad es obligatorio.")]
    [MaxLength(20)]
    public string NivelActividad { get; init; } = string.Empty;

    /// <summary>bajar · mantener · subir</summary>
    [Required(ErrorMessage = "El objetivo es obligatorio.")]
    [RegularExpression("^(bajar|mantener|subir)$", ErrorMessage = "El objetivo debe ser bajar, mantener o subir.")]
    public string Objetivo { get; init; } = string.Empty;

    public bool TieneDiabetes { get; init; }
    public bool TieneHipertension { get; init; }

    /// <summary>Ids de la tabla Alergenos (1 gluten … 9 ajonjolí).</summary>
    [MaxLength(9, ErrorMessage = "Hay solo 9 alérgenos.")]
    public int[]? AlergenoIds { get; init; } = [];

    /// <summary>
    /// ACT-09.2 · Condiciones de salud sin regla (GET /api/condiciones: 1 hipoglucemia, 2 hipotensión), cada una con
    /// lo que indicó el médico. Se registran pero NO cambian el menú. Sin valor o vacío = ninguna.
    /// </summary>
    [MaxLength(10, ErrorMessage = "Demasiadas condiciones.")]
    public CondicionSolicitud[]? Condiciones { get; init; } = [];
}

/// <summary>ACT-09.2 · Una condición de salud del perfil.</summary>
public sealed record CondicionSolicitud
{
    /// <summary>Id de GET /api/condiciones</summary>
    [Range(1, int.MaxValue, ErrorMessage = "La condición no es válida.")]
    public int CondicionId { get; init; }

    /// <summary>Lo que indicó el médico (opcional, máximo 300 caracteres)</summary>
    [MaxLength(300, ErrorMessage = "La indicación del médico no puede pasar de 300 caracteres.")]
    public string? IndicacionMedica { get; init; }
}

public sealed record AlergenoRespuesta(int Id, string Nombre);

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

/// <summary>ACT-09.2 · Condición del catálogo (para la pantalla del perfil).</summary>
/// <param name="AdaptaMenu">Siempre false: estas condiciones se registran, pero el menú no cambia</param>
public sealed record CondicionRespuesta(int Id, string Clave, string Nombre, string Descripcion, bool AdaptaMenu);

/// <summary>ACT-09.2 · Condición que tiene la persona, con la indicación de su médico.</summary>
public sealed record CondicionPerfilRespuesta(int Id, string Clave, string Nombre, string? IndicacionMedica, DateOnly RegistradaEn);

public sealed record PesoRespuesta(DateOnly Fecha, decimal PesoKg);

/// <summary>Todo lo que la app guarda de la persona (derecho de acceso, LOPDP).</summary>
public sealed record MisDatosRespuesta(
    string Correo,
    DateTimeOffset? ConsentimientoDatosSalud,
    PerfilRespuesta? Perfil,
    IReadOnlyList<PesoRespuesta> HistorialPeso,
    IReadOnlyList<RegistroComidaDatos> RegistrosComida,
    IReadOnlyList<RecomendacionDatos> RecomendacionesElegidas,
    int? MetaAguaMl,
    IReadOnlyList<RegistroAguaDatos> RegistrosAgua,
    RecordatorioAguaDatos? RecordatorioAgua,
    decimal? FactorCalibracion,
    IReadOnlyList<CalibracionDatos> Calibraciones);

/// <summary>ACT-07.2 · Un registro de agua en "mis datos" (con los datos de su foto si la tuvo; la imagen no se guarda).</summary>
public sealed record RegistroAguaDatos(
    DateTime FechaHoraConsumo, DateOnly Fecha, int? CantidadMl, string Origen, string Estado, DateTime CreadoEn,
    FotoAguaDatos? Foto);

/// <summary>ACT-07.2 · Metadatos y análisis de la foto (sin la imagen ni el GPS; los hashes no se exportan).</summary>
public sealed record FotoAguaDatos(
    DateTime FechaTomaExif, string? MarcaDispositivo, string? ModeloDispositivo, int AnchoPx, int AltoPx,
    int? VolumenEstimadoMl, bool? EsAgua, decimal? Confianza, string? ModeloAnalisis, bool ImagenBorrada);

/// <summary>ACT-07.2 · Configuración de recordatorios de agua (ACT-12 - 08.1: con las horas de las comidas).</summary>
public sealed record RecordatorioAguaDatos(bool Activo, TimeOnly HoraInicio, TimeOnly HoraFin, int IntervaloMin,
    TimeOnly HoraDesayuno, TimeOnly HoraAlmuerzo, TimeOnly HoraCena);
