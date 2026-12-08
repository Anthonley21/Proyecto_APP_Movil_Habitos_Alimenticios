using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>
/// ACT-07.3 · Normalización del catálogo: los CSV quedaron en 1FN/3FN y el motor obtiene los mismos datos que antes
/// (categoría de IG, plato ecuatoriano, origen y tiempo).
/// </summary>
public class NormalizacionCatalogoTests
{
    private static string Csv(string tabla) => Path.Combine(CatalogoCsv.BuscarCarpeta(), tabla + ".csv");
    private static List<Dictionary<string, string>> Leer(string tabla) => CatalogoCsv.Leer(Csv(tabla));
    private static string[] Columnas(string tabla) => Leer(tabla)[0].Keys.ToArray();

    // ---------------- 3FN: datos glucémicos calculados

    [Theory]
    [InlineData(4.99, 80, "no aplica (bajo en carbohidratos)")]   // casi sin carbohidratos: el IG no aplica
    [InlineData(5.0, null, "sin dato")]
    [InlineData(20, 55, "bajo")]
    [InlineData(20, 56, "medio")]
    [InlineData(20, 69, "medio")]
    [InlineData(20, 70, "alto")]
    public void Categoria_de_IG(double carbDisponible, int? ig, string esperada)
    {
        Assert.Equal(esperada, Glucemia.CategoriaIG((decimal)carbDisponible, ig));
    }

    [Fact]
    public void Carbohidratos_disponibles_y_carga_glucemica()
    {
        Assert.Equal(27.77m, Glucemia.CarbDisponible(28.17m, 0.4m));   // arroz blanco cocido
        Assert.Equal(0m, Glucemia.CarbDisponible(1m, 3m));             // nunca negativo
        Assert.Equal(5m, Glucemia.CarbDisponible(5m, null));
        Assert.Equal(16.0m, Glucemia.CargaGlucemica(31.9m, 50));       // 15,95 → 16,0 (redondeo hacia arriba)
        Assert.Null(Glucemia.CargaGlucemica(31.9m, null));
    }

    [Fact]
    public void La_categoria_calculada_reproduce_la_columna_que_tenia_el_CSV()
    {
        // Distribución de la antigua columna CategoriaIG de Alimentos.csv (997 alimentos, ACT-06 + 06.2)
        var conteo = Leer("Alimentos")
            .Select(f => Glucemia.CategoriaIG(
                Glucemia.CarbDisponible(decimal.Parse(f["CarbohidratosG"], System.Globalization.CultureInfo.InvariantCulture),
                    string.IsNullOrEmpty(f["FibraG"]) ? null : decimal.Parse(f["FibraG"], System.Globalization.CultureInfo.InvariantCulture)),
                string.IsNullOrEmpty(f["IndiceGlucemico"]) ? null : (int)decimal.Parse(f["IndiceGlucemico"], System.Globalization.CultureInfo.InvariantCulture)))
            .GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(345, conteo["no aplica (bajo en carbohidratos)"]);
        Assert.Equal(341, conteo["sin dato"]);
        Assert.Equal(194, conteo["bajo"]);
        Assert.Equal(73, conteo["medio"]);
        Assert.Equal(44, conteo["alto"]);
    }

    // ---------------- 1FN: platos

    [Fact]
    public void Los_platos_ecuatorianos_siguen_siendo_98()
    {
        // 87 con origen "Ecuador" + 11 adaptaciones ("Italia/Ecuador (adaptación)", "Ecuador (Esmeraldas)"…)
        Assert.Equal(98, CatalogoCsv.Real.Platos.Count(p => p.EsEcuatoriana));
    }

    [Fact]
    public void El_origen_y_el_tiempo_se_muestran_como_antes()
    {
        var lasana = CatalogoCsv.Real.Plato(30)!;   // Lasaña de Carne
        Assert.True(lasana.EsEcuatoriana);
        Assert.Equal("Italia/Ecuador (adaptación)", lasana.Datos!.PaisOrigen);
        Assert.Equal("Italia|Ecuador", string.Join("|", lasana.Datos.Origenes!));

        var sancocho = CatalogoCsv.Real.Plato(1)!;
        Assert.Equal("02:30", sancocho.Datos!.Tiempo);
        Assert.Equal(150, sancocho.Datos.TiempoMin);
        Assert.Equal("Sopa", string.Join("|", sancocho.Datos.Categorias!));
        Assert.Equal("Res", sancocho.Datos.Subtipo);
    }

