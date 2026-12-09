using System.ComponentModel.DataAnnotations;

namespace NutriApp.Api.Contratos;

// ---------- ACT-12 · Explicaciones y menú del día ----------

/// <summary>Botón «¿Por qué?»: una frase y los puntos que la respaldan.</summary>
public sealed record ExplicacionRespuesta(string Resumen, IReadOnlyList<string> Puntos);

/// <summary>Menú del día: de 3 a 5 alternativas por comida, cada una con su explicación.</summary>
/// <param name="AvisoGeneral">NutriApp da sugerencias generales, no sustituye a un profesional (ACT-05)</param>
/// <param name="AvisosSalud">ACT-09.2: avisos de las condiciones sin regla (hipoglucemia, hipotensión) y lo que indicó el médico</param>
public sealed record MenuRespuesta(
    DateOnly Fecha,
    double KcalDia,
    RestriccionesRespuesta Restricciones,
    string AvisoGeneral,
    IReadOnlyList<MenuComidaRespuesta> Comidas,
    IReadOnlyList<AvisoSaludRespuesta> AvisosSalud);

/// <summary>ACT-09.2 · Aviso de una condición de salud sin regla.</summary>
/// <param name="Codigo">"hipoglucemia", "hipoglucemia_indicacion", "hipoglucemia_comidas", "hipotension", …</param>
public sealed record AvisoSaludRespuesta(string Codigo, string Texto);

/// <param name="KcalRegistradas">Lo que ya registraste en esa comida ese día</param>
/// <param name="Elegida">La alternativa que elegiste ese día para esta comida (null si aún no eliges)</param>
public sealed record MenuComidaRespuesta(
    int TipoComidaId,
    string Comida,
    double MetaKcal,
    MacrosRespuesta MetaMacros,
    bool Suficiente,
    string? Aviso,
    double KcalRegistradas,
    ElegidaRespuesta? Elegida,
    IReadOnlyList<OpcionMenuRespuesta> Alternativas);

public sealed record ElegidaRespuesta(int RecomendacionId, string Tipo, int Id, string Nombre, double Kcal);

/// <summary>Una tarjeta del menú (ACT-15): qué comer, cuánto, y por qué.</summary>
/// <param name="Tipo">"alimento", "plato" o "combinacion"</param>
/// <param name="ImagenUrl">Foto del plato (solo platos; puede ser null). ACT-12 - 12.1: mejor usar Imagen</param>
/// <param name="Imagen">ACT-12 - 12.1 · Foto de la receta o ícono del grupo (siempre trae el ícono)</param>
/// <param name="ElegidaHaceDias">ACT-15 · Si la elegiste en los 7 días anteriores, hace cuántos días (va al final)</param>
public sealed record OpcionMenuRespuesta(
    int Posicion,
    string Tipo,
    int Id,
    string Nombre,
    string Cantidad,
    double Gramos,
    double Kcal,
    double PorcentajeMeta,
    double ProteinaG,
    double CarbohidratosG,
    double GrasaG,
    string Grupo,
    string NombreGrupo,
    double Similitud,
    string? ImagenUrl,
    IReadOnlyList<ComponenteRespuesta>? Componentes,
    ExplicacionRespuesta Explicacion,
    ImagenRespuesta Imagen,
    int? ElegidaHaceDias = null);

/// <summary>Botón «Elegir»: guarda la alternativa como elegida y la registra como comida.</summary>
public sealed record ElegirSolicitud
{
    /// <summary>Día (sin valor: hoy). No puede ser futuro.</summary>
    public DateOnly? Fecha { get; init; }

    /// <example>desayuno</example>
    [Required(ErrorMessage = "Indica la comida.")]
    public string? Comida { get; init; }

    /// <summary>"alimento", "plato" o "combinacion" (como viene en el menú)</summary>
    /// <example>combinacion</example>
    [Required(ErrorMessage = "Indica el tipo.")]
    public string? Tipo { get; init; }

    /// <summary>Id de la alternativa, como viene en el menú</summary>
    [Range(1, int.MaxValue, ErrorMessage = "El id no es válido.")]
    public int Id { get; init; }
}

