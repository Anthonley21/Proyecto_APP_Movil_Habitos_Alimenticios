using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NutriApp.Domain.Motor;

/// <summary>La explicación de una alternativa (botón «¿Por qué?»): una frase y los puntos que la respaldan.</summary>
public sealed record Explicacion(string Resumen, IReadOnlyList<string> Puntos)
{
    /// <summary>Texto en una sola cadena (así se guarda en Recomendaciones.Explicacion).</summary>
    public string ComoTexto() => Resumen + string.Concat(Puntos.Select(p => "\n• " + p));
}

/// <summary>
/// ACT-12 · Plantillas de las explicaciones y de las advertencias, leídas de parametros_motor.json
/// (secciones "explicaciones" y "advertencias"). Se cambian los textos sin tocar el código.
/// </summary>
public sealed class Plantillas
{
    public required IReadOnlyList<(double Desde, string Texto)> Parecido { get; init; }
    public required IReadOnlyDictionary<string, string> Explicaciones { get; init; }
    public required IReadOnlyDictionary<string, string> Advertencias { get; init; }
    /// <summary>IG menor que este valor = "bajo" (ISO 26642: ≤ 55)</summary>
    public required int IgBajoHasta { get; init; }
    /// <summary>Límite diario de sodio para el progreso (OMS: 2000 mg)</summary>
    public required double SodioMaxDiaMg { get; init; }
    /// <summary>"NutriApp da sugerencias generales y no sustituye…" (alcance, ACT-05)</summary>
    public required string AvisoGeneral { get; init; }

    public static Plantillas Predeterminadas { get; } = DesdeJson(ParametrosMotor.LeerJsonIncrustado());

    public static Plantillas DesdeJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        var exp = r.GetProperty("explicaciones");
        var adv = r.GetProperty("advertencias");

        static Dictionary<string, string> Textos(JsonElement e) => e.EnumerateObject()
            .Where(x => x.Value.ValueKind == JsonValueKind.String && x.Name != "nota")
            .ToDictionary(x => x.Name, x => x.Value.GetString()!);

        var p = new Plantillas
        {
            Parecido = exp.GetProperty("parecido").EnumerateArray()
                .Select(x => (x.GetProperty("desde").GetDouble(), x.GetProperty("texto").GetString()!))
                .OrderByDescending(x => x.Item1).ToList(),
            Explicaciones = Textos(exp),
            Advertencias = Textos(adv),
            IgBajoHasta = r.GetProperty("reglas_salud").GetProperty("diabetes").GetProperty("ig_bajo_hasta").GetInt32(),
            SodioMaxDiaMg = r.GetProperty("limites_diarios_progreso").GetProperty("sodio_max_mg").GetDouble(),
            AvisoGeneral = r.GetProperty("alcance").GetProperty("aviso").GetString()!,
        };
        string[] necesarias = ["resumen", "energia", "margen_ampliado", "macros", "porcion_ajustada", "combinacion",
            "alergenos", "alergenos_plato", "diabetes_ig", "diabetes_ig_no_aplica", "diabetes_ig_sin_dato",
            "diabetes_azucares", "diabetes_combinacion", "hipertension_sodio", "hipertension_combinacion",
            "variedad", "grupo_repetido", "poco_parecida", "receta_ecuatoriana", "rotacion"];
        var faltan = necesarias.Where(n => !p.Explicaciones.ContainsKey(n)).ToList();
        if (faltan.Count > 0 || p.Parecido.Count == 0)
            throw new InvalidOperationException("Faltan plantillas de explicación: " + string.Join(", ", faltan));
        return p;
    }

    private static readonly Regex Marcador = new(@"\{(\w+)\}", RegexOptions.CultureInvariant);

    /// <summary>Reemplaza {clave} por su valor. Una clave sin valor se deja tal cual (se nota en las pruebas).</summary>
    public static string Llenar(string plantilla, IReadOnlyDictionary<string, string> valores) =>
        Marcador.Replace(plantilla, m => valores.TryGetValue(m.Groups[1].Value, out var v) ? v : m.Value);

    public string TextoParecido(double similitud) =>
        Parecido.First(x => similitud >= x.Desde - 1e-9).Texto;

    public string CategoriaIg(int ig, int igAltoDesde) =>
        ig <= IgBajoHasta ? "bajo" : ig < igAltoDesde ? "medio" : "alto";

    // ------------------------------------------------------------------ formato de números (coma decimal)

    private static readonly NumberFormatInfo Es = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = " " };

    public static string N(double x, int decimales) =>
        Math.Round(x, decimales, MidpointRounding.AwayFromZero).ToString(decimales == 0 ? "0" : "0." + new string('#', decimales), Es);

    /// <summary>"lácteos", "lácteos y huevo", "gluten, lácteos y huevo" (con "ni" para frases negativas: "gluten ni lácteos")</summary>
    public static string Lista(IReadOnlyList<string> nombres, string conjuncion = "y") => nombres.Count switch
    {
        0 => "",
        1 => nombres[0],
        _ => string.Join(", ", nombres.Take(nombres.Count - 1)) + $" {conjuncion} " + nombres[^1],
    };
}

