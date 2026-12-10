using System.ComponentModel.DataAnnotations;

namespace NutriApp.Api.Contratos;

// ---------- ACT-12 - 08.1 · Agua ----------

/// <summary>Meta de agua del día y de dónde sale.</summary>
/// <param name="Origen">"medico" (la indicó tu médico), "general" (EFSA por sexo) o "general_actividad" (subida por actividad)</param>
/// <param name="BaseMl">Meta por sexo sin el ajuste (o la del médico)</param>
/// <param name="FactorActividad">max(1, factor de actividad ÷ 1,6); 1 con la meta del médico</param>
public sealed record MetaAguaRespuesta(int Ml, string Origen, int BaseMl, double FactorActividad, string Explicacion);

/// <summary>Una toma de agua antes de comer (solo con el objetivo "bajar").</summary>
public sealed record TomaAguaRespuesta(string Comida, TimeOnly Hora, int Ml, string Texto);

/// <summary>Un registro de agua del día.</summary>
/// <param name="Origen">"manual" o "foto"</param>
/// <param name="Estado">"confirmado", "por_confirmar" o "rechazado" (solo lo confirmado suma)</param>
public sealed record RegistroAguaRespuesta(int Id, DateTime FechaHoraConsumo, int? CantidadMl, string Origen, string Estado);

/// <summary>Agua de un día: meta, lo que llevas, las tomas antes de comer y los avisos.</summary>
/// <param name="Avisos">"agua_baja" si vas por debajo de la mitad de lo esperado; "hipotension_agua" si registraste
/// hipotensión y no tienes meta del médico</param>
public sealed record AguaDiaRespuesta(
    DateOnly Fecha,
    MetaAguaRespuesta Meta,
    int ConsumidoMl,
    double Porcentaje,
    int RestanteMl,
    IReadOnlyList<RegistroAguaRespuesta> Registros,
    IReadOnlyList<TomaAguaRespuesta> TomasAntesDeComer,
    IReadOnlyList<AvisoSaludRespuesta> Avisos);

/// <summary>Agua que tomaste (registro manual: queda confirmado).</summary>
public sealed record RegistroAguaSolicitud
{
    /// <example>250</example>
    [Required(ErrorMessage = "Indica la cantidad.")]
    [Range(1, 2000, ErrorMessage = "La cantidad debe estar entre 1 y 2000 ml.")]
    public int? CantidadMl { get; init; }

    /// <summary>Cuándo la tomaste (sin valor: ahora). No puede ser futura.</summary>
    public DateTimeOffset? FechaHora { get; init; }

    /// <summary>ACT-18 · true: la app reconoció un envase en una foto (vaso, taza o botella) y registra la cantidad
    /// estándar de un vaso. Queda con origen "foto" y confirmado. Sin valor o false: registro manual.</summary>
    public bool? VerificadoConFoto { get; init; }

    /// <summary>ACT-19 · Huella de la foto (la imagen no se envía). Con ella la API no acepta la misma foto dos veces
    /// ni una foto que no sea de hoy.</summary>
    public HuellaFotoSolicitud? Foto { get; init; }
}

/// <summary>
/// ACT-19 · Huella de la foto del vaso, calculada en el teléfono. Se guarda en FotosAgua (tabla de ACT-07.2).
/// </summary>
public sealed record HuellaFotoSolicitud
{
    /// <summary>SHA-256 del archivo, en hexadecimal (64 caracteres): el mismo archivo otra vez.</summary>
    /// <example>9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08</example>
    [Required(ErrorMessage = "Falta la huella de la foto.")]
    [RegularExpression("^[0-9a-fA-F]{64}$", ErrorMessage = "La huella de la foto no es válida.")]
    public string? Sha256 { get; init; }

    /// <summary>Hash perceptual de 64 bits (dHash): la misma imagen guardada otra vez, recortada o como captura.</summary>
    public long? HashPerceptual { get; init; }

    /// <summary>Cuándo se tomó, según el EXIF (sin valor si la foto no lo tiene, como las capturas de pantalla).</summary>
    public DateTimeOffset? FechaToma { get; init; }

    [StringLength(100)] public string? Marca { get; init; }
    [StringLength(100)] public string? Modelo { get; init; }

    [Range(1, 100_000, ErrorMessage = "Dimensiones de la foto no válidas.")] public int AnchoPx { get; init; } = 1;
    [Range(1, 100_000, ErrorMessage = "Dimensiones de la foto no válidas.")] public int AltoPx { get; init; } = 1;
    [Range(1, int.MaxValue, ErrorMessage = "Tamaño de la foto no válido.")] public int TamanoBytes { get; init; } = 1;

    /// <summary>Confianza del reconocimiento del envase (0 a 1).</summary>
    [Range(0.0, 1.0)] public decimal? Confianza { get; init; }

    /// <summary>Modelo que reconoció el envase (para auditar).</summary>
    [StringLength(100)] public string? ModeloAnalisis { get; init; }
}

/// <summary>Meta de agua que indicó tu médico. Sin valor (null) se vuelve a la meta general.</summary>
public sealed record MetaAguaSolicitud
{
    /// <example>1500</example>
    [Range(500, 5000, ErrorMessage = "La meta debe estar entre 500 y 5000 ml.")]
    public int? MetaMl { get; init; }
}

/// <summary>Recordatorios de agua y horas habituales de las comidas.</summary>
public sealed record RecordatorioAguaSolicitud
{
    public bool Activo { get; init; } = true;

    /// <example>08:00:00</example>
    [Required(ErrorMessage = "Indica la hora de inicio.")]
    public TimeOnly? HoraInicio { get; init; }

    /// <example>20:00:00</example>
    [Required(ErrorMessage = "Indica la hora de fin.")]
    public TimeOnly? HoraFin { get; init; }