/// <param name="Registros">Lo que quedó registrado (2 registros si es una combinación: uno por parte)</param>
public sealed record ElegirRespuesta(
    int RecomendacionId,
    DateOnly Fecha,
    string Comida,
    ExplicacionRespuesta Explicacion,
    IReadOnlyList<RegistroRespuesta> Registros);

// ---------- ACT-12 · Alimentos y platos ----------

/// <summary>Aviso para la persona: la regla de su perfil que el alimento no cumple.</summary>
public sealed record AdvertenciaRespuesta(string Codigo, string Texto);

public sealed record BusquedaRespuesta(int Total, int Pagina, int Tamano, IReadOnlyList<ResultadoBusquedaRespuesta> Resultados);

/// <param name="Recomendable">false si NutriApp nunca lo recomienda (dato poco confiable); igual se puede registrar</param>
/// <param name="Advertencias">Reglas de TU perfil que no cumple (alérgenos, diabetes, hipertensión)</param>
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

public sealed record GrupoRespuesta(string Codigo, string Nombre, int Alimentos, int Platos);

public sealed record NutrientesRespuesta(
    double Kcal, double ProteinaG, double CarbohidratosG, double GrasaG, double? AzucaresG, double? SodioMg);

/// <param name="Por100">Valores por 100 g (o 100 ml si Unidad = "ml")</param>
/// <param name="PorPorcion">Valores de la porción típica</param>
public sealed record AlimentoDetalleRespuesta(
    int Id,
    string Nombre,
    string Grupo,
    string NombreGrupo,
    string Unidad,
    string Porcion,
    double PorcionGramos,
    NutrientesRespuesta Por100,
    NutrientesRespuesta PorPorcion,
    int? IndiceGlucemico,
    string CategoriaIg,
    bool EsProductoDeMarca,
    bool Recomendable,
    IReadOnlyList<string> Alergenos,
    IReadOnlyList<string> Comidas,
    IReadOnlyList<AdvertenciaRespuesta> Advertencias,
    ImagenRespuesta Imagen);

/// <param name="PaisOrigen">Texto armado: "Italia/Ecuador (adaptación)"</param>
/// <param name="Tiempo">"02:30" (armado desde TiempoMin)</param>
/// <param name="Origenes">ACT-07.3: países o regiones en orden ("Italia", "Ecuador")</param>
/// <param name="Categorias">ACT-07.3: tipos del plato ("Desayuno", "Plato Principal")</param>
public sealed record PlatoDetalleRespuesta(
    int Id,
    string Nombre,
    string Grupo,
    string NombreGrupo,
    bool EsEcuatoriana,
    string? PaisOrigen,
    double PorcionGramos,
    NutrientesRespuesta PorPorcion,
    int? IndiceGlucemico,
    string? Tiempo,
    string? Dificultad,
    string? Url,
    string? ImagenUrl,
    bool Recomendable,
    IReadOnlyList<string> Alergenos,
    IReadOnlyList<string> Comidas,
    IReadOnlyList<string> Ingredientes,
    IReadOnlyList<AdvertenciaRespuesta> Advertencias,
    int? TiempoMin,
    IReadOnlyList<string> Origenes,
    IReadOnlyList<string> Categorias,
    string? Subtipo,
    ImagenRespuesta Imagen);

// ---------- ACT-12 - 12.1 · Imágenes ----------

/// <summary>
/// Qué imagen mostrar. Los alimentos no tienen foto en las fuentes: llevan el ícono de su grupo. Los platos llevan la
/// foto de su receta (con el sitio y el enlace para el crédito) o, si no tiene una válida, el ícono de su grupo.
/// </summary>
/// <param name="Tipo">"foto" o "icono"</param>
/// <param name="Icono">Siempre: nombre del ícono del grupo en la app ("frutas", "carnes", "otros"…); sirve también
/// mientras carga la foto o si no carga</param>
/// <param name="Url">Solo con foto</param>
/// <param name="Fuente">Solo con foto: sitio de la receta ("Recetas Kwa")</param>
/// <param name="FuenteUrl">Solo con foto: página de la receta</param>
public sealed record ImagenRespuesta(string Tipo, string Icono, string? Url, string? Fuente, string? FuenteUrl);

