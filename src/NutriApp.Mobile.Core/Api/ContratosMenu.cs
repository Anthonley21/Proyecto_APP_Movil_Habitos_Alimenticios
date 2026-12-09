namespace NutriApp.Mobile.Core.Api;

// ACT-15 · Copias de los contratos del menú (NutriApp.Api/Contratos/ContratosAct12.cs y ContratosMotor.cs), solo con
// lo que usa la app. La prueba Api/AppMovilMenuTests las lee de la API real, así que si la API cambia, se nota.

public sealed record MenuRespuesta(
    DateOnly Fecha,
    double KcalDia,
    RestriccionesRespuesta Restricciones,
    string AvisoGeneral,
    IReadOnlyList<MenuComidaRespuesta> Comidas,
    IReadOnlyList<AvisoSaludRespuesta> AvisosSalud);

public sealed record RestriccionesRespuesta(bool Diabetes, bool Hipertension, IReadOnlyList<string> Alergenos);

public sealed record AvisoSaludRespuesta(string Codigo, string Texto);

public sealed record MacrosRespuesta(double ProteinaG, double CarbohidratosG, double GrasaG);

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

public sealed record ExplicacionRespuesta(string Resumen, IReadOnlyList<string> Puntos);

/// <param name="Tipo">"foto" o "icono"</param>
/// <param name="Icono">Nombre del ícono del grupo (cereales, frutas…): siempre viene</param>
public sealed record ImagenRespuesta(string Tipo, string Icono, string? Url, string? Fuente, string? FuenteUrl);

public sealed record ComponenteRespuesta(int Id, string Nombre, string Grupo, string Cantidad, double Gramos, double Kcal,
    ImagenRespuesta Imagen);

/// <param name="Tipo">"alimento", "plato" o "combinacion"</param>
/// <param name="ElegidaHaceDias">Si la eligió en los 7 días anteriores, hace cuántos días (rotación)</param>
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

/// <summary>POST /api/recomendaciones/elegir</summary>
public sealed record ElegirSolicitud(DateOnly? Fecha, string Comida, string Tipo, int Id);

/// <summary>Lo que usa la app de la respuesta de «Elegir» (trae también los registros creados).</summary>
public sealed record ElegirRespuesta(int RecomendacionId, DateOnly Fecha, string Comida, ExplicacionRespuesta Explicacion);