/// <summary>
/// ACT-12 · Explicación de cada alternativa con plantillas: por qué encaja (energía y mezcla de nutrientes)
/// y qué reglas de la persona cumple (alérgenos, diabetes, hipertensión), en palabras sencillas.
/// Usa solo datos que el motor ya calculó (ACT-10 y ACT-11): no vuelve a decidir nada.
/// </summary>
public static class Explicador
{
    public static Explicacion Explicar(Alternativa a, AlternativasComida comida, PerfilFiltro perfil, CatalogoMotor catalogo,
        ParametrosFiltro? parametros = null, Plantillas? plantillas = null)
    {
        var p = parametros ?? ParametrosFiltro.Predeterminados;
        var t = plantillas ?? Plantillas.Predeterminadas;
        var c = a.Candidato;
        var alimento = c.Tipo == TipoCandidato.Alimento ? catalogo.Alimento(c.Id) : null;
        var plato = c.Tipo == TipoCandidato.Plato ? catalogo.Plato(c.Id) : null;
        bool liquido = alimento?.EsLiquido ?? false;

        var v = new Dictionary<string, string>
        {
            ["nombre"] = c.Nombre,
            ["comida"] = comida.Comida,
            ["cantidad"] = c.Cantidad,
            ["kcal"] = Plantillas.N(c.Kcal, 0),
            ["meta_kcal"] = Plantillas.N(comida.MetaKcal, 0),
            ["porcentaje"] = Plantillas.N(c.Kcal / comida.MetaKcal * 100, 0),
            ["tolerancia"] = Plantillas.N(comida.ToleranciaAplicada * 100, 0),
            ["proteina"] = Plantillas.N(c.ProteinaG, 1),
            ["carbohidratos"] = Plantillas.N(c.CarbohidratosG, 1),
            ["grasa"] = Plantillas.N(c.GrasaG, 1),
            ["meta_proteina"] = Plantillas.N(comida.MetaMacros.ProteinaG, 1),
            ["meta_carbohidratos"] = Plantillas.N(comida.MetaMacros.CarbohidratosG, 1),
            ["meta_grasa"] = Plantillas.N(comida.MetaMacros.GrasaG, 1),
            ["similitud"] = a.Similitud.ToString("0.000", new NumberFormatInfo { NumberDecimalSeparator = "," }),
            ["parecido"] = t.TextoParecido(a.Similitud),
            ["grupo"] = a.NombreGrupo,
            ["minimo"] = p.AlternativasMin.ToString(CultureInfo.InvariantCulture),
            ["ig_limite"] = p.IgAltoDesde.ToString(CultureInfo.InvariantCulture),
            ["sodio_limite"] = Plantillas.N(liquido ? p.SodioAltoDesdeMgPor100ml : p.SodioAltoDesdeMgPor100g, 0),
            ["azucares_limite"] = Plantillas.N(liquido ? p.AzucaresAltoDesdePor100ml : p.AzucaresAltoDesdePor100g, 1),
            ["unidad"] = liquido ? "100 ml" : "100 g",
            ["alergenos"] = Plantillas.Lista(perfil.Alergenos.Order()
                .Select(id => catalogo.NombresAlergenos.GetValueOrDefault(id, $"alérgeno {id}")).ToList(), "ni"),
        };
        string T(string clave) => Plantillas.Llenar(t.Explicaciones[clave], v);

        var puntos = new List<string>();

        // 1. Energía (y si se amplió el margen)
        var energia = T("energia");
        if (comida.ToleranciaAplicada > p.ToleranciaPrincipal + 1e-9) energia += " " + T("margen_ampliado");
        puntos.Add(energia);

        // 2. Mezcla de nutrientes (similitud coseno)
        puntos.Add(T("macros"));

        // 3. Cantidad: combinación o porción ajustada
        if (c.Componentes is { Count: 2 } partes)
        {
            v["base"] = partes[0].Nombre;
            v["cantidad_base"] = partes[0].Cantidad;
            v["acompanamiento"] = partes[1].Nombre;
            v["cantidad_acompanamiento"] = partes[1].Cantidad;
            puntos.Add(T("combinacion"));
        }
        else if (Math.Abs(c.Multiplicador - 1) > 1e-9)
            puntos.Add(T("porcion_ajustada"));

        // 4. Alérgenos de la persona
        if (perfil.Alergenos.Count > 0)
            puntos.Add(T(c.Tipo == TipoCandidato.Plato ? "alergenos_plato" : "alergenos"));

        // 5. Diabetes
        if (perfil.TieneDiabetes)
        {
            if (c.Tipo == TipoCandidato.Combinacion)
                puntos.Add(T("diabetes_combinacion"));
            else
            {
                if (c.IndiceGlucemico is int ig)
                {
                    v["ig"] = ig.ToString(CultureInfo.InvariantCulture);
                    v["categoria_ig"] = t.CategoriaIg(ig, p.IgAltoDesde);
                    puntos.Add(T("diabetes_ig"));
                }
                else puntos.Add(T(c.IgSinDato ? "diabetes_ig_sin_dato" : "diabetes_ig_no_aplica"));

                double? az100 = alimento?.AzucaresPor100 ?? plato?.Por100g(plato.AzucaresGPorcion);
                if (az100 is double az)
                {
                    v["azucares"] = Plantillas.N(az, 1);
                    puntos.Add(T("diabetes_azucares"));
                }
            }
        }

        // 6. Hipertensión
        if (perfil.TieneHipertension)
        {
            if (c.Tipo == TipoCandidato.Combinacion)
                puntos.Add(T("hipertension_combinacion"));
            else
            {
                double? na100 = alimento?.SodioMgPor100 ?? plato?.Por100g(plato.SodioMgPorcion);
                if (na100 is double na)
                {
                    v["sodio"] = Plantillas.N(na, 0);
                    puntos.Add(T("hipertension_sodio"));
                }
            }
        }

        // 7. Variedad
        puntos.Add(T(a.GrupoRepetido ? "grupo_repetido" : "variedad"));
        if (a.PocoParecida) puntos.Add(T("poco_parecida"));
        // ACT-15 · Rotación: ya la eligió hace pocos días
        if (a.ElegidaHaceDias is int dias)
            puntos.Add(Plantillas.Llenar(t.Explicaciones["rotacion"],
                new Dictionary<string, string> { ["dias"] = dias == 1 ? "1 día" : $"{dias} días" }));

        // 8. Receta ecuatoriana
        if (plato?.EsEcuatoriana == true) puntos.Add(T("receta_ecuatoriana"));

        return new Explicacion(T("resumen"), puntos);
    }
}
