using System.Globalization;

namespace NutriApp.Domain.Motor;

/// <summary>Un aviso para la persona sobre un alimento o plato. Codigo = la regla del filtro que no cumple.</summary>
public sealed record Advertencia(string Codigo, string Texto);

/// <summary>
/// ACT-12 · Avisos al buscar o registrar un alimento o plato: las mismas reglas del filtro (ACT-10), pero aquí no se
/// descarta nada (la persona puede registrar lo que comió); solo se le dice qué regla de su perfil no cumple.
/// A diferencia del filtro, se revisan TODAS las reglas (no solo la primera que falla). No se revisan la comida ni la
/// energía: dependen de cuándo y cuánto se coma.
/// </summary>
public static class Advertencias
{
    public static IReadOnlyList<Advertencia> Para(AlimentoMotor a, PerfilFiltro perfil, CatalogoMotor catalogo,
        ParametrosFiltro? parametros = null, Plantillas? plantillas = null)
    {
        var p = parametros ?? ParametrosFiltro.Predeterminados;
        var t = plantillas ?? Plantillas.Predeterminadas;
        var u = a.EsLiquido ? "100 ml" : "100 g";
        var lista = new List<Advertencia>();
        void Add(string codigo, Dictionary<string, string>? v = null) =>
            lista.Add(new Advertencia(codigo, Plantillas.Llenar(t.Advertencias[codigo], v ?? [])));

        if ((p.UsarSoloAptoMotor && !a.AptoMotor) || a.PorcionGramos <= 0 || a.KcalPor100 <= 0)
            Add(FiltroReglas.Catalogo);

        var suyos = a.Alergenos.Intersect(perfil.Alergenos).Order().ToList();
        if (suyos.Count > 0)
            Add(FiltroReglas.Alergeno, new() { ["alergenos"] = Nombres(suyos, catalogo) });
        else if (perfil.Alergenos.Count > 0 && a.EsProductoDeMarca && p.GruposMarcaConfirmarEtiqueta.Contains(a.GrupoCodigo))
            Add(FiltroReglas.AlergenoMarca, new() { ["alergenos"] = Nombres(perfil.Alergenos.Order().ToList(), catalogo) });

        if (perfil.TieneDiabetes)
        {
            if (p.CategoriasIgExcluidas.Contains(a.CategoriaIG) || a.IndiceGlucemico >= p.IgAltoDesde)
                Add(FiltroReglas.DiabetesIg, new() { ["ig"] = a.IndiceGlucemico is int ig ? $" ({ig.ToString(CultureInfo.InvariantCulture)})" : "" });
            if (a.AzucaresPor100 is null)
                Add(FiltroReglas.DiabetesAzucar + "_sin_dato");
            else if (a.AzucaresPor100 >= (a.EsLiquido ? p.AzucaresAltoDesdePor100ml : p.AzucaresAltoDesdePor100g))
                Add(FiltroReglas.DiabetesAzucar, new() { ["azucares"] = Plantillas.N(a.AzucaresPor100.Value, 1), ["unidad"] = u });
        }
        if (perfil.TieneHipertension)
        {
            if (a.SodioMgPor100 is null)
                Add(FiltroReglas.HipertensionSodio + "_sin_dato");
            else if (a.SodioMgPor100 >= (a.EsLiquido ? p.SodioAltoDesdeMgPor100ml : p.SodioAltoDesdeMgPor100g))
                Add(FiltroReglas.HipertensionSodio, new() { ["sodio"] = Plantillas.N(a.SodioMgPor100.Value, 0), ["unidad"] = u });
        }
        return lista;
    }

    public static IReadOnlyList<Advertencia> Para(PlatoMotor pl, PerfilFiltro perfil, CatalogoMotor catalogo,
        ParametrosFiltro? parametros = null, Plantillas? plantillas = null)
    {
        var p = parametros ?? ParametrosFiltro.Predeterminados;
        var t = plantillas ?? Plantillas.Predeterminadas;
        var lista = new List<Advertencia>();
        void Add(string codigo, Dictionary<string, string>? v = null) =>
            lista.Add(new Advertencia(codigo, Plantillas.Llenar(t.Advertencias[codigo], v ?? [])));

        if (p.PlatosExcluirClasificacion.Contains(pl.Clasificacion) || p.PlatosExcluirCalidad.Contains(pl.CalidadNutricional)
            || (p.PlatosExcluirRevisar && pl.Revisar) || pl.KcalPorcion is null or <= 0 || pl.PorcionG is null or <= 0
            || pl.ProteinaGPorcion is null || pl.CarbohidratosGPorcion is null || pl.GrasaGPorcion is null)
            Add(FiltroReglas.Catalogo);

        var suyos = pl.Alergenos.Intersect(perfil.Alergenos).Order().ToList();
        if (suyos.Count > 0)
            Add(FiltroReglas.Alergeno, new() { ["alergenos"] = Nombres(suyos, catalogo) });

        if (perfil.TieneDiabetes)
        {
            if (pl.IndiceGlucemico >= p.IgAltoDesde)
                Add(FiltroReglas.DiabetesIg, new() { ["ig"] = $" ({pl.IndiceGlucemico.Value.ToString(CultureInfo.InvariantCulture)})" });
            var az = pl.Por100g(pl.AzucaresGPorcion);
            if (az is null) Add(FiltroReglas.DiabetesAzucar + "_sin_dato");
            else if (az >= p.AzucaresAltoDesdePor100g)
                Add(FiltroReglas.DiabetesAzucar, new() { ["azucares"] = Plantillas.N(az.Value, 1), ["unidad"] = "100 g" });
        }
        if (perfil.TieneHipertension)
        {
            var na = pl.Por100g(pl.SodioMgPorcion);
            if (na is null) Add(FiltroReglas.HipertensionSodio + "_sin_dato");
            else if (na >= p.SodioAltoDesdeMgPor100g)
                Add(FiltroReglas.HipertensionSodio, new() { ["sodio"] = Plantillas.N(na.Value, 0), ["unidad"] = "100 g" });
        }
        return lista;
    }

    private static string Nombres(IReadOnlyList<int> ids, CatalogoMotor catalogo) =>
        Plantillas.Lista(ids.Select(id => catalogo.NombresAlergenos.GetValueOrDefault(id, $"alérgeno {id}")).ToList());
}