// ---------- ACT-12 · Registro de comidas ----------

/// <summary>Lo que comiste. Indica la cantidad en gramos O en porciones (no las dos).</summary>
public sealed record RegistroComidaSolicitud
{
    /// <summary>Día (sin valor: hoy). No puede ser futuro.</summary>
    public DateOnly? Fecha { get; init; }

    /// <example>almuerzo</example>
    [Required(ErrorMessage = "Indica la comida.")]
    public string? Comida { get; init; }

    /// <summary>"alimento" o "plato"</summary>
    /// <example>alimento</example>
    [Required(ErrorMessage = "Indica el tipo.")]
    public string? Tipo { get; init; }

    /// <example>1</example>
    [Range(1, int.MaxValue, ErrorMessage = "El id no es válido.")]
    public int Id { get; init; }

    /// <summary>Gramos (o ml si es bebida)</summary>
    [Range(1.0, 3000.0, ErrorMessage = "Los gramos deben estar entre 1 y 3000.")]
    public double? Gramos { get; init; }

    /// <summary>Veces la porción típica (0,25 a 10)</summary>
    /// <example>1</example>
    [Range(0.25, 10.0, ErrorMessage = "Las porciones deben estar entre 0,25 y 10.")]
    public double? Porciones { get; init; }
}

/// <summary>Cambiar la cantidad de un registro: gramos O porciones.</summary>
public sealed record CantidadSolicitud
{
    [Range(1.0, 3000.0, ErrorMessage = "Los gramos deben estar entre 1 y 3000.")]
    public double? Gramos { get; init; }

    [Range(0.25, 10.0, ErrorMessage = "Las porciones deben estar entre 0,25 y 10.")]
    public double? Porciones { get; init; }
}

/// <param name="Tipo">"alimento" o "plato"</param>
/// <param name="ItemId">Id del alimento o del plato</param>
/// <param name="RecomendacionId">Si vino del botón «Elegir» del menú</param>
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

// ---------- ACT-12 · Progreso ----------

/// <param name="Estado">"sin_registros", "por_debajo", "dentro" o "por_encima" (margen ±10 %)</param>
/// <param name="SodioCompleto">false si algún alimento registrado no tiene dato de sodio</param>
/// <param name="AzucaresG">Azúcares TOTALES registrados (incluyen los de frutas y leche)</param>
/// <param name="AzucaresLibresMaxG">Referencia OMS de azúcares LIBRES (10 % de la energía): solo orientativa</param>
/// <param name="AvisosSalud">ACT-09.2: con hipoglucemia, las comidas que aún no registras</param>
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

public sealed record ProgresoComidaRespuesta(
    int TipoComidaId, string Comida, double MetaKcal, double KcalConsumidas, double Porcentaje, int Registros, string Estado);

/// <param name="PorcentajeCumplimiento">Días dentro de la meta (±10 %) ÷ días con registros × 100</param>
/// <param name="Pesos">Pesos registrados en el periodo (al crear o actualizar el perfil, o con POST /api/peso — ACT-12 - 08.1)</param>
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

public sealed record DiaProgresoRespuesta(DateOnly Fecha, double KcalConsumidas, double Porcentaje, string Estado);

// ---------- ACT-12 · Mis datos (LOPDP): también los registros y las recomendaciones elegidas ----------

public sealed record RegistroComidaDatos(
    DateOnly Fecha, int TipoComidaId, int? AlimentoId, int? PlatoId, decimal Gramos, decimal Kcal,
    decimal ProteinaG, decimal CarbohidratosG, decimal GrasaG, int? RecomendacionId, DateTime CreadoEn);

public sealed record RecomendacionDatos(
    int Id, DateOnly Fecha, int TipoComidaId, int? AlimentoId, int? PlatoId, int Posicion, decimal Similitud,
    decimal Gramos, decimal Kcal, string Explicacion, bool Elegida, DateTime CreadoEn);
