using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>Una alternativa del menú tal como la entrega la API o el motor, para revisarla contra el catálogo.</summary>
/// <param name="Tipo">"alimento", "plato" o "combinacion"</param>
/// <param name="Componentes">Ids de los alimentos de una combinación (vacío en los demás casos)</param>
public sealed record OpcionRevisada(
    int TipoComidaId, string Comida, double MetaKcal,
    string Tipo, int Id, string Nombre, double Kcal, IReadOnlyList<int> Componentes);

/// <summary>
/// ACT-14 · Revisión independiente de una alternativa del menú: vuelve a mirar los datos del catálogo (no usa
/// FiltroReglas.ReglaQueFalla, para que el motor no se califique a sí mismo) y devuelve cada regla que se rompe.
/// Una lista vacía = 0 violaciones.
/// </summary>
public static class VerificadorMenu
{
    public static IReadOnlyList<string> Violaciones(OpcionRevisada o, PerfilFiltro perfil, CatalogoMotor cat,
        ParametrosFiltro? parametros = null)
    {
        var p = parametros ?? ParametrosFiltro.Predeterminados;
        var v = new List<string>();
        var donde = $"{o.Comida} → {o.Nombre}";

        // Energía: dentro de la meta de la comida ± la tolerancia ampliada (15 %)
        if (Math.Abs(o.Kcal - o.MetaKcal) > o.MetaKcal * p.ToleranciaAmpliada + 0.5)
            v.Add($"energía: {donde} ({o.Kcal:0.#} kcal para una meta de {o.MetaKcal:0.#})");

        if (o.Tipo == "plato")
        {
            var pl = cat.Platos.FirstOrDefault(x => x.Id == o.Id);
            if (pl is null) { v.Add($"no existe en el catálogo: {donde}"); return v; }
            if (!pl.TiposComida.Contains(o.TipoComidaId)) v.Add($"tipo de comida: {donde}");
            if (pl.Alergenos.Overlaps(perfil.Alergenos)) v.Add($"alérgeno: {donde}");
            if (p.PlatosExcluirClasificacion.Contains(pl.Clasificacion) || p.PlatosExcluirCalidad.Contains(pl.CalidadNutricional)
                || (p.PlatosExcluirRevisar && pl.Revisar))
                v.Add($"plato no confiable: {donde}");
            if (perfil.TieneDiabetes)
            {
                if (pl.IndiceGlucemico >= p.IgAltoDesde) v.Add($"diabetes (IG alto): {donde}");
                var az = pl.Por100g(pl.AzucaresGPorcion);
                if (az is null ? p.ExcluirAzucaresSinDato : az >= p.AzucaresAltoDesdePor100g) v.Add($"diabetes (azúcares): {donde}");
            }
            if (perfil.TieneHipertension)
            {
                var na = pl.Por100g(pl.SodioMgPorcion);
                if (na is null ? p.ExcluirSodioSinDato : na >= p.SodioAltoDesdeMgPor100g) v.Add($"hipertensión (sodio): {donde}");
            }
            return v;
        }

        IReadOnlyList<int> ids = o.Tipo == "combinacion" ? o.Componentes : [o.Id];
        if (o.Tipo == "combinacion" && ids.Count != 2) v.Add($"combinación sin sus 2 partes: {donde}");
        foreach (var id in ids)
        {
            var a = cat.Alimentos.FirstOrDefault(x => x.Id == id);
            if (a is null) { v.Add($"no existe en el catálogo: {donde} (alimento {id})"); continue; }
            var parte = ids.Count > 1 ? $"{donde} ({a.Nombre})" : donde;
            if (p.UsarSoloAptoMotor && !a.AptoMotor) v.Add($"alimento con datos no aptos: {parte}");
            if (!a.TiposComida.Contains(o.TipoComidaId)) v.Add($"tipo de comida: {parte}");
            if (a.Alergenos.Overlaps(perfil.Alergenos)) v.Add($"alérgeno: {parte}");
            if (perfil.Alergenos.Count > 0 && a.EsProductoDeMarca && p.GruposMarcaConfirmarEtiqueta.Contains(a.GrupoCodigo))
                v.Add($"alérgeno (producto de marca sin etiqueta confirmada): {parte}");
            if (perfil.TieneDiabetes)
            {
                if (p.CategoriasIgExcluidas.Contains(a.CategoriaIG) || a.IndiceGlucemico >= p.IgAltoDesde)
                    v.Add($"diabetes (IG alto): {parte}");
                var tope = a.EsLiquido ? p.AzucaresAltoDesdePor100ml : p.AzucaresAltoDesdePor100g;
                if (a.AzucaresPor100 is null ? p.ExcluirAzucaresSinDato : a.AzucaresPor100 >= tope)
                    v.Add($"diabetes (azúcares): {parte}");
            }
            if (perfil.TieneHipertension)
            {
                var tope = a.EsLiquido ? p.SodioAltoDesdeMgPor100ml : p.SodioAltoDesdeMgPor100g;
                if (a.SodioMgPor100 is null ? p.ExcluirSodioSinDato : a.SodioMgPor100 >= tope)
                    v.Add($"hipertensión (sodio): {parte}");
            }
        }
        return v;
    }
}