    [Fact]
    public void Texto_de_origen_y_tiempo()
    {
        Assert.Equal("Desconocido (técnica general)", DatosPlato.TextoOrigen([], "técnica general"));
        Assert.Equal("Desconocido", DatosPlato.TextoOrigen([], null));
        Assert.Equal("Ecuador/Perú", DatosPlato.TextoOrigen(["Ecuador", "Perú"], null));
        Assert.Equal("00:08", DatosPlato.TextoTiempo(8));
        Assert.Null(DatosPlato.TextoTiempo(null));
    }

    [Fact]
    public void Cada_plato_tiene_tipo_y_tiempo_en_minutos()
    {
        var conTipo = Leer("PlatosCategorias").Select(f => f["PlatoId"]).ToHashSet();
        foreach (var p in Leer("Platos"))
        {
            Assert.Contains(p["Id"], conTipo);
            Assert.True(int.Parse(p["TiempoMin"]) > 0, $"Plato {p["Id"]}");
        }
    }

    [Fact]
    public void Las_tablas_varios_a_varios_no_repiten_ni_apuntan_a_ids_que_no_existen()
    {
        var platos = Leer("Platos").Select(f => f["Id"]).ToHashSet();
        foreach (var (tabla, catalogo, fk) in new[] { ("PlatosCategorias", "CategoriasPlato", "CategoriaId"), ("PlatosOrigenes", "Origenes", "OrigenId") })
        {
            var ids = Leer(catalogo).Select(f => f["Id"]).ToHashSet();
            var filas = Leer(tabla);
            Assert.All(filas, f => { Assert.Contains(f["PlatoId"], platos); Assert.Contains(f[fk], ids); });
            Assert.Equal(filas.Count, filas.Select(f => (f["PlatoId"], f[fk])).Distinct().Count());
            Assert.Equal(ids.Count, Leer(catalogo).Select(f => f["Nombre"]).Distinct().Count());   // nombres únicos
        }
    }

    // ---------------- Estructura de los CSV (cada CSV se llama como su tabla)

    [Fact]
    public void Los_CSV_de_tablas_intermedias_estan_en_plural()
    {
        foreach (var t in new[] { "AlimentosAlergenos", "AlimentosTiposComida", "PlatosTiposComida" })
            Assert.True(File.Exists(Csv(t)), t);
        foreach (var t in new[] { "AlimentoAlergeno", "AlimentoTipoComida", "PlatoTipoComida" })
            Assert.False(File.Exists(Csv(t)), t);
    }

    [Fact]
    public void Ya_no_hay_columnas_derivadas_ni_con_varios_valores()
    {
        Assert.DoesNotContain(Columnas("Alimentos"), c => c is "CarbDisponibleG" or "CategoriaIG" or "CargaGlucemica100g" or "Fuente");
        Assert.Contains("FuenteId", Columnas("Alimentos"));
        Assert.DoesNotContain(Columnas("Platos"), c => c is "Categoria" or "PaisOrigen" or "EsEcuatoriana" or "IngredientesSinEquivalente" or "Tiempo");
        Assert.Contains("TiempoMin", Columnas("Platos"));
    }

    [Fact]
    public void Los_textos_de_catalogo_cumplen_las_listas_cerradas_de_la_base()
    {
        // Mismas listas que los CHECK de ConfiguracionModelo (si un CSV trae otro valor, la carga fallaría)
        Assert.All(Leer("Alimentos"), f =>
        {
            Assert.Contains(f["CalidadAzucar"], new[] { "alta", "media", "estimada", "sin dato" });
            Assert.Contains(f["CalidadIG"], new[] { "alta", "media", "baja", "no aplica", "sin dato" });
        });
        Assert.All(Leer("Platos"), f =>
        {
            Assert.Contains(f["Clasificacion"], new[] { "preparable en Ecuador", "preparable con sustituto", "excluida (ingredientes no disponibles)" });
            Assert.Contains(f["CalidadNutricional"], new[] { "confiable", "aceptable", "baja" });
            Assert.Contains(f["Dificultad"], new[] { "Fácil", "Media", "Difícil" });
        });
        string[] estados = ["ok", "condimento", "sin cantidad", "agua", "cantidad asumida (1 cucharada)", "adorno (sin cantidad)",
            "disponible sin dato nutricional", "sin equivalente", "unidad sin peso conocido", "convertido de cocido a seco"];
        Assert.All(Leer("PlatoIngredientes"), f => Assert.Contains(f["Estado"], estados));
    }
}
