namespace NutriApp.Api.Contratos;

// ---------- ACT-10 · Filtro por reglas ----------

/// <summary>Candidatos de cada comida para el perfil del usuario.</summary>
/// <param name="KcalDia">Requerimiento diario (ACT-08)</param>
/// <param name="Restricciones">Lo que se aplicó: diabetes, hipertensión y alérgenos</param>
public sealed record CandidatosRespuesta(
    double KcalDia,
    RestriccionesRespuesta Restricciones,
    IReadOnlyList<CandidatosComidaRespuesta> Comidas);

public sealed record RestriccionesRespuesta(bool Diabetes, bool Hipertension, IReadOnlyList<string> Alergenos);

/// <param name="ToleranciaPorcentaje">10 normalmente; 15 si con ±10 % quedaban menos de 3 candidatos</param>
/// <param name="TotalCandidatos">Cuántos cumplen todas las reglas (la lista trae como máximo "limite")</param>
/// <param name="Suficiente">false si hay menos de 3 (entonces Aviso explica por qué)</param>
/// <param name="Descartes">Cuántos alimentos y platos se descartaron por cada regla</param>
public sealed record CandidatosComidaRespuesta(
    int TipoComidaId,
    string Comida,
    double MetaKcal,
    double ToleranciaPorcentaje,
    double MinKcal,
    double MaxKcal,
    int TotalCandidatos,
    bool Suficiente,
    string? Aviso,
    IReadOnlyDictionary<string, int> Descartes,
    IReadOnlyList<CandidatoRespuesta> Candidatos);

/// <param name="Tipo">"alimento", "plato" o "combinacion" (ACT-11: base + acompañamiento, solo en el desayuno)</param>
/// <param name="Cantidad">Porción ya ajustada: "2 × 1/2 taza", "1 porción (331 g)"</param>
/// <param name="PorcentajeMeta">kcal del candidato ÷ meta de la comida × 100</param>
/// <param name="Reglas">Reglas que cumple, en palabras (base de la explicación de ACT-12)</param>
/// <param name="Componentes">Solo en combinaciones: la base y el acompañamiento (null en alimentos y platos)</param>
public sealed record CandidatoRespuesta(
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
    double? AzucaresG,
    double? SodioMg,
    int? IndiceGlucemico,
    IReadOnlyList<string> Reglas,
    IReadOnlyList<ComponenteRespuesta>? Componentes);

/// <summary>Una parte de una combinación (ACT-11).</summary>
/// <param name="Imagen">ACT-12 - 12.1 · Ícono del grupo (los alimentos no tienen foto)</param>
public sealed record ComponenteRespuesta(int Id, string Nombre, string Grupo, string Cantidad, double Gramos, double Kcal,
    ImagenRespuesta Imagen);

// ---------- ACT-11 · Ranking por similitud coseno ----------

/// <summary>De 3 a 5 alternativas por comida, ordenadas por similitud coseno.</summary>
public sealed record AlternativasRespuesta(
    double KcalDia,
    RestriccionesRespuesta Restricciones,
    IReadOnlyList<AlternativasComidaRespuesta> Comidas);

public sealed record MacrosRespuesta(double ProteinaG, double CarbohidratosG, double GrasaG);

/// <param name="MetaMacros">Gramos de proteína, carbohidratos y grasa que pide la comida: el vector con el que se compara</param>
/// <param name="TotalCandidatos">Cuántos pasaron el filtro de ACT-10</param>
/// <param name="Suficiente">true si hay al menos 3 alternativas</param>
public sealed record AlternativasComidaRespuesta(
    int TipoComidaId,
    string Comida,
    double MetaKcal,
    MacrosRespuesta MetaMacros,
    double ToleranciaPorcentaje,
    int TotalCandidatos,
    bool Suficiente,
    string? Aviso,
    IReadOnlyList<AlternativaRespuesta> Alternativas);

/// <param name="Posicion">1 = la mejor</param>
/// <param name="Similitud">Similitud coseno con la meta de la comida (0 a 1; 1 = misma proporción de nutrientes)</param>
/// <param name="Puntaje">Similitud menos la penalización por IG sin dato (solo con diabetes): es lo que ordena</param>
/// <param name="Grupo">Grupo de alimentos (en platos, el que más proteína aporta); no se repite entre alternativas</param>
/// <param name="GrupoRepetido">true si hubo que repetir grupo por falta de opciones</param>
/// <param name="PocoParecida">true si la similitud es menor que 0,85 (solo entra si no había otra forma de llegar a 3)</param>
/// <param name="Componentes">Solo en combinaciones: la base y el acompañamiento</param>
/// <param name="Explicacion">ACT-12 · Por qué se recomienda, en palabras sencillas</param>
/// <param name="ElegidaHaceDias">ACT-15 · Si la elegiste en los 7 días anteriores, hace cuántos días (va al final)</param>
public sealed record AlternativaRespuesta(
    int Posicion,
    double Similitud,
    double Puntaje,
    string Grupo,
    string NombreGrupo,
    bool GrupoRepetido,
    bool PocoParecida,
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
    double? AzucaresG,
    double? SodioMg,
    int? IndiceGlucemico,
    IReadOnlyList<string> Reglas,
    IReadOnlyList<ComponenteRespuesta>? Componentes,
    ExplicacionRespuesta Explicacion,
    ImagenRespuesta Imagen,
    int? ElegidaHaceDias = null);
