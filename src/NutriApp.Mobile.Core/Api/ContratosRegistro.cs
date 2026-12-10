namespace NutriApp.Mobile.Core.Api;

// ACT-16 · Copias de los contratos de registro de comidas, agua, peso y progreso (NutriApp.Api/Contratos/ContratosAct12.cs
// y ContratosAguaPeso.cs), solo con lo que usa la app. La prueba Api/AppMovilRegistroProgresoTests los lee de la API real.

// ---------------------------------------------------------------- Buscador

public sealed record AdvertenciaRespuesta(string Codigo, string Texto);

public sealed record BusquedaRespuesta(int Total, int Pagina, int Tamano, IReadOnlyList<ResultadoBusquedaRespuesta> Resultados);

/// <param name="Tipo">"alimento" o "plato"</param>
/// <param name="Porcion">Porción típica en palabras ("1 taza")</param>
/// <param name="Unidad">"g" o "ml"</param>
/// <param name="Recomendable">false si NutriApp nunca lo recomienda; igual se puede registrar</param>
/// <param name="Advertencias">Reglas del perfil que no cumple (alérgenos, diabetes, hipertensión)</param>
public sealed record ResultadoBusquedaRespuesta(
    string Tipo,
    int Id,
    string Nombre,
    string Grupo,
    string NombreGrupo,
    string Porcion,
    double PorcionGramos,
    string Unidad,
    double KcalPorcion,
    bool Recomendable,
    IReadOnlyList<AdvertenciaRespuesta> Advertencias,
    ImagenRespuesta Imagen);

// ---------------------------------------------------------------- Registro de comidas

/// <summary>Lo que comió: la cantidad va en gramos O en porciones (no las dos).</summary>
public sealed record RegistroComidaSolicitud(DateOnly? Fecha, string Comida, string Tipo, int Id, double? Gramos, double? Porciones);

public sealed record RegistroRespuesta(
    int Id,
    DateOnly Fecha,
    int TipoComidaId,
    string Comida,
    string Tipo,
    int ItemId,
    string Nombre,
    string Cantidad,
    double Gramos,
    string Unidad,
    double Kcal,
    double ProteinaG,
    double CarbohidratosG,
    double GrasaG,
    int? RecomendacionId,
    DateTime CreadoEn,
    IReadOnlyList<AdvertenciaRespuesta> Advertencias);

public sealed record RegistrosDiaRespuesta(DateOnly Fecha, double KcalTotal, IReadOnlyList<RegistroRespuesta> Registros);

// ---------------------------------------------------------------- Agua

/// <param name="Origen">"medico", "general" o "general_actividad"</param>
public sealed record MetaAguaRespuesta(int Ml, string Origen, int BaseMl, double FactorActividad, string Explicacion);

public sealed record TomaAguaRespuesta(string Comida, TimeOnly Hora, int Ml, string Texto);

/// <param name="Origen">"manual" o "foto"</param>
/// <param name="Estado">"confirmado", "por_confirmar" o "rechazado" (solo lo confirmado suma)</param>
public sealed record RegistroAguaRespuesta(int Id, DateTime FechaHoraConsumo, int? CantidadMl, string Origen, string Estado);

public sealed record AguaDiaRespuesta(
    DateOnly Fecha,
    MetaAguaRespuesta Meta,
    int ConsumidoMl,
    double Porcentaje,
    int RestanteMl,
    IReadOnlyList<RegistroAguaRespuesta> Registros,
    IReadOnlyList<TomaAguaRespuesta> TomasAntesDeComer,
    IReadOnlyList<AvisoSaludRespuesta> Avisos);

public sealed record RegistroAguaSolicitud(int CantidadMl, DateTimeOffset? FechaHora = null, bool? VerificadoConFoto = null,
    HuellaFotoSolicitud? Foto = null);

/// <summary>ACT-19 · Huella de la foto (la imagen no se envía): la API no acepta la misma foto dos veces.</summary>
public sealed record HuellaFotoSolicitud(
    string Sha256, long? HashPerceptual, DateTimeOffset? FechaToma, string? Marca, string? Modelo,
    int AnchoPx, int AltoPx, int TamanoBytes, decimal? Confianza, string? ModeloAnalisis);

// ---------------------------------------------------------------- Peso

public sealed record PesoSolicitud(decimal PesoKg, DateOnly? Fecha = null);

public sealed record PesoRespuesta(DateOnly Fecha, decimal PesoKg);

/// <summary>Lo que usa la app de la respuesta de POST /api/peso (trae también la calibración).</summary>
/// <param name="Mensaje">Si tocaba ajustar la meta pero faltan pesos: qué hacer</param>
public sealed record RegistroPesoRespuesta(PesoRespuesta Peso, decimal PesoActualKg, decimal FactorCalibracion,
    string? Mensaje, DateOnly? SiguienteAjuste);

// ---------------------------------------------------------------- Progreso

public sealed record ProgresoComidaRespuesta(
    int TipoComidaId, string Comida, double MetaKcal, double KcalConsumidas, double Porcentaje, int Registros, string Estado);

/// <param name="Estado">"sin_registros", "por_debajo", "dentro" o "por_encima" (margen ±10 %)</param>
public sealed record ProgresoDiaRespuesta(
    DateOnly Fecha,
    double KcalObjetivo,
    double KcalConsumidas,
    double Porcentaje,
    double KcalRestantes,
    string Estado,
    MacrosRespuesta MacrosObjetivo,
    MacrosRespuesta MacrosConsumidos,
    double SodioMg,
    bool SodioCompleto,
    double SodioMaxMg,
    double AzucaresG,
    double AzucaresLibresMaxG,
    IReadOnlyList<ProgresoComidaRespuesta> Comidas,
    IReadOnlyList<AvisoSaludRespuesta> AvisosSalud);

public sealed record DiaProgresoRespuesta(DateOnly Fecha, double KcalConsumidas, double Porcentaje, string Estado);

public sealed record ProgresoPeriodoRespuesta(
    DateOnly Desde,
    DateOnly Hasta,
    double KcalObjetivo,
    int DiasConRegistros,
    int DiasDentroMeta,
    double? PorcentajeCumplimiento,
    double? PromedioKcal,
    IReadOnlyList<DiaProgresoRespuesta> Dias,
    IReadOnlyList<PesoRespuesta> Pesos);

// ---------- ACT-19 · Recordatorios de agua (GET/PUT api/agua/recordatorios, ya existían en la API desde ACT-12) ----------

public sealed record RecordatorioAguaSolicitud(
    bool Activo, TimeOnly HoraInicio, TimeOnly HoraFin, int IntervaloMin,
    TimeOnly HoraDesayuno, TimeOnly HoraAlmuerzo, TimeOnly HoraCena);

public sealed record RecordatorioAguaRespuesta(
    bool Activo, TimeOnly HoraInicio, TimeOnly HoraFin, int IntervaloMin,
    TimeOnly HoraDesayuno, TimeOnly HoraAlmuerzo, TimeOnly HoraCena, bool Guardado);
