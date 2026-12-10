using NutriApp.Domain.Motor;

namespace NutriApp.Tests.Motor;

/// <summary>ACT-12 · Explicaciones con plantillas (botón «¿Por qué?»).</summary>
public class ExplicacionesTests
{
    public static TheoryData<string> Perfiles => new(PerfilesPrueba.Todos.Select(p => p.Nombre));

    private static IEnumerable<(AlternativasComida Comida, Alternativa Alt, Explicacion Exp)> Todas(PerfilPrueba perfil)
    {
        var cat = CatalogoCsv.Real;
        var req = CalculadoraRequerimiento.Calcular(perfil.Datos);
        foreach (var c in RankingCoseno.Recomendar(cat, perfil.Filtro, req))
            foreach (var a in c.Alternativas)
                yield return (c, a, Explicador.Explicar(a, c, perfil.Filtro, cat));
    }

    [Theory]
    [MemberData(nameof(Perfiles))]
    public void Cada_alternativa_de_los_20_perfiles_tiene_una_explicacion_completa(string nombrePerfil)
    {
        var perfil = PerfilesPrueba.Todos.Single(p => p.Nombre == nombrePerfil);
        var f = perfil.Filtro;
        foreach (var (comida, a, e) in Todas(perfil))
        {
            var todo = e.ComoTexto();
            var donde = $"{comida.Comida}: {a.Candidato.Nombre}";

            // Sin marcadores sin reemplazar y con la frase de resumen
            Assert.DoesNotContain("{", todo);
            Assert.StartsWith($"Encaja en tu {comida.Comida}", e.Resumen);

            // Siempre: energía, mezcla de nutrientes y variedad
            Assert.Contains(e.Puntos, p => p.StartsWith($"Aporta {Plantillas.N(a.Candidato.Kcal, 0)} kcal"));
            Assert.Contains(e.Puntos, p => p.StartsWith("Tiene ") && p.Contains("la mezcla es"));   // ACT-19.1: sin el número de similitud
            Assert.Contains(e.Puntos, p => p.Contains($"«{a.NombreGrupo}»"));

            // Solo si aplica: alérgenos, diabetes, hipertensión, combinación
            Assert.True(f.Alergenos.Count > 0 == e.Puntos.Any(p => p.StartsWith("No contiene")), donde);
            Assert.True(f.TieneDiabetes == e.Puntos.Any(p => p.Contains("índice glucémico", StringComparison.OrdinalIgnoreCase)), donde);
            Assert.True(f.TieneHipertension == e.Puntos.Any(p => p.Contains("sodio")), donde);
            Assert.True(a.Candidato.Componentes is not null == e.Puntos.Any(p => p.StartsWith("Combina ")), donde);

            // Con diabetes, la que no tiene IG medido lo dice (y por eso va después)
            if (f.TieneDiabetes && a.Candidato.IgSinDato)
                Assert.Contains(e.Puntos, p => p.StartsWith("No hay dato de su índice glucémico"));
        }
    }

    [Fact]
    public void Almuerzo_del_perfil_del_plan_explica_la_sopa_de_cangrejo()
    {
        var perfil = PerfilesPrueba.Todos[0];   // F 30, bajar, sin lácteos
        var (comida, a, e) = Todas(perfil).First(x => x.Comida.Comida == "almuerzo");

        Assert.Equal("Sopa de Cangrejo", a.Candidato.Nombre);
        Assert.Equal("Encaja en tu almuerzo: aporta 484 kcal de las 494 que necesitas y su mezcla de proteína, " +
                     "carbohidratos y grasa es casi idéntica a la que buscas.", e.Resumen);
        Assert.Contains("Aporta 484 kcal, el 98 % de la meta de tu almuerzo (494 kcal).", e.Puntos);
        Assert.Contains("No contiene lácteos, que marcaste en tu perfil: se revisaron todos los ingredientes de la receta.", e.Puntos);
        Assert.Contains("Es una receta ecuatoriana.", e.Puntos);
        Assert.Equal(493.5, comida.MetaKcal);
    }

    [Fact]
    public void Una_combinacion_nombra_sus_dos_partes()
    {
        var perfil = PerfilesPrueba.Todos[0];
        var (_, a, e) = Todas(perfil).First(x => x.Alt.Candidato.Componentes is not null);
        var partes = a.Candidato.Componentes!;
        var punto = Assert.Single(e.Puntos, p => p.StartsWith("Combina "));
        Assert.Contains(partes[0].Nombre, punto);
        Assert.Contains(partes[1].Nombre, punto);
    }

    [Fact]
    public void El_texto_completo_pone_cada_punto_en_su_linea()
    {
        var e = new Explicacion("Resumen.", ["Uno.", "Dos."]);
        Assert.Equal("Resumen.\n• Uno.\n• Dos.", e.ComoTexto());
    }

    [Theory]
    [InlineData(0.999, "casi idéntica")]
    [InlineData(0.98, "casi idéntica")]
    [InlineData(0.97, "muy parecida")]
    [InlineData(0.90, "parecida")]
    [InlineData(0.70, "menos parecida")]
    public void Parecido_en_palabras(double similitud, string texto) =>
        Assert.Equal(texto, Plantillas.Predeterminadas.TextoParecido(similitud));

    [Fact]
    public void Llenar_reemplaza_las_claves_y_deja_las_desconocidas()
    {
        var v = new Dictionary<string, string> { ["kcal"] = "350", ["comida"] = "cena" };
        Assert.Equal("350 kcal en tu cena {otra}", Plantillas.Llenar("{kcal} kcal en tu {comida} {otra}", v));
    }

    [Fact]
    public void Lista_de_nombres_en_espanol()
    {
        Assert.Equal("", Plantillas.Lista([]));
        Assert.Equal("gluten", Plantillas.Lista(["gluten"]));
        Assert.Equal("gluten y lácteos", Plantillas.Lista(["gluten", "lácteos"]));
        Assert.Equal("gluten, lácteos ni huevo", Plantillas.Lista(["gluten", "lácteos", "huevo"], "ni"));
    }

    [Theory]
    [InlineData(40, "bajo")]
    [InlineData(55, "bajo")]
    [InlineData(56, "medio")]
    [InlineData(69, "medio")]
    [InlineData(70, "alto")]
    public void Categoria_del_indice_glucemico(int ig, string categoria) =>
        Assert.Equal(categoria, Plantillas.Predeterminadas.CategoriaIg(ig, 70));

    [Fact]
    public void Faltar_una_plantilla_es_un_error_claro()
    {
        var json = System.Text.Json.Nodes.JsonNode.Parse(
            System.IO.File.ReadAllText(RutaParametros()))!.AsObject();
        json["explicaciones"]!.AsObject().Remove("resumen");
        var ex = Assert.Throws<InvalidOperationException>(() => Plantillas.DesdeJson(json.ToJsonString()));
        Assert.Contains("resumen", ex.Message);
    }

    /// <summary>parametros_motor.json del repositorio (el mismo que va incrustado).</summary>
    internal static string RutaParametros() =>
        Path.Combine(Directory.GetParent(CatalogoCsv.BuscarCarpeta())!.Parent!.FullName,
            "src", "NutriApp.Domain", "Motor", "parametros_motor.json");
}
