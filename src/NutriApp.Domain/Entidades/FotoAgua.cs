namespace NutriApp.Domain.Entidades;

/// <summary>
/// ACT-07.2 · Datos de la foto de un registro de agua (1 a 1). La IMAGEN no se guarda en la base: va a un
/// almacenamiento de archivos y se borra después del análisis. Aquí quedan sus huellas (para no aceptar la misma
/// foto dos veces), la fecha de toma del EXIF (sin el GPS) y lo que estimó el análisis.
/// Tabla: "FotosAgua".
/// </summary>
public class FotoAgua
{
    /// <summary>Identificador</summary>
    public int Id { get; set; }

    /// <summary>Registro al que pertenece (único: una foto por registro)</summary>
    public int RegistroAguaId { get; set; }

    /// <summary>
    /// Perfil (el mismo del registro). Está repetido a propósito para que la base haga cumplir
    /// "una persona no sube dos veces la misma foto"; una FK compuesta (RegistroAguaId, PerfilId) garantiza que
    /// coincida con el del registro.
    /// </summary>
    public int PerfilId { get; set; }

    /// <summary>SHA-256 del archivo (32 bytes): detecta el mismo archivo subido otra vez</summary>
    public byte[] HashSha256 { get; set; } = [];

    /// <summary>Hash perceptual de 64 bits: detecta la misma imagen reenviada o recortada (se compara en la API)</summary>
    public long HashPerceptual { get; set; }

    /// <summary>Fecha y hora de toma según el EXIF (DateTimeOriginal)</summary>
    public DateTime FechaTomaExif { get; set; }

    /// <summary>Marca del teléfono (EXIF Make)</summary>
    public string? MarcaDispositivo { get; set; }

    /// <summary>Modelo del teléfono (EXIF Model)</summary>
    public string? ModeloDispositivo { get; set; }

    /// <summary>Ancho [px]</summary>
    public int AnchoPx { get; set; }

    /// <summary>Alto [px]</summary>
    public int AltoPx { get; set; }

    /// <summary>Tamaño del archivo [bytes]</summary>
    public int TamanoBytes { get; set; }

    /// <summary>Cuándo llegó al servidor</summary>
    public DateTime RecibidaEn { get; set; }

    // ---- Resultado del análisis (vacío hasta analizarla)

    /// <summary>Recipiente detectado</summary>
    public int? TipoRecipienteId { get; set; }

    /// <summary>Volumen de agua estimado [ml]</summary>
    public int? VolumenEstimadoMl { get; set; }

    /// <summary>Qué tan lleno está el recipiente [%]</summary>
    public int? NivelLlenadoPct { get; set; }

    /// <summary>true = es agua; false = otra bebida (se rechaza); vacío = no se ve el líquido</summary>
    public bool? EsAgua { get; set; }

    /// <summary>Confianza del análisis (0 a 1)</summary>
    public decimal? Confianza { get; set; }

    /// <summary>Modelo que analizó la foto, con versión (para auditar)</summary>
    public string? ModeloAnalisis { get; set; }

    /// <summary>Cuándo se analizó</summary>
    public DateTime? AnalizadaEn { get; set; }

    /// <summary>Dónde está la imagen en el almacenamiento; vacío cuando ya se borró</summary>
    public string? ClaveArchivo { get; set; }

    // Navegación
    public RegistroAgua Registro { get; set; } = null!;
    public TipoRecipiente? TipoRecipiente { get; set; }
}