    /// <example>120</example>
    [Range(30, 240, ErrorMessage = "El intervalo debe estar entre 30 y 240 minutos.")]
    public int IntervaloMin { get; init; } = 120;

    /// <example>07:00:00</example>
    [Required(ErrorMessage = "Indica la hora del desayuno.")]
    public TimeOnly? HoraDesayuno { get; init; }

    /// <example>12:30:00</example>
    [Required(ErrorMessage = "Indica la hora del almuerzo.")]
    public TimeOnly? HoraAlmuerzo { get; init; }

    /// <example>19:00:00</example>
    [Required(ErrorMessage = "Indica la hora de la cena.")]
    public TimeOnly? HoraCena { get; init; }
}

/// <param name="Guardado">false = aún no los configuras (son los valores iniciales)</param>
public sealed record RecordatorioAguaRespuesta(
    bool Activo, TimeOnly HoraInicio, TimeOnly HoraFin, int IntervaloMin,
    TimeOnly HoraDesayuno, TimeOnly HoraAlmuerzo, TimeOnly HoraCena, bool Guardado);

// ---------- ACT-12 - 08.1 · Peso, predicción y calibración ----------

/// <summary>Tu peso de un día (uno por día: si ya hay uno, se reemplaza).</summary>
public sealed record PesoSolicitud
{
    /// <example>69.4</example>
    [Required(ErrorMessage = "Indica el peso.")]
    [Range(25.0, 300.0, ErrorMessage = "El peso debe estar entre 25 y 300 kg.")]
    public decimal? PesoKg { get; init; }

    /// <summary>Día (sin valor: hoy). No puede ser futuro. Pésate en ayunas, 2 veces por semana.</summary>
    public DateOnly? Fecha { get; init; }
}

/// <summary>Una evaluación de la calibración.</summary>
/// <param name="Motivo">"ajustado", "sin_cambio", "en_limite", "poca_adherencia" o "bajada_rapida"</param>
/// <param name="CambioRealKg">Cambio de peso en la ventana según la tendencia (negativo = bajó)</param>
/// <param name="CambioPredichoKg">Lo que predecía el factor vigente</param>
/// <param name="CambioPredichoSinCalibrarKg">Lo que predecía la fórmula original (factor 1)</param>
/// <param name="Adherencia">Días con las 4 comidas registradas ÷ días de la ventana</param>
public sealed record CalibracionRespuesta(
    DateOnly Fecha, DateOnly Desde, string Motivo, string Explicacion, decimal FactorAnterior, decimal Factor,
    decimal? CambioRealKg, decimal? CambioPredichoKg, decimal? CambioPredichoSinCalibrarKg, decimal Adherencia,
    int PesosUsados, decimal? KcalConsumidasPromedio, decimal GastoEstimadoKcal, decimal? GastoRealKcal);

/// <summary>Resultado de registrar el peso.</summary>
/// <param name="PesoActualKg">El del último día registrado (es el que usa el cálculo de tu meta)</param>
/// <param name="Calibracion">Si tocaba un ajuste y se evaluó (días 14, 21, 28… desde tu primer peso)</param>
/// <param name="Mensaje">Si tocaba un ajuste pero faltan pesos: qué hacer</param>
public sealed record RegistroPesoRespuesta(
    PesoRespuesta Peso, decimal PesoActualKg, decimal FactorCalibracion, CalibracionRespuesta? Calibracion,
    string? Mensaje, DateOnly? SiguienteAjuste);

/// <summary>Historial de peso y ajustes.</summary>
/// <param name="Inicio">Día del primer peso (día 0 de la predicción)</param>
public sealed record PesosRespuesta(
    decimal PesoActualKg, decimal FactorCalibracion, DateOnly? Inicio, DateOnly? SiguienteAjuste,
    IReadOnlyList<PesoRespuesta> Pesos, IReadOnlyList<CalibracionRespuesta> Calibraciones);

/// <summary>Un día del gráfico: peso real (si te pesaste) y las dos predicciones.</summary>
public sealed record PuntoPrediccionRespuesta(
    DateOnly Fecha, double? PesoRealKg, double PredichoSinCalibrarKg, double PredichoCalibradoKg, double Factor);

/// <summary>Error medio de la predicción en las evaluaciones guardadas (para la evaluación con usuarios).</summary>
/// <param name="ErrorMedioSinCalibrarKg">Promedio de |cambio real − cambio predicho con factor 1|</param>
/// <param name="ErrorMedioCalibradoKg">Promedio de |cambio real − cambio predicho con el factor vigente|</param>
public sealed record ErrorPrediccionRespuesta(int Evaluaciones, double ErrorMedioSinCalibrarKg, double ErrorMedioCalibradoKg);

/// <summary>Peso real frente a la predicción, día a día desde tu primer peso.</summary>
public sealed record PrediccionRespuesta(
    DateOnly? Inicio, DateOnly Hasta, decimal FactorCalibracion, DateOnly? SiguienteAjuste,
    IReadOnlyList<PuntoPrediccionRespuesta> Serie, ErrorPrediccionRespuesta? Error,
    IReadOnlyList<CalibracionRespuesta> Calibraciones);

/// <summary>Una calibración en "mis datos".</summary>
public sealed record CalibracionDatos(
    DateOnly Fecha, DateOnly Desde, int PesosUsados, decimal Adherencia, decimal? KcalConsumidasPromedio,
    decimal GastoEstimadoKcal, decimal? GastoRealKcal, decimal? CambioRealKg, decimal? CambioPredichoKg,
    decimal? CambioPredichoSinCalibrarKg, decimal FactorAnterior, decimal Factor, string Motivo, string Explicacion,
    DateTime CreadoEn);
